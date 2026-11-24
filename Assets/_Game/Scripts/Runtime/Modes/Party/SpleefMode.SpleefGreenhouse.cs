using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Cam Sera", the collapsing floor's Victorian glass greenhouse on a bright day. The floor is a round donut of glass
    /// cells round a solid planter (no cell: a low mound with a palm), cut into four quadrants by four aisles one cell wide
    /// that are gone from the start. The planter's rim overlaps the inner corners of the quadrants, so it is the hub a
    /// driver can cross by; bots never do (their routes run over solid cells only, and the aisles are none).
    /// Twist: a sunbeam patch, 5 x 5 cells, moves round the ring. Its place is a function of the round clock the host
    /// replicates, so every machine sees it at the same spot, and only the host's <see cref="Crumble"/> acts on it: cells
    /// under it crumble in half the time. <see cref="SpleefGreenhouseSun"/> draws it.
    /// Edge: a drop. The kill plane is the mode's own (8 m); 20 m under it lies the garden the greenhouse stands in.
    /// </summary>
    public partial class SpleefMode
    {
        const string GreenhouseName = "Cam Sera";
        const string GreenhouseCellArt = "SpleefGreenhouseCell";
        /// <summary>Add to the round's instructions on this map (empty on the others).</summary>
        string GreenhouseHint => IsGreenhouse ? " Güneş lekesindeki kareler iki kat hızlı çöker!" : string.Empty;

        const float PlanterRadius = 7f;
        const float SunbeamCells = 5f;      // the patch's side
        const float SunbeamLap = 70f;       // seconds round the ring
        const float SunbeamShareOfTime = 0.5f;
        const float PlanterCampTime = 3f;   // the planter is no cell and never falls: nobody may sit it out
        const float PlanterShove = 15f;
        const float GardenDepth = 28f;      // kill plane (8) + 20

        // The dome model's numbers (ArtSource/Maps/_build/SpleefGreenhouse.py): built at r 135, 100 high.
        const float DomeModelRadius = 135f, DomeModelHeight = 100f, DomeModelEave = 36f, DomeModelCrown = 92f, DomeModelRing = 14f;

        internal bool IsGreenhouse => ArenaName == GreenhouseName;
        internal float CellSpan => cellSize;
        internal float HalfSpan => Half;
        internal int SideCells => ArenaSide;
        internal Vector3 Middle => center;
        readonly Dictionary<NetworkPlayer, double> onPlanterSince = new();
        float lastSunClock;

        Color GreenhouseCellColor(int x, int z) =>
            (x + z) % 2 == 0 ? new Color(0.71f, 0.875f, 0.71f) : new Color(0.62f, 0.8f, 0.62f);

        // ================= The floor's shape =================

        /// <summary>A round floor (its corners gone), the middle cell and the four aisles out from it gone too.</summary>
        bool GreenhouseCarved(int index)
        {
            int x = index % ArenaSide, z = index / ArenaSide;
            int mid = ArenaSide / 2;
            if (x == mid || z == mid) return true;
            float dx = x - (ArenaSide - 1) * 0.5f, dz = z - (ArenaSide - 1) * 0.5f, r = ArenaSide * 0.5f + 0.15f;
            return dx * dx + dz * dz > r * r;
        }

        /// <summary>Host and clients: this cell's art and collider are there to light (no round: its shape alone).</summary>
        internal bool GreenhouseCellThere(int index)
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            if (net && gm && gm.IsSpawned && gm.Mode == this && net.CellCount == CellCount)
                return PartyModeNet.StateOf(net.Cell(index)) != PartyModeNet.Gone;
            return !GreenhouseCarved(index);
        }

        /// <summary>
        /// Starts spread evenly by angle over the cells half way out: never on an aisle, never on the planter, and no
        /// two cars on one cell (there are always more cells in this band than cars).
        /// </summary>
        Pose GreenhouseSpawn(int slot)
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
            float reach = ArenaSide * 0.5f, mid = (ArenaSide - 1) * 0.5f;
            var band = new List<(float angle, int cell)>();
            for (int i = 0; i < CellCount; i++)
            {
                if (GreenhouseCarved(i)) continue;
                float dx = i % ArenaSide - mid, dz = i / ArenaSide - mid, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d >= reach * 0.4f && d <= reach * 0.72f) band.Add((Mathf.Atan2(dz, dx), i));
            }
            band.Sort((a, b) => a.angle.CompareTo(b.angle));
            int pick = band.Count > 0 ? (rank * band.Count / count + band.Count / (2 * count)) % band.Count : -1;
            Vector3 position = (pick >= 0 ? CellCenter(band[pick].cell) : center + Vector3.right * cellSize * 2f) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        // ================= The sunbeam =================

        /// <summary>Seconds into the round by the host's replicated round end: the same on every machine.</summary>
        float SunClock()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned || gm.Mode != this) return Time.time * 0.35f; // the lobby's look at the map
            if (gm.State == GameState.Countdown) return lastSunClock = 0f;
            if (gm.State == GameState.Playing) return lastSunClock = Mathf.Max(0f, roundTimeLimit - gm.RoundTimeRemaining);
            return lastSunClock;
        }

        /// <summary>The patch's middle, relative to the floor's: half way between the planter and what is left of the edge.</summary>
        internal Vector2 SunbeamCentre()
        {
            float clock = SunClock();
            float closed = MaximumClosingRings == 0 ? 0f
                : Mathf.Clamp((clock - firstShrinkAfter) / Mathf.Max(1f, shrinkInterval), 0f, MaximumClosingRings);
            float outer = (ArenaSide * 0.5f - closed) * cellSize;
            float orbit = (PlanterRadius + outer) * 0.5f;
            float angle = Mathf.PI * 0.25f + clock / SunbeamLap * Mathf.PI * 2f; // starts over a quadrant
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * orbit;
        }

        internal float SunbeamHalf => SunbeamCells * cellSize * 0.5f;

        /// <summary>Host: how much of the crumble time this cell gets now (1 everywhere but under the sun on this map).</summary>
        float SunbeamShare(int index)
        {
            if (!IsGreenhouse) return 1f;
            Vector2 sun = SunbeamCentre();
            Vector3 at = CellCenter(index) - center;
            return Mathf.Abs(at.x - sun.x) < SunbeamHalf && Mathf.Abs(at.z - sun.y) < SunbeamHalf ? SunbeamShareOfTime : 1f;
        }

        // ================= The planter (host) =================

        bool GreenhouseOnPlanter(NetworkPlayer player)
        {
            if (!IsGreenhouse || !player) return false;
            Vector3 p = player.transform.position - center;
            return p.y > -0.3f && p.x * p.x + p.z * p.z < PlanterRadius * PlanterRadius;
        }

        /// <summary>Host, each tick: a car that stays on the planter is thrown off it towards the nearest quadrant.</summary>
        void GreenhouseTick(PartyModeNet net, double now)
        {
            if (!IsGreenhouse) return;
            if (Elapsed < 0.5f) onPlanterSince.Clear();
            foreach (var p in alive)
            {
                if (!p) continue;
                if (!GreenhouseOnPlanter(p) || p.TeleportPending)
                {
                    onPlanterSince.Remove(p);
                    continue;
                }
                if (!onPlanterSince.TryGetValue(p, out double since))
                {
                    onPlanterSince[p] = now;
                    continue;
                }
                if (now - since < PlanterCampTime) continue;
                onPlanterSince[p] = now;
                Vector3 off = p.transform.position - center;
                // Along a diagonal: towards the middle of a quadrant, never down an aisle.
                Vector3 way = new Vector3(Mathf.Sign(off.x), 0f, Mathf.Sign(off.z)).normalized;
                p.Knock(way * PlanterShove + Vector3.up * 5f, 0f, 0.3f);
                p.PlayHitEverywhere(p.transform.position, LauncherHitImpact);
                net.Splash(PartyModeNet.SplashZap, p.transform.position, LauncherZapSize);
            }
        }

        // ================= Scenery (every machine) =================

        float DomeRadius => Half * 1.35f;
        float DomeHeight => GardenDepth + DomeRadius * 0.53f;

        // Where the dome's ribs are at this distance from the axis, in the game.
        float DomeY(float radius)
        {
            float modelR = radius / DomeRadius * DomeModelRadius;
            float root = Mathf.Sqrt(Mathf.Max(0f, 1f - modelR * modelR / (DomeModelRadius * DomeModelRadius)));
            float ring = Mathf.Sqrt(1f - DomeModelRing * DomeModelRing / (DomeModelRadius * DomeModelRadius));
            float z = DomeModelEave + (DomeModelCrown - DomeModelEave) * root / ring;
            return center.y - GardenDepth + z / DomeModelHeight * DomeHeight;
        }

        void Greenhouse()
        {
            var s = Scenery("Greenhouse");
            float scale = DomeRadius / DomeModelRadius;
            Color pale = new(0.71f, 0.875f, 0.71f), whiteIron = new(0.95f, 0.95f, 0.97f), leaf = new(0.31f, 0.56f, 0.27f);

            // The world outside: the lawn (one skirt, below everything but the feet that stand in it), the hills, the garden.
            Sheet(s, "Lawn", 32f, 1400f, new Color(0.3f, 0.52f, 0.24f), 1f);
            Prop(s, "Hills", center + Vector3.up * (-33.75f + 31f), new Vector3(1070f, 62f, 1065f), leaf, null, "SpleefGreenhouseHills", false);
            // The garden's gravel (6 m up the 16 m model) is the floor of the fall.
            Prop(s, "Garden", center + Vector3.up * (-GardenDepth - 6f + 8f), new Vector3(272f * scale, 16f, 272f * scale), pale, null, "SpleefGreenhouseGarden", false);
            // The dome: ribs only, no collider, its shadow striping the floor.
            Prop(s, "DomeRibs", center + Vector3.up * (DomeHeight * 0.5f - GardenDepth), new Vector3(270f * scale, DomeHeight, 270f * scale), whiteIron, null, "SpleefGreenhouseFrame");

            var sun = s.gameObject.AddComponent<SpleefGreenhouseSun>();
            sun.Begin(this);

            BuildPlanter(s, sun, leaf);

            // Tall palms out past the edge, from the garden up to the floor's height: their crowns ring the drop.
            for (int k = 0; k < 8; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 0.25f;
                Vector3 foot = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Half + 9f) + Vector3.down * (GardenDepth + 0.05f);
                var pivot = Pivot(s, "TallPalm", foot);
                Prop(pivot, "Palm", foot + Vector3.up * 18f, new Vector3(16f, 36f, 16f), leaf, Quaternion.Euler(0f, k * 47f, 0f), "SpleefGreenhousePalm");
                sun.Sway(pivot, 0.45f, 0.17f + k * 0.011f, k * 1.3f);
            }

            // Ferns in baskets on long chains from the ribs (every other rib: 30 degrees apart), well over the cars' heads.
            float[] reach = { 0.42f, 0.66f, 0.86f };
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                float r = Half * reach[k % 3];
                Vector3 flat = new(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 anchor = center + flat + Vector3.up * (DomeY(r) - center.y);
                float basket = center.y + 11.5f;
                var pivot = Pivot(s, "HangingFern", anchor);
                float chain = anchor.y - (basket + 2.3f);
                Prop(pivot, "Chain", anchor + Vector3.down * (chain * 0.5f), new Vector3(0.14f, chain, 0.14f), Iron, shadows: false);
                Prop(pivot, "Fern", new Vector3(anchor.x, basket, anchor.z), new Vector3(5.6f, 4.6f, 5.6f), leaf, Quaternion.Euler(0f, k * 67f, 0f), "SpleefGreenhouseFern");
                sun.Sway(pivot, 1.3f, 0.21f + k * 0.013f, k * 0.9f);
            }

            // Pollen drifting in the light.
            var motes = ArenaWeather.Snow(s, center + Vector3.up * 22f, new Vector3(Half * 2f, 1f, Half * 2f), 45f);
            if (motes)
            {
                var main = motes.GetComponent<ParticleSystem>().main;
                main.startColor = new Color(1f, 0.95f, 0.72f, 0.75f);
            }

            // The shared daylight (docs/MapRevision/ART_BIBLE.md §1). The sun stands where the sunbeam's game expects it
            // (SpleefGreenhouseSun.SunAngles), the horizon leaning a little to the garden's green.
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(450f).ClearToSky().UsePreset(MapLookPreset.Day, new MapLookTweak
            {
                OverrideSunPitch = true, SunPitch = SpleefGreenhouseSun.SunAngles.x,
                OverrideSunYaw = true, SunYaw = SpleefGreenhouseSun.SunAngles.y,
                Tint = new Color(0.62f, 0.8f, 0.55f), TintAmount = 0.08f,
            });
        }

        void BuildPlanter(Transform s, SpleefGreenhouseSun sun, Color leaf)
        {
            // The iron column under it, from the garden up to the bowl under the planter (2 cm clear of the floor's top).
            Prop(s, "PlanterPedestal", center + Vector3.up * (-14f - 0.02f), new Vector3(13.8f, 28f, 13.8f), Iron, null, "SpleefGreenhousePedestal");
            // The planter's rim is an edge on the floor's top, sunk a centimetre; it has no bottom face.
            Prop(s, "Planter", center + Vector3.up * (0.75f - 0.01f), new Vector3(14f, 1.5f, 14f), new Color(0.77f, 0.42f, 0.27f), null, "SpleefGreenhousePlanter");

            var bump = new GameObject("PlanterBump");
            bump.transform.SetParent(s, false);
            bump.transform.position = center;
            var mesh = PlanterMesh();
            sun.Keep(mesh);
            var solid = bump.AddComponent<MeshCollider>();
            solid.sharedMesh = mesh;
            solid.convex = true;

            // The palm in the middle: a trunk that stops a car, a crown over everything.
            Vector3 foot = center + Vector3.up * 1.44f;
            var pivot = Pivot(s, "CentrePalm", foot);
            Prop(pivot, "Palm", foot + Vector3.up * 7.3f, new Vector3(11f, 14.6f, 11f), leaf, null, "SpleefGreenhousePalm");
            sun.Sway(pivot, 0.35f, 0.19f, 0.5f);
            var trunk = new GameObject("PalmTrunk").AddComponent<CapsuleCollider>();
            trunk.transform.SetParent(s, false);
            trunk.transform.position = foot + Vector3.up * 4f;
            trunk.radius = 1f;
            trunk.height = 8f;

            // Ferns round it in the earth (no collider: a car drives through them).
            for (int k = 0; k < 6; k++)
            {
                float a = (k + 0.5f) * Mathf.PI / 3f, r = 3.9f;
                float slope = 0.74f + (4.85f - r) * 0.267f;
                Vector3 at = center + new Vector3(Mathf.Cos(a) * r, slope - 0.4f + 1.38f, Mathf.Sin(a) * r);
                Prop(s, "PlanterFern", at, new Vector3(3.36f, 2.76f, 3.36f), leaf, Quaternion.Euler(0f, k * 73f, 0f), "SpleefGreenhouseFern");
            }
        }

        // The planter's solid shape, the model's profile: a bump a car can ride, a convex hull for the physics.
        static Mesh PlanterMesh()
        {
            (float r, float y)[] profile = { (PlanterRadius, -1.2f), (PlanterRadius, -0.01f), (5f, 0.69f), (2f, 1.49f) };
            const int N = 24;
            var vertices = new List<Vector3>();
            foreach (var (r, y) in profile)
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    vertices.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                }
            var triangles = new List<int>();
            for (int b = 0; b < profile.Length - 1; b++)
                for (int i = 0; i < N; i++)
                {
                    int a0 = b * N + i, a1 = b * N + (i + 1) % N, c0 = a0 + N, c1 = a1 + N;
                    triangles.AddRange(new[] { a0, c0, a1, a1, c0, c1 });
                }
            var mesh = new Mesh { name = "PlanterBump" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Transform Pivot(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = at;
            return t;
        }
    }
}
