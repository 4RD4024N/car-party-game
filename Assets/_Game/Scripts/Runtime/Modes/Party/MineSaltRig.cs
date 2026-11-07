using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The salt lake's moving things, all looks and each machine its own: flocks of flamingos standing on the crust round
    /// the course, swaying; a flock always circling high up; heat shimmering in ribbons over the crust. A mine going off
    /// (<see cref="Startle"/>) sends the standing flocks near it up and round and back, and a burst of birds up from just
    /// behind the wall nearest the blast and away.
    /// </summary>
    public sealed class MineSaltRig : MonoBehaviour
    {
        const string StandKey = "MineSaltFlamingo", FlyKey = "MineSaltFlamingoFly", WingKey = "MineSaltFlamingoWing", ShimmerKey = "MineSaltShimmer";
        const float StandHeight = 3f, WingSpan = 2.2f, FlockReach = 110f;
        const int BurstBirds = 8, BurstPool = 24;

        sealed class Flyer
        {
            public Transform body, right, left;
            public float seed;
            // The flight under way.
            public bool flying, returns;
            public Vector3 from, away, last;
            public float start, duration, distance, height;
            public Standing bird;
        }

        sealed class Standing
        {
            public Transform transform;
            public Quaternion rest;
            public Flyer flyer;
            public float seed;
        }

        sealed class Circler
        {
            public Flyer flyer;
            public float angle, radius, height, speed;
        }

        readonly List<List<Standing>> flocks = new();
        readonly List<Vector3> flockHomes = new();
        readonly List<Flyer> flights = new();
        readonly List<Flyer> pool = new();
        readonly List<Circler> circlers = new();
        readonly List<(Transform t, float seed, Vector3 scale)> shimmers = new();
        Material shimmerA, shimmerB;
        System.Random random;
        Transform art;

        /// <summary>Puts the birds and the shimmer under <paramref name="parent"/>. Without the models: nothing.</summary>
        public void Build(Transform parent)
        {
            art = parent;
            random = new System.Random(4127);
            if (ArenaKit.HasModel(StandKey) && ArenaKit.HasModel(FlyKey) && ArenaKit.HasModel(WingKey)) Birds();
            if (ArenaKit.HasModel(ShimmerKey)) Shimmer();
        }

        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        void Birds()
        {
            // Local (x, z): behind the walls, in the bends' middles and outside them; each within sight of a stretch of course.
            (float x, float z)[] homes =
            {
                (-25f, -58f), (18f, -60f), (25f, 60f), (-18f, 62f), (106f, 40f), (-106f, -60f), (-110f, 130f), (110f, -130f),
            };
            foreach (var (hx, hz) in homes)
            {
                var flock = new List<Standing>();
                Vector3 home = MineSaltField.World(hx, hz);
                for (int i = 0; i < 6; i++)
                {
                    var stand = ArenaKit.Model(art, StandKey);
                    float a = i * 1.05f + Range(-0.3f, 0.3f), r = i == 0 ? 0f : Range(2.6f, 8f);
                    Vector3 at = home + new Vector3(Mathf.Cos(a) * r, StandHeight * 0.5f - 0.02f, Mathf.Sin(a) * r);
                    var rest = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                    stand.transform.SetPositionAndRotation(at, rest);
                    var bird = new Standing { transform = stand.transform, rest = rest, seed = Range(0f, 100f) };
                    bird.flyer = MakeFlyer();
                    bird.flyer.body.gameObject.SetActive(false);
                    bird.flyer.bird = bird;
                    flock.Add(bird);
                }
                flocks.Add(flock);
                flockHomes.Add(home);
            }
            for (int i = 0; i < BurstPool; i++)
            {
                var flyer = MakeFlyer();
                flyer.body.gameObject.SetActive(false);
                pool.Add(flyer);
            }
            // The ambient flock, a loose line wheeling high over the lake.
            for (int i = 0; i < 9; i++)
                circlers.Add(new Circler { flyer = MakeFlyer(), angle = -i * 0.07f, radius = 120f + (i % 3) * 6f, height = 30f + (i % 2) * 2.5f, speed = 0.11f });
        }

        // A bird in flight: the body, facing the holder's +z, and two wings hinged at the shoulders.
        Flyer MakeFlyer()
        {
            var holder = new GameObject("Flamingo").transform;
            holder.SetParent(art, false);
            ArenaKit.Model(holder, FlyKey);
            var flyer = new Flyer { body = holder, seed = Range(0f, 100f) };
            flyer.right = Hinge(holder, 1f);
            flyer.left = Hinge(holder, -1f);
            return flyer;
        }

        Transform Hinge(Transform holder, float side)
        {
            var hinge = new GameObject(side > 0f ? "WingR" : "WingL").transform;
            hinge.SetParent(holder, false);
            hinge.localPosition = new Vector3(side * 0.2f, 0.1f, 0.0f);
            // The part's shoulder at its -x, its tip at +x; the left wing mirrored (the renderer copes with the flipped side).
            if (side < 0f) hinge.localScale = new Vector3(-1f, 1f, 1f);
            var wing = ArenaKit.Model(hinge, WingKey);
            if (wing) wing.transform.localPosition = new Vector3(WingSpan * 0.5f, 0f, 0f);
            return hinge;
        }

        static void Flap(Flyer flyer, float time, float beatsPerSecond)
        {
            float angle = Mathf.Sin((time * beatsPerSecond + flyer.seed) * Mathf.PI * 2f) * 34f + 8f;
            flyer.right.localRotation = Quaternion.Euler(0f, 0f, angle);
            flyer.left.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }

        void Shimmer()
        {
            shimmerA = ShimmerMaterial();
            shimmerB = ShimmerMaterial();
            (float x, float z)[] near =
            {
                (8f, -48f), (-30f, -40f), (-5f, 50f), (40f, 75f), (110f, -60f), (-110f, 60f), (-100f, -130f), (105f, 130f),
                (30f, -80f), (-30f, 85f), (60f, 20f), (-60f, -20f),
            };
            for (int i = 0; i < near.Length; i++)
                AddShimmer(MineSaltField.World(near[i].x, near[i].z, 2.5f), 1f, i);
            // A wider band far out: the horizon wavering.
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2f / 18f;
                AddShimmer(MineSaltField.World(Mathf.Cos(a) * 430f, Mathf.Sin(a) * 430f, 14f), 6f, i + near.Length);
            }
        }

        static Material ShimmerMaterial()
        {
            var material = ArenaKit.Fade(new Color(0.88f, 0.95f, 1f, 0.14f));
            material.SetFloat("_Cull", 0f); // both sides
            return material;
        }

        void AddShimmer(Vector3 at, float scale, int index)
        {
            var model = ArenaKit.Model(art, ShimmerKey);
            if (!model) return;
            model.transform.position = at;
            model.transform.localScale = Vector3.one * scale;
            var material = index % 2 == 0 ? shimmerA : shimmerB;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            shimmers.Add((model.transform, Range(0f, 100f), Vector3.one * scale));
        }

        /// <summary>Every machine, a mine has gone off here: the flamingos near it go up.</summary>
        public void Startle(Vector3 point)
        {
            if (flocks.Count == 0) return;
            float now = Time.time;
            // The standing flocks in reach, or at least the nearest: up and round and back to where they stood.
            int nearest = 0;
            float bestSq = float.MaxValue;
            for (int k = 0; k < flockHomes.Count; k++)
            {
                float sq = (flockHomes[k] - point).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    nearest = k;
                }
            }
            for (int k = 0; k < flocks.Count; k++)
            {
                if (k != nearest && (flockHomes[k] - point).sqrMagnitude > FlockReach * FlockReach) continue;
                Vector3 away = flockHomes[k] - point;
                away.y = 0f;
                away = away.sqrMagnitude > 1f ? away.normalized : Vector3.forward;
                foreach (var bird in flocks[k])
                {
                    var f = bird.flyer;
                    if (f.flying) continue;
                    Launch(f, bird.transform.position, Quaternion.Euler(0f, Range(-35f, 35f), 0f) * away, now + Range(0f, 0.6f), Range(11f, 16f), Range(40f, 80f), Range(18f, 34f), true);
                }
            }
            Burst(point, now);
        }

        // A small flock up from behind the wall nearest the blast, right where the player is looking, away for good.
        void Burst(Vector3 point, float now)
        {
            MineSaltField.ProjectWorld(point, out float along, out float off);
            float side = off >= 0f ? 1f : -1f;
            MineSaltField.PointAt(along, side * (MineSaltField.HalfWidth + 5f), out float x, out float z);
            Vector3 from = MineSaltField.World(x, z, 1.6f);
            Vector3 away = from - point;
            away.y = 0f;
            away = away.sqrMagnitude > 1f ? away.normalized : Vector3.forward;
            int launched = 0;
            foreach (var f in pool)
            {
                if (f.flying) continue;
                Vector3 place = from + new Vector3(Range(-6f, 6f), 0f, Range(-6f, 6f));
                Launch(f, place, Quaternion.Euler(0f, Range(-25f, 25f), 0f) * away, now + Range(0f, 0.35f), Range(9f, 12f), Range(170f, 240f), Range(50f, 75f), false);
                if (++launched == BurstBirds) break;
            }
        }

        void Launch(Flyer f, Vector3 from, Vector3 away, float start, float duration, float distance, float height, bool returns)
        {
            f.flying = true;
            f.returns = returns;
            f.from = from;
            f.last = from;
            f.away = away;
            f.start = start;
            f.duration = duration;
            f.distance = distance;
            f.height = height;
            f.body.SetPositionAndRotation(from, Quaternion.LookRotation(away));
            f.body.gameObject.SetActive(start <= Time.time);
            flights.Add(f);
        }

        void Update()
        {
            float now = Time.time;
            // Standing: a slow shift of weight.
            foreach (var flock in flocks)
            {
                foreach (var bird in flock)
                {
                    if (!bird.transform.gameObject.activeSelf) continue;
                    bird.transform.rotation = bird.rest * Quaternion.Euler(Mathf.Sin(now * 0.7f + bird.seed) * 2.5f, 0f, Mathf.Sin(now * 0.5f + bird.seed * 2f) * 1.5f);
                }
            }
            // Flying.
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var f = flights[i];
                float u = (now - f.start) / f.duration;
                if (u < 0f) continue;
                if (!f.body.gameObject.activeSelf) f.body.gameObject.SetActive(true);
                // The standing bird gives way to the flying one at the moment it goes.
                if (f.bird != null && u < 1f && f.bird.transform.gameObject.activeSelf) f.bird.transform.gameObject.SetActive(false);
                if (u >= 1f)
                {
                    f.flying = false;
                    f.body.gameObject.SetActive(false);
                    if (f.bird != null) f.bird.transform.gameObject.SetActive(true);
                    flights.RemoveAt(i);
                    continue;
                }
                Vector3 at;
                if (f.returns)
                {
                    float arch = Mathf.Sin(Mathf.PI * u);
                    at = f.from + f.away * (f.distance * arch) + Vector3.up * (f.height * Mathf.Pow(arch, 0.7f));
                }
                else
                {
                    at = f.from + f.away * (f.distance * u * u * (3f - 2f * u)) + Vector3.up * (f.height * Mathf.Pow(u, 0.7f));
                }
                at += new Vector3(Mathf.Sin(now * 1.4f + f.seed), 0f, Mathf.Cos(now * 1.1f + f.seed)) * 0.6f;
                Vector3 moved = at - f.last;
                f.last = at;
                f.body.position = at;
                if (moved.sqrMagnitude > 1e-5f) f.body.rotation = Quaternion.LookRotation(moved.normalized);
                Flap(f, now, u < 0.25f ? 3.6f : 2.6f);
            }
            // The ambient flock.
            Vector3 middle = MineSaltField.Center;
            foreach (var c in circlers)
            {
                float a = c.angle + now * c.speed;
                Vector3 at = middle + new Vector3(Mathf.Cos(a) * c.radius, c.height + Mathf.Sin(now * 0.6f + c.flyer.seed) * 0.8f, Mathf.Sin(a) * c.radius);
                c.flyer.body.position = at;
                c.flyer.body.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                Flap(c.flyer, now, 2.2f);
            }
            // The heat: each ribbon set turned to the camera, breathing, fading in and out.
            if (shimmers.Count > 0)
            {
                var cam = Camera.main;
                Vector3 eye = cam ? cam.transform.position : middle;
                foreach (var (t, seed, scale) in shimmers)
                {
                    if (!t) continue;
                    Vector3 face = eye - t.position;
                    face.y = 0f;
                    if (face.sqrMagnitude > 1f) t.rotation = Quaternion.LookRotation(face);
                    float breath = Mathf.Sin(now * 1.3f + seed);
                    t.localScale = new Vector3(scale.x * (1f + 0.05f * breath), scale.y * (1f + 0.12f * Mathf.Sin(now * 1.9f + seed * 1.7f)), scale.z);
                }
                if (shimmerA) ArenaKit.SetColor(shimmerA, new Color(0.88f, 0.95f, 1f, 0.09f + 0.06f * Mathf.Sin(now * 0.9f)));
                if (shimmerB) ArenaKit.SetColor(shimmerB, new Color(0.88f, 0.95f, 1f, 0.09f + 0.06f * Mathf.Sin(now * 1.3f + 2f)));
            }
        }

        void OnDestroy()
        {
            if (shimmerA) Destroy(shimmerA);
            if (shimmerB) Destroy(shimmerB);
        }
    }
}
