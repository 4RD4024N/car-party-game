using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The collapsing floor's "Kristal Mağara": two floors stacked in an amethyst cave. Fall through the upper floor and
    /// the lower one (smaller, 9 m down, off to one side) catches you; only falling off that is out. The lower floor
    /// crumbles twice as fast and closes its rings twice as often.
    /// <para>
    /// The cells of both floors are one replicated list: the upper floor is 0 .. <c>CellCount</c> - 1 as in every arena,
    /// the lower floor follows it up to <see cref="TotalCells"/> - 1. Launchers, the upper rings and the spawns only ever
    /// look at the upper floor, so they are as they are elsewhere. Which floor a car counts on goes by its height
    /// (<see cref="CrystalFloorSwitch"/>), a car in the air between the two still counts on the upper one.
    /// </para>
    /// </summary>
    public partial class SpleefMode
    {
        /// <summary>This arena's place in <c>ArenaNames</c>.</summary>
        const int SpleefCrystalArena = 0;
        const float CrystalLowerDepth = 9f;      // the lower floor's top, under the upper floor's
        const float CrystalFloorSwitch = 6.5f;   // below this (under the upper floor's top) a car is at the lower floor
        const float CrystalLowerRate = 2f;       // how much faster everything goes down there
        const int CrystalLowerSafeSide = 3;
        const float CrystalRiverDepth = 37f;     // kill plane (9 + 8 m) and 20 m more
        const float CrystalCaveWidthPerHalf = 4.4f;
        const float CrystalCaveHeight = 90f;
        const float CrystalCaveCentre = 3f;      // the cave's box: 42 m below the floor to 48 m above it
        const float CrystalStalactiteRoot = 47f; // up in the vault's rock
        const float CrystalHeartHeight = 18f;

        static readonly Color CrystalA = new(0.478f, 0.31f, 0.788f), CrystalB = new(0.604f, 0.498f, 0.839f);
        static readonly Color CrystalLowA = new(0.239f, 0.329f, 0.522f), CrystalLowB = new(0.298f, 0.451f, 0.698f);
        static readonly Color CrystalRock = new(0.271f, 0.271f, 0.29f);
        static readonly Color CrystalRiver = new(0.13f, 0.72f, 0.85f);
        static readonly Color CrystalRimUpper = new(0.72f, 0.35f, 1f), CrystalRimLower = new(0.13f, 0.9f, 1f);

        readonly Dictionary<NetworkPlayer, List<int>> crystalRoutes = new();
        int crystalLowerRings;

        bool TwoFloors => Arena == SpleefCrystalArena;

        /// <summary>The cells the host replicates: both floors' here, the one floor's elsewhere.</summary>
        public int TotalCells => CellCount + CrystalLowerSide * CrystalLowerSide;

        // 25 -> 17, 21 -> 15, 17 -> 11, 13 -> 9: odd, so a cell lies on its middle and the two grids line up.
        int CrystalLowerSide => TwoFloors ? CrystalLowerSideOf(ArenaSide) : 0;
        static int CrystalLowerSideOf(int side) => (side * 17 / 25) | 1;
        float CrystalLowerHalf => CrystalLowerSide * cellSize * 0.5f;

        // Off to one side by whole cells, the lower floor still under the upper floor's outline: from any edge of the
        // upper floor some falls land and some do not.
        Vector3 CrystalLowerCentre
        {
            get
            {
                int free = ArenaSide - CrystalLowerSide;
                return center + new Vector3(Mathf.RoundToInt(free * 0.375f) * cellSize, -CrystalLowerDepth, -Mathf.RoundToInt(free * 0.25f) * cellSize);
            }
        }

        // Falling off the lower floor is out: the kill plane hangs under that one, not under the upper floor.
        float KillPlaneY => center.y - (TwoFloors ? CrystalLowerDepth : 0f) - fallDepth;

        bool CrystalAtLowerFloor(Vector3 position) => TwoFloors && position.y < center.y - CrystalFloorSwitch;

        Vector3 CrystalLowerCellCenter(int index)
        {
            int local = index - CellCount, side = CrystalLowerSide;
            return CrystalLowerCentre + new Vector3((local % side + 0.5f) * cellSize - CrystalLowerHalf, 0f, (local / side + 0.5f) * cellSize - CrystalLowerHalf);
        }

        int CrystalLowerCellAt(Vector3 position)
        {
            Vector3 local = position - CrystalLowerCentre;
            int side = CrystalLowerSide;
            int x = Mathf.FloorToInt((local.x + CrystalLowerHalf) / cellSize);
            int z = Mathf.FloorToInt((local.z + CrystalLowerHalf) / cellSize);
            if (x < 0 || z < 0 || x >= side || z >= side) return -1;
            return CellCount + z * side + x;
        }

        int CrystalLowerRing(int index)
        {
            int local = index - CellCount, side = CrystalLowerSide;
            int x = local % side, z = local / side;
            return Mathf.Min(Mathf.Min(x, z), Mathf.Min(side - 1 - x, side - 1 - z));
        }

        int CrystalMaximumLowerRings => Mathf.Max(0, (CrystalLowerSide - CrystalLowerSafeSide) / 2);
        float CrystalNextLowerRingAt => firstShrinkAfter + crystalLowerRings * Mathf.Max(1f, shrinkInterval) / CrystalLowerRate;

        float CrumbleTimeAt(int index) => index >= CellCount ? CrumbleTimeNow / CrystalLowerRate : CrumbleTimeNow;
        float CampTimeAt(int index) => index >= CellCount ? campTime / CrystalLowerRate : campTime;

        /// <summary>The arena's side for a replicated cell count, -1 if it is no floor of this arena.</summary>
        int SideForCells(int count)
        {
            if (!TwoFloors)
            {
                int side = Mathf.RoundToInt(Mathf.Sqrt(count));
                return side >= 9 && side * side == count ? side : -1;
            }
            for (int side = 9; side * side < count; side++)
            {
                int lower = CrystalLowerSideOf(side);
                if (side * side + lower * lower == count) return side;
            }
            return -1;
        }

        const string CrystalInstructions = "Kristal Mağara: Geçtiğin kareler 2 saniyede çöker. Düşersen alt kata inersin: orada kareler iki kat hızlı çöker, oradan da düşen elenir! Zemin dıştan daralır; son kalan kazanır. Süre biterse beraberlik.";
        const string CrystalLowerHint = "Alt kattasın: kareler iki kat hızlı çöker, buradan düşersen elenirsin!";

        // ================= Round (host) =================

        void CrystalBeginRound()
        {
            crystalLowerRings = 0;
            crystalRoutes.Clear();
        }

        void CrystalCloseLowerRings(double now)
        {
            if (!TwoFloors) return;
            while (crystalLowerRings < CrystalMaximumLowerRings && Elapsed >= CrystalNextLowerRingAt)
            {
                for (int i = CellCount; i < TotalCells; i++)
                    if (CrystalLowerRing(i) == crystalLowerRings) Crumble(i, now, shrinkWarning / CrystalLowerRate);
                crystalLowerRings++;
            }
        }

        // ================= Bots on the lower floor =================

        // As on the upper floor (GetBotGoal, PlanRoute), on the lower grid, which has no launchers. A bot under the upper
        // floor or falling past the lower one's edge heads for the lower floor's middle.
        BotGoal CrystalLowerBotGoal(NetworkPlayer bot, int here, PartyModeNet net)
        {
            if (here < CellCount) return BotGoal.DriveTo(CrystalLowerCentre, 8f);
            if (BotSlidingOff(bot, here, net, out var back)) return back;
            crystalRoutes.TryGetValue(bot, out var route);
            int at = route != null ? route.IndexOf(here) : -1;
            if (at >= 0) route.RemoveRange(0, at + 1);
            bool broken = route == null || route.Count == 0 || Time.time > botRethink.GetValueOrDefault(bot)
                          || route.Any(i => PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Solid);
            if (broken)
            {
                route = CrystalLowerRoute(here, net, bot);
                crystalRoutes[bot] = route;
                botRethink[bot] = Time.time + Random.Range(0.5f, 0.9f);
            }
            if (route.Count == 0) return BotGoal.DriveTo(CellCenter(here), 4f);
            bool straight = route.Count > 1 && route[1] - route[0] == route[0] - here;
            return BotGoal.DriveTo(CellCenter(route[straight ? 1 : 0]), BotRouteSpeed(here, route, straight, net));
        }

        List<int> CrystalLowerRoute(int start, PartyModeNet net, NetworkPlayer bot)
        {
            var route = CrystalLowerRoute(start, net, bot, avoidHoles: true);
            return route.Count >= 3 ? route : CrystalLowerRoute(start, net, bot, avoidHoles: false);
        }

        List<int> CrystalLowerRoute(int start, PartyModeNet net, NetworkPlayer bot, bool avoidHoles)
        {
            int side = CrystalLowerSide, first = CellCount;
            var from = new int[side * side];
            var depth = new int[side * side];
            for (int i = 0; i < depth.Length; i++) depth[i] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(start - first);
            depth[start - first] = 0;
            from[start - first] = -1;
            int goal = -1;
            float best = float.MinValue;
            Vector3 middle = CrystalLowerCentre;
            var others = alive.Where(p => p && p != bot && CrystalAtLowerFloor(p.transform.position)).Select(p => p.transform.position).ToList();
            int closing = crystalLowerRings < CrystalMaximumLowerRings && CrystalNextLowerRingAt - Elapsed < 4f ? crystalLowerRings : -1;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                if (depth[c] >= 1)
                {
                    Vector3 at = CellCenter(c + first);
                    float score = -Vector3.Distance(Flat(at), Flat(middle)) * 0.3f - depth[c] * 0.5f + Random.value * 2f;
                    if (depth[c] >= 3) score += 20f;
                    if (CrystalLowerRing(c + first) <= closing) score -= 12f;
                    foreach (var o in others) score -= Mathf.Max(0f, 16f - Vector3.Distance(Flat(o), Flat(at))) * 0.4f;
                    if (score > best)
                    {
                        best = score;
                        goal = c;
                    }
                }
                if (depth[c] >= 9) continue;
                int x = c % side, z = c / side;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= side || nz >= side) continue;
                    int next = nz * side + nx;
                    if (depth[next] >= 0 || PartyModeNet.StateOf(net.Cell(next + first)) != PartyModeNet.Solid) continue;
                    if (avoidHoles && NearHole(next + first, net)) continue;
                    depth[next] = depth[c] + 1;
                    from[next] = c;
                    queue.Enqueue(next);
                }
            }
            var route = new List<int>();
            for (int c = goal; c >= 0 && c != start - first; c = from[c]) route.Add(c + first);
            route.Reverse();
            return route;
        }

        // ================= The cave (every machine) =================

        static float CrystalRiverZ(float x) => 42f * Mathf.Sin(x / 70f) + 18f * Mathf.Sin(x / 31f + 1f); // as the model's river

        /// <summary>The scenery, and the lower floor with it: before the floor's view is made (BuildFloor).</summary>
        void CrystalCave()
        {
            var s = Scenery("CrystalCave");
            var rng = new System.Random(32);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var cells = CrystalPalette(0.32f);
            var lowerCells = CrystalPalette(0.3f);
            var crystals = CrystalPalette(1.15f);
            var rock = CrystalPalette(0.42f);
            CrystalLowerCells(lowerCells);
            for (int i = 0; i < CellCount; i++) CrystalPaint(cellObjects[i], cells);

            // The cave round everything, its size going with the floor's. The river runs along its bed.
            float width = Half * CrystalCaveWidthPerHalf, scale = width / 440f;
            CrystalPaint(Prop(s, "Cave", center + Vector3.up * CrystalCaveCentre, new Vector3(width, CrystalCaveHeight, width), CrystalRock, null,
                "SpleefCrystalCaveBackdrop", false), rock);
            var river = CrystalRiverStrip(s, scale);

            // Rock pillars round the upper floor, crystal clusters on them: out of reach, no colliders.
            float ring = Half + 16f;
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                foreach (float along in new[] { -1f, -0.45f, 0.35f })
                    CrystalPillar(s, center + turn * new Vector3(along * ring, 0f, ring), -1.5f, 1.15f, R(1.7f, 2.5f), crystals, rock, R);
            }
            // Lower ones round the lower floor, their crystals short enough to stay under the upper floor.
            float low = CrystalLowerHalf + 13f;
            foreach (var (x, z) in new[] { (1f, 0.4f), (0.3f, 1f), (-0.55f, 1f), (-1f, -0.3f), (-0.2f, -1f), (0.7f, -1f) })
                CrystalPillar(s, CrystalLowerCentre + new Vector3(x * low, CrystalLowerDepth, z * low), -CrystalLowerDepth - 1f, 0.9f, R(0.9f, 1.3f), crystals, rock, R);

            // Stalactites hanging from the vault, high over the floor: no colliders. (The plan's part.)
            for (int i = 0; i < 46; i++)
            {
                float x = R(-1.85f, 1.85f) * Half, z = R(-1.85f, 1.85f) * Half, k = R(1.2f, 2.9f);
                if (Mathf.Abs(x) < 14f && Mathf.Abs(z) < 14f) continue; // the heart's place
                float h = 10f * k;
                CrystalPaint(Prop(s, "Stalactite", center + new Vector3(x, CrystalStalactiteRoot - h * 0.5f, z), new Vector3(2f * k, h, 2f * k), CrystalRock,
                    Quaternion.Euler(0f, R(0f, 360f), 0f), "SpleefCrystalStalactite", false), crystals);
            }

            // The set piece: the Crystal Heart, floating over the upper floor's middle, turning and breathing light.
            var pivot = new GameObject("CrystalHeart").transform;
            pivot.SetParent(s, false);
            pivot.position = center + Vector3.up * CrystalHeartHeight;
            CrystalPaint(Prop(pivot, "Heart", pivot.position, new Vector3(14f, 22f, 14f), CrystalA, null, "SpleefCrystalHeart", false), crystals);
            var heartLight = CrystalLight(s, "HeartLight", pivot.position, new Color(0.7f, 0.42f, 1f), 80f, 420f);

            // Under the upper floor there is no sun: its own light, from the lower floor's corners and the river.
            foreach (var (x, z, colour) in new[] { (-0.5f, -0.5f, new Color(0.55f, 0.4f, 1f)), (0.5f, -0.5f, new Color(0.25f, 0.75f, 1f)),
                         (-0.5f, 0.5f, new Color(0.25f, 0.75f, 1f)), (0.5f, 0.5f, new Color(0.55f, 0.4f, 1f)) })
                CrystalLight(s, "LowerLight", CrystalLowerCentre + new Vector3(x * CrystalLowerHalf, 4.5f, z * CrystalLowerHalf), colour, 46f, 170f);
            CrystalLight(s, "RiverGlow", center + Vector3.down * (CrystalRiverDepth - 8f), CrystalRiver, 90f, 500f);

            // Where each floor ends: thin glowing lines just outside it, for the eye only.
            CrystalRim(s, center + Vector3.down * 0.45f, Half, CrystalRimUpper, 1.5f);
            CrystalRim(s, CrystalLowerCentre + Vector3.down * 0.45f, CrystalLowerHalf, CrystalRimLower, 1.8f);

            // Motes of light rising out of the chasm.
            var motes = ArenaWeather.Embers(s, center + Vector3.down * (CrystalRiverDepth - 3f), new Vector3(Half * 3f, 1f, Half * 3f), 80f);
            if (motes && motes.TryGetComponent<ParticleSystem>(out var ps))
            {
                var main = ps.main;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.45f, 1f), new Color(0.35f, 0.85f, 1f));
                var colour = ps.colorOverLifetime;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
                colour.color = fade;
            }

            pivot.gameObject.AddComponent<SpleefCrystalCave>().Configure(heartLight, crystals, river, CrystalRiver);

            // Dark blue-violet: a thin cold light from cracks far above, deep violet haze, the crystals doing the rest.
            Air(new Vector3(62f, 35f, 0f), new Color(0.62f, 0.56f, 1f), 0.6f, new Color(0.1f, 0.07f, 0.22f), 0.0045f, new Color(0.03f, 0.02f, 0.08f),
                new Color(0.3f, 0.26f, 0.55f), new Color(0.34f, 0.24f, 0.6f), new Color(0.2f, 0.3f, 0.55f), 1f);
            var air = root.GetComponentInChildren<DriftAtmosphere>();
            if (air) air.Within(700f);
        }

        void CrystalLowerCells(Material material)
        {
            int side = CrystalLowerSide, first = CellCount;
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                int i = first + z * side + x;
                var cell = ArenaKit.Box(root, $"CrystalLowerCell_{x}_{z}", CrystalLowerCellCenter(i) - Vector3.up * cellThickness * 0.5f,
                    new Vector3(cellSize - 0.08f, cellThickness, cellSize - 0.08f), (x + z) % 2 == 0 ? CrystalLowA : CrystalLowB,
                    Quaternion.Euler(0f, 90f * (int)(Hash(z + 101, x) * 4f), 0f), art: "SpleefCrystalCellLow");
                CrystalPaint(cell, material);
                cellObjects[i] = cell;
            }
        }

        void CrystalPillar(Transform parent, Vector3 foot, float top, float width, float clusterScale, Material crystals, Material rock, System.Func<float, float, float> R)
        {
            Vector3 at = new(foot.x, center.y + top, foot.z);
            CrystalPaint(Prop(parent, "Outcrop", at - Vector3.up * 19f, new Vector3(16f * width, 38f, 16f * width), CrystalRock,
                Quaternion.Euler(0f, R(0f, 360f), 0f), "SpleefCrystalOutcrop", false), rock);
            for (int n = 0; n < 2; n++)
            {
                float k = clusterScale * (n == 0 ? 1f : 0.7f);
                Vector3 off = n == 0 ? Vector3.zero : Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * (3.6f * width);
                // Its foot sunk into the pillar's top: no faces meeting.
                CrystalPaint(Prop(parent, "Cluster", at + off + Vector3.up * (3f * k - 0.3f), new Vector3(4f * k, 6f * k, 4f * k), CrystalA,
                    Quaternion.Euler(0f, R(0f, 360f), 0f), "SpleefCrystalCluster", false), crystals);
            }
        }

        // The river's faint glow along the channel in the cave's bed: overlapping strips, every other a little lower.
        Material CrystalRiverStrip(Transform parent, float scale)
        {
            var material = ArenaKit.Glow(CrystalRiver, 0.75f);
            material.SetFloat("_ZWrite", 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            sceneryMaterials.Add(material);
            int n = 0;
            for (float x = -220f; x < 220f; x += 40f, n++)
            {
                Vector3 a = new(x * scale, 0f, CrystalRiverZ(x) * scale), b = new((x + 40f) * scale, 0f, CrystalRiverZ(x + 40f) * scale);
                Vector3 d = b - a;
                var strip = Prop(parent, "River", center + (a + b) * 0.5f + Vector3.down * (CrystalRiverDepth + 0.15f + n % 2 * 0.05f),
                    new Vector3(36f * scale, 0.3f, d.magnitude + 3f), CrystalRiver, Quaternion.LookRotation(d), shadows: false);
                var look = strip.GetComponent<Renderer>();
                look.sharedMaterial = material;
                look.receiveShadows = false;
            }
            return material;
        }

        void CrystalRim(Transform parent, Vector3 middle, float half, Color color, float brightness)
        {
            const float Out = 0.55f, Bar = 0.3f;
            var material = ArenaKit.Glow(color, brightness);
            sceneryMaterials.Add(material);
            float reach = half + Out;
            // Two run through the corners, the other two stop short of them: no two bars share a face.
            foreach (var (at, size) in new[]
                     {
                         (new Vector3(0f, 0f, reach), new Vector3(2f * (reach + Bar * 0.5f), Bar, Bar)),
                         (new Vector3(0f, 0f, -reach), new Vector3(2f * (reach + Bar * 0.5f), Bar, Bar)),
                         (new Vector3(reach, 0f, 0f), new Vector3(Bar, Bar, 2f * (reach - Bar))),
                         (new Vector3(-reach, 0f, 0f), new Vector3(Bar, Bar, 2f * (reach - Bar))),
                     })
            {
                var look = Prop(parent, "Rim", middle + at, size, color, shadows: false).GetComponent<Renderer>();
                look.sharedMaterial = material;
                look.receiveShadows = false;
            }
        }

        Light CrystalLight(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        // The palette, glowing a little by its own colour: dark rock stays dark, amethyst shines in the dark cave.
        Material CrystalPalette(float glow)
        {
            var palette = PartyArt.Instance ? PartyArt.Instance.Palette : null;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!palette || !shader || !palette.HasProperty("_BaseMap")) return null;
            var map = palette.GetTexture("_BaseMap");
            var material = new Material(shader) { name = "SpleefCrystalPalette" };
            material.SetTexture("_BaseMap", map);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.45f);
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", map);
            material.SetColor("_EmissionColor", Color.white * glow);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            sceneryMaterials.Add(material);
            return material;
        }

        // Only what is dressed in a model: a plain shape (no model) keeps its colour.
        static void CrystalPaint(GameObject shape, Material material)
        {
            if (!material || !shape) return;
            var own = shape.GetComponent<Renderer>();
            if (own && own.enabled) return;
            foreach (var r in shape.GetComponentsInChildren<Renderer>())
            {
                if (r == own) continue;
                var list = r.sharedMaterials;
                for (int i = 0; i < list.Length; i++) list[i] = material;
                r.sharedMaterials = list;
            }
        }
    }
}
