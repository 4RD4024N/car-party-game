using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// GECE AVI's <b>Sular Altındaki Kasaba</b>, built in code on every machine alike: a town half drowned by a dam lake,
    /// in fog and moonlight. Banked cobbled streets stand over 0.3 m of shallow water anyone can drive through (slower,
    /// and throwing up spray and noise that give a car away); narrow railed piers cross the deep canals and the town pool,
    /// the chokepoints; flat roofs with plank ramps give lookouts and one kicker; the dam closes the north. The hunters
    /// start on the old churchyard's island, under the church tower that sticks out of the pool.
    /// <para>
    /// Deep water is railed off, wall high and 3.5 m near the ramps. A car that gets over a rail anyway is put back on the
    /// nearest street (<see cref="Soak"/>, host). The drag and the put-back run on their own here: the mode only has to
    /// call <see cref="Build"/>.
    /// </para>
    /// The light rig rides on the mode's night rather than <see cref="DriftAtmosphere"/>: that one rewrites the fog every
    /// frame (losing the hunters' red night) and keeps its own copy of the sun, which can go stale between the two. Here
    /// only what <c>NightHuntMode.SetNight</c> restores is touched, after it has run, and only while its night is on.
    /// </summary>
    public sealed class HauntDrownArena : MonoBehaviour
    {
        public const float Half = 140f;      // the walls' inner line; NightHuntMode's night reaches 200 m from the middle
        const float Bed = -0.3f;             // the shallows' floor (the water's top is at 0)
        const float Top = 0.6f;              // the streets, the piers, the island
        const float DeepBed = -6f;           // under the deep water: below where the mode's fall check looks, above its -10
        const float Deck = 4.6f;             // the roofs one drives on
        const float SoakY = -1.2f;           // a car this far under the water is in the deep
        const float StreetHalf = 5f;
        const float BankRun = 2.6667f;       // the banks' width: HauntDrown.py's causeway, 1 m down
        const float PierHalf = 4f;
        const float RailIn = 3.75f;          // the pier's rails, usable width 7 m
        const float RailHeight = 2.4f, RailTallHeight = 3.5f;
        const float RailTop = 3.0f, RailTallTop = 4.1f; // the colliders' tops: wall height over a street's top
        const float LipReach = 40f;          // rails this near a ramp's lip are the tall ones

        static readonly Color Cobble = new(0.3f, 0.31f, 0.29f);
        static readonly Color OldStone = new(0.42f, 0.41f, 0.37f);
        static readonly Color Rusty = new(0.3f, 0.2f, 0.14f);
        static readonly Color Plaster = new(0.55f, 0.52f, 0.43f);
        static readonly Color Planks = new(0.3f, 0.2f, 0.12f);
        static readonly Color Lamp = new(0.75f, 0.85f, 0.6f);

        readonly struct Area
        {
            public readonly float x0, x1, z0, z1;
            public Area(float x0, float x1, float z0, float z1) { this.x0 = x0; this.x1 = x1; this.z0 = z0; this.z1 = z1; }
            public bool Holds(float x, float z, float pad = 0f) => x >= x0 - pad && x <= x1 + pad && z >= z0 - pad && z <= z1 + pad;
            public bool Meets(Area o, float pad) => x0 - pad < o.x1 && x1 + pad > o.x0 && z0 - pad < o.z1 && z1 + pad > o.z0;
        }

        // The deep water: the lake at the dam, the town pool round the island, the two canals running off the lake.
        static readonly Area Lake = new(-Half, Half, 92f, 128f);
        static readonly Area Pool = new(-36f, 36f, -16f, 52f);
        static readonly Area EastCanal = new(70f, 92f, -Half, 92f);
        static readonly Area WestCanal = new(-92f, -70f, -50f, 92f);
        static readonly Area[] Deep = { Lake, Pool, EastCanal, WestCanal };
        static readonly Area Island = new(-13f, 13f, 0f, 30f);

        // ================= Building it (every machine) =================

        /// <summary>
        /// The whole arena; fills the mode's lists (spots at street height: the mode adds its 0.6 m when it places a car).
        /// The root stays at the world's origin; destroying it lets everything go.
        /// </summary>
        public static Transform Build(Vector3 center, List<Vector3> hiderSpots, List<Vector3> hunterSpots,
            List<Vector3> hidingPlaces, List<Vector3> patrol)
        {
            var root = ArenaKit.Root("HauntDrown");
            root.gameObject.AddComponent<HauntDrownArena>().Setup(root, center, hiderSpots, hunterSpots, hidingPlaces, patrol);
            return root;
        }

        Transform root;
        Vector3 middle;
        readonly List<Area> tops = new();      // driven on at street height: a rail standing here stands on it
        readonly List<Area> taken = new();     // nothing random goes here (with room round it)
        readonly List<Vector2> lips = new();   // where a roof or a ramp can launch a car
        readonly List<Vector3> land = new();   // where the deep water puts a car back

        readonly List<(Light light, float seed, float level)> lamps = new();
        readonly List<(Transform body, Vector3 rest, Quaternion turn, float phase)> boats = new();
        readonly List<Object> owned = new();
        Transform bell;
        Light moon, towerLight;

        Vector3 At(float x, float z, float y = 0f) => middle + new Vector3(x, y, z);

        void Setup(Transform arenaRoot, Vector3 center, List<Vector3> hiderSpots, List<Vector3> hunterSpots,
            List<Vector3> hidingPlaces, List<Vector3> patrol)
        {
            root = arenaRoot;
            middle = center;
            var random = new System.Random(4417); // the same town on every machine

            Ground();
            Streets();
            Roofs();
            Rails();
            Edge();
            Church();
            Dam();
            Spots(hiderSpots, hunterSpots, patrol);
            StreetLamps();
            Town(random, hidingPlaces);
            Boats();
            Water();
            Air();
            Spray();
        }

        // ---------------------------------------------------------------- the floor

        // The shallows' floor where the deep water is not, the deep floor everywhere under it. Colliders only: the water
        // (opaque, its top at 0) hides both; wheels wade in it.
        void Ground()
        {
            var xs = new[] { -Half, -92f, -70f, -36f, 36f, 70f, 92f, Half };
            var zs = new[] { -Half, -50f, -16f, 52f, 92f, 128f };
            for (int i = 0; i + 1 < xs.Length; i++)
            for (int j = 0; j + 1 < zs.Length; j++)
            {
                var cell = new Area(xs[i], xs[i + 1], zs[j], zs[j + 1]);
                if (IsDeep((cell.x0 + cell.x1) * 0.5f, (cell.z0 + cell.z1) * 0.5f)) continue;
                Hidden("Bed", new Vector3((cell.x0 + cell.x1) * 0.5f, Bed - 0.5f, (cell.z0 + cell.z1) * 0.5f),
                    new Vector3(cell.x1 - cell.x0, 1f, cell.z1 - cell.z0));
            }
            Hidden("DeepBed", new Vector3(0f, DeepBed - 0.5f, 0f), new Vector3(Half * 2f + 6f, 1f, Half * 2f + 6f));
            // The world round the town, far below: nothing to fall into, and the fog has it long before the camera does.
            ArenaKit.Box(root, "Backdrop", At(0f, 0f, -25f), new Vector3(1400f, 1f, 1400f), new Color(0.05f, 0.07f, 0.09f), collider: false);
        }

        static bool IsDeep(float x, float z)
        {
            foreach (var area in Deep)
                if (area.Holds(x, z)) return true;
            return false;
        }

        // ---------------------------------------------------------------- the streets

        void Streets()
        {
            // East-west first: they run whole, the north-south ones stop at their edges.
            StreetEW(-100f, -121f, 121f, true, true);
            StreetEW(-40f, -121f, 48f, true, false);
            StreetEW(20f, 58f, 121f, false, true);
            StreetEW(76f, -121f, 121f, true, true);

            StreetNS(0f, -135f, -16f, true);
            Pier(false, 0f, -16f, 0f);
            Pier(false, 0f, 30f, 52f);
            StreetNS(0f, 52f, 71f, false);
            StreetNS(-53f, -95f, 71f, false);
            StreetNS(53f, -95f, 71f, false);
            StreetNS(-116f, -125f, 71f, true);
            StreetNS(116f, -125f, 71f, true);
        }

        static readonly (float z, float x0, float x1)[] Crossings = { (-100f, -121f, 121f), (-40f, -121f, 48f), (20f, 58f, 121f), (76f, -121f, 121f) };

        void StreetEW(float z, float x0, float x1, bool capWest, bool capEast)
        {
            float x = x0;
            foreach (var canal in new[] { WestCanal, EastCanal })
            {
                if (!canal.Holds(canal.x0, z) || canal.x1 <= x0 || canal.x0 >= x1) continue;
                Bank(true, z, x, canal.x0);
                Pier(true, z, canal.x0, canal.x1);
                x = canal.x1;
            }
            Bank(true, z, x, x1);
            if (capWest) Cap(new Vector3(x0, 0f, z), Vector3.left);
            if (capEast) Cap(new Vector3(x1, 0f, z), Vector3.right);
        }

        void StreetNS(float x, float z0, float z1, bool capSouth)
        {
            float z = z0;
            foreach (var (cz, cx0, cx1) in Crossings)
            {
                if (x < cx0 || x > cx1 || cz + StreetHalf <= z0 || cz - StreetHalf >= z1) continue;
                Bank(false, x, z, cz - StreetHalf);
                z = cz + StreetHalf;
            }
            Bank(false, x, z, z1);
            if (capSouth) Cap(new Vector3(x, 0f, z0), Vector3.back);
        }

        /// <summary>A banked stretch of street along an axis: x from..to at this z, or z from..to at this x (local metres).</summary>
        void Bank(bool alongX, float across, float from, float to)
        {
            float length = to - from;
            if (length < 0.5f) return;
            float mid = (from + to) * 0.5f;
            var at = alongX ? new Vector3(mid, 0f, across) : new Vector3(across, 0f, mid);
            tops.Add(alongX ? new Area(from, to, across - StreetHalf, across + StreetHalf) : new Area(across - StreetHalf, across + StreetHalf, from, to));
            float wide = StreetHalf + BankRun;
            taken.Add(alongX ? new Area(from, to, across - wide, across + wide) : new Area(across - wide, across + wide, from, to));

            Hidden("StreetTop", new Vector3(at.x, Top - 0.75f, at.z),
                alongX ? new Vector3(length, 1.5f, StreetHalf * 2f) : new Vector3(StreetHalf * 2f, 1.5f, length));
            foreach (float side in new[] { 1f, -1f })
            {
                var outward = alongX ? new Vector3(0f, 0f, side) : new Vector3(side, 0f, 0f);
                var edge = at + outward * StreetHalf + Vector3.up * Top;
                Surface("StreetBank", edge, edge + outward * BankRun + Vector3.down, length);
            }
            Pieces(from, to, 20f, (a, b) =>
            {
                float c = (a + b) * 0.5f;
                Along("Causeway", alongX ? new Vector3(c, Top - 0.5f, across) : new Vector3(across, Top - 0.5f, c), 15.33f, 1f, b - a, alongX, Cobble, "HauntDrownCauseway");
            });
        }

        // A dead end's slope down into the water, going <paramref name="outward"/> from the street's end.
        void Cap(Vector3 end, Vector3 outward)
        {
            var edge = end + Vector3.up * Top;
            Surface("StreetCap", edge, edge + outward * BankRun + Vector3.down, StreetHalf * 2f);
            ArenaKit.Box(root, "StreetEnd", W(end + outward * (BankRun * 0.5f) + Vector3.up * (Top - 0.5f)),
                new Vector3(15.33f, 1f, BankRun), Cobble, Quaternion.LookRotation(-outward), collider: false, art: "HauntDrownStreetEnd");
            taken.Add(new Area(end.x - 8f + Mathf.Min(0f, outward.x) * BankRun, end.x + 8f + Mathf.Max(0f, outward.x) * BankRun,
                end.z - 8f + Mathf.Min(0f, outward.z) * BankRun, end.z + 8f + Mathf.Max(0f, outward.z) * BankRun));
        }

        // A narrow railed pier over the deep: the rails belong to it.
        void Pier(bool alongX, float across, float from, float to)
        {
            float mid = (from + to) * 0.5f, length = to - from;
            tops.Add(alongX ? new Area(from, to, across - PierHalf, across + PierHalf) : new Area(across - PierHalf, across + PierHalf, from, to));
            Hidden("PierTop", alongX ? new Vector3(mid, Top - 3.75f, across) : new Vector3(across, Top - 3.75f, mid),
                alongX ? new Vector3(length, 7.5f, PierHalf * 2f) : new Vector3(PierHalf * 2f, 7.5f, length));
            Pieces(from, to, 20f, (a, b) =>
            {
                float c = (a + b) * 0.5f;
                Along("Pier", alongX ? new Vector3(c, Top - 3.45f, across) : new Vector3(across, Top - 3.45f, c), 8f, 6.9f, b - a, alongX, OldStone, "HauntDrownBridge");
            });
        }

        static void Pieces(float from, float to, float each, System.Action<float, float> place)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((to - from) / each));
            float step = (to - from) / count;
            for (int i = 0; i < count; i++) place(from + step * i, from + step * (i + 1));
        }

        // ---------------------------------------------------------------- the roofs and their ramps

        void Roofs()
        {
            // Over the shortcut between the middle streets, both ways.
            RoofRun(new Vector2(5f, -60f), new Vector2(19f, -60f), new Vector2(34f, -60f), new Vector2(48f, -60f), Top, Top);
            RoofRun(new Vector2(-5f, -75f), new Vector2(-19f, -75f), new Vector2(-34f, -75f), new Vector2(-48f, -75f), Top, Top);
            // Long blocks along the side walls, up out of the water and down again.
            RoofRun(new Vector2(131f, -50f), new Vector2(131f, -34f), new Vector2(131f, -4f), new Vector2(131f, 12f), Bed, Bed);
            RoofRun(new Vector2(-131f, 50f), new Vector2(-131f, 34f), new Vector2(-131f, 4f), new Vector2(-131f, -12f), Bed, Bed);
            // The kicker: no way down but the jump, off the roof's end towards the east canal (its rails are the tall ones).
            RoofRun(new Vector2(14f, -124f), new Vector2(30f, -124f), new Vector2(45f, -124f), null, Bed, Bed);
        }

        void RoofRun(Vector2 foot, Vector2 up, Vector2 down, Vector2? farFoot, float footY, float farY)
        {
            Ramp(foot, up, footY);
            if (farFoot.HasValue) Ramp(farFoot.Value, down, farY);
            lips.Add(up);
            lips.Add(down);

            bool alongX = Mathf.Abs(down.x - up.x) > Mathf.Abs(down.y - up.y);
            float across = alongX ? up.y : up.x;
            float from = alongX ? Mathf.Min(up.x, down.x) : Mathf.Min(up.y, down.y);
            float to = alongX ? Mathf.Max(up.x, down.x) : Mathf.Max(up.y, down.y);
            float mid = (from + to) * 0.5f, length = to - from;
            var size = new Vector3(8f, Deck - Bed, length);
            var box = alongX ? new Vector3(length, Deck - Bed, 8f) : size;
            Hidden("RoofBlock", alongX ? new Vector3(mid, (Deck + Bed) * 0.5f, across) : new Vector3(across, (Deck + Bed) * 0.5f, mid), box);
            taken.Add(alongX ? new Area(from, to, across - 4f, across + 4f) : new Area(across - 4f, across + 4f, from, to));
            foreach (float side in new[] { 3.85f, -3.85f })
            {
                // The parapets stop a car sliding off the side (a low bump: the open ends are the way off).
                var at = alongX ? new Vector3(mid, Deck + 0.4f, across + side) : new Vector3(across + side, Deck + 0.4f, mid);
                Hidden("RoofParapet", at, alongX ? new Vector3(length, 0.8f, 0.3f) : new Vector3(0.3f, 0.8f, length));
            }
            Pieces(from, to, 15f, (a, b) =>
            {
                float c = (a + b) * 0.5f;
                Along("Roof", alongX ? new Vector3(c, 2f, across) : new Vector3(across, 2f, c), 8.16f, 6f, b - a, alongX, Plaster, "HauntDrownRoof");
            });
        }

        // A plank ramp from foot (at height y) up to the deck. HauntDrownRamp has its deck rising to Blender +Y, 5 m over 15,
        // its legs 1.2 m below the low end: scaled so the planks meet exactly where the collider's surface does.
        void Ramp(Vector2 foot, Vector2 head, float y)
        {
            var low = new Vector3(foot.x, y, foot.y);
            var high = new Vector3(head.x, Deck, head.y);
            float rise = Deck - y, run = Vector2.Distance(foot, head), scale = rise / 5f;
            float legs = 1.2f * scale, tall = rise + legs;
            Surface("RampDeck", low, high, 8f);
            var look = (high - low);
            look.y = 0f;
            look.Normalize();
            var midpoint = (low + high) * 0.5f;
            ArenaKit.Box(root, "Ramp", W(new Vector3(midpoint.x, y - legs + tall * 0.5f, midpoint.z)), new Vector3(8f, tall, run), Planks,
                Quaternion.LookRotation(look), collider: false, art: "HauntDrownRamp");
            // Solid under its higher half: no driving in under the planks where a car would be caught.
            var under = midpoint + look * (run * 0.25f);
            float topY = midpoint.y - 0.5f;
            Hidden("RampUnder", new Vector3(under.x, (topY + Bed) * 0.5f, under.z),
                Mathf.Abs(look.x) > Mathf.Abs(look.z) ? new Vector3(run * 0.5f, topY - Bed, 8f) : new Vector3(8f, topY - Bed, run * 0.5f));
            float pad = 4f;
            taken.Add(new Area(Mathf.Min(foot.x, head.x) - pad, Mathf.Max(foot.x, head.x) + pad, Mathf.Min(foot.y, head.y) - pad, Mathf.Max(foot.y, head.y) + pad));
        }

        // ---------------------------------------------------------------- the rails

        void Rails()
        {
            // The lake's shore, the canals' mouths left open (the canal rails run on up to it).
            RailRun(true, Lake.z0, -Half, WestCanal.x0);
            RailRun(true, Lake.z0, WestCanal.x1, EastCanal.x0);
            RailRun(true, Lake.z0, EastCanal.x1, Half);

            foreach (float x in new[] { WestCanal.x0, WestCanal.x1 })
                RailRun(false, x, WestCanal.z0, WestCanal.z1, -40f, 76f);
            RailRun(true, WestCanal.z0, WestCanal.x0, WestCanal.x1);
            foreach (float x in new[] { EastCanal.x0, EastCanal.x1 })
                RailRun(false, x, EastCanal.z0, EastCanal.z1, -100f, 20f, 76f);

            foreach (float x in new[] { Pool.x0, Pool.x1 })
                RailRun(false, x, Pool.z0, Pool.z1);
            foreach (float z in new[] { Pool.z0, Pool.z1 })
                RailRun(true, z, Pool.x0, Pool.x1, 0f);

            // The piers' own rails.
            foreach (var (z, x0, x1) in new[] { (-100f, EastCanal.x0, EastCanal.x1), (-40f, WestCanal.x0, WestCanal.x1), (20f, EastCanal.x0, EastCanal.x1),
                         (76f, WestCanal.x0, WestCanal.x1), (76f, EastCanal.x0, EastCanal.x1) })
                foreach (float side in new[] { RailIn, -RailIn })
                    RailRun(true, z + side, x0, x1);
            foreach (var (z0, z1) in new[] { (Pool.z0, Island.z0), (Island.z1, Pool.z1) })
                foreach (float side in new[] { RailIn, -RailIn })
                    RailRun(false, side, z0, z1);

            // Round the island, on its stone.
            float inX = Island.x1 - 0.25f;
            foreach (float x in new[] { inX, -inX })
                RailRun(false, x, Island.z0, Island.z1);
            foreach (float z in new[] { Island.z0 + 0.25f, Island.z1 - 0.25f })
                RailRun(true, z, -Island.x1, Island.x1, 0f);
        }

        /// <summary>
        /// A rail along an axis, with a gap of a pier's width at each of <paramref name="gaps"/>. It breaks wherever it goes
        /// on to a street's top (the fence stands on the top there, in the water elsewhere), and it is the tall one near a lip.
        /// </summary>
        void RailRun(bool alongX, float across, float from, float to, params float[] gaps)
        {
            var cuts = new List<float> { from, to };
            foreach (float gap in gaps)
            {
                cuts.Add(gap - PierHalf);
                cuts.Add(gap + PierHalf);
            }
            foreach (var top in tops)
            {
                float start = alongX ? top.x0 : top.z0, end = alongX ? top.x1 : top.z1;
                float low = alongX ? top.z0 : top.x0, high = alongX ? top.z1 : top.x1;
                if (across < low || across > high) continue;
                cuts.Add(start);
                cuts.Add(end);
            }
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float a = Mathf.Max(cuts[i], from), b = Mathf.Min(cuts[i + 1], to);
                if (b - a < 0.4f) continue;
                float c = (a + b) * 0.5f;
                bool inGap = false;
                foreach (float gap in gaps) inGap |= Mathf.Abs(c - gap) < PierHalf;
                if (inGap) continue;
                bool onTop = OnTop(alongX ? c : across, alongX ? across : c);
                Pieces(a, b, 10f, (pa, pb) => RailPiece(alongX, across, pa, pb, onTop));
            }
        }

        bool OnTop(float x, float z)
        {
            foreach (var top in tops)
                if (top.Holds(x, z, 0.01f)) return true;
            return Island.Holds(x, z);
        }

        void RailPiece(bool alongX, float across, float a, float b, bool onTop)
        {
            float c = (a + b) * 0.5f;
            var spot = alongX ? new Vector2(c, across) : new Vector2(across, c);
            bool tall = false;
            foreach (var lip in lips) tall |= (lip - spot).sqrMagnitude < LipReach * LipReach;

            float height = tall ? RailTallHeight : RailHeight;
            // The runs along X stand 2 cm higher than those along Z: where two meet at a corner their tops don't coincide.
            float foot = (onTop ? Top - 0.01f : -0.35f) + (alongX ? 0.02f : 0f);
            float y = foot + height * 0.5f;
            var go = Along("Rail", alongX ? new Vector3(c, y, across) : new Vector3(across, y, c), 0.5f, height, b - a, alongX, Rusty,
                tall ? "HauntDrownRailTall" : "HauntDrownRail", collider: true);

            // The fence is the look; what stops a car goes from under the water to a wall's height over the street's top.
            float solidTop = tall ? RailTallTop : RailTop, solidFoot = DeepBed - 0.5f;
            var box = go.GetComponent<BoxCollider>();
            box.size = new Vector3(0.8f, (solidTop - solidFoot) / height, 1f);
            box.center = new Vector3(0f, ((solidTop + solidFoot) * 0.5f - y) / height, 0f);
        }

        // ---------------------------------------------------------------- the edge

        void Edge()
        {
            // The old flood wall, 5 m over the water, on the three sides the dam leaves.
            Pieces(-Half, Half, 20f, (a, b) =>
                Along("TownWall", new Vector3((a + b) * 0.5f, 2f, -Half - 0.6f), 1.2f, 6f, b - a, true, OldStone, "HauntDrownWall"));
            foreach (float x in new[] { -Half - 0.6f, Half + 0.6f })
                Pieces(-Half - 1.2f, 128f, 20f, (a, b) =>
                    Along("TownWall", new Vector3(x, 2f, (a + b) * 0.5f), 1.2f, 6f, b - a, false, OldStone, "HauntDrownWall"));
            float solidY = (5f + DeepBed - 0.5f) * 0.5f, solidTall = 5f - DeepBed + 0.5f;
            Hidden("WallS", new Vector3(0f, solidY, -Half - 0.6f), new Vector3(Half * 2f, solidTall, 1.2f));
            Hidden("WallW", new Vector3(-Half - 0.6f, solidY, -6.6f), new Vector3(1.2f, solidTall, 268f + 1.2f));
            Hidden("WallE", new Vector3(Half + 0.6f, solidY, -6.6f), new Vector3(1.2f, solidTall, 268f + 1.2f));

            // The containment shell, invisible, and a ceiling at 25 m over the water.
            const float out0 = Half + 3f;
            Hidden("Shell", new Vector3(0f, 17f, -out0), new Vector3(out0 * 2f + 4f, 50f, 2f));
            Hidden("Shell", new Vector3(0f, 17f, out0), new Vector3(out0 * 2f + 4f, 50f, 2f));
            Hidden("Shell", new Vector3(-out0, 17f, 0f), new Vector3(2f, 50f, out0 * 2f));
            Hidden("Shell", new Vector3(out0, 17f, 0f), new Vector3(2f, 50f, out0 * 2f));
            Hidden("Ceiling", new Vector3(0f, 26f, 0f), new Vector3(out0 * 2f, 2f, out0 * 2f));
        }

        // ---------------------------------------------------------------- the island and the dam

        void Church()
        {
            // The hunters' start: the churchyard's raised stone, in the deep pool, the tower in its middle.
            var cx = 0f;
            var cz = (Island.z0 + Island.z1) * 0.5f;
            Hidden("IslandTop", new Vector3(cx, Top - 3.75f, cz), new Vector3(Island.x1 - Island.x0, 7.5f, Island.z1 - Island.z0));
            ArenaKit.Box(root, "Island", W(new Vector3(cx, Top - 3.45f, cz)), new Vector3(26f, 6.9f, 30f), OldStone, collider: false, art: "HauntDrownQuay");

            // Tower 8 x 8 x 30: -2 .. 28, its door south.
            Hidden("TowerSolid", new Vector3(cx, 11f, cz), new Vector3(8f, 34f, 8f));
            ArenaKit.Box(root, "Tower", W(new Vector3(cx, 13f, cz)), new Vector3(8.06f, 30f, 8.09f), OldStone, collider: false, art: "HauntDrownTower");

            // The bell swings from the beam under the belfry's roof (model z 24, world 22).
            var pivot = new GameObject("BellPivot").transform;
            pivot.SetParent(root, false);
            pivot.position = W(new Vector3(cx, 22f, cz));
            ArenaKit.Box(pivot, "Bell", W(new Vector3(cx, 21f, cz)), new Vector3(1.8f, 2f, 1.71f), Rusty, collider: false, art: "HauntDrownBell");
            bell = pivot;

            // A warm light up there, the only warm one in town: what one steers by across the water.
            towerLight = Point("TowerLight", new Vector3(cx, 19.5f, cz), new Color(1f, 0.78f, 0.42f), 34f, 3.2f);
            lamps.Add((towerLight, 41.5f, 3.2f));
        }

        void Dam()
        {
            // HauntDrownDam's slope (+X in the model) comes out facing south; its modules are 40 m long, gate in each one's middle.
            for (int i = 0; i < 7; i++)
                Along("Dam", new Vector3(-120f + i * 40f, 8f, 134.25f), 12.5f, 18f, 40f, true, new Color(0.45f, 0.45f, 0.44f), "HauntDrownDam");
            Hidden("DamSolid", new Vector3(0f, 5.5f, 134f), new Vector3(Half * 2f + 6f, 23f, 12f));
            foreach (float x in new[] { -40f, 80f }) Spillway(x);
            foreach (float x in new[] { -100f, 0f, 100f }) lamps.Add((Point("DamLamp", new Vector3(x, 19f, 129.5f), Lamp, 26f, 2.4f), x * 0.13f + 7f, 2.4f));

            // The roar of the spillways, as far as the shore.
            var source = new GameObject("SpillwaySound").AddComponent<AudioSource>();
            source.transform.SetParent(root, false);
            source.transform.position = W(new Vector3(-40f, 4f, 126f));
            source.clip = SoundBank.Gust;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 20f;
            source.maxDistance = 130f;
            source.volume = 0.6f;
            source.pitch = 0.7f;
            source.Play();
        }

        // A curtain of water out of a gate, down the dam's slope (the slope's foot is at z 128.5) and into the lake.
        void Spillway(float x)
        {
            var fall = ArenaWeather.Snow(root, W(new Vector3(x, 9f, 130.2f)), new Vector3(5.4f, 1.5f, 0.4f), 140f);
            if (fall)
            {
                var ps = fall.GetComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = 1.4f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
                main.startColor = new Color(0.72f, 0.82f, 0.92f, 0.7f);
                main.gravityModifier = 1f;
                var noise = ps.noise;
                noise.enabled = false;
                var drift = ps.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(0f);
                drift.y = new ParticleSystem.MinMaxCurve(0f);
                drift.z = new ParticleSystem.MinMaxCurve(-1.5f);
                ps.Play();
            }
            var foam = ArenaWeather.Mist(root, W(new Vector3(x, 0.4f, 127f)), new Vector3(7f, 0.2f, 2.2f), 26f);
            if (foam)
            {
                var ps = foam.GetComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = 1.1f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
                main.startColor = new Color(0.65f, 0.75f, 0.85f, 0.3f);
                main.gravityModifier = -0.05f;
                ps.Play();
            }
        }

        // ---------------------------------------------------------------- where everyone goes

        void Spots(List<Vector3> hiderSpots, List<Vector3> hunterSpots, List<Vector3> patrol)
        {
            // Hiders round the edge, every one on a street's top.
            foreach (var (x, z) in new[]
                     {
                         (-116f, -120f), (116f, -120f), (-116f, 60f), (116f, 60f), (0f, -125f), (-116f, -65f), (116f, -50f), (-85f, -100f),
                         (35f, -100f), (103f, 76f), (-103f, 76f), (53f, 55f), (-53f, 55f), (53f, -80f), (-53f, -80f), (116f, -5f),
                     })
            {
                hiderSpots.Add(At(x, z, Top));
                land.Add(At(x, z, Top));
            }
            // The hunters on the island's south side, by the head of the pier.
            foreach (var (x, z) in new[] { (-3f, 6f), (3f, 6f), (-8f, 8f), (8f, 8f) })
                hunterSpots.Add(At(x, z, Top));

            // The hunting bots walk the street crossings and the piers.
            foreach (var (x, z) in new[]
                     {
                         (0f, -100f), (0f, -40f), (0f, 76f), (-53f, -100f), (-53f, -40f), (-53f, 76f), (53f, -100f), (53f, 20f), (53f, 76f),
                         (-116f, -100f), (-116f, -40f), (-116f, 76f), (116f, -100f), (116f, 20f), (116f, 76f), (81f, -100f), (81f, 20f), (81f, 76f),
                         (-81f, -40f), (-81f, 76f), (0f, -8f), (9f, 15f), (0f, 41f),
                     })
            {
                patrol.Add(At(x, z, Top));
                land.Add(At(x, z, Top));
            }
            // The flooded fields, away from the streets, on the same walk.
            foreach (var (x, z) in new[] { (-30f, -120f), (52f, -132f), (-80f, -125f), (-85f, -70f), (25f, 57f), (-20f, 62f), (28f, -28f), (-28f, -28f), (104f, -80f), (-128f, -38f) })
            {
                patrol.Add(At(x, z, Bed));
                taken.Add(new Area(x - 6f, x + 6f, z - 6f, z + 6f));
            }
        }

        void StreetLamps()
        {
            var posts = new[]
            {
                (66f, -95f), (96f, -95f), (66f, 25f), (96f, 25f), (66f, 71.6f), (96f, 71.6f),
                (-66f, -35f), (-96f, -35f), (-66f, 71.6f), (-96f, 71.6f),
                (4.6f, -20f), (-4.6f, 56f),
                (-48.4f, -35f), (-111.6f, -35f), (111.6f, -95f), (111.6f, 25f), (-111.6f, 71.6f), (111.6f, 71.6f),
                (-4.6f, -95f), (48.4f, -95f), (-48.4f, -95f), (48.4f, 71.6f), (-48.4f, 71.6f),
                (-11f, 2.5f), (11f, 27.5f),
            };
            int i = 0;
            foreach (var (x, z) in posts)
            {
                var foot = new Vector3(x, Top, z);
                // The arm's lantern reaches towards +Z, 0.52 m off the box's middle.
                var solid = ArenaKit.Box(root, "LampPost", W(foot + Vector3.up * 2.5f), new Vector3(0.35f, 5f, 0.35f), Rusty);
                solid.GetComponent<Renderer>().enabled = false;
                ArenaKit.Box(root, "LampLook", W(new Vector3(x, Top - 0.6f + 2.8f, z)), new Vector3(1.4f, 5.6f, 1.76f), Rusty, collider: false, art: "HauntDrownLamp");
                lamps.Add((Point("LampLight", new Vector3(x, Top + 3.9f, z + 0.52f), Lamp, 15f, 1.8f), i++ * 3.7f, 1.8f));
                taken.Add(new Area(x - 2f, x + 2f, z - 2f, z + 2f));
            }
        }

        // The town: half-sunk houses over the flooded fields, workshops to hide in, a dead tree, a sign.
        void Town(System.Random random, List<Vector3> hidingPlaces)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            foreach (var area in Deep) taken.Add(new Area(area.x0 - 3f, area.x1 + 3f, area.z0 - 3f, area.z1 + 3f));
            foreach (var spot in land) taken.Add(new Area(spot.x - middle.x - 6f, spot.x - middle.x + 6f, spot.z - middle.z - 6f, spot.z - middle.z + 6f));

            const float reach = Half - 10f;
            const float BuildingRoom = 3.5f; // the blocks between the streets are narrow: room for a car round a building, no more
            int garages = 0, houses = 0;
            var behind = new List<Vector3>();
            var blocks = new List<Area>();
            bool Place(float halfX, float halfZ, float room, out float x, out float z)
            {
                for (int attempt = 0; attempt < 400; attempt++)
                {
                    x = R(-reach, reach);
                    z = R(-reach, 88f);
                    var box = new Area(x - halfX, x + halfX, z - halfZ, z + halfZ);
                    bool free = true;
                    foreach (var other in taken)
                        if (box.Meets(other, room)) { free = false; break; }
                    if (!free) continue;
                    taken.Add(box);
                    return true;
                }
                x = z = 0f;
                return false;
            }

            // Workshops first: their doors open towards the middle of the town (a car hides right inside).
            for (int i = 0; i < 9; i++)
            {
                if (!Place(7f, 7f, BuildingRoom, out float x, out float z)) continue;
                garages++;
                float yaw = Mathf.Abs(x) > Mathf.Abs(z) ? (x > 0f ? -90f : 90f) : (z > 0f ? 180f : 0f);
                Garage(new Vector3(x, 0f, z), yaw);
                hidingPlaces.Add(At(x, z, Bed));
            }

            // Houses, some leaning as the ground under them gave. The side they turn from the middle hides a car.
            for (int i = 0; i < 40; i++)
            {
                bool tall = i % 3 == 2;
                float w = tall ? 8f : 12f, d = tall ? 9f : 10f;
                if (!Place(Mathf.Max(w, d) * 0.5f + 0.5f, Mathf.Max(w, d) * 0.5f + 0.5f, BuildingRoom, out float x, out float z)) continue;
                houses++;
                int turn = random.Next(4);
                bool side = turn % 2 == 1;
                float lean = random.Next(3) == 0 ? R(-4.5f, 4.5f) : 0f, tip = random.Next(3) == 0 ? R(-3f, 3f) : 0f;
                float height = tall ? 11f : 9f;
                float y = -1f + height * 0.5f;
                Hidden("HouseSolid", new Vector3(x, (height - 2f + Bed) * 0.5f, z), side ? new Vector3(d, height - 2f - Bed, w) : new Vector3(w, height - 2f - Bed, d));
                var look = Quaternion.Euler(tip, turn * 90f, lean);
                ArenaKit.Box(root, "House", W(new Vector3(x, y, z)), tall ? new Vector3(8.7f, height, 9.7f) : new Vector3(12.7f, height, 10.7f), Plaster, look,
                    collider: false, art: tall ? "HauntDrownHouseTall" : "HauntDrownHouse");
                blocks.Add(new Area(x - 8f, x + 8f, z - 8f, z + 8f));
                if (i % 3 == 0)
                {
                    var away = new Vector2(x, z).normalized;
                    float off = Mathf.Max(w, d) * 0.5f + 3.2f;
                    behind.Add(At(x + away.x * off, z + away.y * off, Bed));
                }
            }

            // Hiding behind a house: only where no other house or street came after all.
            foreach (var at in behind)
            {
                float x = at.x - middle.x, z = at.z - middle.z;
                bool clear = Mathf.Abs(x) < reach && z < 88f;
                foreach (var top in tops) clear &= !top.Holds(x, z, 4f);
                foreach (var area in Deep) clear &= !area.Holds(x, z, 3f);
                foreach (var other in blocks)
                    clear &= !(x > other.x0 + 2.6f && x < other.x1 - 2.6f && z > other.z0 + 2.6f && z < other.z1 - 2.6f);
                if (clear) hidingPlaces.Add(at);
            }
            Debug.Log($"[CarParty] Sular Altındaki Kasaba: {garages} workshops, {houses} houses, {hidingPlaces.Count} hiding places.");

            // Dead trees and old signs in the water.
            for (int i = 0; i < 18; i++)
            {
                bool tree = i % 3 != 2;
                if (!Place(tree ? 1.5f : 0.8f, tree ? 1.5f : 0.8f, 3f, out float x, out float z)) continue;
                var turn = Quaternion.Euler(0f, R(0f, 360f), 0f);
                if (tree)
                {
                    ArenaKit.Box(root, "Trunk", W(new Vector3(x, 1.5f, z)), new Vector3(0.8f, 3.6f, 0.8f), Rusty).GetComponent<Renderer>().enabled = false;
                    ArenaKit.Box(root, "Snag", W(new Vector3(x, 2.52f, z)), new Vector3(4.16f, 6.04f, 4.15f), Rusty, turn, collider: false, art: "HauntDrownSnag");
                }
                else
                {
                    ArenaKit.Box(root, "SignPole", W(new Vector3(x, 1.2f, z)), new Vector3(0.25f, 3f, 0.25f), Rusty).GetComponent<Renderer>().enabled = false;
                    ArenaKit.Box(root, "Sign", W(new Vector3(x, 1.3f, z)), new Vector3(1.6f, 3.2f, 0.3f), Rusty, turn, collider: false, art: "HauntDrownSign");
                }
            }
        }

        // A workshop: three walls and a roof, open to its +Z. Inside a car hides, at the shallows' floor.
        void Garage(Vector3 at, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            ArenaKit.Box(root, "Garage", W(at + Vector3.up * 1.8f), new Vector3(9.4f, 5.6f, 12.4f), Plaster, q, collider: false, art: "HauntDrownGarage");
            void Part(Vector3 local, Vector3 size)
            {
                var box = ArenaKit.Box(root, "GarageSolid", W(at + q * local), size, Plaster, q);
                box.GetComponent<Renderer>().enabled = false;
            }
            Part(new Vector3(-4.25f, 1.6f, 0f), new Vector3(0.5f, 5.2f, 12f));
            Part(new Vector3(4.25f, 1.6f, 0f), new Vector3(0.5f, 5.2f, 12f));
            Part(new Vector3(0f, 1.6f, -5.75f), new Vector3(8f, 5.2f, 0.5f));
            Part(new Vector3(0f, 4.3f, 0f), new Vector3(9.4f, 0.4f, 12.4f));
        }

        // Empty rowing boats, adrift on the deep water behind the rails: looks only, nothing can reach them.
        void Boats()
        {
            foreach (var (x, z, yaw) in new[] { (-22f, 34f, 40f), (24f, -4f, 200f), (81f, -50f, 8f), (-81f, 22f, 170f), (-60f, 110f, 80f), (32f, 106f, 300f), (108f, 113f, 130f) })
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                var rest = W(new Vector3(x, 0.32f, z));
                var boat = ArenaKit.Box(root, "Boat", rest, new Vector3(2.4f, 1.4f, 6f), Planks, turn, collider: false, art: "HauntDrownBoat");
                boats.Add((boat.transform, rest, turn, boats.Count * 1.7f));
            }
        }

        // ---------------------------------------------------------------- the water

        Vector3[] waterAt, waterNormals;
        Mesh waterMesh;
        float nextRipple;

        // One tessellated mesh, shallow and deep each their own material, at y = 0 (5 cm and more under every lip, and every
        // bank and wall goes on down through it). Its normals are stirred now and then: the moon runs on it.
        void Water()
        {
            const float pitch = 7f;
            var verts = new List<Vector3>();
            var shallow = new List<int>();
            var deep = new List<int>();
            var xs = new[] { -Half, -92f, -70f, -36f, 36f, 70f, 92f, Half };
            var zs = new[] { -Half, -50f, -16f, 52f, 92f, 128f };
            for (int i = 0; i + 1 < xs.Length; i++)
            for (int j = 0; j + 1 < zs.Length; j++)
            {
                float x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / pitch)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / pitch));
                var triangles = IsDeep((x0 + x1) * 0.5f, (z0 + z1) * 0.5f) ? deep : shallow;
                int first = verts.Count;
                for (int a = 0; a <= nx; a++)
                for (int b = 0; b <= nz; b++)
                    verts.Add(W(new Vector3(Mathf.Lerp(x0, x1, a / (float)nx), 0f, Mathf.Lerp(z0, z1, b / (float)nz))));
                for (int a = 0; a < nx; a++)
                for (int b = 0; b < nz; b++)
                {
                    int p = first + a * (nz + 1) + b, q = p + nz + 1;
                    triangles.Add(p); triangles.Add(p + 1); triangles.Add(q);
                    triangles.Add(q); triangles.Add(p + 1); triangles.Add(q + 1);
                }
            }
            waterAt = verts.ToArray();
            waterNormals = new Vector3[waterAt.Length];
            waterMesh = new Mesh { name = "DrownWater", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            waterMesh.MarkDynamic();
            waterMesh.vertices = waterAt;
            waterMesh.subMeshCount = 2;
            waterMesh.SetTriangles(shallow, 0);
            waterMesh.SetTriangles(deep, 1);
            StirWater(0f);
            waterMesh.RecalculateBounds();
            owned.Add(waterMesh);

            var go = new GameObject("Water");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                WaterMaterial(new Color(0.075f, 0.14f, 0.16f), 0.86f),
                WaterMaterial(new Color(0.012f, 0.034f, 0.055f), 0.93f),
            };
            renderer.receiveShadows = true;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Material WaterMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "DrownWater" };
            ArenaKit.SetColor(material, color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0.15f);
            owned.Add(material);
            return material;
        }

        void StirWater(float t)
        {
            if (waterMesh == null) return;
            for (int i = 0; i < waterAt.Length; i++)
            {
                Vector3 p = waterAt[i];
                float nx = Mathf.Sin(p.x * 0.53f + p.z * 0.21f + t * 0.8f) * 0.05f + Mathf.Sin(p.x * 1.31f - t * 1.1f) * 0.02f;
                float nz = Mathf.Sin(p.z * 0.61f - p.x * 0.17f + t * 0.65f) * 0.05f + Mathf.Sin(p.z * 1.17f + t * 0.9f) * 0.02f;
                waterNormals[i] = new Vector3(nx, 1f, nz).normalized;
            }
            waterMesh.normals = waterNormals;
        }

        // ---------------------------------------------------------------- light and air

        void Air()
        {
            // The moon (behind the viewer looking at the dam): no brighter than a moon, lying on the water.
            var go = new GameObject("Moon");
            go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.Euler(34f, -35f, 0f);
            moon = go.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.73f, 1f);
            moon.intensity = 0.42f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;
            moon.renderMode = LightRenderMode.ForcePixel;
            moon.enabled = false; // only inside the mode's night: SetNight must not take it for the sun

            // Mist lying on the water.
            var mist = ArenaWeather.Mist(root, W(new Vector3(0f, 1.8f, -5f)), new Vector3(Half * 2f, 2.4f, 260f), 10f);
            if (mist)
            {
                var ps = mist.GetComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = 15f;
                main.startSize = new ParticleSystem.MinMaxCurve(9f, 17f);
                main.startColor = new Color(0.62f, 0.72f, 0.8f, 0.055f);
                main.gravityModifier = 0f;
                ps.Play();
            }
        }

        bool NightHere()
        {
            var gm = GameManager.Instance;
            var cam = Camera.main;
            if (!gm || !gm.IsSpawned || gm.Mode is not NightHuntMode || !cam) return false;
            if (gm.State is not (GameState.Countdown or GameState.Playing or GameState.RoundEnd)) return false;
            Vector3 d = cam.transform.position - middle;
            return Mathf.Abs(d.x) < 200f && Mathf.Abs(d.z) < 200f && d.y > -60f && d.y < 120f;
        }

        // After the mode's Update (which sets the night only as it changes, and puts everything back as it ends).
        void LateUpdate()
        {
            bool on = NightHere();
            if (moon && moon.enabled != on) moon.enabled = on;
            if (!on) return;
            bool hunter = NightHuntMode.IsHunter(NetworkPlayer.Local);
            RenderSettings.fogColor = hunter ? new Color(0.17f, 0.1f, 0.12f) : new Color(0.16f, 0.2f, 0.25f);
            RenderSettings.fogDensity = hunter ? 0.0155f : 0.0175f;
            RenderSettings.ambientLight = hunter ? new Color(0.12f, 0.06f, 0.065f) : new Color(0.085f, 0.105f, 0.135f);
            var cam = Camera.main;
            if (cam) cam.backgroundColor = RenderSettings.fogColor;
        }

        // ---------------------------------------------------------------- the water and the cars

        sealed class Wader
        {
            public Vector3 last;
            public bool seen, wet, plunged;
            public float nextSpray, nextSound, soakedAt = -1f;
        }

        readonly Dictionary<NetworkPlayer, Wader> waders = new();
        readonly List<(Transform ring, Material material, float born, float size)> ripples = new();
        ParticleSystem spray;
        static readonly RaycastHit[] Under = new RaycastHit[8];

        void Spray()
        {
            var go = ArenaWeather.Snow(root, middle, Vector3.one, 0f);
            if (!go) return;
            spray = go.GetComponent<ParticleSystem>();
            spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = spray.main;
            main.prewarm = false;
            main.startLifetime = 0.8f;
            main.gravityModifier = 1.1f;
            var noise = spray.noise;
            noise.enabled = false;
            var emission = spray.emission;
            emission.rateOverTime = 0f;
            spray.Play();
        }

        void Update()
        {
            float t = Time.time;
            AnimateTown(t);
            if (waterMesh != null && t >= nextRipple)
            {
                nextRipple = t + 0.12f;
                StirWater(t);
            }
            var gm = GameManager.Instance;
            bool ours = gm && gm.IsSpawned && gm.Mode is NightHuntMode;
            if (ours)
                foreach (var p in NetworkPlayer.All)
                    if (p && p.IsInWorld && p.Car) Wade(p, gm.IsServer, t);
            FadeRipples(t);
        }

        void AnimateTown(float t)
        {
            foreach (var (body, rest, turn, phase) in boats)
            {
                if (!body) continue;
                body.position = rest + Vector3.up * (Mathf.Sin(t * 0.9f + phase) * 0.07f);
                body.rotation = turn * Quaternion.Euler(Mathf.Sin(t * 0.7f + phase) * 2.6f, Mathf.Sin(t * 0.13f + phase) * 12f, Mathf.Sin(t * 1.05f + phase) * 3.4f);
            }
            if (bell) bell.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.85f) * (12f + Mathf.Sin(t * 0.11f) * 7f), 0f, 0f);
            foreach (var (light, seed, level) in lamps)
            {
                if (!light) continue;
                float n = Mathf.PerlinNoise(t * 3.1f, seed);
                bool dead = Mathf.PerlinNoise(t * 0.7f, seed + 11f) < 0.2f;
                light.intensity = dead ? level * 0.05f : level * Mathf.Lerp(0.45f, 1.1f, n);
            }
        }

        void Wade(NetworkPlayer p, bool host, float t)
        {
            if (!waders.TryGetValue(p, out var w)) waders[p] = w = new Wader();
            Vector3 position = p.transform.position;
            Vector3 flat = position - w.last;
            flat.y = 0f;
            float dt = Mathf.Max(Time.deltaTime, 1e-3f);
            float speed = w.seen ? Mathf.Min(flat.magnitude / dt, 60f) : 0f;
            w.seen = true;
            w.last = position;

            bool inside = Mathf.Abs(position.x - middle.x) < Half + 3f && Mathf.Abs(position.z - middle.z) < Half + 3f;
            if (!inside) return;
            float ground = GroundUnder(position);
            float height = position.y - middle.y;
            bool wet = ground < 0.05f && position.y - (middle.y + ground) < 2f;
            bool deep = height < SoakY;

            if (wet && !w.wet && speed > 4f) Splash(position, speed, t, w, 1f);
            w.wet = wet;
            if (deep && !w.plunged)
            {
                w.plunged = true;
                Splash(new Vector3(position.x, middle.y, position.z), 22f, t, w, 1.6f);
            }
            else if (!deep) w.plunged = false;

            if (wet && speed > 2.5f && t >= w.nextSpray)
            {
                w.nextSpray = t + 0.05f;
                Throw(position, flat / Mathf.Max(flat.magnitude, 1e-3f), speed);
                if (speed > 7f && t >= w.nextSound)
                {
                    w.nextSound = t + 0.55f;
                    SoundBank.PlayAt(SoundBank.Splat, position, Mathf.Lerp(0.08f, 0.22f, speed / 28f));
                }
            }

            // The water takes the speed: wherever the car is simulated, sideways only (a jump keeps its fall).
            if (wet && !deep && p.IsOwner && p.Car.GroundedWheelCount > 0)
            {
                Vector3 v = p.Car.Velocity;
                v.y = 0f;
                if (v.sqrMagnitude > 81f)
                    p.Car.ApplyKnock(-v * (1f - Mathf.Exp(-0.5f * dt)), 0f);
            }

            if (host) Soak(p, w, deep, t);
        }

        // Host: a car in the deep goes back on the nearest street, a moment after it went in.
        void Soak(NetworkPlayer p, Wader w, bool deep, float t)
        {
            if (!deep)
            {
                w.soakedAt = -1f;
                return;
            }
            if (w.soakedAt < 0f)
            {
                w.soakedAt = t;
                return;
            }
            if (t - w.soakedAt < 0.7f || p.TeleportPending) return;
            w.soakedAt = -1f;
            if (land.Count == 0) return;
            Vector3 from = p.transform.position, best = land[0];
            float nearest = float.MaxValue;
            foreach (var spot in land)
            {
                float d = (spot - from).sqrMagnitude;
                if (d >= nearest) continue;
                nearest = d;
                best = spot;
            }
            p.Teleport(best + Vector3.up * 0.6f, ArenaKit.Flat(middle - best));
        }

        // The height of the ground under a car, not its own hull: relative to the water's top.
        float GroundUnder(Vector3 position)
        {
            int n = Physics.RaycastNonAlloc(position + Vector3.up * 2f, Vector3.down, Under, 12f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (Under[i].collider.attachedRigidbody) continue;
                best = Mathf.Max(best, Under[i].point.y);
            }
            return best == float.MinValue ? 99f : best - middle.y;
        }

        void Splash(Vector3 position, float speed, float t, Wader w, float size)
        {
            SoundBank.PlayAt(SoundBank.Splat, position, Mathf.Lerp(0.3f, 0.75f, speed / 26f) * Mathf.Min(size, 1.2f));
            w.nextSound = t + 0.4f;
            if (spray)
            {
                int count = Mathf.RoundToInt(10f * size);
                for (int i = 0; i < count; i++)
                {
                    float a = i / (float)count * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Emit(position + dir * 0.9f, dir * Random.Range(1.5f, 3.6f) * size + Vector3.up * Random.Range(2.6f, 5.2f), Random.Range(0.35f, 0.75f) * size);
                }
            }
            Ripple(position, 7f * size);
        }

        // A fan off the back wheels on both sides, and a ring on the water now and then.
        void Throw(Vector3 position, Vector3 heading, float speed)
        {
            var side = new Vector3(heading.z, 0f, -heading.x);
            float k = Mathf.Clamp01(speed / 22f);
            if (spray)
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 from = new Vector3(position.x, middle.y + 0.08f, position.z) + side * s * 0.9f - heading * 1.1f;
                    Vector3 up = Vector3.up * Random.Range(1.2f, 2.4f + k * 2.2f);
                    Vector3 out0 = side * s * Random.Range(0.6f, 2.2f) - heading * Random.Range(0f, 1.6f);
                    Emit(from, up + out0, Random.Range(0.18f, 0.32f + k * 0.28f));
                }
            if (Random.value < 0.12f) Ripple(position, Mathf.Lerp(3f, 6f, k));
        }

        void Emit(Vector3 where, Vector3 velocity, float size)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = where,
                velocity = velocity,
                startSize = size,
                startLifetime = Random.Range(0.45f, 0.85f),
                startColor = new Color(0.72f, 0.84f, 0.92f, 0.62f),
                applyShapeToPosition = false,
            };
            spray.Emit(e, 1);
        }

        // A ring opening on the water, a few cm over it, no depth written, like the mode's noise rings.
        void Ripple(Vector3 position, float size)
        {
            if (ripples.Count >= 18) return;
            var material = ArenaKit.Fade(new Color(0.65f, 0.8f, 0.9f, 0.28f));
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Ripple";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(position.x, middle.y + 0.05f, position.z);
            go.transform.localScale = new Vector3(0.5f, 0.005f, 0.5f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ripples.Add((go.transform, material, Time.time, size));
        }

        void FadeRipples(float t)
        {
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var (ring, material, born, full) = ripples[i];
                float age = (t - born) / 1.25f;
                if (!ring || age >= 1f)
                {
                    if (ring)
                    {
                        Destroy(ring.gameObject);
                    }
                    if (material) Destroy(material);
                    ripples.RemoveAt(i);
                    continue;
                }
                float size = Mathf.Lerp(0.5f, full, Mathf.Clamp01(age));
                ring.localScale = new Vector3(size, 0.005f, size);
                ArenaKit.SetColor(material, new Color(0.65f, 0.8f, 0.9f, (1f - Mathf.Clamp01(age)) * 0.28f));
            }
        }

        void OnDestroy()
        {
            foreach (var (_, material, _, _) in ripples)
                if (material) Destroy(material);
            ripples.Clear();
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
        }

        // ---------------------------------------------------------------- shapes

        /// <summary>Local (from the middle) to world.</summary>
        Vector3 W(Vector3 local) => middle + local;

        // A collider with nothing to see.
        void Hidden(string name, Vector3 local, Vector3 size)
        {
            ArenaKit.Box(root, name, W(local), size, Color.gray).GetComponent<Renderer>().enabled = false;
        }

        // An invisible sloped surface from a to b (local), its top face on that line, this wide across.
        void Surface(string name, Vector3 a, Vector3 b, float width)
        {
            Vector3 along = b - a;
            var turn = Quaternion.LookRotation(along.normalized, Vector3.up);
            const float thick = 0.4f;
            Vector3 mid = (a + b) * 0.5f - turn * Vector3.up * (thick * 0.5f);
            ArenaKit.Box(root, name, W(mid), new Vector3(width, thick, along.magnitude), Color.gray, turn).GetComponent<Renderer>().enabled = false;
        }

        // A long piece lying along X or Z (the models' length is their +Z, a quarter turn takes it to +X).
        GameObject Along(string name, Vector3 local, float width, float height, float length, bool alongX, Color color, string key, bool collider = false)
        {
            return ArenaKit.Box(root, name, W(local), new Vector3(width, height, length), color,
                alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity, collider, key);
        }

        Light Point(string name, Vector3 local, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = W(local);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }
    }
}
