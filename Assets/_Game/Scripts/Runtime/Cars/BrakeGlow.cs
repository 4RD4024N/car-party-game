using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Brake discs that glow through the spokes after hard stops from speed: on the wheel's own disc where it has one
    /// (else a ring behind the rim face), dark red to
    /// orange as it heats, cooling over a few seconds. Read from how fast the car slows, so every machine sees the same.</summary>
    [DisallowMultipleComponent]
    public class BrakeGlow : MonoBehaviour
    {
        // brake temperature as a hidden bar (owner, 2026-12-16): 0 cold to Max, the glow read off it. Braking fills it by
        // how hard it slows and how fast the car is going (the heat a disc takes is the speed it scrubs off, worth more
        // from high speed): Gain units a second per m/s² at FastSpeed, less below. A full stop from FastSpeed adds about
        // 24, from 25 m/s about 9, from town speed next to nothing. It cools on its own, quicker the hotter it is.
        public const float Max = 100f;
        const float Gain = 0.6f, FastSpeed = 40f;
        const float CoolBase = 1.5f, CoolShare = 0.025f;
        // dark red from here, bright orange at GlowFull and above: one hard stop from speed shows a dull red,
        // two or three in a row glow
        const float GlowFrom = 10f, GlowFull = 70f;
        // above this a frame's slowing is a crash, not the brakes
        const float CrashDecel = 40f;
        const float RearShare = 0.6f;
        // behind the spokes: this share of the face depth out from the wheel's middle
        const float Depth = 0.15f;

        static readonly int HeatId = Shader.PropertyToID("_Heat");
        static Material material;

        class Disc
        {
            public CarController.Wheel wheel;
            public Transform visual;
            public MeshRenderer renderer;
            public float share;
        }

        readonly List<Disc> discs = new();
        CarController car;
        CarLights lights;
        MaterialPropertyBlock block;
        float lastSpeed, temperature;
        CarView view;

        /// <summary>The brakes' temperature bar, 0..Max</summary>
        public float Temperature => temperature;
        bool hasLast;

        void Awake()
        {
            car = GetComponent<CarController>();
            lights = GetComponent<CarLights>();
            block = new MaterialPropertyBlock();
        }

        void OnDestroy() => Clear();

        void Clear()
        {
            foreach (var d in discs)
                if (d.renderer) Destroy(d.renderer.gameObject);
            discs.Clear();
        }

        void LateUpdate()
        {
            if (!car || !view.Due(car, out float dt)) return;
            // smoothed: a remote car's velocity comes in steps
            float raw = Vector3.Dot(car.Velocity, transform.forward);
            float speed = hasLast && dt > 0f ? Mathf.Lerp(lastSpeed, raw, 1f - Mathf.Exp(-dt / 0.08f)) : raw;
            if (hasLast && dt > 0f)
            {
                // slowing in the direction of travel, either way round
                float decel = (Mathf.Abs(lastSpeed) - Mathf.Abs(speed)) / dt;
                // only the brake pedal heats them: a drift's slide scrubs speed off too, but not through the discs
                if (decel > 0f && decel < CrashDecel && Braking())
                    temperature += decel * Gain * (Mathf.Abs(speed) / FastSpeed * 2f) * dt;
            }
            lastSpeed = speed;
            hasLast = car.IsInWorld;
            temperature = Mathf.Clamp(temperature - (CoolBase + temperature * CoolShare) * dt, 0f, Max);
            // the shader's heat: 0 dark, 1.4 its brightest
            float heat = Mathf.InverseLerp(GlowFrom, GlowFull, temperature) * 1.4f;

            bool on = GraphicsOptions.Effects.Value > 0.5f && heat > 0.04f;
            if (on && !Bound()) Bind();
            foreach (var d in discs)
            {
                if (!d.renderer) continue;
                float h = on && !d.wheel.lost ? heat * d.share : 0f;
                bool show = h > 0.04f;
                if (d.renderer.enabled != show) d.renderer.enabled = show;
                if (!show) continue;
                block.SetFloat(HeatId, h);
                d.renderer.SetPropertyBlock(block);
            }
        }

        bool Braking() => lights ? lights.ServiceBraking : CarController.IsServiceBraking(car.Throttle, car.ForwardSpeed);

        bool Bound()
        {
            var wheels = car.Wheels;
            if (discs.Count != wheels.Count) return false;
            for (int i = 0; i < discs.Count; i++)
                if (discs[i].visual != wheels[i].visual) return false;
            return true;
        }

        void Bind()
        {
            Clear();
            if (!material)
            {
                var shader = Shader.Find("Hidden/CarParty/Brake Glow");
                if (!shader) return;
                material = new Material(shader) { name = "BrakeGlow", hideFlags = HideFlags.DontSave };
            }
            float frontZ = float.MinValue;
            foreach (var wheel in car.Wheels)
                if (wheel.anchor) frontZ = Mathf.Max(frontZ, transform.InverseTransformPoint(wheel.anchor.position).z);
            foreach (var wheel in car.Wheels)
            {
                var d = new Disc { wheel = wheel, visual = wheel.visual };
                discs.Add(d);
                if (!wheel.visual) continue;
                var filter = wheel.visual.GetComponentInChildren<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                Bounds b = filter.sharedMesh.bounds;
                float outward = Mathf.Sign(filter.transform.InverseTransformDirection(transform.right).x
                                           * transform.InverseTransformPoint(filter.transform.TransformPoint(b.center)).x);
                if (outward == 0f) outward = 1f;
                // a wheel with its own brake disc glows on that disc's faces
                var own = DiscOf(filter.sharedMesh, filter.GetComponent<Renderer>(), b.center);
                if (own)
                {
                    var hot = new GameObject("BrakeGlow", typeof(MeshFilter), typeof(MeshRenderer));
                    hot.transform.SetParent(filter.transform, false);
                    hot.GetComponent<MeshFilter>().sharedMesh = own;
                    Setup(d, hot, frontZ, wheel);
                    continue;
                }
                float tyre = Mathf.Max(b.extents.y, b.extents.z);
                if (!WheelBlur.MeasureRim(filter.sharedMesh, filter.GetComponent<Renderer>(), b.center, outward, out float rim, out float face))
                {
                    rim = tyre * 0.66f;
                    face = b.extents.x;
                }
                var go = new GameObject("BrakeGlow", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(filter.transform, false);
                go.transform.localPosition = b.center + new Vector3(outward * face * Depth, 0f, 0f);
                go.transform.localScale = new Vector3(outward, rim * 0.85f, rim * 0.85f);
                go.GetComponent<MeshFilter>().sharedMesh = WheelBlur.DiscMesh();
                Setup(d, go, frontZ, wheel);
            }
        }

        void Setup(Disc d, GameObject go, float frontZ, CarController.Wheel wheel)
        {
            d.renderer = go.GetComponent<MeshRenderer>();
            d.renderer.sharedMaterial = material;
            d.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            d.renderer.receiveShadows = false;
            d.renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            d.renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            d.renderer.enabled = false;
            // front brakes do most of the stopping
            bool front = wheel.anchor && transform.InverseTransformPoint(wheel.anchor.position).z > frontZ - 0.5f;
            d.share = front ? 1f : RearShare;
        }

        // the wheel mesh's own brake disc (a "BrakeDisc" submesh) as a mesh of its own, uv mapped so the disc's edge is at
        // the unit circle like the stand-in ring; null when the wheel has none. One per wheel mesh, shared by every car
        static readonly Dictionary<Mesh, Mesh> OwnDiscs = new();

        /// <summary>The discs of wheels about to be destroyed go with them.</summary>
        internal static void Forget(HashSet<Mesh> wheels)
        {
            foreach (var wheel in wheels)
                if (OwnDiscs.Remove(wheel, out var disc) && disc) Destroy(disc);
        }

        static Mesh DiscOf(Mesh mesh, Renderer renderer, Vector3 centre)
        {
            if (!mesh) return null;
            if (OwnDiscs.TryGetValue(mesh, out var cached)) return cached;
            Mesh disc = null;
            var materials = renderer ? renderer.sharedMaterials : null;
            if (mesh.isReadable && materials != null)
            {
                int slot = -1;
                for (int s = 0; s < Mathf.Min(materials.Length, mesh.subMeshCount); s++)
                {
                    string n = materials[s] ? materials[s].name.ToLowerInvariant() : "";
                    if (n.Contains("brakedisc") || n.Contains("brake_disc") || n.Contains("rotor")) { slot = s; break; }
                }
                if (slot >= 0)
                {
                    var vertices = new List<Vector3>();
                    var indices = new List<int>();
                    mesh.GetVertices(vertices);
                    mesh.GetIndices(indices, slot);
                    var remap = new Dictionary<int, int>();
                    var verts = new List<Vector3>();
                    var tris = new List<int>();
                    foreach (int i in indices)
                    {
                        if (!remap.TryGetValue(i, out int j))
                        {
                            j = verts.Count;
                            remap[i] = j;
                            verts.Add(vertices[i]);
                        }
                        tris.Add(j);
                    }
                    float radius = 0f;
                    foreach (var v in verts)
                        radius = Mathf.Max(radius, new Vector2(v.y - centre.y, v.z - centre.z).magnitude);
                    if (verts.Count >= 8 && radius > 0.01f)
                    {
                        var uvs = new List<Vector2>(verts.Count);
                        foreach (var v in verts)
                            uvs.Add(new Vector2((v.y - centre.y) / radius * 0.5f + 0.5f, (v.z - centre.z) / radius * 0.5f + 0.5f));
                        disc = new Mesh { name = mesh.name + "_BrakeGlow", hideFlags = HideFlags.DontSave };
                        disc.SetVertices(verts);
                        disc.SetUVs(0, uvs);
                        disc.SetTriangles(tris, 0);
                        disc.RecalculateBounds();
                    }
                }
            }
            OwnDiscs[mesh] = disc;
            return disc;
        }
    }
}
