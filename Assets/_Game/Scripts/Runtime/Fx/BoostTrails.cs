using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>On boost the car's red tail lenses smear backwards into streaks of light, longer the faster it goes, drawn by
    /// CarParty/Fx Lamp Streak. The streaks start where this car's own red lenses are on its model (a Formula's rain light
    /// and wing-end lamps, a saloon's two clusters), not at the lamp rig's stand-in points; the rig's tail lamps only when
    /// the model has no red lens. They fade out behind once the boost ends. Owned by <see cref="CarFx"/>; looks only.</summary>
    sealed class BoostTrails
    {
        // seconds of travel a streak keeps at full speed, and the speed (m/s) it is that long at
        const float MostTime = 0.2f, FullSpeed = 45f;
        // streak width from the lens's size, within these (m)
        const float NarrowWidth = 0.07f, WideWidth = 0.17f;
        const int MostStreaks = 4;
        // lens triangles closer than this (m) are one lamp; a lamp smaller than this share of the biggest draws no streak
        const float SameLamp = 0.2f, SmallLamp = 0.12f;
        // a lamp that jumps further than this in one frame was moved (respawn, teleport): no streak across the map
        const float Jump = 12f;

        static readonly Color Tail = new(1f, 0.1f, 0.05f, 1f);

        // where a streak starts: a point on the part that holds the lens, so it moves with that part (dents, a lost bumper)
        struct Source
        {
            public Renderer part;
            public Vector3 local;
            public float width;
            public int side; // the rig's tail lamp on this side says whether it is broken: 0 left, 1 right
        }

        readonly List<Source> sources = new();
        readonly List<TrailRenderer> trails = new();
        readonly List<Vector3> last = new();
        readonly List<bool> had = new();
        readonly List<float> shownWidth = new();
        Transform measuredBody;
        float share;

        public void Step(CarController car, CarLights lights, bool boosting, float dt)
        {
            float speed = car ? Mathf.Max(0f, car.ForwardSpeed) : 0f;
            share = Mathf.MoveTowards(share, boosting ? 1f : 0f, dt * (boosting ? 8f : 3f));
            float time = MostTime * Mathf.Clamp01(speed / FullSpeed) * share;
            if (car && (boosting || share > 0f)) Measure(car);

            for (int i = 0; i < Mathf.Max(sources.Count, trails.Count); i++)
            {
                Vector3 point = default;
                bool lamp = i < sources.Count && lights && car && car.IsInWorld && Where(sources[i], lights, out point);
                var trail = i < trails.Count ? trails[i] : null;
                if (!lamp)
                {
                    if (trail) trail.emitting = false;
                    if (i < had.Count) had[i] = false;
                    continue;
                }
                if (!trail)
                {
                    if (!boosting) continue;
                    while (trails.Count <= i)
                    {
                        trails.Add(null);
                        last.Add(default);
                        had.Add(false);
                        shownWidth.Add(0f);
                    }
                    trail = trails[i] = Make();
                    if (!trail) continue;
                }
                float width = sources[i].width;
                if (!Mathf.Approximately(shownWidth[i], width))
                {
                    shownWidth[i] = width;
                    trail.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, width * 0.35f));
                }
                if (had[i] && (point - last[i]).sqrMagnitude > Jump * Jump) trail.Clear();
                last[i] = point;
                had[i] = true;
                trail.transform.position = point;
                // a streak shortens with its time, so a fading boost draws the tails in rather than cutting them off
                trail.time = Mathf.Max(0.001f, time);
                trail.emitting = share > 0.02f && speed > 4f;
            }
        }

        // the streak's start now; false when its part is gone or hidden, or the tail lamp on its side is broken
        static bool Where(Source source, CarLights lights, out Vector3 world)
        {
            world = default;
            if (source.part)
            {
                if (!source.part.enabled || !source.part.gameObject.activeInHierarchy) return false;
                if (!lights.LampAt(2 + source.side, out _)) return false;
                world = source.part.transform.TransformPoint(source.local);
                return true;
            }
            return lights.LampAt(2 + source.side, out world);
        }

        // the red lenses on this body, once per body: rear-facing LensRed triangles gathered into lamps
        void Measure(CarController car)
        {
            var body = car.transform.Find("Body");
            if (body == measuredBody && sources.Count > 0) return;
            measuredBody = body;
            sources.Clear();
            if (body) FindLenses(car.transform, body, sources);
            if (sources.Count == 0)
                for (int side = 0; side < 2; side++)
                    sources.Add(new Source { side = side, width = 0.13f });
        }

        struct Lamp
        {
            public Vector3 sum;     // area-weighted, in car space
            public float area;
            public Vector3 min, max;
            public Renderer part;
            public Vector3 Centre => sum / Mathf.Max(area, 1e-8f);
        }

        static readonly List<Vector3> Vertices = new();
        static readonly List<int> Indices = new();
        static readonly List<Material> Materials = new();

        static void FindLenses(Transform car, Transform body, List<Source> into)
        {
            var lamps = new List<Lamp>();
            var rig = body.Find("LampRig");
            var toCar = car.worldToLocalMatrix;
            foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (rig && renderer.transform.IsChildOf(rig)) continue;
                if (renderer.name.StartsWith("RearLens")) continue;
                if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                var mesh = filter.sharedMesh;
                renderer.GetSharedMaterials(Materials);
                Vertices.Clear();
                bool loaded = false;
                var partToCar = toCar * renderer.transform.localToWorldMatrix;
                for (int sub = 0; sub < Mathf.Min(mesh.subMeshCount, Materials.Count); sub++)
                {
                    var material = Materials[sub];
                    if (!material || !material.name.StartsWith("LensRed")) continue;
                    if (!loaded)
                    {
                        mesh.GetVertices(Vertices);
                        loaded = true;
                    }
                    mesh.GetTriangles(Indices, sub);
                    for (int t = 0; t + 2 < Indices.Count; t += 3)
                    {
                        Vector3 a = partToCar.MultiplyPoint3x4(Vertices[Indices[t]]);
                        Vector3 b = partToCar.MultiplyPoint3x4(Vertices[Indices[t + 1]]);
                        Vector3 c = partToCar.MultiplyPoint3x4(Vertices[Indices[t + 2]]);
                        Vector3 cross = Vector3.Cross(b - a, c - a);
                        float area = cross.magnitude * 0.5f;
                        if (area < 1e-7f) continue;
                        // facing back, either winding (a lens may be modelled inside out)
                        float back = Mathf.Abs(cross.z) / (area * 2f);
                        Vector3 centre = (a + b + c) / 3f;
                        if (back < 0.35f) continue;
                        Gather(lamps, renderer, centre, area);
                    }
                }
            }
            if (lamps.Count == 0) return;

            // only the rear half's lenses: a red reflector up front is not a tail lamp
            float rearmost = float.MaxValue, frontmost = float.MinValue;
            foreach (var lamp in lamps)
            {
                rearmost = Mathf.Min(rearmost, lamp.min.z);
                frontmost = Mathf.Max(frontmost, lamp.max.z);
            }
            lamps.RemoveAll(l => l.Centre.z > Mathf.Lerp(rearmost, frontmost, 0.5f) && frontmost - rearmost > 1f);
            lamps.Sort((x, y) => y.area.CompareTo(x.area));
            float biggest = lamps.Count > 0 ? lamps[0].area : 0f;
            foreach (var lamp in lamps)
            {
                if (into.Count >= MostStreaks || lamp.area < biggest * SmallLamp) break;
                var centre = lamp.Centre;
                // just behind the lens, so the streak leaves its face rather than its middle
                var start = new Vector3(centre.x, centre.y, lamp.min.z - 0.02f);
                var size = lamp.max - lamp.min;
                float width = Mathf.Clamp(Mathf.Min(Mathf.Max(size.x, 0.01f), Mathf.Max(size.y, 0.01f)) * 1.1f, NarrowWidth, WideWidth);
                into.Add(new Source
                {
                    part = lamp.part,
                    local = lamp.part.transform.InverseTransformPoint(car.TransformPoint(start)),
                    width = width,
                    side = centre.x < 0f ? 0 : 1,
                });
            }
        }

        static void Gather(List<Lamp> lamps, Renderer part, Vector3 centre, float area)
        {
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                if (lamp.part != part || (lamp.Centre - centre).sqrMagnitude > SameLamp * SameLamp) continue;
                lamp.sum += centre * area;
                lamp.area += area;
                lamp.min = Vector3.Min(lamp.min, centre);
                lamp.max = Vector3.Max(lamp.max, centre);
                lamps[i] = lamp;
                return;
            }
            lamps.Add(new Lamp { sum = centre * area, area = area, min = centre, max = centre, part = part });
        }

        static Material streakMaterial;

        static Material StreakMaterial()
        {
            if (streakMaterial) return streakMaterial;
            var shader = Shader.Find("CarParty/Fx Lamp Streak");
            if (shader && shader.isSupported) return streakMaterial = new Material(shader) { name = "LampStreak" };
            var library = FxLibrary.Instance;
            return library ? library.Get(FxKind.Beam) : null;
        }

        static TrailRenderer Make()
        {
            var material = StreakMaterial();
            if (!material) return null;
            var go = new GameObject("BoostTrailTail");
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.textureMode = LineTextureMode.Stretch;
            trail.alignment = LineAlignment.View;
            trail.minVertexDistance = 0.2f;
            trail.numCapVertices = 2;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 0.001f;
            // the streak shader reads how far along it is from the alpha (1 at the lamp, 0 at the tail) and fades by itself;
            // the plain beam gets the same as a fade
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Tail, 0f), new GradientColorKey(Tail, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            return trail;
        }

        public void Dispose()
        {
            foreach (var trail in trails)
                if (trail) Object.Destroy(trail.gameObject);
        }
    }
}
