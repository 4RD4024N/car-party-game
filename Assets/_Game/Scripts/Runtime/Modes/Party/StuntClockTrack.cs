using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// AKROBASİ YARIŞI's "Saat Kulesi" (docs/MapPlan.md 3.23.3): a road of bronze plate and brass rails up two floors of
    /// spiral round a clock tower, giant gears turning beside it and a clock's great wall behind. Then its own modules:
    /// pendulum gates swinging across the road, turntables that spin a car, and a mainspring, a coil unwinding downhill
    /// around a gear. Built on <see cref="StuntTrack"/>'s pieces, about 1700 m (the old Spiral Kule was 750).
    /// Models: ArtSource/Maps/_build/StuntClock.py.
    /// </summary>
    public static class StuntClockTrack
    {
        // StuntTrack's road cross-section, for what sits on it.
        const float RoadHalfWidth = 6f, RailWidth = 0.6f, RailHeight = 1f;

        // Numbers from StuntClock.py.
        const float FrameCentre = 9.4f, PivotHeight = 18.6f, PendulumCentre = -8.85f, BobDrop = 16.6f;
        const float HandCentre = 0.36f;      // the hand's middle above its pivot, per metre of hand
        const float StrutWidth = 3.12f;

        // The gears' pitch radii: the two models' teeth are about the same size, 24 and 12 of them.
        const int BigTeeth = 24, SmallTeeth = 12;
        const float BigPitch = 22.8f, SmallPitch = 10.8f;

        // Palette cells.
        static readonly Color Brass = Hex(0xB58A20), BrassLight = Hex(0xE0B030), Copper = Hex(0xA65C2A), Bronze = Hex(0x4C2B1A), BronzeLight = Hex(0x69391C);

        const string DecorName = "Clockwork";

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>The whole map, for <see cref="StuntRaceMode"/>'s list, heading +Z from <paramref name="start"/>.</summary>
        public static StuntTrack Build(string name, Vector3 start)
        {
            var track = new StuntTrack(name, start, Vector3.forward);
            Vector3 World(float x, float y, float z) => start + new Vector3(x, y, z);

            track.Straight(60f);
            int spiralFrom = track.Line.Count;
            track.ClockSpiral(2, 30f, 30f, 25f);
            int spiralTo = track.Line.Count;
            track.PendulumGates(64f, 16f, 34f).Jump(18f, 22f, 26f, 8f, 38f).Turntables(40f, 0.32f, 0.72f)
                .Turn(-90f, 35f, 40f).BoostStraight(34f).Loop(16f).Straight(24f).WallRide(60f, 80f, 1f).Straight(20f)
                .Mainspring(34f, 16f, 3, 12f, 30f)
                .BoostStraight(36f).Loop(15f, -16f).Straight(30f).Straight(60f, sweepers: 2);
            // Down to the height it started at: nothing is lower, so the haze and the tower's foot are known.
            track.Hill(50f, start.y - track.Line[^1].y).Turntables(60f, 0.25f, 0.5f, 0.75f).Finish();

            var decor = Decor(track);
            var driver = Driver(track, decor);
            float foot = track.LowestY - 60f; // under the haze (StuntTrack: 55 below the lowest road)

            RethemeRoad(track, decor);
            RailCaps(track, decor);
            Air(track);

            // The tower in the spiral's eye: the road's inner edge runs at 24 m from its middle, the tower's corners at 19.8.
            Vector3 eye = World(30f, 0f, 60f);
            ArenaKit.Box(decor, "ClockTower", new Vector3(eye.x, foot + 85f, eye.z), new Vector3(28f, 170f, 28f), Hex(0x8F4230), art: "StuntClockTower");
            Brackets(track, decor, spiralFrom, spiralTo, eye);

            // Gears beside the spiral, on all four sides, 46 m out: 9.4 clear of the road's outer rail.
            var x = Vector3.right;
            var y = Vector3.up;
            var z = Vector3.forward;
            var north = BigGear(driver, decor, foot, World(38f, 18f, 106f), z, x, 14f, 20f);
            SmallGear(driver, decor, north, 50f);
            var east = BigGear(driver, decor, foot, World(76f, 32f, 60f), x, y, -14f, 0f);
            SmallGear(driver, decor, east, -120f);
            MeshedGear(driver, decor, foot, east, 70f, true);
            var south = BigGear(driver, decor, foot, World(46f, 44f, 14f), -z, x, 12f, 40f);
            // Its axis is -Z, so a positive angle runs from +X toward -Y here.
            SmallGear(driver, decor, south, 60f);
            var west = BigGear(driver, decor, foot, World(-16f, 56f, 34f), -x, y, 12f, 10f);
            // Axis -X: a positive angle runs from +Y toward -Z.
            SmallGear(driver, decor, west, 110f);

            // A flat gear in the eye of the mainspring.
            BigGear(driver, decor, foot, World(-173f, 30f, 263f), y, x, 8f, 0f);

            // A train of them along the last stretch, on the far side from the road.
            var train = BigGear(driver, decor, foot, World(-88f, 12f, 248f), z, x, -10f, 0f);
            var trainSmall = SmallGear(driver, decor, train, 0f);
            MeshedGear(driver, decor, foot, trainSmall, 0f, true);

            ClockWall(driver, decor, World(-60f, 65f, 398f));
            return track;
        }

        // ================= Modules =================

        /// <summary><paramref name="floors"/> whole turns to the right, each climbing <paramref name="rise"/>.</summary>
        public static StuntTrack ClockSpiral(this StuntTrack track, int floors, float radius, float bank, float rise)
        {
            for (int i = 0; i < floors; i++) track.Turn(360f, radius, bank, rise);
            return track;
        }

        /// <summary>
        /// A coil unwinding to the left, each half turn <paramref name="grow"/> wider than the last and
        /// <paramref name="drop"/> lower, so it passes under itself.
        /// </summary>
        public static StuntTrack Mainspring(this StuntTrack track, float radius, float grow, int halves, float drop, float bank)
        {
            for (int i = 0; i < halves; i++) track.Turn(-180f, radius + grow * i, bank, -drop);
            return track;
        }

        /// <summary>
        /// A straight with a gate at each of <paramref name="at"/> (metres along it): an arch over the road with a pendulum
        /// swinging across, each out of step with the last. Its bob hits at the middle of the road and passes over a car
        /// near the rails, at the top of its swing.
        /// </summary>
        public static StuntTrack PendulumGates(this StuntTrack track, float length, params float[] at)
        {
            track.Straight(length);
            var (end, forward) = RoadEnd(track);
            var rotation = Quaternion.LookRotation(forward);
            var decor = Decor(track);
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 road = end - forward * (length - at[i]);
                // Without its model a plain box this size would stand across the road.
                if (ArenaKit.HasModel("StuntClockFrame"))
                    ArenaKit.Box(decor, "PendulumFrame", road + Vector3.up * FrameCentre, new Vector3(23f, 22f, 3f), Bronze, rotation,
                        collider: false, art: "StuntClockFrame");

                var pivot = new GameObject("PendulumPivot");
                pivot.transform.SetParent(track.Root, false);
                pivot.transform.SetPositionAndRotation(road + Vector3.up * PivotHeight, rotation);
                ArenaKit.Box(pivot.transform, "Pendulum", pivot.transform.position + Vector3.up * PendulumCentre, new Vector3(3.4f, 18.9f, 1f), Brass,
                    rotation, collider: false, art: "StuntClockPendulum");
                var hit = pivot.AddComponent<BoxCollider>();
                hit.center = new Vector3(0f, -BobDrop, 0f);
                hit.size = new Vector3(3.2f, 3.2f, 1.6f);
                pivot.AddComponent<Rigidbody>().isKinematic = true;
                pivot.AddComponent<StuntClockSwing>().Configure(forward, 24f, 4f, i * 180f);
            }
            return track;
        }

        /// <summary>
        /// A straight with a turntable at each share of its length in <paramref name="at"/>, on alternate sides (a clear
        /// lane stays beside each), turning alternate ways.
        /// </summary>
        public static StuntTrack Turntables(this StuntTrack track, float length, params float[] at)
        {
            const float Radius = 4.2f, Offset = 1.6f;
            track.Straight(length);
            var (end, forward) = RoadEnd(track);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var rotation = Quaternion.LookRotation(forward);
            for (int i = 0; i < at.Length; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                // Its underside a centimetre above the road: its layers are the only flat things here.
                Vector3 centre = end - forward * (length * (1f - at[i])) + right * (side * Offset) + Vector3.up * 0.04f;
                var disc = ArenaKit.Box(track.Root, "Turntable", centre, new Vector3(Radius * 2f, 0.06f, Radius * 2f), Copper, rotation,
                    collider: false, art: "StuntClockDisc");
                ArenaKit.Look(disc).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                disc.AddComponent<StuntClockTurntable>().Configure(Radius, side * 110f);
            }
            return track;
        }

        // Where the road ends and its way there (the piece just laid must be a straight).
        static (Vector3 end, Vector3 forward) RoadEnd(StuntTrack track)
        {
            var line = track.Line;
            Vector3 along = line[^1] - line[^2];
            along.y = 0f;
            return (line[^1], along.normalized);
        }

        static Transform Decor(StuntTrack track)
        {
            var found = track.Root.Find(DecorName);
            if (found) return found;
            var decor = new GameObject(DecorName).transform;
            decor.SetParent(track.Root, false);
            return decor;
        }

        static StuntClockDriver Driver(StuntTrack track, Transform decor)
        {
            // In the middle of the map, for how near the camera is.
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (var p in track.Line)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            var go = new GameObject("ClockworkDriver");
            go.transform.SetParent(track.Root, false);
            go.transform.position = (min + max) * 0.5f;
            var driver = go.AddComponent<StuntClockDriver>();
            driver.Configure(decor, 560f);
            return driver;
        }

        // ================= Dressing the finished track =================

        // StuntTrack's road, rails and pillars in this map's metals; the pillars and their caps go with the decor.
        static void RethemeRoad(StuntTrack track, Transform decor)
        {
            var children = new List<Transform>();
            foreach (Transform child in track.Root) children.Add(child);
            int piece = 0;
            foreach (var child in children)
            {
                if (child.name.StartsWith("Piece_"))
                {
                    var renderer = child.GetComponent<MeshRenderer>();
                    if (renderer)
                        renderer.sharedMaterials = new[] { ArenaKit.Lit(piece++ % 2 == 0 ? Bronze : BronzeLight), ArenaKit.Lit(Brass), ArenaKit.Lit(BrassLight) };
                }
                else if (child.name == "Pillar")
                {
                    child.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(Bronze);
                    Vector3 size = child.localScale;
                    child.localScale = new Vector3(2.6f, size.y, 2.6f);
                    ArenaKit.Dress(child.gameObject, "StuntClockStrut");
                    child.SetParent(decor, true);
                }
                else if (child.name == "PillarCap")
                {
                    child.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(Brass);
                    child.localScale = new Vector3(3.4f, 0.8f, 3.4f);
                    child.SetParent(decor, true);
                }
                else if (child.name == "PillarBand") Object.Destroy(child.gameObject); // the strut has its own
            }
        }

        // Riveted brass caps along both rails, sunk a little into them so no face lies on the rail's top.
        static void RailCaps(StuntTrack track, Transform decor)
        {
            if (!ArenaKit.HasModel("StuntClockRail")) return;
            const float Every = 12f;
            var line = track.Line;
            float since = Every;
            for (int i = 1; i + 1 < line.Count && i < track.LineUp.Count; i++)
            {
                float step = Vector3.Distance(line[i], line[i - 1]);
                if (step > 4f) // over a jump's gap
                {
                    since = Every * 0.5f;
                    continue;
                }
                since += step;
                if (since < Every) continue;
                Vector3 along = line[i + 1] - line[i - 1];
                if (along.sqrMagnitude < 0.01f || along.sqrMagnitude > 16f) continue;
                since = 0f;
                Vector3 f = along.normalized, u = track.LineUp[i], r = Vector3.Cross(u, f);
                var rotation = Quaternion.LookRotation(f, u);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = line[i] + r * (side * (RoadHalfWidth + RailWidth * 0.5f)) + u * (RailHeight + 0.2f);
                    ArenaKit.Box(decor, "RailCap", at, new Vector3(0.72f, 0.5f, 6f), Brass, rotation, collider: false, art: "StuntClockRail");
                }
            }
        }

        // Golden dusk: the sun low behind the start, on the clock's face; amber haze for the cloud sea.
        static void Air(StuntTrack track)
        {
            var amber = new Color(0.86f, 0.62f, 0.38f);
            var sea = track.Root.Find("CloudSea");
            if (sea)
            {
                // Its material is the track's (shared with the puffs; StuntTrack lets go of it).
                var material = sea.GetComponent<Renderer>().sharedMaterial;
                if (material) ArenaKit.SetGlow(material, new Color(amber.r, amber.g, amber.b, 0.92f), 1.05f);
            }
            var sky = track.Root.Find("Sky");
            var air = sky ? sky.GetComponent<DriftAtmosphere>() : null;
            if (!air) return;
            float radius = 0f;
            foreach (var p in track.Line)
                radius = Mathf.Max(radius, Vector3.Distance(new Vector3(p.x, sky.position.y, p.z), sky.position));
            air.Within(Mathf.Min(radius + 120f, 440f))
                .ClearToSky()
                .Configure(new Vector3(24f, 20f, 0f), new Color(1f, 0.8f, 0.56f), 1.45f, amber, 0.0018f,
                    new Color(0.93f, 0.66f, 0.4f), new Color(0.78f, 0.64f, 0.5f), new Color(0.88f, 0.66f, 0.44f), new Color(0.42f, 0.3f, 0.22f), 1.05f);
        }

        // Girders from the tower out to the road's inner edge, under each floor of the spiral.
        static void Brackets(StuntTrack track, Transform decor, int from, int to, Vector3 eye)
        {
            const int Every = 23; // about eight to a floor
            for (int i = from + Every / 2; i < to && i + 1 < track.Line.Count; i += Every)
            {
                Vector3 f = track.Line[i + 1] - track.Line[i];
                if (f.sqrMagnitude < 0.01f) continue; // where two pieces meet, the same point twice
                f.Normalize();
                Vector3 u = track.LineUp[i];
                Vector3 inner = track.Line[i] + Vector3.Cross(u, f) * RoadHalfWidth - u * 1.1f;
                Vector3 toRoad = new Vector3(inner.x - eye.x, 0f, inner.z - eye.z);
                if (toRoad.sqrMagnitude < 1f) continue;
                Vector3 root = new Vector3(eye.x, inner.y - 3f, eye.z) + toRoad.normalized * 11f; // inside the tower's wall
                Vector3 span = inner - root;
                ArenaKit.Box(decor, "Bracket", (inner + root) * 0.5f, new Vector3(0.9f, 0.9f, span.magnitude), Bronze,
                    Quaternion.LookRotation(span.normalized), collider: false).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ================= Gears =================

        // A gear in the plane through its centre, seen along its axis: tooth k stands at k pitches round from u, toward
        // Cross(axis, u). The models' teeth are symmetric, so this holds whichever way ArenaKit turned them.
        readonly struct Gear
        {
            public readonly Vector3 centre, axis, u;
            public readonly int teeth;
            public readonly float rate, phase, foot;

            public Gear(Vector3 centre, Vector3 axis, Vector3 u, int teeth, float rate, float phase, float foot)
            {
                this.centre = centre;
                this.axis = axis;
                this.u = u;
                this.teeth = teeth;
                this.rate = rate;
                this.phase = phase;
                this.foot = foot;
            }

            public float Pitch => teeth == BigTeeth ? BigPitch : SmallPitch;
        }

        static void Show(StuntClockDriver driver, Transform decor, Gear gear)
        {
            bool big = gear.teeth == BigTeeth;
            float across = big ? 48f : 24f;
            var rest = Quaternion.LookRotation(Vector3.Cross(gear.u, gear.axis), gear.axis);
            var go = ArenaKit.Box(decor, "Gear", gear.centre, new Vector3(across, 3f, across), Brass, rest, collider: false,
                art: big ? "StuntClockGear" : "StuntClockGearSmall");
            SurfaceLibrary.AttachToObject(go);
            driver.Spin(go.transform, gear.axis, gear.rate, gear.phase);
        }

        // A stub from a gear's middle back to what carries it.
        static void Axle(Transform decor, Vector3 centre, Vector3 back, float length)
        {
            ArenaKit.Cylinder(decor, "Axle", centre + back * (length * 0.5f), 1.8f, length, Bronze).transform.rotation =
                Quaternion.FromToRotation(Vector3.up, back);
        }

        // A big gear on a lattice column behind it, the axis pointing away from the road (for a flat one, up). Teeth in
        // step with nothing: the first of a set.
        static Gear BigGear(StuntClockDriver driver, Transform decor, float foot, Vector3 centre, Vector3 axis, Vector3 u, float rate, float phase)
        {
            var gear = new Gear(centre, axis, u, BigTeeth, rate, phase, foot);
            Show(driver, decor, gear);
            if (Mathf.Abs(axis.y) > 0.5f) Column(decor, centre, centre.y - 1f, foot);
            else
            {
                Column(decor, centre + axis * 4.5f, centre.y + 2f, foot);
                Axle(decor, centre, axis, 4.5f);
            }
            return gear;
        }

        static Gear SmallGear(StuntClockDriver driver, Transform decor, Gear parent, float angle) => MeshedGear(driver, decor, parent.foot, parent, angle, false);

        /// <summary>
        /// A gear meshing with <paramref name="parent"/> at <paramref name="angle"/> round it: spun at the teeth's ratio, the
        /// other way, its phase putting a gap where the parent's tooth comes. Carried on a brace from the parent's
        /// column, or (big) a column of its own.
        /// </summary>
        static Gear MeshedGear(StuntClockDriver driver, Transform decor, float foot, Gear parent, float angle, bool big)
        {
            int teeth = big ? BigTeeth : SmallTeeth;
            float pitch = big ? BigPitch : SmallPitch;
            float a = angle * Mathf.Deg2Rad;
            Vector3 v = Vector3.Cross(parent.axis, parent.u);
            // A few cm along the axis: the teeth pass through each other's gaps, their faces never in one plane.
            Vector3 centre = parent.centre + (parent.u * Mathf.Cos(a) + v * Mathf.Sin(a)) * (parent.Pitch + pitch) + parent.axis * 0.05f;
            float ratio = parent.teeth / (float)teeth;
            float phase = -ratio * (parent.phase - angle) + angle + 180f + 180f / teeth;
            var gear = new Gear(centre, parent.axis, parent.u, teeth, -parent.rate * ratio, phase, foot);
            Show(driver, decor, gear);
            Axle(decor, centre, parent.axis, 3f);
            if (big) Column(decor, centre + parent.axis * 4.5f, centre.y + 2f, foot);
            else
            {
                Vector3 from = parent.centre + parent.axis * 3f, to = centre + parent.axis * 3f, span = to - from;
                ArenaKit.Box(decor, "GearBrace", (from + to) * 0.5f, new Vector3(1.3f, 1.3f, span.magnitude), Bronze,
                    Quaternion.LookRotation(span.normalized), collider: false);
            }
            return gear;
        }

        // A lattice column from under the haze up to <paramref name="top"/>.
        static void Column(Transform decor, Vector3 at, float top, float foot)
        {
            float height = top - foot;
            if (height < 1f) return;
            ArenaKit.Box(decor, "GearColumn", new Vector3(at.x, foot + height * 0.5f, at.z), new Vector3(StrutWidth, height, StrutWidth), Bronze,
                collider: false, art: "StuntClockStrut");
        }

        // ================= The great clock =================

        // The wall's front faces back down the track (-Z); the hands, on pivots at the dial's middle, stand off the
        // numerals (28.375 in front of the model's middle) and clear of each other.
        static void ClockWall(StuntClockDriver driver, Transform decor, Vector3 centre)
        {
            var front = Quaternion.LookRotation(Vector3.back);
            ArenaKit.Box(decor, "ClockWall", centre, new Vector3(270f, 360f, 60f), Hex(0x8F4230), front, collider: false, art: "StuntClockFace");
            Vector3 dial = centre + Vector3.up * 30f;
            Hand(driver, decor, dial + Vector3.back * 28.8f, front, 70f, 6.3f, -0.5f, -300f);
            Hand(driver, decor, dial + Vector3.back * 29.5f, front, 100f, 9f, -6f, 0f);
        }

        // Negative rate: clockwise to someone facing the dial (who looks along -axis).
        static void Hand(StuntClockDriver driver, Transform decor, Vector3 pivotAt, Quaternion front, float length, float width, float rate, float phase)
        {
            var pivot = new GameObject("ClockHand").transform;
            pivot.SetParent(decor, false);
            pivot.SetPositionAndRotation(pivotAt, front);
            ArenaKit.Box(pivot, "Hand", pivotAt + Vector3.up * (length * HandCentre), new Vector3(width, length, 0.6f), Hex(0x1F1F24), front,
                collider: false, art: "StuntClockHand");
            SurfaceLibrary.AttachToObject(pivot.gameObject);
            driver.Spin(pivot, front * Vector3.forward, rate, phase);
        }
    }
}
