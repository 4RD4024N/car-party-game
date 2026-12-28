using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>On boost the car's tail lamps light up and smear backwards into short soft streaks, longer the faster it goes,
    /// drawn by CarParty/Fx Lamp Streak. They start at the shells that light up as its tail lamps (LampRig Brake_L/R), split
    /// into the separate lamps, and each is as wide as its lamp looks from the camera: a light bar leaves a band, a round
    /// lamp a line. Owned by <see cref="CarFx"/>; looks only.</summary>
    sealed class BoostTrails
    {
        // seconds of travel a streak keeps at full speed, and the speed (m/s) it is that long at
        const float MostTime = 0.12f, FullSpeed = 45f;
        const float Narrowest = 0.05f;      // m
        const int MostPerSide = 2;
        // lit triangles whose boxes come this close (m) are one lamp; a lamp smaller than this share of the side's biggest
        // draws no streak (a third brake light)
        const float SameLamp = 0.05f, SmallLamp = 0.3f;
        // a lamp that jumps further than this in one frame was moved (respawn, teleport): no streak across the map
        const float Jump = 12f;

        static readonly Color Tail = new(1f, 0.1f, 0.05f, 1f);

        // where a streak starts
        struct Source
        {
            public int side;        // 0 left, 1 right
            public Vector3 local;   // on the side's shell
            public Vector2 size;    // the lamp's width and height on the car (m)
        }

        readonly List<Source> sources = new();
        readonly List<TrailRenderer> trails = new();
        readonly List<Vector3> last = new();
        readonly List<bool> had = new();
        readonly Renderer[] shells = new Renderer[2];
        float share;

        public void Step(CarController car, CarLights lights, bool boosting, float dt)
        {
            float speed = car ? Mathf.Max(0f, car.ForwardSpeed) : 0f;
            share = Mathf.MoveTowards(share, boosting ? 1f : 0f, dt * (boosting ? 8f : 3f));
            float time = MostTime * Mathf.Clamp01(speed / FullSpeed) * share;
            if (lights) lights.BoostGlow = share;
            if (car && lights && share > 0f) Measure(car, lights);
            var camera = share > 0f ? Camera.main : null;

            for (int i = 0; i < Mathf.Max(sources.Count, trails.Count); i++)
            {
                Vector3 point = default;
                bool lamp = i < sources.Count && CarLights.TailLights && lights && car && car.IsInWorld && Where(sources[i], lights, out point);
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
                    }
                    trail = trails[i] = Make();
                    if (!trail) continue;
                }
                if (camera) trail.widthMultiplier = Width(sources[i].size, car.transform, camera.transform.position - point);
                if (had[i] && (point - last[i]).sqrMagnitude > Jump * Jump) trail.Clear();
                last[i] = point;
                had[i] = true;
                trail.transform.position = point;
                // a streak shortens with its time, so a fading boost draws the tails in rather than cutting them off
                trail.time = Mathf.Max(0.001f, time);
                trail.emitting = share > 0.02f && speed > 4f;
            }
        }

        // the lamp's size across its streak, as the camera sees it: its width from behind and above, its height from the side
        static float Width(Vector2 size, Transform car, Vector3 toCamera)
        {
            Vector3 across = Vector3.Cross(car.forward, toCamera).normalized;
            float width = Mathf.Abs(Vector3.Dot(across, car.right)) * size.x + Mathf.Abs(Vector3.Dot(across, car.up)) * size.y;
            return Mathf.Max(Narrowest, width);
        }

        // the streak's start now; false when the tail lamp on its side is gone or broken
        static bool Where(Source source, CarLights lights, out Vector3 world)
        {
            if (!lights.LampAt(2 + source.side, out world)) return false;
            var shell = lights.TailLamp(source.side);
            if (!shell) return false;
            world = shell.transform.TransformPoint(source.local);
            return true;
        }

        // again whenever the car has other lamps (another body)
        void Measure(CarController car, CarLights lights)
        {
            var left = lights.TailLamp(0);
            var right = lights.TailLamp(1);
            if (shells[0] == left && shells[1] == right) return;
            shells[0] = left;
            shells[1] = right;
            sources.Clear();
            for (int side = 0; side < 2; side++)
            {
                if (!shells[side] || !shells[side].TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                foreach (var lamp in LampsOf(filter, car.transform))
                    sources.Add(new Source { side = side, local = lamp.Centre, size = lamp.size });
            }
        }

        struct Lamp
        {
            public Vector3 sum;     // area-weighted, on the shell
            public float area;
            public Bounds bounds;   // in car space
            public Vector2 size;
            public List<Bounds> pieces;
            public Vector3 Centre => sum / Mathf.Max(area, 1e-8f);
        }

        static readonly Dictionary<Mesh, List<Lamp>> Measured = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Measured.Clear();

        // the lamps of a shell, biggest first; the same for every car of a model
        static List<Lamp> LampsOf(MeshFilter shell, Transform car)
        {
            var mesh = shell.sharedMesh;
            if (Measured.TryGetValue(mesh, out var lamps)) return lamps;
            lamps = new List<Lamp>();
            var toCar = car.worldToLocalMatrix * shell.transform.localToWorldMatrix;
            if (mesh.isReadable)
            {
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    var bounds = new Bounds(toCar.MultiplyPoint3x4(a), Vector3.zero);
                    Vector3 toB = toCar.MultiplyPoint3x4(b) - bounds.center, toC = toCar.MultiplyPoint3x4(c) - bounds.center;
                    Vector3 cross = Vector3.Cross(toB, toC);
                    float area = cross.magnitude * 0.5f;
                    // the part that faces back, either winding: not where the lamp wraps round the car's side
                    if (area < 1e-7f || Mathf.Abs(cross.z) < 0.35f * 2f * area) continue;
                    Vector3 corner = bounds.center;
                    bounds.Encapsulate(corner + toB);
                    bounds.Encapsulate(corner + toC);
                    Gather(lamps, (a + b + c) / 3f, area, bounds);
                }
            }
            lamps.Sort((x, y) => y.area.CompareTo(x.area));
            float least = lamps.Count > 0 ? lamps[0].area * SmallLamp : 0f;
            lamps.RemoveAll(l => l.area < least);
            if (lamps.Count > MostPerSide) lamps.RemoveRange(MostPerSide, lamps.Count - MostPerSide);
            if (lamps.Count == 0)
            {
                Vector3 size = toCar.MultiplyVector(mesh.bounds.size);
                lamps.Add(new Lamp { sum = mesh.bounds.center, area = 1f, size = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)) });
            }
            return Measured[mesh] = lamps;
        }

        // adds a triangle, joining every lamp it touches
        static void Gather(List<Lamp> lamps, Vector3 centre, float area, Bounds bounds)
        {
            var lamp = new Lamp { sum = centre * area, area = area, bounds = bounds, pieces = new List<Bounds> { bounds } };
            var reach = bounds;
            reach.Expand(SameLamp * 2f);
            for (int i = lamps.Count - 1; i >= 0; i--)
            {
                var other = lamps[i];
                if (!other.bounds.Intersects(reach) || !other.pieces.Exists(p => p.Intersects(reach))) continue;
                lamp.sum += other.sum;
                lamp.area += other.area;
                lamp.bounds.Encapsulate(other.bounds);
                other.pieces.AddRange(lamp.pieces);
                lamp.pieces = other.pieces;
                lamps.RemoveAt(i);
            }
            lamp.size = new Vector2(lamp.bounds.size.x, lamp.bounds.size.y);
            lamps.Add(lamp);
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
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.7f));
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
