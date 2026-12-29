using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>What stands behind a building is not drawn, nor what has shrunk to a few pixels: for the city maps that are built while loading,
    /// which the engine's baked occlusion cannot know. Worked out for the very camera about to draw, so nothing comes up late. What is hidden but
    /// may throw a shadow into view keeps its shadow. A map with nothing big enough to hide behind is left alone.</summary>
    public static class MapCulling
    {
        // screen heights at High detail: about three pixels at 1440 lines, and the shadow of about twelve
        const float LeastSeen = 0.002f, LeastShadow = 0.008f;
        const int MostOccluders = 32;
        // m: this near, a lamp's shadow counts as well as the sun's (by day none is drawn)
        const float LampShadows = 50f;
        const int CheckedAFrame = 160;

        sealed class Item
        {
            public Object owner;
            public Renderer[] renderers;
            public ShadowCastingMode[] shadows;
            public bool casts, moves;
            public byte state;
        }

        struct Box { public float3 centre, x, y, z; public EntityId owner; }

        struct Plane9
        {
            public int count;
            public float4x4 a, b;
            public float4 c;
            public float4 this[int i]
            {
                get => i < 4 ? a[i] : i < 8 ? b[i - 4] : c;
                set { if (i < 4) a[i] = value; else if (i < 8) b[i - 4] = value; else c = value; }
            }
        }

        static readonly List<Item> items = new();
        static readonly List<Box> boxes = new();
        static NativeList<float3> centres, extents;
        static NativeArray<byte> wanted;
        static NativeList<float4> frustum;
        static NativeList<Plane9> volumes;
        static readonly UnityEngine.Plane[] planes = new UnityEngine.Plane[6];
        static MapOccluders table;
        static int checking, checkedFrame = -1;

        /// <summary>Every camera, also one drawing into a texture (stills in the editor); off: only the one on the screen.</summary>
        public static bool AllCameras { get; set; }
        /// <summary>Off: all is drawn as it was.</summary>
        public static bool On { get; set; } = true;
        public static int Occluders => boxes.Count;
        public static int Items => items.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            End();
            table = null;
            On = true;
        }

        /// <summary>Takes in the renderers of a map just built (before any static batching: its houses are known by their meshes),
        /// until the owner is taken out or destroyed.</summary>
        public static void Add(Object owner, IEnumerable<MeshRenderer> renderers)
        {
            Remove(null);
            if (!table) table = Resources.Load<MapOccluders>(MapOccluders.ResourceName);
            if (!table) return;
            var groups = new Dictionary<LODGroup, List<Renderer>>();
            var fresh = new List<(List<Renderer> renderers, Bounds bounds)>();
            foreach (var r in renderers)
            {
                if (!r || !r.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                if (r.enabled && r.gameObject.activeInHierarchy && Opaque(r) && table.TryGet(filter.sharedMesh, out var solid)) AddBox(owner, r.transform, solid);
                // see-through things are few and often move; the sky's and the sea's meshes reach everywhere
                var bounds = r.bounds;
                if (bounds.size.x > 150f || bounds.size.z > 150f) continue;
                var group = r.GetComponentInParent<LODGroup>();
                if (!group) fresh.Add((new List<Renderer> { r }, bounds));
                else if (groups.TryGetValue(group, out var list)) list.Add(r);
                else
                {
                    groups[group] = list = new List<Renderer> { r };
                    fresh.Add((list, bounds));
                }
            }
            if (!centres.IsCreated)
            {
                centres = new NativeList<float3>(1024, Allocator.Persistent);
                extents = new NativeList<float3>(1024, Allocator.Persistent);
                frustum = new NativeList<float4>(6, Allocator.Persistent);
                volumes = new NativeList<Plane9>(MostOccluders, Allocator.Persistent);
                RenderPipelineManager.beginCameraRendering += OnCamera;
                Application.quitting += End;
            }
            foreach (var (list, first) in fresh)
            {
                var item = new Item { owner = owner, renderers = list.ToArray(), shadows = new ShadowCastingMode[list.Count] };
                var bounds = first;
                for (int i = 0; i < list.Count; i++)
                {
                    item.shadows[i] = list[i].shadowCastingMode;
                    item.casts |= item.shadows[i] != ShadowCastingMode.Off;
                    bounds.Encapsulate(list[i].bounds);
                }
                items.Add(item);
                centres.Add(bounds.center);
                extents.Add(bounds.extents);
            }
        }

        /// <summary>Solid boxes (world space, square to the axes) nothing is seen through, in place of the owner's earlier ones: for a map that
        /// knows its own walls, as the labyrinth does.</summary>
        public static void HideBehind(Object owner, IEnumerable<Bounds> walls)
        {
            var id = owner.GetEntityId();
            boxes.RemoveAll(b => b.owner.Equals(id));
            foreach (var wall in walls)
                boxes.Add(new Box
                {
                    owner = id, centre = wall.center, x = new float3(wall.extents.x, 0f, 0f), y = new float3(0f, wall.extents.y, 0f), z = new float3(0f, 0f, wall.extents.z),
                });
        }

        static bool Opaque(Renderer r)
        {
            foreach (var m in r.sharedMaterials)
                if (!m || m.renderQueue >= (int)RenderQueue.AlphaTest) return false;
            return true;
        }

        static void AddBox(Object owner, Transform t, Bounds solid)
        {
            var m = t.localToWorldMatrix;
            var box = new Box
            {
                owner = owner.GetEntityId(),
                centre = m.MultiplyPoint3x4(solid.center),
                x = m.MultiplyVector(Vector3.right * solid.extents.x),
                y = m.MultiplyVector(Vector3.up * solid.extents.y),
                z = m.MultiplyVector(Vector3.forward * solid.extents.z),
            };
            // as it stands, whatever way up its model was made
            float up = math.abs(box.x.y) + math.abs(box.y.y) + math.abs(box.z.y);
            float across = math.max(math.length(box.x.xz), math.max(math.length(box.y.xz), math.length(box.z.xz)));
            if (up > 1.5f && across > 2f) boxes.Add(box);
        }

        /// <summary>The owner's map is taken down: what is left of it is drawn again. Whatever lost its owner goes as well.</summary>
        public static void Remove(Object owner)
        {
            var gone = new HashSet<EntityId>();
            int kept = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!item.owner || item.owner == owner)
                {
                    if (item.owner is not null) gone.Add(item.owner.GetEntityId());
                    Show(item, 0);
                    continue;
                }
                items[kept] = item;
                centres[kept] = centres[i];
                extents[kept++] = extents[i];
            }
            if (kept == items.Count) return;
            items.RemoveRange(kept, items.Count - kept);
            centres.Resize(kept, NativeArrayOptions.UninitializedMemory);
            extents.Resize(kept, NativeArrayOptions.UninitializedMemory);
            boxes.RemoveAll(b => gone.Contains(b.owner));
            checking = 0;
        }

        static void End()
        {
            foreach (var item in items) Show(item, 0);
            items.Clear();
            boxes.Clear();
            checking = 0;
            if (!centres.IsCreated) return;
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            Application.quitting -= End;
            centres.Dispose();
            extents.Dispose();
            frustum.Dispose();
            volumes.Dispose();
            if (wanted.IsCreated) wanted.Dispose();
        }

        static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera.orthographic || !AllCameras && (camera.targetTexture || !Application.isPlaying)) return;
            View(camera);
        }

        /// <summary>Hides what this camera cannot see.</summary>
        public static void View(Camera camera)
        {
            if (items.Count == 0 || boxes.Count == 0) return;
            if (!On)
            {
                foreach (var item in items) Show(item, 0);
                return;
            }
            Follow();
            float3 eye = camera.transform.position;
            Volumes(camera, eye);

            var sun = RenderSettings.sun;
            bool sunny = sun && sun.isActiveAndEnabled && sun.shadows != LightShadows.None;
            float3 ray = sunny ? sun.transform.forward : new float3(0f, -1f, 0f);
            if (wanted.Length != items.Count)
            {
                if (wanted.IsCreated) wanted.Dispose();
                wanted = new NativeArray<byte>(items.Count, Allocator.Persistent);
            }
            float detail = 2f / Mathf.Max(0.3f, QualitySettings.lodBias);
            new Sift
            {
                centres = centres.AsArray(), extents = extents.AsArray(), frustum = frustum.AsArray(), volumes = volumes.AsArray(), wanted = wanted,
                eye = eye, ray = ray, sunny = sunny, lamps = !sunny || sun.intensity < 0.6f, tall = 2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad),
                leastSeen = LeastSeen * detail, leastShadow = LeastShadow * detail,
            }.Schedule(items.Count, 128).Complete();
            for (int i = 0; i < items.Count; i++)
                if (items[i].state != wanted[i]) Show(items[i], wanted[i]);
        }

        // what moves is found out by looking at a few of them every frame, and is followed from then on
        static void Follow()
        {
            if (checkedFrame == Time.frameCount && Application.isPlaying) return;
            checkedFrame = Time.frameCount;
            for (int i = 0; i < items.Count; i++)
                if (items[i].moves) Measure(i);
            for (int n = Mathf.Min(CheckedAFrame, items.Count); n > 0; n--)
            {
                checking = (checking + 1) % items.Count;
                if (!items[checking].moves && Measure(checking)) items[checking].moves = true;
            }
        }

        static bool Measure(int i)
        {
            bool any = false;
            float3 low = default, high = default;
            foreach (var r in items[i].renderers)
            {
                if (!r) continue;
                var b = r.bounds;
                float3 min = b.min, max = b.max;
                low = any ? math.min(low, min) : min;
                high = any ? math.max(high, max) : max;
                any = true;
            }
            if (!any) return false;
            float3 centre = (low + high) * 0.5f, extent = (high - low) * 0.5f;
            if (math.cmax(math.abs(centre - centres[i])) < 0.01f && math.cmax(math.abs(extent - extents[i])) < 0.01f) return false;
            centres[i] = centre;
            extents[i] = extent;
            return true;
        }

        // 0 drawn, 1 only its shadow, 2 not at all
        static void Show(Item item, byte state)
        {
            if (item.state == state) return;
            item.state = state;
            for (int i = 0; i < item.renderers.Length; i++)
            {
                var r = item.renderers[i];
                if (!r) continue;
                bool shadowOnly = state == 1 && item.shadows[i] != ShadowCastingMode.Off;
                var mode = shadowOnly ? ShadowCastingMode.ShadowsOnly : item.shadows[i];
                if (r.shadowCastingMode != mode) r.shadowCastingMode = mode;
                bool off = state != 0 && !shadowOnly;
                if (r.forceRenderingOff != off) r.forceRenderingOff = off;
            }
        }

        // the space behind each of the buildings that cover most of the view
        static void Volumes(Camera camera, float3 eye)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            frustum.Clear();
            foreach (var p in planes) frustum.Add(new float4(p.normal, p.distance));
            volumes.Clear();
            var best = new NativeList<float2>(boxes.Count, Allocator.Temp);
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                float3 reach = math.abs(b.x) + math.abs(b.y) + math.abs(b.z);
                if (Outside(frustum.AsArray(), b.centre, reach)) continue;
                float d2 = math.max(1f, math.distancesq(b.centre, eye));
                best.Add(new float2(-math.length(reach.xz) * reach.y / d2, i));
            }
            best.Sort(new ByCover());
            for (int k = 0; k < best.Length && volumes.Length < MostOccluders; k++)
                if (Behind(boxes[(int)best[k].y], eye, out var volume)) volumes.Add(volume);
            best.Dispose();
        }

        struct ByCover : IComparer<float2>
        {
            public int Compare(float2 a, float2 b) => a.x.CompareTo(b.x);
        }

        // planes, looking in: the near faces' and one through the eye and each edge of the outline
        static bool Behind(in Box b, float3 eye, out Plane9 volume)
        {
            volume = default;
            var axes = new float3x3(b.x, b.y, b.z);
            float3 to = eye - b.centre;
            var facing = new int3(0);
            int seen = 0;
            for (int i = 0; i < 3; i++)
            {
                float length = math.length(axes[i]);
                if (length < 0.01f) return false;
                float along = math.dot(to, axes[i] / length);
                if (math.abs(along) <= length) continue;
                facing[i] = along > 0f ? 1 : -1;
                seen++;
            }
            if (seen == 0) return false;   // inside it
            for (int i = 0; i < 3; i++)
            {
                if (facing[i] == 0) continue;
                float3 n = -math.normalize(axes[i]) * facing[i];
                volume[volume.count++] = new float4(n, -math.dot(n, b.centre + axes[i] * facing[i]));
            }
            // an edge lies between a face of axis i and one of axis j, along axis k; on the outline when just one of the two looks at the eye
            for (int k = 0; k < 3; k++)
            {
                int i = (k + 1) % 3, j = (k + 2) % 3;
                for (int si = -1; si <= 1; si += 2)
                for (int sj = -1; sj <= 1; sj += 2)
                {
                    if (facing[i] == si == (facing[j] == sj)) continue;
                    float3 on = b.centre + axes[i] * si + axes[j] * sj;
                    float3 n = math.normalizesafe(math.cross(on - eye, axes[k]));
                    if (math.lengthsq(n) < 0.5f) return false;
                    if (math.dot(n, b.centre - eye) < 0f) n = -n;
                    if (volume.count >= 9) return false;
                    volume[volume.count++] = new float4(n, -math.dot(n, eye));
                }
            }
            return true;
        }

        static bool Outside(in NativeArray<float4> planes, float3 centre, float3 extent)
        {
            for (int i = 0; i < planes.Length; i++)
                if (math.dot(planes[i].xyz, centre) + planes[i].w + math.dot(math.abs(planes[i].xyz), extent) < 0f) return true;
            return false;
        }

        [BurstCompile]
        struct Sift : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> centres, extents;
            [ReadOnly] public NativeArray<float4> frustum;
            [ReadOnly] public NativeArray<Plane9> volumes;
            [WriteOnly] public NativeArray<byte> wanted;
            public float3 eye, ray;
            public bool sunny, lamps;
            public float tall, leastSeen, leastShadow;

            public void Execute(int i)
            {
                float3 centre = centres[i], extent = extents[i];
                float size = 2f * math.cmax(extent);
                float distance = math.length(math.max(0f, math.abs(eye - centre) - extent));
                float share = size / (math.max(0.1f, distance) * tall);
                bool tiny = share < leastSeen, faint = share < leastShadow;
                // the engine leaves out what is beside the view by itself; only its shadow is asked about here
                bool aside = Outside(frustum, centre, extent);
                bool hidden = tiny || !aside && Covered(centre, extent);
                if (!hidden && !aside)
                {
                    wanted[i] = 0;
                    return;
                }
                if (faint)
                {
                    wanted[i] = 2;
                    return;
                }
                if (lamps && distance < LampShadows)
                {
                    wanted[i] = 1;
                    return;
                }
                if (!sunny)
                {
                    wanted[i] = 2;
                    return;
                }
                // where its shadow can fall: from it down the sun's way to a little under its foot
                float drop = extent.y * 2f + 8f;
                float3 reach = ray * (drop / math.max(0.12f, -ray.y));
                float3 low = math.min(centre - extent, centre - extent + reach), high = math.max(centre + extent, centre + extent + reach);
                float3 c = (low + high) * 0.5f, e = (high - low) * 0.5f;
                wanted[i] = Outside(frustum, c, e) || Covered(c, e) ? (byte)2 : (byte)1;
            }

            bool Covered(float3 centre, float3 extent)
            {
                for (int v = 0; v < volumes.Length; v++)
                {
                    var volume = volumes[v];
                    bool all = true;
                    for (int p = 0; p < volume.count && all; p++)
                    {
                        float4 plane = volume[p];
                        all = math.dot(plane.xyz, centre) + plane.w - math.dot(math.abs(plane.xyz), extent) > 0.02f;
                    }
                    if (all) return true;
                }
                return false;
            }
        }
    }
}
