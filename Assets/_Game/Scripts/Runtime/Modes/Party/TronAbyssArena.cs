using System;
using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// TRON's deep sea, "Derin Okyanus Cukuru", built in code on every machine: a flat round abyssal floor whose deadly edge closes in as a circle, four solid coral pillars (HitsCoral), looks-only jellyfish, black smokers and anglerfish.
    /// The rules that differ from the square (PastEdge, EdgeRoom, HitsCoral, FreeAlong, SpawnPose) live here for the mode's host and bots.
    /// </summary>
    public sealed class TronAbyssArena : MonoBehaviour
    {
        // local metres from the middle, 42 m out; clear of the start ring (0.62 of the 90 m radius, 55.8 m) and behind the edge before it stops at 25 m
        static readonly Vector2[] Corals = { new(29.7f, 29.7f), new(-29.7f, 29.7f), new(-29.7f, -29.7f), new(29.7f, -29.7f) };
        const float CoralSolid = 5.2f; // side of the two crossed collider boxes: an octagon, 2.81 m to a corner
        const float CoralTouch = 3.4f; // a nose this near a pillar's axis has touched it: corner plus the bumper's lead
        const float SpawnTurn = 60f; // of turns 0-60 by 5 the clearest: for 2 to 8 cars no start line runs within 6.3 m of an axis
        const float BotCoral = 4.5f; // m from a pillar's axis: corner, car's half width, some air
        // Where the coral model has its arm tips, up from the base's middle (ArtSource/Maps/_build/TronAbyss.py TIPS).
        static readonly Vector3[] CoralTips =
        {
            new(2.72f, 5.3f, 0f), new(-2.72f, 5.3f, 0f), new(0f, 3.9f, 2.72f), new(0f, 3.9f, -2.72f),
            new(1.25f, 7.3f, 1.1f), new(-1.25f, 7.3f, -1.1f), new(-1.1f, 7f, 1.25f), new(1.1f, 7f, -1.25f),
        };

        const float FloorRadius = 98f; // TronAbyssFloor is this round, its top at 0
        const float WallApothem = 92f; // wall's inner faces, the rim's foot just behind them
        const int WallPieces = 36;

        static readonly Color Silt = new(0.09f, 0.14f, 0.24f);
        static readonly Color Rock = new(0.16f, 0.23f, 0.28f);
        static readonly Color CoralPink = new(0.84f, 0.3f, 0.42f);
        static readonly Color Teal = new(0.25f, 0.95f, 0.95f, 0.5f);
        static readonly Color Violet = new(0.6f, 0.35f, 1f, 0.55f);
        static readonly Color HaloPink = new(1f, 0.25f, 0.65f, 0.75f);
        static readonly Color LureGold = new(1f, 0.85f, 0.45f, 0.95f);
        static readonly Color FarCyan = new(0.3f, 0.9f, 1f, 0.95f);

        public static bool PastEdge(Vector2 p, float radius) => p.sqrMagnitude > radius * radius;

        public static float EdgeRoom(Vector2 p, float edge) => edge - p.magnitude;

        public static bool HitsCoral(Vector2 p)
        {
            foreach (Vector2 coral in Corals)
                if ((p - coral).sqrMagnitude < CoralTouch * CoralTouch) return true;
            return false;
        }

        /// <summary>A start on the usual ring, turned so its straight run clears the pillars</summary>
        public static Pose SpawnPose(Vector3 center, float half, int rank, int count)
        {
            float angle = rank / (float)Mathf.Max(1, count) * Mathf.PI * 2f;
            Vector3 outward = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 position = center + outward * (count <= 1 ? 0f : half * 0.62f) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(Quaternion.Euler(0f, SpawnTurn, 0f) * -outward));
        }

        /// <summary>How far along a ray (d normalised) to the edge circle or a coral pillar, up to best; past the edge it gives the way back in, or 0 heading out; a bot pressed against a pillar is stopped only by heading further in</summary>
        public static float FreeAlong(Vector2 p, Vector2 d, float edgeRadius, float best)
        {
            float along = Vector2.Dot(p, d);
            float root = along * along - p.sqrMagnitude + edgeRadius * edgeRadius;
            best = Mathf.Min(best, root > 0f ? Mathf.Max(0f, -along + Mathf.Sqrt(root)) : 0f);
            float reach = BotCoral * BotCoral;
            foreach (Vector2 coral in Corals)
            {
                Vector2 to = coral - p;
                float ahead = Vector2.Dot(to, d);
                if (ahead <= 0f) continue;
                float aside = to.sqrMagnitude - ahead * ahead;
                if (aside >= reach) continue;
                best = Mathf.Min(best, Mathf.Max(0f, ahead - Mathf.Sqrt(reach - aside)));
            }
            return best;
        }

        /// <summary>The whole arena; the root stays at the world origin, destroying it frees everything, the edge's material too</summary>
        public static Transform Build(Vector3 center, float half, float wallHeight, Material edgeGlow, Func<float> edgeNow)
        {
            var root = ArenaKit.Root("TronAbyss");
            root.gameObject.AddComponent<TronAbyssArena>().Setup(root, center, half, wallHeight, edgeGlow, edgeNow);
            return root;
        }

        sealed class Drifter
        {
            public Transform body;
            public Vector3 home, size;
            public float reach, speed, phase, beat;
        }

        sealed class Swimmer
        {
            public Transform body;
            public float radius, angle, height, speed, phase;
        }

        readonly List<Drifter> drifters = new();
        readonly List<Swimmer> swimmers = new();
        readonly List<Light> ventLights = new();
        readonly List<Light> coralLights = new();
        readonly List<UnityEngine.Object> owned = new();
        readonly Material[] bells = new Material[3];
        readonly Color[] bellColors = { new(0.25f, 0.85f, 1f, 0.42f), new(1f, 0.3f, 0.85f, 0.42f), new(0.55f, 0.4f, 1f, 0.42f) };
        Material ringGlow, dotGlow, haloGlow, lureA, lureB, farA, farB;
        Light giantLight;
        Transform edgeRing;
        Func<float> edge;
        float edgeTall;
        Vector3 middle;

        void Setup(Transform root, Vector3 center, float half, float wallHeight, Material edgeGlow, Func<float> edgeNow)
        {
            middle = center;
            edge = edgeNow;
            edgeTall = wallHeight;
            Own(edgeGlow);
            var random = new System.Random(1717);

            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(FloorRadius * 2f, 1f, FloorRadius * 2f), Silt, art: "TronAbyssFloor");
            Marks(root, center, half);
            Shell(root, center);
            EdgeRing(root, center, half, edgeGlow);
            for (int i = 0; i < Corals.Length; i++) Coral(root, center, i);

            // looks only, each hidden when its model is not there (a plain box would be a block of rock)
            Scenery(root, "Rim", center + Vector3.up * 1.3f, new Vector3(200f, 5.8f, 200f), Rock, "TronAbyssRim", Quaternion.identity);
            Scenery(root, "Seabed", center + Vector3.up * 43.5f, new Vector3(900f, 90f, 900f), Rock, "TronAbyssSeabed", Quaternion.identity);
            Vents(root, center);
            Jellies(root, center, random);
            Anglers(root, center, random);
            FarLights(root, center, random);

            var snow = ArenaWeather.Snow(root, center + Vector3.up * 30f, new Vector3(260f, 1f, 260f), 150f);
            if (snow)
            {
                var main = snow.GetComponent<ParticleSystem>().main;
                main.startColor = new Color(0.6f, 0.82f, 0.95f, 0.8f);
            }

            // black water: faint cold light from far above, ambient up so the cars read, fog that swallows the trench
            var water = new Color(0.008f, 0.03f, 0.06f);
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(700f).ClearToSky().Sky(Fx.SkyStyle.Underwater)
                .Configure(new Vector3(78f, 30f, 0f), new Color(0.42f, 0.66f, 0.95f), 0.5f, water, 0.0058f, water,
                    new Color(0.28f, 0.48f, 0.68f), new Color(0.17f, 0.3f, 0.42f), new Color(0.09f, 0.15f, 0.22f), 1.1f);
        }

        static GameObject Scenery(Transform root, string name, Vector3 at, Vector3 size, Color color, string art, Quaternion turn)
        {
            var shape = ArenaKit.Box(root, name, at, size, color, turn, collider: false, art: art);
            if (!ArenaKit.HasModel(art)) shape.SetActive(false);
            return shape;
        }

        // wall that stops a car: straight pieces, inner faces just outside the edge's first position, 12 m tall (rim art shows the first 3 m), overlapping at outer corners
        static void Shell(Transform root, Vector3 center)
        {
            bool bare = !ArenaKit.HasModel("TronAbyssRim");
            const float thick = 2f;
            float length = 2f * (WallApothem + thick) * Mathf.Tan(Mathf.PI / WallPieces) + 0.5f;
            for (int i = 0; i < WallPieces; i++)
            {
                float a = i * Mathf.PI * 2f / WallPieces;
                var outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var piece = ArenaKit.Box(root, "Shell", center + outward * (WallApothem + thick * 0.5f) + Vector3.up * 5.75f,
                    new Vector3(length, 12.5f, thick), Rock, Quaternion.LookRotation(outward));
                piece.GetComponent<Renderer>().enabled = bare;
            }
        }

        void EdgeRing(Transform root, Vector3 center, float half, Material edgeGlow)
        {
            const int segments = 96;
            var vertices = new List<Vector3>(segments * 2);
            var triangles = new List<int>(segments * 12);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var at = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                vertices.Add(at);
                vertices.Add(at + Vector3.up);
                int b = (i + 1) % segments;
                int v0 = i * 2, v1 = v0 + 1, v2 = b * 2 + 1, v3 = b * 2;
                triangles.AddRange(new[] { v0, v1, v2, v0, v2, v3, v0, v2, v1, v0, v3, v2 }); // seen from both sides
            }
            edgeRing = NewMeshObject(root, "EdgeLight", center, vertices, triangles, edgeGlow).transform;
            edgeRing.localScale = new Vector3(half, edgeTall, half);
        }

        void Coral(Transform root, Vector3 center, int index)
        {
            Vector3 at = center + new Vector3(Corals[index].x, 0f, Corals[index].y);
            foreach (float turn in new[] { 0f, 45f })
            {
                var solid = ArenaKit.Box(root, "CoralSolid", at + Vector3.up * 3.75f, new Vector3(CoralSolid, 8.5f, CoralSolid), CoralPink, Quaternion.Euler(0f, turn, 0f));
                solid.GetComponent<Renderer>().enabled = false;
            }
            var yaw = Quaternion.Euler(0f, 17f + index * 67f, 0f);
            // 1 cm into the floor: the model has no bottom, nothing lies on the floor's plane.
            ArenaKit.Box(root, "Coral", at + Vector3.up * 3.99f, new Vector3(6f, 8f, 6f), CoralPink, yaw, collider: false, art: "TronAbyssCoral");
            if (ArenaKit.HasModel("TronAbyssCoral"))
                foreach (Vector3 tip in CoralTips)
                    Ball(root, "CoralTip", at + yaw * tip, 0.42f, tip.y > 6f ? dotGlow : haloGlow);
            var light = new GameObject("CoralLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = at + Vector3.up * 6.5f + (center - at).normalized * 4f;
            light.type = LightType.Point;
            light.color = index % 2 == 0 ? new Color(1f, 0.4f, 0.75f) : new Color(0.6f, 0.5f, 1f);
            light.range = 26f;
            light.intensity = 42f;
            light.shadows = LightShadows.None;
            coralLights.Add(light);
        }

        // what says "round floor": glowing rings and spokes, a bright ring where the edge will stop, halos round pillars, specks; see-through, each layer on its own rung above the floor
        void Marks(Transform root, Vector3 center, float half)
        {
            ringGlow = Own(ArenaKit.Glow(Teal, 1.2f));
            dotGlow = Own(ArenaKit.Glow(Violet, 1.5f));
            haloGlow = Own(ArenaKit.Glow(HaloPink, 1.8f));

            var v = new List<Vector3>();
            var t = new List<int>();
            foreach (float radius in new[] { 40f, 55f, 70f, 85f }) Ring(v, t, Vector3.zero, radius, 0.16f, 0.03f, 96);
            Ring(v, t, Vector3.zero, 25f, 0.36f, 0.03f, 64); // the last ring: where the edge stops
            for (int s = 0; s < 12; s++)
            {
                float a = s * 30f * Mathf.Deg2Rad; // every 30 degrees: never under a pillar (they are on the 45s)
                var u = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var side = new Vector3(u.z, 0f, -u.x) * 0.07f;
                Quad(v, t, u * 6f - side, u * (half - 2f) - side, u * (half - 2f) + side, u * 6f + side, 0.04f);
            }
            NewMeshObject(root, "DepthChart", center, v, t, ringGlow);

            v = new List<Vector3>();
            t = new List<int>();
            foreach (Vector2 coral in Corals) Ring(v, t, new Vector3(coral.x, 0f, coral.y), 3.55f, 0.3f, 0.06f, 28);
            NewMeshObject(root, "CoralHalos", center, v, t, haloGlow);

            v = new List<Vector3>();
            t = new List<int>();
            var random = new System.Random(2929);
            var specks = new List<Vector3>();
            for (int tries = 0; tries < 900 && specks.Count < 170; tries++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float r = 7f + Mathf.Sqrt((float)random.NextDouble()) * (half - 10f);
                var at = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (specks.Exists(o => (o - at).sqrMagnitude < 4f)) continue;
                specks.Add(at);
                Speck(v, t, at, 0.09f + (float)random.NextDouble() * 0.13f, 0.05f);
            }
            NewMeshObject(root, "Specks", center, v, t, dotGlow);
        }

        void Vents(Transform root, Vector3 center)
        {
            const int count = 8;
            const float baseY = -1.6f;
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.35f) * Mathf.PI * 2f / count;
                float r = 107f + (i * 7 % 5) * 3f;
                float s = 1f + (i * 3 % 4) * 0.1f;
                var out_ = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 at = center + out_ * r;
                var vent = Scenery(root, "Vent", at + Vector3.up * (baseY + 6f * s), new Vector3(8f, 12f, 8f) * s, Rock, "TronAbyssVent", Quaternion.Euler(0f, i * 47f, 0f));
                if (!vent.activeSelf) continue;
                Vector3 mouth = at + Vector3.up * (baseY + 12f * s);
                Plume(root, mouth);
                ArenaWeather.Embers(root, mouth, new Vector3(1.2f, 0.5f, 1.2f), 5f);
                if (i % 2 != 0) continue;
                var light = new GameObject("VentLight").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = mouth - out_ * 3f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.42f, 0.14f);
                light.range = 30f;
                light.intensity = 55f;
                light.shadows = LightShadows.None;
                ventLights.Add(light);
            }
        }

        static void Plume(Transform root, Vector3 mouth)
        {
            if (!FxLibrary.Instance) return;
            var go = new GameObject("VentPlume");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(mouth, Quaternion.Euler(-90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, FxKind.Smoke))
            {
                Free(go);
                return;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startColor = new Color(0.07f, 0.06f, 0.07f, 0.85f);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.4f;
            var emission = ps.emission;
            emission.rateOverTime = 7f;
            var growth = ps.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 3.2f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.55f, 0.3f), 0f), new GradientColorKey(Color.white, 0.12f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            ps.Play();
        }

        void Jellies(Transform root, Vector3 center, System.Random random)
        {
            for (int i = 0; i < bells.Length; i++) bells[i] = Own(ArenaKit.Glow(bellColors[i], 1.5f));
            if (!ArenaKit.HasModel("TronAbyssJelly")) return;

            // giant over the middle, 25 m tall, tentacles ending 12 m above the floor
            var giant = Jelly(root, center + Vector3.up * 24.5f, 5f, 0, 2.5f, 0.09f, 0f, 0.55f);
            giantLight = new GameObject("GiantLight").AddComponent<Light>();
            giantLight.transform.SetParent(giant, false);
            giantLight.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            giantLight.type = LightType.Point;
            giantLight.color = new Color(0.35f, 0.85f, 1f);
            giantLight.range = 85f;
            giantLight.intensity = 230f;
            giantLight.shadows = LightShadows.None;

            // small kin over the floor, all ending well above a car and its camera
            for (int i = 0; i < 14; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float r = 18f + (float)random.NextDouble() * 66f;
                float s = 0.9f + (float)random.NextDouble() * 1.3f;
                float y = 7f + 2.5f * s + (float)random.NextDouble() * 10f;
                Jelly(root, center + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), s, i % 3, 2f + (float)random.NextDouble() * 4f,
                    0.14f + (float)random.NextDouble() * 0.12f, (float)random.NextDouble() * 6.28f, 1.5f + (float)random.NextDouble() * 0.8f);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = (i + (float)random.NextDouble() * 0.7f) * Mathf.PI * 2f / 12f;
                float r = 102f + (float)random.NextDouble() * 80f;
                float s = 1.1f + (float)random.NextDouble() * 1.9f;
                float y = 8f + (float)random.NextDouble() * 24f;
                Jelly(root, center + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), s, i % 3, 3f + (float)random.NextDouble() * 4f,
                    0.1f + (float)random.NextDouble() * 0.1f, (float)random.NextDouble() * 6.28f, 1.2f + (float)random.NextDouble() * 0.7f);
            }
        }

        Transform Jelly(Transform root, Vector3 at, float scale, int color, float reach, float speed, float phase, float beat)
        {
            var size = new Vector3(3.2f, 5f, 3.2f) * scale;
            var body = ArenaKit.Box(root, "Jelly", at, size, bellColors[color], collider: false, art: "TronAbyssJelly");
            ArenaKit.Look(body).sharedMaterial = bells[color];
            ArenaKit.Look(body).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // heart under the dome (model's middle 2.5 m up, heart 4 m up; the box's scale takes it)
            var heart = Ball(body.transform, "Heart", at, 1f, bells[color]);
            heart.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            heart.transform.localScale = new Vector3(0.34f, 0.22f, 0.34f);
            drifters.Add(new Drifter { body = body.transform, home = at, size = size, reach = reach, speed = speed, phase = phase, beat = beat });
            return body.transform;
        }

        void Anglers(Transform root, Vector3 center, System.Random random)
        {
            lureA = Own(ArenaKit.Glow(LureGold, 3f));
            lureB = Own(ArenaKit.Glow(LureGold, 3f));
            if (!ArenaKit.HasModel("TronAbyssAngler")) return;
            for (int i = 0; i < 5; i++)
            {
                float s = 1.2f + (float)random.NextDouble() * 1.1f;
                var body = ArenaKit.Box(root, "Angler", center, new Vector3(2.4f, 3.6f, 6f) * s, Rock, collider: false, art: "TronAbyssAngler");
                // lure on the model: 2.75 m ahead of its middle, 1.5 m up (box's scale takes it)
                var lure = Ball(body.transform, "Lure", center, 1f, i % 2 == 0 ? lureA : lureB);
                lure.transform.localPosition = new Vector3(0f, 1.5f / 3.6f, 2.75f / 6f);
                lure.transform.localScale = new Vector3(0.75f / 2.4f, 0.75f / 3.6f, 0.75f / 6f);
                swimmers.Add(new Swimmer
                {
                    body = body.transform,
                    radius = 106f + (float)random.NextDouble() * 34f,
                    angle = i * 1.26f,
                    height = 7f + (float)random.NextDouble() * 16f,
                    speed = (i % 2 == 0 ? 1f : -1f) * (3f + (float)random.NextDouble() * 2.5f),
                    phase = (float)random.NextDouble() * 6.28f,
                });
            }
        }

        void FarLights(Transform root, Vector3 center, System.Random random)
        {
            farA = Own(ArenaKit.Glow(LureGold, 3f));
            farB = Own(ArenaKit.Glow(FarCyan, 3f));
            for (int i = 0; i < 16; i++)
            {
                float a = (i + (float)random.NextDouble()) * Mathf.PI * 2f / 16f;
                float r = 150f + (float)random.NextDouble() * 110f;
                float y = 6f + (float)random.NextDouble() * 40f;
                Ball(root, "FarLure", center + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), 1f + (float)random.NextDouble() * 1.2f, i % 2 == 0 ? farA : farB);
            }
        }

        void Update()
        {
            float t = Time.time;
            if (edgeRing && edge != null)
            {
                float radius = edge();
                edgeRing.localScale = new Vector3(radius, edgeTall, radius);
            }
            foreach (var d in drifters)
            {
                if (!d.body) continue;
                float beat = Mathf.Sin(t * d.beat + d.phase);
                float a = t * d.speed + d.phase;
                d.body.position = d.home + new Vector3(Mathf.Sin(a) * d.reach, Mathf.Sin(a * 0.7f + d.phase) * 1.4f + beat * 0.25f, Mathf.Cos(a * 0.8f) * d.reach);
                d.body.localScale = Vector3.Scale(d.size, new Vector3(1f + 0.08f * beat, 1f - 0.06f * beat, 1f + 0.08f * beat));
                d.body.rotation = Quaternion.Euler(Mathf.Sin(a * 0.6f) * 5f, a * 8f, Mathf.Cos(a * 0.5f) * 5f);
            }
            foreach (var s in swimmers)
            {
                if (!s.body) continue;
                float angle = s.angle + t * s.speed / s.radius;
                var out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var way = new Vector3(out_.z, 0f, -out_.x) * Mathf.Sign(s.speed);
                s.body.SetPositionAndRotation(middle + out_ * s.radius + Vector3.up * (s.height + Mathf.Sin(t * 0.3f + s.phase) * 2f),
                    Quaternion.LookRotation(Quaternion.Euler(0f, Mathf.Sin(t * 1.4f + s.phase) * 7f, 0f) * way));
            }
            for (int i = 0; i < bells.Length; i++)
                if (bells[i]) ArenaKit.SetGlow(bells[i], bellColors[i], 1.2f + 0.7f * (0.5f + 0.5f * Mathf.Sin(t * 1.3f + i * 2.1f)));
            if (ringGlow) ArenaKit.SetGlow(ringGlow, Teal, 0.85f + 0.5f * (0.5f + 0.5f * Mathf.Sin(t * 0.9f)));
            if (dotGlow) ArenaKit.SetGlow(dotGlow, Violet, 1f + Mathf.PerlinNoise(t * 0.5f, 3.1f) * 1.6f);
            if (lureA) ArenaKit.SetGlow(lureA, LureGold, Blink(t, 0.7f));
            if (lureB) ArenaKit.SetGlow(lureB, LureGold, Blink(t + 3.7f, 1.1f));
            if (farA) ArenaKit.SetGlow(farA, LureGold, Blink(t + 1.3f, 0.45f));
            if (farB) ArenaKit.SetGlow(farB, FarCyan, Blink(t + 7.1f, 0.6f));
            if (giantLight) giantLight.intensity = 190f + 80f * Mathf.Sin(t * 0.55f);
            foreach (var light in ventLights)
                if (light) light.intensity = 40f + 30f * Mathf.PerlinNoise(t * 2.2f, light.transform.position.x * 0.1f);
            foreach (var light in coralLights)
                if (light) light.intensity = 42f * (0.8f + 0.3f * Mathf.Sin(t * 0.8f + light.transform.position.x));
        }

        static float Blink(float t, float rate)
        {
            float v = Mathf.PerlinNoise(t * rate, rate * 9.3f);
            return v < 0.28f ? 0.1f : 1.6f + v * 2.6f;
        }

        void OnDestroy()
        {
            foreach (var thing in owned) Free(thing);
            owned.Clear();
        }

        T Own<T>(T thing) where T : UnityEngine.Object
        {
            owned.Add(thing);
            return thing;
        }

        // a plain mesh for a see-through unlit material: no normals, no shadow
        GameObject NewMeshObject(Transform root, string name, Vector3 at, List<Vector3> vertices, List<int> triangles, Material material)
        {
            var mesh = Own(new Mesh { name = name });
            mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static GameObject Ball(Transform parent, string name, Vector3 at, float diameter, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Free(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * diameter;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static void Free(UnityEngine.Object thing)
        {
            if (!thing) return;
            if (Application.isPlaying) Destroy(thing);
            else DestroyImmediate(thing);
        }

        // faces up: inner, outer, next outer goes clockwise from above (angle runs from +z toward +x)
        static void Ring(List<Vector3> v, List<int> t, Vector3 around, float radius, float width, float y, int segments)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                var u0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                var u1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
                float inner = radius - width * 0.5f, outer = radius + width * 0.5f;
                Quad(v, t, around + u0 * inner, around + u0 * outer, around + u1 * outer, around + u1 * inner, y);
            }
        }

        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float y)
        {
            int n = v.Count;
            var up = Vector3.up * y;
            v.Add(a + up);
            v.Add(b + up);
            v.Add(c + up);
            v.Add(d + up);
            t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }

        static void Speck(List<Vector3> v, List<int> t, Vector3 at, float radius, float y)
        {
            int n = v.Count;
            v.Add(at + Vector3.up * y);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                v.Add(at + new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius));
            }
            for (int i = 0; i < 6; i++) t.AddRange(new[] { n, n + 1 + i, n + 1 + (i + 1) % 6 });
        }
    }
}
