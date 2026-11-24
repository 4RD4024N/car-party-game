using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The derby's <b>Gladyatör Kolezyumu</b>, built in code on every machine alike: a Roman colosseum at bright midday.
    /// An ellipse of sand inside a 3.5 m podium wall, a low <b>spina</b> down the long axis (four 10 m runs with three
    /// gaps: 20 m in the middle where the kit falls, 9 m either side, statues and obelisks on top), four hypogeum
    /// <b>lifts</b> in the sand that stand up as ramps (<see cref="DerbyColosseumRig"/>). Two of them send a car over
    /// the spina, two along the lanes. Round about: stone tiers, a crowd whose wave runs round the bowl, the emperor's
    /// box on the +z side, the triumphal gates at both ends, the outer arcade and the velarium over all of it.
    /// </summary>
    public partial class DerbyMode
    {
        /// <summary>This map's number in the mode's list (it takes the old harbour's place).</summary>
        const int ColosseumArena = 2;
        /// <summary>The screen name, for the mode's name list.</summary>
        const string ColosseumArenaName = "Gladyatör Kolezyumu";

        const float ColosseumWallHeight = 3.5f;
        const float ColosseumWallThick = 1.4f;
        const float ColosseumSpinaHeight = 1.4f, ColosseumSpinaWidth = 2.6f;
        const int ColosseumWallPieces = 28;   // about 10 m each
        const int ColosseumRingPieces = 24;   // even: the neighbours alternate their height (no two tops in one plane)

        // The four solid runs of the spina (x of their middles; 10 m long, on z = 0), and the way through: the middles of
        // the gaps and the passes past the ends.
        static readonly float[] ColosseumRuns = { -34f, -15f, 15f, 34f };
        static readonly float[] ColosseumWays = { -44.5f, -24.5f, 0f, 24.5f, 44.5f };
        const float ColosseumRunHalf = 5f;

        // The lifts: where, and the way the lip faces (where a car is thrown). 0 and 2 go over the spina's inner runs, 1 and
        // 3 along the lanes. Clear of every spawn (GetSpawnPose's oval at 0.78) and every kit spot.
        static readonly (Vector2 at, Vector2 lip)[] ColosseumLifts =
        {
            (new Vector2(15f, 14f), new Vector2(0f, -1f)),
            (new Vector2(-20f, 14f), new Vector2(1f, 0f)),
            (new Vector2(-15f, -14f), new Vector2(0f, 1f)),
            (new Vector2(20f, -14f), new Vector2(-1f, 0f)),
        };

        static readonly Color ColosseumSand = new(0.9f, 0.83f, 0.66f);
        static readonly Color ColosseumStone = new(0.85f, 0.82f, 0.75f);

        // A chord of an ellipse (half axes a, b) in a ring of equal arcs, in the plan round the centre: its middle, the way
        // inward and its length.
        readonly struct ColosseumChord
        {
            public readonly Vector3 From, To, Middle, Inward;
            public readonly float Length;

            public ColosseumChord(Vector3 from, Vector3 to)
            {
                From = from;
                To = to;
                Middle = (from + to) * 0.5f;
                Length = Vector3.Distance(from, to);
                Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized);
                Inward = Vector3.Dot(side, -Middle) >= 0f ? side : -side;
            }
        }

        // The ellipse cut into pieces of equal arc, starting at +x (so a joint lies on each axis when pieces is a multiple
        // of four).
        static List<ColosseumChord> ColosseumRing(float a, float b, int pieces)
        {
            const int fine = 720;
            var arc = new float[fine + 1];
            Vector3 On(float angle) => new(Mathf.Cos(angle) * a, 0f, Mathf.Sin(angle) * b);
            for (int i = 1; i <= fine; i++)
                arc[i] = arc[i - 1] + Vector3.Distance(On((i - 1) * Mathf.PI * 2f / fine), On(i * Mathf.PI * 2f / fine));
            var points = new List<Vector3>(pieces);
            int at = 0;
            for (int k = 0; k < pieces; k++)
            {
                float want = arc[fine] * k / pieces;
                while (at < fine && arc[at + 1] < want) at++;
                float within = Mathf.InverseLerp(arc[at], arc[at + 1], want);
                points.Add(On((at + within) * Mathf.PI * 2f / fine));
            }
            var chords = new List<ColosseumChord>(pieces);
            for (int k = 0; k < pieces; k++) chords.Add(new ColosseumChord(points[k], points[(k + 1) % pieces]));
            return chords;
        }

        static float YawOf(Vector3 facing) => Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

        /// <summary>The whole map (every machine), in place of <see cref="BuildBowl"/>.</summary>
        void BuildColosseum()
        {
            root = ArenaKit.Root("DerbyColosseum");
            var rig = root.gameObject.AddComponent<DerbyColosseumRig>();
            rig.Begin(this, ArenaKit.Glow(new Color(1f, 0.42f, 0.1f, 0.9f), 3.5f));

            // The sand, whose collider is the floor (top at the centre's height), and the ground the outside stands on.
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(radius.x * 2f + 30f, 1f, radius.y * 2f + 30f), ColosseumSand,
                art: "DerbyColosseumFloor");
            ArenaKit.Box(root, "Ground", center + Vector3.down * 0.56f, new Vector3(radius.x * 2f + 340f, 1f, radius.y * 2f + 340f), new Color(0.72f, 0.66f, 0.5f),
                collider: false);

            float wallA = radius.x * 1.04f, wallB = radius.y * 1.04f;
            ColosseumWalls(wallA, wallB);
            ColosseumSpina();
            ColosseumCover();
            ColosseumLiftsBuild(rig);
            ColosseumStands(rig, wallA, wallB);

            // The shared daylight (docs/MapRevision/ART_BIBLE.md §1) instead of a 1.85 midday that burnt the sand white;
            // the horizon leaning a little to the travertine.
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<CarParty.Fx.DriftAtmosphere>().Within(500f).ClearToSky().UsePreset(CarParty.Fx.MapLookPreset.Day,
                new CarParty.Fx.MapLookTweak { Tint = new Color(0.9f, 0.82f, 0.66f), TintAmount = 0.08f });
        }

        // The podium wall, 3.5 m all the way round since the lifts throw cars; a pier on each joint; the unseen cage above it
        // up to the lid and, outside all that, a last box of shell.
        void ColosseumWalls(float a, float b)
        {
            var chords = ColosseumRing(a, b, ColosseumWallPieces);
            for (int i = 0; i < chords.Count; i++)
            {
                var chord = chords[i];
                var turn = Quaternion.LookRotation(chord.Inward);
                Vector3 mid = center + chord.Middle;
                // Exact lengths: the chords meet on the wall's centre line, each at its own angle to the next.
                ArenaKit.Box(root, "ColosseumWall", mid + Vector3.up * ColosseumWallHeight * 0.5f,
                    new Vector3(chord.Length, ColosseumWallHeight, ColosseumWallThick), ColosseumStone, turn, art: "DerbyColosseumWall");
                Invisible("ColosseumWallAbove", mid + Vector3.up * (ColosseumWallHeight + (CageHeight - ColosseumWallHeight) * 0.5f),
                    new Vector3(ColosseumWallThick, CageHeight - ColosseumWallHeight, chord.Length + 0.4f),
                    Quaternion.LookRotation(chord.To - chord.From));
                Vector3 facing = chord.Inward + chords[(i + chords.Count - 1) % chords.Count].Inward;
                Prop("ColosseumPier", center + chord.From + Vector3.down * 0.01f, new Vector3(1.7f, 5.4f, 1.7f), ColosseumStone, YawOf(facing), "DerbyColosseumPier");
            }
            Invisible("ColosseumLid", center + Vector3.up * (CageHeight + 1f), new Vector3(a * 2f + 6f, 2f, b * 2f + 6f), Quaternion.identity);
            const float shellHeight = 30f;
            float sx = a + 5f, sz = b + 5f;
            Vector3 up = Vector3.up * (shellHeight * 0.5f - 1f);
            Invisible("ColosseumShell", center + up + Vector3.right * sx, new Vector3(2f, shellHeight, sz * 2f + 2f), Quaternion.identity);
            Invisible("ColosseumShell", center + up + Vector3.left * sx, new Vector3(2f, shellHeight, sz * 2f + 2f), Quaternion.identity);
            Invisible("ColosseumShell", center + up + Vector3.forward * sz, new Vector3(sx * 2f + 2f, shellHeight, 2f), Quaternion.identity);
            Invisible("ColosseumShell", center + up + Vector3.back * sz, new Vector3(sx * 2f + 2f, shellHeight, 2f), Quaternion.identity);
        }

        // The spina: four runs, with a statue at each end and an obelisk on the two outer runs. The inner runs keep their
        // middle clear: that is where the lifts on the other side throw a car over.
        void ColosseumSpina()
        {
            Color stone = ColosseumStone;
            foreach (float x in ColosseumRuns)
                ArenaKit.Box(root, "ColosseumSpina", center + new Vector3(x, ColosseumSpinaHeight * 0.5f, 0f),
                    new Vector3(ColosseumRunHalf * 2f, ColosseumSpinaHeight, ColosseumSpinaWidth), stone, art: "DerbyColosseumSpina");
            float top = ColosseumSpinaHeight - 0.01f;
            float[] statues = { -37.5f, -30.5f, -18.5f, -11.5f, 11.5f, 18.5f, 30.5f, 37.5f };
            for (int i = 0; i < statues.Length; i++)
            {
                // Each looks out over a lane, by turns.
                float yaw = i % 2 == 0 ? 0f : 180f;
                Vector3 at = center + new Vector3(statues[i], top, 0f);
                Prop("ColosseumStatue", at, new Vector3(2.2f, 5.6f, 2f), Color.white, yaw, "DerbyColosseumStatue");
                Invisible("ColosseumStatueBody", at + Vector3.up * 2.6f, new Vector3(1.4f, 5.2f, 1.4f), Quaternion.identity);
            }
            foreach (float x in new[] { -34f, 34f })
            {
                Vector3 at = center + new Vector3(x, top, 0f);
                Prop("ColosseumObelisk", at, new Vector3(1.8f, 9f, 1.8f), new Color(0.7f, 0.4f, 0.3f), 0f, "DerbyColosseumObelisk");
                Invisible("ColosseumObeliskBody", at + Vector3.up * 4.5f, new Vector3(1.5f, 9f, 1.5f), Quaternion.identity);
            }
        }

        // Low cover, off the lifts' run-ups and landings and off the lines from the spawns to the middle: broken columns
        // and two smashed chariots.
        void ColosseumCover()
        {
            foreach (var (x, z) in new[] { (36f, 14f), (-36f, -14f), (-26f, 10f), (26f, -10f) })
                ArenaKit.Box(root, "ColosseumDrum", center + new Vector3(x, 0.79f, z), new Vector3(2.2f, 1.6f, 2.2f), ColosseumStone, art: "DerbyColosseumDrum");
            foreach (var (x, z, yaw) in new[] { (-13f, 20f, 72f), (13f, -20f, 250f) })
                ArenaKit.Box(root, "ColosseumChariot", center + new Vector3(x, 0.89f, z), new Vector3(2.4f, 1.8f, 3.6f), new Color(0.6f, 0.2f, 0.15f),
                    Quaternion.Euler(0f, yaw, 0f), art: "DerbyColosseumChariot");
        }

        // A lift: a rim in the sand with its lamps, the wedge to look at (squashed flat at rest) and, hinged at the wedge's
        // low edge, a solid box whose top is the deck and that reaches well below the sand, so nothing gets under it.
        void ColosseumLiftsBuild(DerbyColosseumRig rig)
        {
            const float deck = 5.85f;    // a little short of the 6 m: its end leans out as it tilts, and that lands on the lip
            const float depth = 2.5f;
            const float hatchTop = 0.07f;
            for (int i = 0; i < ColosseumLifts.Length; i++)
            {
                var (at, lip) = ColosseumLifts[i];
                Vector3 mid = center + new Vector3(at.x, 0f, at.y);
                Vector3 forward = new(lip.x, 0f, lip.y);
                var flat = Quaternion.LookRotation(forward);
                float half = DerbyColosseumRig.Run * 0.5f;

                Prop("ColosseumHatch", mid + Vector3.down * 0.01f, new Vector3(6.7f, 0.08f, 6.7f), new Color(0.54f, 0.51f, 0.44f), YawOf(forward), "DerbyColosseumHatch");
                var lamps = new List<Renderer>();
                foreach (var (x, z) in new[] { (0f, 3.185f), (0f, -3.185f), (3.185f, 0f), (-3.185f, 0f) })
                {
                    bool across = z != 0f;
                    var lamp = ArenaKit.Box(root, "ColosseumLiftLamp", mid + new Vector3(x, hatchTop + 0.015f, z),
                        new Vector3(across ? 5.4f : 0.18f, 0.02f, across ? 0.18f : 5.4f), Color.white, collider: false);
                    var look = lamp.GetComponent<Renderer>();
                    look.sharedMaterial = rig.LampMaterial;
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lamps.Add(look);
                }

                var wedge = ArenaKit.Box(root, "ColosseumLift", mid + Vector3.up * 0.03f, new Vector3(DerbyColosseumRig.Run, 0.02f, DerbyColosseumRig.Run),
                    new Color(0.5f, 0.4f, 0.22f), flat, collider: false, art: "DerbyColosseumLift");

                var hinge = new GameObject("ColosseumLiftBody");
                hinge.transform.SetParent(root, false);
                // The deck's top lies a centimetre under the sand when it is flat: nothing to bump over.
                hinge.transform.SetPositionAndRotation(mid - forward * half + Vector3.down * 0.01f, flat);
                var box = hinge.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, -depth * 0.5f, deck * 0.5f);
                box.size = new Vector3(DerbyColosseumRig.Run, depth, deck);
                hinge.AddComponent<CameraPassThrough>();
                var body = hinge.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                rig.AddLift(i, body, flat, wedge.transform, new Vector3(mid.x, center.y, mid.z), lamps.ToArray());
            }
        }

        // Everything behind the wall (looks only, no colliders): tiers, crowd, outer arcade, sails, the emperor's box, the
        // gates, banners, the cypresses on the hills beyond.
        void ColosseumStands(DerbyColosseumRig rig, float wallA, float wallB)
        {
            const float rowDepth = 16f / 6f;
            const float rowRise = 1.6f, firstRow = 4.2f;

            // The tiers: their front stands just behind the wall.
            const float tierOffset = 9.5f;
            var tiers = ColosseumRing(wallA + tierOffset, wallB + tierOffset, ColosseumRingPieces);
            for (int i = 0; i < tiers.Count; i++)
            {
                var chord = tiers[i];
                // The emperor's box takes the place of the two pieces in front of it.
                if (chord.Middle.z > 0f && Mathf.Abs(chord.Middle.x) < 15f) continue;
                float lift = i % 2 == 0 ? 0f : 0.03f;
                float width = chord.Length * 1.14f;
                float yaw = YawOf(chord.Inward);
                Vector3 mid = center + chord.Middle + Vector3.up * lift;
                Prop("ColosseumStand", mid, new Vector3(width, 13.6f, 16f), ColosseumStone, yaw, "DerbyColosseumStand");
                // The wave's phase runs with the angle round the bowl.
                float round = Mathf.Atan2(chord.Middle.z, chord.Middle.x);
                for (int row = 0; row < 5; row++)
                {
                    float inward = 8f - (row + 0.5f) * rowDepth - (row == 0 ? 0.3f : 0f);
                    Vector3 at = mid + chord.Inward * inward + Vector3.up * (firstRow + row * rowRise - 0.45f);
                    Vector3 plan = at - center;
                    if (Mathf.Abs(plan.x) > 52f && Mathf.Abs(plan.z) < 10f) continue; // inside a gate
                    var cards = Prop("ColosseumCrowd", at, new Vector3(width * 0.97f, 2f, 0.3f), Color.white, yaw, "DerbyColosseumCrowd");
                    if (cards.activeSelf) rig.AddCrowd(cards.transform, round * 3f + row * 0.35f);
                }
            }

            // The outer arcade and, on every other piece, a sail reaching in from its top; on the others a long banner.
            const float rimOffset = 18.9f;
            var rims = ColosseumRing(wallA + rimOffset, wallB + rimOffset, ColosseumRingPieces);
            for (int i = 0; i < rims.Count; i++)
            {
                var chord = rims[i];
                float yaw = YawOf(chord.Inward);
                float lift = i % 2 == 0 ? 0f : 0.03f;
                // Past the sand's edge the rim stands on the plain, whose top lies 6 cm lower: its foot goes into that.
                Vector3 mid = center + chord.Middle + Vector3.up * (lift - 0.08f);
                Prop("ColosseumRim", mid, new Vector3(chord.Length * 1.09f, 22f, 3f), ColosseumStone, yaw, "DerbyColosseumRim");
                if (i % 2 == 0)
                    Prop("ColosseumAwning", mid + chord.Inward * 5f + Vector3.up * 21.6f, new Vector3(chord.Length * 1.05f, 3.5f, 10f), new Color(0.65f, 0.17f, 0.13f), yaw, "DerbyColosseumAwning");
                else
                    ColosseumBanner(rig, center + chord.Middle + chord.Inward * 2f + Vector3.up * 21.4f, chord.Inward, "DerbyColosseumBannerPurple", i * 1.3f);
            }

            // Banners on masts behind the wall, every other joint but before the emperor and the gates.
            var joints = ColosseumRing(wallA + 1.6f, wallB + 1.6f, ColosseumWallPieces);
            for (int i = 0; i < joints.Count; i += 2)
            {
                var chord = joints[i];
                Vector3 p = chord.From;
                if ((p.z > 0f && Mathf.Abs(p.x) < 20f) || Mathf.Abs(p.x) > 49f) continue;
                Vector3 top = center + p + Vector3.up * 11f;
                ArenaKit.Cylinder(root, "ColosseumMast", center + p + Vector3.up * 5.5f, 0.2f, 11f, new Color(0.45f, 0.3f, 0.16f));
                ColosseumBanner(rig, top + Vector3.down * 0.1f, chord.Inward, "DerbyColosseumBanner", i * 0.9f);
            }

            // The emperor's box in the middle of the +z side, its front just behind the wall's back; the gates on the ends.
            Prop("ColosseumEmperor", center + new Vector3(0f, 0f, wallB + 0.94f + 5f), new Vector3(36f, 17f, 10f), ColosseumStone, 180f, "DerbyColosseumEmperor");
            foreach (float s in new[] { -1f, 1f })
                Prop("ColosseumGate", center + new Vector3(s * (wallA + 1.2f + 5f), 0f, 0f), new Vector3(20f, 15f, 10f), ColosseumStone, s > 0f ? -90f : 90f, "DerbyColosseumGate");

            // Cypresses far beyond the rim, on the plain.
            var random = new System.Random(50);
            for (int i = 0; i < 36; i++)
            {
                float a = i / 36f * Mathf.PI * 2f + (float)random.NextDouble() * 0.12f;
                float far = 26f + (float)random.NextDouble() * 34f;
                float k = 0.8f + (float)random.NextDouble() * 0.5f;
                Vector3 p = new(Mathf.Cos(a) * (wallA + rimOffset + far), -0.08f, Mathf.Sin(a) * (wallB + rimOffset + far));
                Prop("ColosseumCypress", center + p, new Vector3(4f, 14f, 4f) * k, new Color(0.2f, 0.32f, 0.17f), a * 40f, "DerbyColosseumCypress");
            }
        }

        // A banner hanging from a pivot at its yard (the rig sways the pivot).
        void ColosseumBanner(DerbyColosseumRig rig, Vector3 top, Vector3 facing, string art, float phase)
        {
            if (!ArenaKit.HasModel(art)) return;
            var pivot = new GameObject("ColosseumBannerPivot").transform;
            pivot.SetParent(root, false);
            pivot.position = top;
            const float height = 7.2f;
            ArenaKit.Box(pivot, "ColosseumBanner", top + Vector3.down * height * 0.5f, new Vector3(2.4f, height, 0.24f), Color.white,
                Quaternion.LookRotation(facing), collider: false, art: art);
            rig.AddBanner(pivot, facing, phase);
        }

        // ================= What the mode's shared code asks of this map =================

        /// <summary>
        /// A bot's goal on this map: a straight line through a solid run of the spina goes by the best way through instead
        /// (a gap, or the pass round the end), so that nobody spends the round pushing against the wall.
        /// </summary>
        BotGoal ColosseumBotGoal(NetworkPlayer bot, BotGoal goal)
        {
            if (!goal.Active || !bot) return goal;
            Vector3 from = bot.transform.position - center, to = goal.Target - center;
            if (from.z * to.z >= 0f) return goal;
            float across = from.x + (to.x - from.x) * from.z / (from.z - to.z);
            if (!ColosseumOnRun(across, 1.5f)) return goal;
            float best = float.MaxValue, way = 0f;
            foreach (float x in ColosseumWays)
            {
                var point = new Vector3(x, 0f, 0f);
                float length = Vector3.Distance(new Vector3(from.x, 0f, from.z), point) + Vector3.Distance(point, new Vector3(to.x, 0f, to.z));
                if (length < best)
                {
                    best = length;
                    way = x;
                }
            }
            goal.Target = center + new Vector3(way, 0f, 0f);
            return goal;
        }

        static bool ColosseumOnRun(float x, float margin)
        {
            foreach (float run in ColosseumRuns)
                if (Mathf.Abs(x - run) < ColosseumRunHalf + margin) return true;
            return false;
        }

        /// <summary>A world position a car may be put back on: not in the spina, not on a lift, however high that one is now.</summary>
        Vector3 ColosseumClearSpot(Vector3 world)
        {
            Vector3 local = world - center;
            const float liftReach = 5.5f;
            foreach (var (at, _) in ColosseumLifts)
            {
                float dx = local.x - at.x, dz = local.z - at.y;
                if (Mathf.Abs(dx) >= liftReach || Mathf.Abs(dz) >= liftReach) continue;
                // Out by the side it is already nearest.
                if (Mathf.Abs(dx) > Mathf.Abs(dz)) local.x = at.x + Mathf.Sign(dx) * liftReach;
                else local.z = at.y + Mathf.Sign(dz) * liftReach;
            }
            const float spinaReach = 3.6f;
            if (Mathf.Abs(local.z) < spinaReach && ColosseumOnRun(local.x, 2.5f))
                local.z = (local.z >= 0f ? 1f : -1f) * spinaReach;
            return center + new Vector3(local.x, world.y - center.y, local.z);
        }

        /// <summary>The middle's line for the lifts, a key of the language tables (null: nothing to say).</summary>
        string ColosseumLiftKey() => DerbyColosseumRig.Notice(this) switch
        {
            0 => "hud.derby.lift.rising",
            1 => "hud.derby.lift.ramp",
            _ => null,
        };
    }
}
