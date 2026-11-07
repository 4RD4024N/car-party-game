using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The bomb's fourth arena, built in code on every machine alike: <b>Metro İstasyonu</b>, a late-night open-cut metro
    /// interchange under a city, 140 m across at its own spot in the sky (<see cref="MetroCenter"/>).
    /// <list type="bullet">
    /// <item>Two track trenches cross it along X, 2.5 m deep: on the hall side of each a car lane with a ramp up at both
    /// ends, on the outer side the train lane, its ends walled with a tunnel mouth. Three drawbridge level crossings span
    /// each trench.</item>
    /// <item>The ticket hall in the middle (the start ring round the booth) between the trenches; outside them the
    /// platforms (kiosks, columns), stair ramps and escalators up to a mezzanine 3.5 m up along the north and south walls
    /// (railings 1.2 m, an invisible 3 m wall over them).</item>
    /// <item>Tiled walls 4 m high, a glass roof on bowstring girders (no collider, the camera sees through), the city's
    /// towers round the cut, fluorescent strips; an invisible shell round it and a ceiling at +20 m.</item>
    /// <item>The twist: trains (<see cref="BombMetroRig"/>), host-timed through the arena hazard
    /// (<see cref="BombMetroRig.TrainKind"/>): bells, red lights, gates and the crossings rising 3 s before, then a train
    /// through the trench - a moving solid; whoever is in its lane is thrown out onto the platform, never crushed.</item>
    /// </list>
    /// Wired in by the mode (see the integration notes): <see cref="BuildMetro"/>, <see cref="MetroSpawnPose"/>,
    /// <see cref="TickMetroHazards"/>, <see cref="MetroNavigation"/>.
    /// </summary>
    public partial class BombMode
    {
        /// <summary>The metro's middle: its own spot in the sky, away from the other three arenas'.</summary>
        public static readonly Vector3 MetroCenter = new(3000f, 300f, 2400f);

        // Layout (local metres from the middle; ground 0): trenches z 20..30 either side (car lane 20..25 at -2.5,
        // train lane 25..30), the hall between z -16..16, platforms to z 49, the mezzanine z 50..70 at +3.5.
        const float MetroTrenchIn = 20f, MetroTrenchOut = 30f, MetroLaneSplit = 25f, MetroDepth = 2.5f, MetroBed = 3.1f;
        const float MetroMezzEdge = 50f, MetroMezzHeight = 3.5f, MetroRampLow = 35f, MetroRampX = 24f;
        const float MetroGirderY = 12f;
        static readonly float[] MetroCrossingX = { -40f, 0f, 40f };

        static readonly Color MetroHallFloor = new(0.74f, 0.71f, 0.64f);
        static readonly Color MetroPave = new(0.65f, 0.68f, 0.72f);
        static readonly Color MetroPanel = new(0.9f, 0.9f, 0.92f);
        static readonly Color MetroConcrete = new(0.48f, 0.49f, 0.45f);
        static readonly Color MetroLane = new(0.56f, 0.55f, 0.53f);
        static readonly Color MetroGravel = new(0.55f, 0.5f, 0.42f);
        static readonly Color MetroTile = new(0.94f, 0.93f, 0.88f);
        static readonly Color MetroNavy = new(0.18f, 0.27f, 0.41f);
        static readonly Color MetroSteel = new(0.19f, 0.28f, 0.36f);
        static readonly Color MetroYellow = new(0.96f, 0.8f, 0.1f);
        static readonly Color MetroBlue = new(0.2f, 0.5f, 0.75f);
        static readonly Color MetroRetaining = new(0.42f, 0.42f, 0.44f);
        static readonly Color MetroStreet = new(0.17f, 0.17f, 0.18f);

        readonly HazardClock metroTrains = new(new Vector2(2.5f, 7f));
        bool metroClockSet;
        int metroLastTrench = -1;
        BombMetroRig metroRig;

        Vector3 MAt(float x, float z, float y = 0f) => MetroCenter + new Vector3(x, y, z);

        // A rotation whose local +x points along <paramref name="right"/> (flat), +y up.
        static Quaternion MetroFacing(Vector3 right) => Quaternion.LookRotation(Vector3.Cross(right.normalized, Vector3.up), Vector3.up);

        GameObject MBox(string name, float x, float z, float y, Vector3 size, Color color, Quaternion? turn = null, bool collider = true, string art = null) =>
            ArenaKit.Box(arenaRoot, name, MAt(x, z, y), size, color, turn, collider, art);

        // A collider with nothing shown.
        GameObject MetroSolid(string name, Vector3 world, Vector3 size, Quaternion? turn = null)
        {
            var go = ArenaKit.Box(arenaRoot, name, world, size, Color.black, turn);
            go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        // A whole model at its own size, its middle offset from a holder (scale -1 on z mirrors it).
        Transform MetroPlace(string key, Vector3 world, Quaternion turn, Vector3 middle, bool mirrorZ = false, Transform parent = null)
        {
            var holder = new GameObject(key).transform;
            holder.SetParent(parent ? parent : arenaRoot, false);
            holder.SetPositionAndRotation(world, turn);
            if (mirrorZ) holder.localScale = new Vector3(1f, 1f, -1f);
            var model = ArenaKit.Model(holder, key);
            if (model) model.transform.localPosition = middle;
            return model ? holder : null;
        }

        // A sloped slab from low to high (its top along the line between, exactly that long).
        GameObject MetroRamp(Vector3 low, Vector3 high, float width, Color color, bool shown = true)
        {
            Vector3 along = high - low;
            var turn = Quaternion.LookRotation(along.normalized, Vector3.up);
            Vector3 middle = (low + high) * 0.5f - turn * Vector3.up * 0.25f;
            var go = ArenaKit.Box(arenaRoot, "Ramp", middle, new Vector3(width, 0.5f, along.magnitude), color, turn);
            if (!shown) go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        // ================= Building it (every machine) =================

        /// <summary>Every machine: builds the metro (the mode's BuildMap calls it for the metro's arena).</summary>
        void BuildMetro()
        {
            arenaRoot = ArenaKit.Root("BombMetro");
            metroClockSet = false;
            metroLastTrench = -1;
            var marks = new FlatMarks();
            metroRig = arenaRoot.gameObject.AddComponent<BombMetroRig>();
            metroRig.Begin(MetroCenter);

            MetroFloors(marks);
            for (int t = -1; t <= 1; t += 2) MetroTrench(t, marks);
            MetroWalls();
            MetroMezzanines();
            MetroPlatforms();
            MetroHall(marks);
            MetroRoof();
            MetroLights();
            MetroCity();
            MetroShell();
            MetroAtmosphere();
            marks.Build(arenaRoot);

            foreach (var r in arenaRoot.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void MetroFloors(FlatMarks marks)
        {
            // The hall between the trenches and the platforms outside them (their trench edges are the edge pieces).
            MBox("HallFloor", 0f, 0f, -0.5f, new Vector3(140f, 1f, 32f), MetroHallFloor);
            foreach (float t in new[] { -1f, 1f })
                MBox("PlatformFloor", 0f, t * 41.5f, -0.5f, new Vector3(140f, 1f, 15f), MetroPave);

            // Edge pieces both sides of both trenches, their faces to the trench.
            bool modelled = ArenaKit.HasModel("BombMetroPlatform");
            foreach (float t in new[] { -1f, 1f })
                foreach (var (z, toward) in new[] { (t * (MetroTrenchIn - 2f), t), (t * (MetroTrenchOut + 2f), -t) })
                    for (int k = 0; k < 14; k++)
                    {
                        float x = -65f + k * 10f;
                        MBox("PlatformEdge", x, z, -MetroBed * 0.5f, new Vector3(4f, MetroBed, 10f), MetroPave,
                            MetroFacing(new Vector3(0f, 0f, toward)), art: "BombMetroPlatform");
                        if (!modelled)
                            marks.Add(MetroYellow, MAt(x, z + toward * 1.3f, 0.02f), 10f, 0.25f);
                    }
        }

        // One trench (t = +1 north, -1 south): the car lane and its end ramps, the track bed, the crossings, the
        // portals at its ends, the train.
        void MetroTrench(int t, FlatMarks marks)
        {
            float laneMid = t * (MetroTrenchIn + MetroLaneSplit) * 0.5f;   // 22.5
            float trainMid = t * (MetroLaneSplit + MetroTrenchOut) * 0.5f; // 27.5
            // The car lane (concrete) along the middle; its ramps up at both ends to the strip by the end walls.
            MBox("CarLane", 0f, laneMid, -MetroDepth - 0.5f, new Vector3(104f, 1f, 5f), MetroLane);
            foreach (float s in new[] { -1f, 1f })
            {
                MetroRamp(MAt(s * 52f, laneMid, -MetroDepth), MAt(s * 64f, laneMid, 0f), 5f, MetroLane);
                // Under the ramp, filled (from the train lane it reads as a stepped plinth).
                for (int k = 0; k < 4; k++)
                {
                    float x0 = 52f + k * 3f, top = -MetroDepth + MetroDepth * (k * 3f) / 12f;
                    if (k == 0) continue;
                    float h = top + MetroDepth + 0.5f;
                    MBox("RampFill", s * (x0 + 1.5f), laneMid, -MetroDepth - 0.5f + h * 0.5f, new Vector3(3f, h, 5f), MetroConcrete);
                }
                MBox("LaneEnd", s * 67f, laneMid, -1.75f, new Vector3(6f, 3.5f, 5f), MetroPave);
                marks.Add(MetroYellow, MAt(s * 67f, laneMid + t * 2.3f, 0.02f), 6f, 0.3f);
            }
            // Dashed yellow line along the car lane, its edge by the trains.
            for (float x = -50f; x < 50f; x += 4f)
                marks.Add(MetroYellow, MAt(x + 1f, t * (MetroLaneSplit - 0.25f), -MetroDepth + 0.02f), 2f, 0.2f);
            for (float x = -48f; x <= 48f; x += 24f)
                marks.Add(Color.white, MAt(x, laneMid, -MetroDepth + 0.02f), 3f, 0.25f, 45f);

            // The track bed: one collider (rails' top at the lane's level), the track pieces on it.
            var bed = MBox("TrackBed", 0f, trainMid, -MetroDepth - 0.3f, new Vector3(140f, 0.6f, 5f), MetroGravel);
            if (ArenaKit.HasModel("BombMetroTrack"))
            {
                bed.GetComponent<Renderer>().enabled = false;
                for (int k = 0; k < 14; k++)
                    MetroPlace("BombMetroTrack", MAt(-65f + k * 10f, trainMid, -MetroDepth - 0.15f), Quaternion.Euler(0f, 90f, 0f), Vector3.zero);
            }

            // The tunnel mouths at both ends (the train lane's end walls), a plug over each opening.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 face = MAt(s * 70f, t * 25f, -MetroBed);
                var turn = MetroFacing(new Vector3(-s, 0f, 0f));
                bool mirror = Vector3.Dot(turn * Vector3.forward, new Vector3(0f, 0f, t)) < 0f;
                var portal = MetroPlace("BombMetroPortal", face, turn, new Vector3(-2.725f, 3.55f, 0f), mirror);
                // Solid: the car-lane half to the top, the lintel over the opening; the opening is plugged.
                MetroSolid("PortalWall", MAt(s * 70.5f, laneMid, -MetroBed + 3.55f), new Vector3(1f, 7.1f, 5f));
                MetroSolid("PortalLintel", MAt(s * 70.5f, trainMid, (2.1f + 4f) * 0.5f), new Vector3(1f, 1.9f, 5f));
                MetroSolid("PortalPlug", MAt(s * 70.5f, trainMid, (-MetroBed + 2.1f) * 0.5f), new Vector3(1f, 2.1f + MetroBed, 5f));
                if (!portal)
                {
                    MBox("PortalLook", s * 70.5f, laneMid, -MetroBed + 3.55f, new Vector3(1f, 7.1f, 5f), MetroConcrete, collider: false);
                    MBox("PortalLook", s * 70.5f, trainMid, 3.05f, new Vector3(1f, 1.9f, 5f), MetroYellow, collider: false);
                    MBox("PortalDark", s * 71.5f, trainMid, -0.5f, new Vector3(1f, 4.6f, 4.2f), Color.black, collider: false);
                }
                metroRig.AddPortal(t, portal, face, turn, mirror);
            }

            // The crossings: drawbridges hinged on the hall side; signals and gates either side.
            foreach (float cx in MetroCrossingX)
            {
                var pivot = new GameObject("CrossingHinge").transform;
                pivot.SetParent(arenaRoot, false);
                pivot.SetPositionAndRotation(MAt(cx, t * MetroTrenchIn, 0f), Quaternion.Euler(0f, t > 0 ? 0f : 180f, 0f));
                var deck = ArenaKit.Box(pivot, "CrossingDeck", pivot.TransformPoint(new Vector3(0f, -0.225f, 5f)), new Vector3(8f, 0.45f, 9.98f),
                    new Color(0.25f, 0.25f, 0.27f), pivot.rotation, art: "BombMetroCrossing");
                metroRig.AddDeck(t, pivot, deck);

                foreach (var (sx, sz, along) in new[] { (cx + 4.8f, t * 17.4f, -1f), (cx - 4.8f, t * 32.6f, 1f) })
                {
                    var post = MetroPlace("BombMetroSignal", MAt(sx, sz), Quaternion.identity, new Vector3(0f, 1.8f, 0f));
                    MetroSolid("SignalPost", MAt(sx, sz, 1.6f), new Vector3(0.3f, 3.2f, 0.3f));
                    if (!post)
                    {
                        MBox("SignalPole", sx, sz, 1.6f, new Vector3(0.15f, 3.2f, 0.15f), Color.white, collider: false);
                        MBox("SignalBar", sx, sz, 2.23f, new Vector3(1.3f, 0.45f, 0.24f), Color.black, collider: false);
                    }
                    var lampPositions = new List<Vector3>();
                    foreach (float lx in new[] { -0.45f, 0.45f })
                        foreach (float lz in new[] { -0.17f, 0.17f })
                            lampPositions.Add(MAt(sx + lx, sz + lz, 2.23f));
                    // The gate arm: pivot by the post, over the crossing's width when down.
                    var arm = new GameObject("GateArm").transform;
                    arm.SetParent(arenaRoot, false);
                    arm.SetPositionAndRotation(MAt(sx, sz + (Mathf.Abs(sz) < 25f ? -t : t) * 0.45f, 1.05f), Quaternion.LookRotation(new Vector3(along, 0f, 0f)));
                    if (!MetroPlace("BombMetroGateArm", arm.position, arm.rotation, new Vector3(0f, 0f, 3.0f), parent: arm))
                        ArenaKit.Box(arm, "GateBar", arm.TransformPoint(new Vector3(0f, 0f, 3.5f)), new Vector3(0.14f, 0.14f, 6.5f), new Color(0.8f, 0.12f, 0.1f),
                            arm.rotation, collider: false);
                    metroRig.AddCrossingSignal(t, MAt(sx, sz, 2.2f), lampPositions, arm);
                }
                // Hazard paint where the decks meet the edges.
                marks.Add(MetroYellow, MAt(cx, t * (MetroTrenchIn - 0.5f), 0.02f), 8f, 0.4f);
                marks.Add(MetroYellow, MAt(cx, t * (MetroTrenchOut + 0.5f), 0.02f), 8f, 0.4f);
            }

            // The train, parked in its tunnel until the host sends it through.
            var train = new GameObject(t > 0 ? "TrainNorth" : "TrainSouth");
            train.transform.SetParent(arenaRoot, false);
            train.transform.SetPositionAndRotation(MAt(BombMetroRig.ParkX, trainMid, -MetroDepth + 2f), Quaternion.Euler(0f, 90f, 0f));
            ArenaKit.Box(train.transform, "TrainBody", train.transform.position, new Vector3(3f, 4f, 40f), new Color(0.78f, 0.8f, 0.82f), train.transform.rotation,
                art: t > 0 ? "BombMetroTrain" : "BombMetroTrainRed");
            var body = train.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            metroRig.AddTrain(t, body, MetroCenter.z + trainMid, MetroCenter.y - MetroDepth + 2f);
        }

        void MetroWalls()
        {
            bool modelled = ArenaKit.HasModel("BombMetroWall");
            // North and south: on the mezzanine, 4 m over it.
            foreach (float t in new[] { -1f, 1f })
                for (int k = 0; k < 14; k++)
                    MBox("Wall", -65f + k * 10f, t * 70.5f, MetroMezzHeight + 2f, new Vector3(1f, 4f, 10f), MetroTile,
                        MetroFacing(new Vector3(0f, 0f, -t)), art: "BombMetroWall");
            // East and west: 10 m pieces, the portals at the trenches; on the mezzanine they stand on it.
            float[] middles = { -65f, -55f, -45f, -35f, -15f, -5f, 5f, 15f, 35f, 45f, 55f, 65f };
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in middles)
                {
                    float foot = Mathf.Abs(z) > MetroMezzEdge ? MetroMezzHeight : 0f;
                    MBox("Wall", s * 70.5f, z, foot + 2f, new Vector3(1f, 4f, 10f), MetroTile, MetroFacing(new Vector3(-s, 0f, 0f)), art: "BombMetroWall");
                }
            // The corners over the mezzanine.
            foreach (float s in new[] { -1f, 1f })
                foreach (float t in new[] { -1f, 1f })
                    MBox("WallCorner", s * 70.5f, t * 70.5f, MetroMezzHeight + 2.1f, new Vector3(1f, 4.2f, 1f), MetroSteel);
            if (!modelled)
                foreach (float t in new[] { -1f, 1f })
                    MBox("WallBand", 0f, t * 69.98f, MetroMezzHeight + 1.3f, new Vector3(140f, 0.2f, 0.02f), MetroBlue, collider: false);
        }

        void MetroMezzanines()
        {
            foreach (int t in new[] { -1, 1 })
            {
                // The deck (a solid block to the outer walls), its tiled face to the platform.
                MBox("Mezzanine", 0f, t * 60.5f, MetroMezzHeight * 0.5f, new Vector3(142f, MetroMezzHeight, 21f), MetroPanel);
                for (int k = 0; k < 14; k++)
                    MBox("MezzFace", -65f + k * 10f, t * 49.5f, MetroMezzHeight * 0.5f, new Vector3(1f, MetroMezzHeight, 10f), MetroTile,
                        MetroFacing(new Vector3(0f, 0f, -t)), art: "BombMetroWall");
                // Railings along the edge (not at the stairs' mouths), and an invisible wall 3 m over them.
                float railZ = t * 50.15f;
                float runStart = float.NaN;
                for (int k = 0; k <= 28; k++)
                {
                    float x = -67.5f + k * 5f;
                    bool open = k == 28 || (Mathf.Abs(x) - 2.5f < MetroRampX + 4.8f && Mathf.Abs(x) + 2.5f > MetroRampX - 4.8f);
                    if (!open)
                    {
                        MBox("Railing", x, railZ, MetroMezzHeight + 0.6f, new Vector3(0.3f, 1.2f, 5f), MetroSteel, Quaternion.Euler(0f, 90f, 0f),
                            art: "BombMetroRailing");
                        if (float.IsNaN(runStart)) runStart = x - 2.5f;
                    }
                    if ((open || k == 27) && !float.IsNaN(runStart))
                    {
                        float runEnd = open ? x - 2.5f : x + 2.5f;
                        MetroSolid("RailingGuard", MAt((runStart + runEnd) * 0.5f, railZ, MetroMezzHeight + 1.5f), new Vector3(runEnd - runStart, 3f, 0.3f));
                        runStart = float.NaN;
                    }
                }
                // Stair ramps with an escalator each side, up from the platform to the mezzanine.
                foreach (float s in new[] { -1f, 1f })
                    MetroStair(s * MetroRampX, t);
                // On the mezzanine: kiosks, benches along the back wall, the wall boards, ads.
                foreach (float x in t > 0 ? new[] { -38f, 38f } : new[] { -8f, 52f })
                    MBox("Kiosk", x, t * 63f, MetroMezzHeight + 1.5f, new Vector3(3f, 3f, 3f), new Color(0.78f, 0.25f, 0.23f),
                        Quaternion.Euler(0f, t > 0 ? 180f : 0f, 0f), art: "BombMetroKiosk");
                foreach (float x in new[] { -56f, -20f, 8f, 30f, 62f })
                    MBox("Bench", x, t * 68.6f, MetroMezzHeight + 0.45f, new Vector3(0.67f, 0.9f, 3f), MetroSteel,
                        Quaternion.Euler(0f, t > 0 ? -90f : 90f, 0f), art: "BombMetroBench");
                foreach (float x in new[] { -46f, 18f })
                    MetroBoard(MAt(x, t * 69.75f, MetroMezzHeight + 2.6f), t > 0 ? 180f : 0f, false);
            }
        }

        void MetroStair(float x, int t)
        {
            float low = t * MetroRampLow, high = t * (MetroMezzEdge - 1f);
            float mid = (low + high) * 0.5f;
            var turn = Quaternion.Euler(0f, t > 0 ? 0f : 180f, 0f);
            bool modelled = MetroPlace("BombMetroStair", MAt(x, mid), turn, new Vector3(0f, 2.385f, 0f));
            MetroRamp(MAt(x, low), MAt(x, high, MetroMezzHeight), 5.2f, new Color(0.69f, 0.69f, 0.66f), shown: !modelled);
            // The balustrades (colliders along the slope) and the space under the ramp filled.
            foreach (float s in new[] { -1f, 1f })
            {
                var wall = MetroRamp(MAt(x + s * 2.8f, low, 1f), MAt(x + s * 2.8f, high, MetroMezzHeight + 1f), 0.4f, MetroNavy, shown: !modelled);
                wall.transform.localScale = new Vector3(0.4f, 1.5f, wall.transform.localScale.z);
            }
            for (int k = 1; k < 4; k++)
            {
                float h = MetroMezzHeight * k / 4f;
                float z0 = low + t * 3.5f * k, z1 = low + t * 3.5f * (k + 1);
                MetroSolid("StairFill", MAt(x, (z0 + z1) * 0.5f, h * 0.5f), new Vector3(6f, h, 3.5f));
            }
            // Escalators either side: one up, one down.
            foreach (float s in new[] { -1f, 1f })
            {
                float ex = x + s * 3.9f;
                bool esc = MetroPlace("BombMetroEscalator", MAt(ex, mid), turn, new Vector3(0f, 2.3425f, 0f));
                MetroRamp(MAt(ex, low + t * 1.4f, 0.1f), MAt(ex, high - t * 1.4f, MetroMezzHeight + 0.1f), 1.8f, MetroSteel, shown: !esc);
                metroRig.AddEscalator(MAt(ex, low + t * 1.4f, 0.13f), MAt(ex, high - t * 1.4f, MetroMezzHeight + 0.13f), s > 0 ? 1f : -1f, arenaRoot);
            }
        }

        void MetroPlatforms()
        {
            foreach (int t in new[] { -1, 1 })
            {
                // Columns under every girder.
                for (int k = 0; k < 9; k++)
                    MBox("Column", -64f + k * 16f, t * 42f, 6f, new Vector3(1.2f, 12f, 1.24f), MetroSteel, art: "BombMetroColumn");
                // Kiosks for cover, windows to the trench.
                foreach (float x in t > 0 ? new[] { -56f, -8f, 56f } : new[] { -56f, 8f, 56f })
                    MBox("Kiosk", x, t * 42f, 1.5f, new Vector3(3f, 3f, 3f), new Color(0.78f, 0.25f, 0.23f), Quaternion.Euler(0f, t > 0 ? 180f : 0f, 0f),
                        art: "BombMetroKiosk");
                foreach (float x in new[] { -36f, 40f })
                    MBox("Bench", x, t * 45f, 0.45f, new Vector3(0.67f, 0.9f, 3f), MetroSteel, Quaternion.Euler(0f, 90f, 0f), art: "BombMetroBench");
                // The station's name over the mezzanine's face.
                foreach (float x in new[] { -40f, 0f, 40f })
                    ArenaKit.Label(arenaRoot, "StationName", MAt(x, t * (49f - 0.03f), 2.55f), Quaternion.LookRotation(new Vector3(0f, 0f, t)),
                        t > 0 ? "MERKEZ · KUZEY" : "MERKEZ · GÜNEY", 0.07f, MetroNavy);
            }
        }

        void MetroHall(FlatMarks marks)
        {
            // The ticket booth in the middle (an octagon: two boxes crossed), the start ring round it.
            var booth = MBox("TicketHall", 0f, 0f, 2.75f, new Vector3(8f, 5.5f, 8f), MetroNavy, collider: false, art: "BombMetroTicketHall");
            if (!ArenaKit.HasModel("BombMetroTicketHall")) booth.transform.localScale = new Vector3(5f, 3.2f, 5f);
            MetroSolid("Booth", MAt(0f, 0f, 1.6f), new Vector3(4.6f, 3.2f, 4.6f));
            MetroSolid("Booth", MAt(0f, 0f, 1.6f), new Vector3(4.6f, 3.2f, 4.6f), Quaternion.Euler(0f, 45f, 0f));
            for (int k = 0; k < 4; k++)
            {
                var face = Quaternion.Euler(0f, k * 90f, 0f);
                ArenaKit.Label(arenaRoot, "Gise", MAt(0f, 0f, 2.88f) + face * Vector3.forward * 2.33f, face * Quaternion.Euler(0f, 180f, 0f), "GİŞE",
                    0.07f, MetroNavy);
            }
            // The floor mosaic: rings of tiles round the booth (the start rings), compass rays, a border by the edges.
            foreach (var (rx, rz, color) in new[] { (15f, 9f, MetroYellow), (26f, 13f, MetroBlue) })
            {
                int dashes = 48;
                for (int k = 0; k < dashes; k++)
                {
                    float a = k * Mathf.PI * 2f / dashes;
                    Vector3 p = new(Mathf.Sin(a) * rx, 0f, Mathf.Cos(a) * rz);
                    Vector3 tangent = new(Mathf.Cos(a) * rx, 0f, -Mathf.Sin(a) * rz);
                    marks.Add(color, MAt(p.x, p.z, 0.02f), 0.35f, 1.6f, Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg);
                }
            }
            for (int k = 0; k < 8; k++)
            {
                float yaw = k * 45f;
                Vector3 p = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 6f;
                marks.Add(k % 2 == 0 ? MetroNavy : MetroBlue, MAt(p.x, p.z, 0.025f), 0.6f, 3f, yaw);
            }
            for (float x = -68f; x < 68f; x += 2f)
                foreach (float t in new[] { -1f, 1f })
                    marks.Add(((int)((x + 68f) / 2f)) % 2 == 0 ? MetroNavy : MetroTile, MAt(x + 1f, t * 15.2f, 0.02f), 2f, 0.6f);
            // Pigeons in the hall and on the mezzanines; when a car comes they go up onto the walls, the booth's canopy,
            // the railings and the kiosks' roofs.
            metroRig.AddPigeons(MAt(-30f, -5f), 6, arenaRoot);
            metroRig.AddPigeons(MAt(32f, 6f), 5, arenaRoot);
            metroRig.AddPigeons(MAt(8f, 60f, MetroMezzHeight), 5, arenaRoot);
            metroRig.AddPigeons(MAt(-28f, -62f, MetroMezzHeight), 5, arenaRoot);
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -10f, 0f, 10f, 40f, -40f }) metroRig.AddPerch(MAt(s * 70.5f, z, 4.02f));
                foreach (float x in new[] { -50f, -5f, 45f }) metroRig.AddPerch(MAt(x, s * 50.15f, MetroMezzHeight + 1.22f));
                metroRig.AddPerch(MAt(s * 2.5f, s * 2f, 3.62f));
                metroRig.AddPerch(MAt(s * 46f, s * 6f, 3.02f));
            }
            // Kiosks as cover, staggered, and the departure boards on posts by the trench edges.
            MBox("Kiosk", 46f, 6f, 1.5f, new Vector3(3f, 3f, 3f), new Color(0.78f, 0.25f, 0.23f), Quaternion.Euler(0f, -90f, 0f), art: "BombMetroKiosk");
            MBox("Kiosk", -46f, -6f, 1.5f, new Vector3(3f, 3f, 3f), new Color(0.78f, 0.25f, 0.23f), Quaternion.Euler(0f, 90f, 0f), art: "BombMetroKiosk");
            foreach (float sx in new[] { -1f, 1f })
                foreach (float t in new[] { -1f, 1f })
                {
                    float x = sx * 22f, z = t * 13f;
                    foreach (float px in new[] { -2.6f, 2.6f })
                        MBox("BoardPost", x + px, z, 2.0f, new Vector3(0.18f, 4f, 0.18f), MetroSteel);
                    MetroBoard(MAt(x, z, 4.3f), 0f, true);
                }
        }

        // A split-flap board (both faces when free-standing, the front only on a wall) at its middle.
        void MetroBoard(Vector3 middle, float yaw, bool twoFaced)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            ArenaKit.Box(arenaRoot, "Board", middle, new Vector3(6f, 1.5f, 0.412f), new Color(0.08f, 0.08f, 0.09f), turn, collider: false, art: "BombMetroBoard");
            metroRig.AddBoard(middle, turn, twoFaced, arenaRoot);
        }

        void MetroRoof()
        {
            // Bowstring girders on the columns and the outer walls, the glass on their top chords (see-through, no collider).
            for (int k = 0; k < 9; k++)
                MBox("Girder", -64f + k * 16f, 0f, MetroGirderY + 2.48f, new Vector3(1.2f, 4.96f, 144f), MetroSteel, collider: false, art: "BombMetroGirder");
            metroRig.BuildGlassRoof(arenaRoot, MetroGirderY);
        }

        void MetroLights()
        {
            // Fluorescent strips hung over the platforms, the hall's edges and the mezzanines.
            var tube = ArenaKit.Glow(new Color(0.85f, 0.95f, 1f), 3.2f);
            foreach (var (z, y) in new[] { (12f, 6.5f), (-12f, 6.5f), (38f, 6.5f), (-38f, 6.5f), (60f, 8.5f), (-60f, 8.5f) })
                for (float x = -60f; x <= 60f; x += 8f)
                {
                    MBox("Fixture", x, z, y + 0.1f, new Vector3(3.2f, 0.14f, 0.36f), MetroSteel, collider: false);
                    var glow = MBox("Tube", x, z, y - 0.02f, new Vector3(3f, 0.08f, 0.22f), Color.white, collider: false);
                    glow.GetComponent<Renderer>().sharedMaterial = tube;
                    glow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    foreach (float px in new[] { -1.3f, 1.3f })
                        MBox("Rod", x + px, z, (y + MetroGirderY) * 0.5f, new Vector3(0.04f, MetroGirderY - y, 0.04f), MetroSteel, collider: false);
                }
            // Cool white pools from under the roof (looks; the night ambient keeps the rest readable).
            foreach (float x in new[] { -48f, -16f, 16f, 48f })
                foreach (float z in new[] { -30f, 30f })
                {
                    var spot = new GameObject("RoofLight").AddComponent<Light>();
                    spot.transform.SetParent(arenaRoot, false);
                    spot.transform.SetPositionAndRotation(MAt(x, z, 15f), Quaternion.LookRotation(Vector3.down + new Vector3(0f, 0f, -z * 0.01f)));
                    spot.type = LightType.Spot;
                    spot.spotAngle = 115f;
                    spot.innerSpotAngle = 70f;
                    spot.range = 45f;
                    spot.intensity = 700f;
                    spot.color = new Color(0.85f, 0.92f, 1f);
                    spot.shadows = LightShadows.None;
                }
        }

        // The cut's retaining walls up to the street, the street round it, the city's towers, ads in the cut.
        void MetroCity()
        {
            foreach (float s in new[] { -1f, 1f })
            {
                MBox("Retaining", s * 72.5f, 0f, 8f, new Vector3(3f, 8f, 148f), MetroRetaining, collider: false);
                MBox("Retaining", 0f, s * 72.5f, 9.75f, new Vector3(142f, 4.5f, 3f), MetroRetaining, collider: false);
                MBox("Street", s * 167f, 0f, 11.5f, new Vector3(186f, 1f, 520f), MetroStreet, collider: false);
                MBox("Street", 0f, s * 167f, 11.5f, new Vector3(148f, 1f, 186f), MetroStreet, collider: false);
                // A kerb and a railing along the cut's edge.
                MBox("Kerb", s * 74.2f, 0f, 12.6f, new Vector3(0.4f, 1.2f, 148f), MetroSteel, collider: false);
                MBox("Kerb", 0f, s * 74.2f, 12.6f, new Vector3(148f, 1.2f, 0.4f), MetroSteel, collider: false);
            }
            // Billboards on the retaining walls, lit.
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -36f, -8f, 8f, 36f })
                    MBox("Ad", s * 70.85f, z, 6.2f, new Vector3(6f, 3f, 0.3f), new Color(0.35f, 0.65f, 0.72f), Quaternion.LookRotation(new Vector3(-s, 0f, 0f)),
                        collider: false, art: "BombMetroAd");
                foreach (float x in new[] { -50f, -10f, 30f })
                    MBox("Ad", x, s * 70.85f, 9.6f, new Vector3(6f, 3f, 0.3f), new Color(0.35f, 0.65f, 0.72f), Quaternion.LookRotation(new Vector3(0f, 0f, -s)),
                        collider: false, art: "BombMetroAd");
            }
            // Towers round the cut, lit windows; nearer ones lower.
            var random = new System.Random(91);
            for (int k = 0; k < 22; k++)
            {
                float a = k * Mathf.PI * 2f / 22f + (float)random.NextDouble() * 0.12f;
                float r = 105f + (float)random.NextDouble() * 110f;
                bool tall = k % 2 == 0;
                float scale = 0.8f + (float)random.NextDouble() * 0.6f;
                Vector3 size = tall ? new Vector3(24f, 70f * scale, 24f) : new Vector3(18f, 46f * scale, 30f);
                MBox("Tower", Mathf.Sin(a) * r, Mathf.Cos(a) * r, 12f + size.y * 0.5f, size, new Color(0.3f, 0.3f, 0.33f),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f), collider: false, art: tall ? "BombMetroTowerA" : "BombMetroTowerB");
            }
        }

        // Nobody leaves: an invisible shell round the walls, 23 m high, and the ceiling at +20.
        void MetroShell()
        {
            foreach (float s in new[] { -1f, 1f })
            {
                MetroSolid("Shell", MAt(s * 72f, 0f, 8f), new Vector3(2f, 24f, 148f));
                MetroSolid("Shell", MAt(0f, s * 72f, 8f), new Vector3(146f, 24f, 2f));
            }
            MetroSolid("Ceiling", MAt(0f, 0f, 20.5f), new Vector3(146f, 1f, 146f));
        }

        void MetroAtmosphere()
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(arenaRoot, false);
            at.transform.position = MetroCenter;
            // Late night: a cold moon high up, a navy sky, fog thick enough to fade the far towers, ambient kept up so
            // the yard stays readable under the strips.
            at.AddComponent<Fx.DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(new Vector3(58f, -35f, 0f), new Color(0.62f, 0.7f, 1f), 0.45f, new Color(0.035f, 0.045f, 0.08f), 0.0045f,
                    new Color(0.015f, 0.02f, 0.05f), new Color(0.34f, 0.38f, 0.52f), new Color(0.3f, 0.3f, 0.34f), new Color(0.12f, 0.12f, 0.14f), 1.05f);
        }

        // ================= The start ring, the trains (host), the bots' roads =================

        /// <summary>Two rings round the ticket booth (ellipses: the hall is wider than deep), each car along its ring.</summary>
        public Pose MetroSpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            int ring = (i / 12) % 2;
            float a = ((i % 12) * 30f + ring * 15f) * Mathf.Deg2Rad;
            float rx = ring == 0 ? 15f : 26f, rz = ring == 0 ? 9f : 13f;
            Vector3 p = new(Mathf.Sin(a) * rx, 0f, Mathf.Cos(a) * rz);
            Vector3 tangent = new(Mathf.Cos(a) * rx, 0f, -Mathf.Sin(a) * rz);
            return new Pose(MetroCenter + p + Vector3.up * 0.6f, Quaternion.LookRotation(tangent.normalized));
        }

        /// <summary>The metro's own screen grade (cold, late night) for the mode's Grade while it is played.</summary>
        static ScreenGrade MetroGrade => new()
        {
            Temperature = -14f, Tint = 2f, Saturation = 4f, Contrast = 14f, Exposure = 0.15f, Vignette = 0.12f,
            Filter = new Color(0.9f, 0.96f, 1.06f),
        };

        /// <summary>Host, at the start of a round on the metro (from StartHazards): the trains' timetable starts afresh.</summary>
        void StartMetroHazards()
        {
            metroClockSet = false;
            metroLastTrench = -1;
        }

        /// <summary>
        /// Host, every Tick while the metro is played: a train through one trench, then the other, every 12-18 s (each
        /// trench every 25-35 s); 3 s of bells first. The rig plays it on every machine from the replicated hazard.
        /// </summary>
        void TickMetroHazards()
        {
            var net = PartyModeNet.Instance;
            if (!net || !MapShown) return;
            if (!metroClockSet)
            {
                metroTrains.Reset(first: 9f);
                metroClockSet = true;
            }
            if (!metroTrains.Due) return;
            int trench = metroLastTrench > 0 ? -1 : 1;
            metroLastTrench = trench;
            float speed = Random.Range(22f, 27f);
            metroTrains.Start(new ArenaHazard
            {
                Kind = BombMetroRig.TrainKind, Warn = BombMetroRig.WarnSeconds, Duration = BombMetroRig.PassSeconds(speed),
                A = new Vector3(trench, Random.value < 0.5f ? 1f : -1f, speed), B = MetroCenter,
            });
        }

        /// <summary>The bots' road graph over the metro: hall, crossings, car lanes and their ramps, platforms, stair ramps, mezzanines.</summary>
        BotNavGraph MetroNavigation()
        {
            Physics.SyncTransforms();
            var points = new List<Vector3>();
            void P(float x, float z, float y = 0f) => points.Add(MAt(x, z, y + 0.5f));
            for (int k = 0; k < 8; k++)
            {
                float a = (k * 45f + 22.5f) * Mathf.Deg2Rad;
                P(Mathf.Sin(a) * 8f, Mathf.Cos(a) * 6.5f);
            }
            foreach (float x in new[] { -62f, -45f, -30f, -15f, 0f, 15f, 30f, 45f, 62f })
                foreach (float z in new[] { -11f, 0f, 11f })
                    if (!(Mathf.Abs(x) < 1f && Mathf.Abs(z) < 1f)) P(x, z);
            foreach (float t in new[] { -1f, 1f })
            {
                foreach (float cx in MetroCrossingX) P(cx, t * 25f);
                foreach (float x in new[] { -48f, -32f, -16f, 0f, 16f, 32f, 48f }) P(x, t * 22.5f, -MetroDepth);
                foreach (float s in new[] { -1f, 1f })
                {
                    P(s * 58f, t * 22.5f, -MetroDepth * 0.5f);
                    P(s * 67f, t * 22.5f);
                }
                foreach (float x in new[] { -60f, -30f, 0f, 30f, 60f }) P(x, t * 27.5f, -MetroDepth);
                foreach (float x in new[] { -62f, -44f, -34f, -12f, 0f, 12f, 34f, 44f, 62f })
                {
                    P(x, t * 37f);
                    P(x, t * 46.5f);
                }
                foreach (float s in new[] { -1f, 1f })
                {
                    P(s * MetroRampX, t * 36.5f, 0.4f);
                    P(s * MetroRampX, t * 47.5f, 3.1f);
                }
                foreach (float x in new[] { -60f, -45f, -30f, -15f, 0f, 15f, 30f, 45f, 60f })
                {
                    P(x, t * 55f, MetroMezzHeight);
                    P(x, t * 64f, MetroMezzHeight);
                }
            }
            // Short links only: a long one would run straight over a trench.
            return new BotNavGraph(points, 20f);
        }
    }
}
