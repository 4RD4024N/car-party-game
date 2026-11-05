using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The collapsing floor's three arenas, built in code on every machine alike: the sky platform (the blue panels,
    /// a steel frame and scoreboards round them), the lava lake (basalt slabs hung by chains from four basalt spires
    /// over a sea of lava, volcanoes smoking on the horizon, embers rising; the floor round, its corners gone) and the
    /// glacier (slabs of ice over a cold sea, icebergs and ice floes with penguins, crystal spires, snowy peaks far
    /// off, snow falling; its edge ragged). The host carves the floor's shape at the start of each round
    /// (<see cref="CarveFloor"/>): those cells are gone from the start, on every machine, and the rest plays as ever.
    /// </summary>
    public partial class SpleefMode
    {
        const int Arenas = 3;
        const int SkyArena = 0, LavaArena = 1, GlacierArena = 2;
        static readonly string[] ArenaNames = { "Gök Platformu", "Lav Gölü", "Buzul" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 sky platform, 1 lava lake, 2 glacier), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        static readonly Color BasaltA = new(0.27f, 0.27f, 0.29f), BasaltB = new(0.345f, 0.36f, 0.33f);
        static readonly Color IceA = new(0.749f, 0.918f, 0.98f), IceB = new(0.36f, 0.78f, 0.95f);
        static readonly Color Lava = new(1f, 0.38f, 0.08f);
        static readonly Color Iron = new(0.23f, 0.235f, 0.255f);
        static readonly Color Sea = new(0.07f, 0.17f, 0.27f);

        // What the scenery made that is not an asset: let go with the map.
        readonly List<Material> sceneryMaterials = new();

        /// <summary>Host, before a round: another arena than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        string CellArt => Arena switch { LavaArena => "SpleefLavaCell", GlacierArena => "SpleefIceCell", _ => "SpleefCell" };

        // A themed slab a quarter turn one way or another (the same on every machine), so the floor is no wallpaper.
        Quaternion CellTurn(int x, int z) => Arena == SkyArena ? Quaternion.identity : Quaternion.Euler(0f, 90f * (int)(Hash(z, x) * 4f), 0f);

        Color CellColor(int x, int z)
        {
            bool even = (x + z) % 2 == 0;
            return Arena switch
            {
                LavaArena => even ? BasaltA : BasaltB,
                GlacierArena => even ? IceA : IceB,
                _ => even ? SolidA : SolidB,
            };
        }

        // ================= The floor's shape (host) =================

        /// <summary>Host, as a round begins: the cells this arena's floor never had, gone from the start.</summary>
        void CarveFloor(PartyModeNet net)
        {
            if (!net.IsServer || Arena == SkyArena) return;
            for (int i = 0; i < CellCount; i++)
                if (Carved(i)) net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
        }

        // The lava lake's floor is round (its corners gone); the glacier's edge is ragged (cells of its outer two rings
        // broken off, the same ones every round). The middle, where the cars start, is always whole.
        bool Carved(int index)
        {
            int x = index % ArenaSide, z = index / ArenaSide;
            float mid = (ArenaSide - 1) * 0.5f;
            if (Arena == LavaArena)
            {
                float dx = x - mid, dz = z - mid, r = ArenaSide * 0.5f + 0.15f;
                return dx * dx + dz * dz > r * r;
            }
            if (Arena == GlacierArena)
            {
                int ring = RingOf(index);
                float h = Hash(x, z);
                return ring == 0 ? h < 0.45f : ring == 1 && h < 0.14f;
            }
            return false;
        }

        float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(ArenaSide * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xffff) / 65536f;
            }
        }

        // ================= Scenery (every machine) =================

        void BuildScenery()
        {
            switch (Arena)
            {
                case LavaArena: LavaLake(); break;
                case GlacierArena: Glacier(); break;
                default:
                    // A rim far below so the fall is seen against something (no collider).
                    ArenaKit.Box(root, "Abyss", center - Vector3.up * 60f, new Vector3(Half * 3f, 1f, Half * 3f), new Color(0.08f, 0.1f, 0.18f),
                        collider: false);
                    arenaArt = new SpleefArenaArt(root, center, Half);
                    break;
            }
        }

        void DisposeScenery()
        {
            foreach (var m in sceneryMaterials) if (m) Destroy(m);
            sceneryMaterials.Clear();
        }

        Transform Scenery(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // A plain shape for looks: no collider, no shadow of its own unless asked.
        GameObject Prop(Transform parent, string name, Vector3 position, Vector3 size, Color color, Quaternion? rotation = null, string art = null,
            bool shadows = true)
        {
            var go = ArenaKit.Box(parent, name, position, size, color, rotation, collider: false, art: art);
            var c = go.GetComponent<Collider>();
            if (c) c.enabled = false;
            if (!shadows)
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // A flat unlit sheet (the lava, the sea) far below, glowing as bright as asked.
        void Sheet(Transform parent, string name, float depth, float size, Color color, float brightness)
        {
            var go = Prop(parent, name, center - Vector3.up * depth, new Vector3(size, 0.5f, size), color, shadows: false);
            var material = ArenaKit.Glow(color, brightness);
            material.SetFloat("_ZWrite", 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            sceneryMaterials.Add(material);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.receiveShadows = false;
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            // At the floor (the root is at the world's origin): its reach is measured from here.
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
            at.GetComponent<DriftAtmosphere>().ClearToSky();
        }

        // ---------------- The lava lake ----------------

        const float LavaDepth = 42f;

        void LavaLake()
        {
            var s = Scenery("LavaLake");
            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Sheet(s, "Lava", LavaDepth, Half * 18f, Lava, 1.15f);
            // Cooling crust drifting on it.
            for (int i = 0; i < 70; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(Half * 0.3f, Half * 6f);
                Vector3 p = center + new Vector3(Mathf.Cos(a) * d, -LavaDepth + 0.35f, Mathf.Sin(a) * d);
                Prop(s, "Crust", p, new Vector3(R(3f, 14f), 0.5f, R(2f, 9f)), i % 3 == 0 ? BasaltB : BasaltA, Quaternion.Euler(0f, R(0f, 360f), 0f),
                    shadows: false);
            }

            // Four basalt spires out past the corners, the floor hung from their tops by chains.
            float spire = Half + 7f;
            foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            {
                Vector3 foot = center + new Vector3(sx * spire, -LavaDepth, sz * spire);
                Prop(s, "Spire", foot + Vector3.up * 24f, new Vector3(7f, 48f, 7f), BasaltA, Quaternion.Euler(0f, R(0f, 360f), 0f), "SpleefLavaSpire");
                Vector3 top = foot + Vector3.up * 46f;
                foreach (float t in new[] { -0.2f, 0.2f })
                {
                    // to the floor's rim at its diagonal, a little either side
                    float a = Mathf.Atan2(sz, sx) + t;
                    Vector3 rim = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Half * 0.97f) + Vector3.down * 0.6f;
                    Vector3 d = rim - top;
                    Prop(s, "Chain", (top + rim) * 0.5f, new Vector3(0.35f, 0.35f, d.magnitude), Iron, Quaternion.LookRotation(d), shadows: false);
                }
            }

            // Rocky islets in the lava, near and far.
            for (int i = 0; i < 16; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(Half * 1.4f, Half * 6f), k = R(0.8f, 2.6f);
                Vector3 p = center + new Vector3(Mathf.Cos(a) * d, -LavaDepth + 3f * k - 0.5f, Mathf.Sin(a) * d);
                Prop(s, "Islet", p, new Vector3(20f * k, 6f * k, 20f * k), BasaltB, Quaternion.Euler(0f, R(0f, 360f), 0f), "SpleefLavaRocks");
            }

            // Volcanoes on the horizon, smoking.
            foreach (var (deg, dist, k) in new[] { (35f, 330f, 2.2f), (160f, 420f, 2.8f), (250f, 360f, 1.7f) })
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 foot = center + new Vector3(Mathf.Cos(a) * dist, -LavaDepth, Mathf.Sin(a) * dist);
                Prop(s, "Volcano", foot + Vector3.up * 23f * k, new Vector3(80f * k, 46f * k, 80f * k), BasaltA, null, "SpleefLavaVolcano", false);
                FxEmitters.SmokeColumn(s, foot + Vector3.up * 45f * k, 4f * k);
            }

            // The lava's glow on the floor's underside and on whatever falls.
            foreach (var (x, z) in new[] { (-0.5f, -0.5f), (0.5f, 0.5f) })
            {
                var glow = new GameObject("LavaGlow").AddComponent<Light>();
                glow.transform.SetParent(s, false);
                glow.transform.position = center + new Vector3(x * Half, -LavaDepth + 8f, z * Half);
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.45f, 0.15f);
                glow.range = 80f;
                glow.intensity = 900f;
                glow.shadows = LightShadows.None;
            }
            ArenaWeather.Embers(s, center + Vector3.down * (LavaDepth - 2f), new Vector3(Half * 4f, 1f, Half * 4f), 70f);

            // A smoky red dusk: a low orange sun through ash, red haze, the lava lighting everything from below.
            Air(new Vector3(22f, -35f, 0f), new Color(1f, 0.6f, 0.4f), 1.1f, new Color(0.42f, 0.17f, 0.09f), 0.0032f,
                new Color(0.3f, 0.1f, 0.06f), new Color(0.5f, 0.32f, 0.28f), new Color(0.75f, 0.38f, 0.2f), new Color(0.95f, 0.4f, 0.12f), 1.05f);
        }

        // ---------------- The glacier ----------------

        const float SeaDepth = 30f;

        void Glacier()
        {
            var s = Scenery("Glacier");
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Sheet(s, "Sea", SeaDepth, Half * 24f, Sea, 1f);

            // Crystal spires of ice out past the corners, rising from the sea above the floor.
            float spire = Half + 9f;
            foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            {
                Vector3 foot = center + new Vector3(sx * spire, -SeaDepth, sz * spire);
                Prop(s, "Crystal", foot + Vector3.up * 21f, new Vector3(11f, 42f, 11f), IceA, Quaternion.Euler(0f, R(0f, 360f), 0f), "KingIceCrystal");
            }

            // Icebergs all round, ice floes with penguins on them.
            for (int i = 0; i < 18; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(Half * 1.5f, Half * 7f), k = R(0.8f, 3f);
                Vector3 p = center + new Vector3(Mathf.Cos(a) * d, -SeaDepth + 4.5f * k - 1.5f, Mathf.Sin(a) * d);
                Prop(s, "Iceberg", p, new Vector3(24f * k, 9f * k, 24f * k), IceA, Quaternion.Euler(0f, R(0f, 360f), 0f), "SpleefIceberg");
            }
            for (int i = 0; i < 5; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(Half * 1.3f, Half * 3f), k = R(2.5f, 4f);
                Vector3 p = center + new Vector3(Mathf.Cos(a) * d, -SeaDepth + 0.3f, Mathf.Sin(a) * d);
                var turn = Quaternion.Euler(0f, R(0f, 360f), 0f);
                Prop(s, "Floe", p, new Vector3(8f * k, 1.2f, 8f * k), IceA, turn, "SpleefIceCell");
                for (int n = 0; n < 2; n++)
                {
                    Vector3 off = turn * new Vector3(R(-2.5f, 2.5f) * k, 0f, R(-2.5f, 2.5f) * k);
                    Prop(s, "Penguins", p + off + Vector3.up * 1.2f, new Vector3(2.6f, 1.15f, 1.3f), Iron, Quaternion.Euler(0f, R(0f, 360f), 0f),
                        "SpleefPenguins");
                }
            }

            // Snowy peaks far off.
            foreach (var (deg, dist, k) in new[] { (10f, 560f, 3.2f), (70f, 640f, 2.4f), (140f, 600f, 3.6f), (205f, 620f, 2.8f), (290f, 540f, 3f) })
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 foot = center + new Vector3(Mathf.Cos(a) * dist, -SeaDepth - 2f, Mathf.Sin(a) * dist);
                Prop(s, "Peak", foot + Vector3.up * 27.5f * k, new Vector3(90f * k, 55f * k, 90f * k), IceA, Quaternion.Euler(0f, deg * 3f, 0f),
                    "SpleefSnowPeak", false);
            }
            ArenaWeather.Snow(s, center + Vector3.up * 28f, new Vector3(Half * 3f, 1f, Half * 3f), 160f);

            // A bright polar noon: white low sun, pale sky, cold blue haze.
            Air(new Vector3(24f, 140f, 0f), new Color(0.93f, 0.97f, 1f), 1.4f, new Color(0.78f, 0.86f, 0.95f), 0.0026f,
                new Color(0.68f, 0.8f, 0.94f), new Color(0.66f, 0.78f, 0.98f), new Color(0.85f, 0.9f, 1f), new Color(0.6f, 0.7f, 0.82f), 1.1f);
        }
    }
}
