using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The life of the golf course (<see cref="CaptureTheFlagMode"/>'s Golf Kulübü), on every machine alike: the ball and
    /// sprinklers turning, flags swaying, birds and carts going round. And the bunkers: where a car is simulated the sand
    /// holds it back; on every machine it throws up a puff. Local looks; a car's speed follows from its own machine's
    /// simulation, so nothing here is networked.
    /// </summary>
    public class CtfGolfRig : MonoBehaviour
    {
        const float SandDrag = 2.4f;        // of the speed per second, above SandEasy
        const float SandEasy = 7f;          // m/s: crawling through at this speed costs nothing
        const float SandTop = 0.75f;        // m over the floor: a car in the air above a bunker is not in it
        const float PuffEvery = 0.09f;      // s per car
        const float PuffSpeed = 3f;         // m/s

        struct Flyer
        {
            public Transform transform;
            public Vector3 middle;
            public float radius, speed, phase, wing;
        }

        struct PathCart
        {
            public Transform transform;
            public Vector3 middle;
            public float halfX, halfZ, speed, phase;
        }

        readonly List<Object> owned = new();
        readonly List<(Transform transform, float degrees, Vector3 axis)> spinners = new();
        readonly List<(Transform transform, float degrees, float phase, Quaternion rest)> swayers = new();
        readonly List<Flyer> flyers = new();
        readonly List<PathCart> carts = new();
        readonly Dictionary<NetworkPlayer, float> nextPuff = new();

        static readonly Vector2[] Ring = new Vector2[8];

        Vector3 center;
        Vector2[] bunkers;
        Vector2 half;
        ParticleSystem sand;

        public void Setup(Vector3 arenaCenter, Vector2[] bunkerMiddles, Vector2 bunkerHalf)
        {
            center = arenaCenter;
            bunkers = bunkerMiddles;
            half = bunkerHalf;
            sand = MakeSand();
        }

        /// <summary>Something made for this arena alone (a mesh, a material): destroyed with it.</summary>
        public void Own(Object thing) => owned.Add(thing);

        public void AddSpin(Transform transform, float degreesPerSecond) => spinners.Add((transform, degreesPerSecond, Vector3.up));

        public void AddSway(Transform transform, float degrees, float phase) => swayers.Add((transform, degrees, phase, transform.rotation));

        public void AddFlyer(Transform transform, Vector3 middle, float radius, float radiansPerSecond, float phase) =>
            flyers.Add(new Flyer { transform = transform, middle = middle, radius = radius, speed = radiansPerSecond, phase = phase, wing = transform.localScale.x });

        /// <summary>A cart going round a rectangle with cut corners, its nose along the way; phase: the share of a lap.</summary>
        public void AddPathCart(Transform transform, Vector3 middle, float halfX, float halfZ, float speed, float phase) =>
            carts.Add(new PathCart { transform = transform, middle = middle, halfX = halfX, halfZ = halfZ, speed = speed, phase = phase });

        void Update()
        {
            float t = Time.time;
            foreach (var (shape, degrees, axis) in spinners)
                if (shape) shape.Rotate(axis, degrees * Time.deltaTime, Space.World);
            foreach (var (shape, degrees, phase, rest) in swayers)
                if (shape) shape.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.9f + phase) * degrees, Vector3.up) * rest;

            foreach (var f in flyers)
            {
                if (!f.transform) continue;
                float a = t * f.speed + f.phase;
                f.transform.position = f.middle + new Vector3(Mathf.Cos(a) * f.radius, Mathf.Sin(a * 1.3f) * 1.5f, Mathf.Sin(a) * f.radius);
                f.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(f.speed));
                // Flapping now and then: the span comes and goes.
                Vector3 scale = f.transform.localScale;
                float beat = Mathf.Max(0f, Mathf.Sin(t * 0.7f + f.phase));
                scale.x = f.wing * Mathf.Lerp(1f, Mathf.Lerp(0.6f, 1f, 0.5f + 0.5f * Mathf.Sin(t * 10f + f.phase)), beat);
                f.transform.localScale = scale;
            }

            foreach (var c in carts)
            {
                if (!c.transform) continue;
                PathPose(c, t, out Vector3 at, out Vector3 along);
                c.transform.position = at;
                c.transform.rotation = Quaternion.RotateTowards(c.transform.rotation, Quaternion.LookRotation(along), 90f * Time.deltaTime);
            }

            Puffs(t);
        }

        // The lap as eight straight legs: the four sides, the four cut corners.
        static void PathPose(PathCart c, float t, out Vector3 at, out Vector3 along)
        {
            const float cut = 5f;
            float x = c.halfX, z = c.halfZ;
            var ring = Ring;
            ring[0] = new Vector2(x, -z + cut);
            ring[1] = new Vector2(x, z - cut);
            ring[2] = new Vector2(x - cut, z);
            ring[3] = new Vector2(-x + cut, z);
            ring[4] = new Vector2(-x, z - cut);
            ring[5] = new Vector2(-x, -z + cut);
            ring[6] = new Vector2(-x + cut, -z);
            ring[7] = new Vector2(x - cut, -z);
            float lap = 0f;
            for (int i = 0; i < 8; i++) lap += (ring[(i + 1) % 8] - ring[i]).magnitude;
            float s = Mathf.Repeat(t * c.speed + c.phase * lap, lap);
            for (int i = 0; i < 8; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % 8];
                float length = (b - a).magnitude;
                if (s <= length || i == 7)
                {
                    Vector2 p = Vector2.Lerp(a, b, Mathf.Clamp01(s / length));
                    at = c.middle + new Vector3(p.x, 0f, p.y);
                    Vector2 d = (b - a) / length;
                    along = new Vector3(d.x, 0f, d.y);
                    return;
                }
                s -= length;
            }
            at = c.middle;
            along = Vector3.forward;
        }

        // ================= The sand =================

        bool InSand(Vector3 world)
        {
            Vector3 local = world - center;
            if (local.y > SandTop) return false;
            foreach (var b in bunkers)
                if (Mathf.Abs(local.x - b.x) < half.x && Mathf.Abs(local.z - b.y) < half.y) return true;
            return false;
        }

        void FixedUpdate()
        {
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || !p.Car || !p.Car.Simulate || !p.Car.Body) continue;
                if (!InSand(p.transform.position)) continue;
                var body = p.Car.Body;
                Vector3 v = body.linearVelocity;
                float flat = new Vector2(v.x, v.z).magnitude;
                if (flat <= SandEasy) continue;
                float keep = Mathf.Max(SandEasy / flat, 1f - SandDrag * Time.fixedDeltaTime);
                body.linearVelocity = new Vector3(v.x * keep, v.y, v.z * keep);
            }
        }

        void Puffs(float t)
        {
            if (!sand) return;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || !InSand(p.transform.position)) continue;
                if (p.Car && Mathf.Abs(p.Car.ForwardSpeed) < PuffSpeed) continue;
                if (nextPuff.TryGetValue(p, out float at) && t < at) continue;
                nextPuff[p] = t + PuffEvery;
                Vector3 back = p.transform.position - p.transform.forward * 1.6f + Vector3.up * 0.2f;
                var emit = new ParticleSystem.EmitParams
                {
                    position = back,
                    velocity = -p.transform.forward * Random.Range(1f, 3f) + Vector3.up * Random.Range(1.2f, 2.6f) + Random.insideUnitSphere * 0.6f,
                    startSize = Random.Range(0.6f, 1.2f),
                    startLifetime = 0.8f,
                    startColor = new Color(0.92f, 0.84f, 0.66f, 1f),
                    rotation = Random.Range(0f, 360f),
                };
                sand.Emit(emit, 1);
            }
        }

        // A soft puff of the sand's colour, the effects' own smoke sprite, in the world. None without the effects' library.
        ParticleSystem MakeSand()
        {
            if (!FxLibrary.Instance) return null;
            var go = new GameObject("SandPuffs");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.5f;
            main.maxParticles = 160;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            if (!FxLibrary.Dress(ps, FxKind.Smoke))
            {
                Destroy(go);
                return null;
            }
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
        }
    }
}
