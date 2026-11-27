using CarParty.Localization;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// DYNO's "Ar-Ge Laboratuvarı": a clean white OEM test lab, built in code for 1-8 bays with no scene. The bays stand in
    /// a semicircle (<see cref="DynoLabLayout"/>) round a drum: its lower band carries each bay's scoreboard facing that
    /// bay, a key panel on it turns to the player of this machine, and on top of it sits the glass control room with its
    /// engineers. The far half of the round hall holds the wind tunnel, instrument cabinets and a prototype on a
    /// turntable. A robot arm stands at each bay's side. The hall is closed: floor, a ring of wall colliders and a ceiling,
    /// and the mode's own fall check under it all.
    /// It hands the mode a normal <see cref="DynoHallView"/> (<see cref="View"/>), so the stations are the same parts as in
    /// the workshop's scenes; only their places and turns differ, which is what <see cref="Arrange"/> does after
    /// <see cref="DynoHallView.Configure"/>. Art: ArtSource/Maps/_build/DynoLab.py.
    /// </summary>
    public class DynoLabHall : MonoBehaviour
    {
        // The drum: dark band radius 5.2 m, scoreboards at local y 2.05-5.05 in the bay's own space.
        const float DrumRadius = 5.2f;
        const float ColumnBottom = 2.05f, ColumnHeight = 3f, ColumnDepth = 0.1f;
        const float ColumnFront = DynoLabLayout.Radius - DrumRadius - 0.12f; // the column's face, in the bay's +Z: r = 5.32 m
        const float DrumTop = 7.7f, ControlHeight = 5.6f, GlassBottom = 0.75f, GlassHeight = 2.25f;

        // The bar on the column (world place from the mode, through these).
        public const float BarBottom = 2.9f, BarHeight = 1.3f;

        // Front to back on a column, 2 cm apart so nothing shares a plane: peak line, labels, bar, column's face.
        const float BarOffset = 0.05f, PeakOffset = 0.08f, ColumnLabelOffset = 0.1f;

        // The key panel, in its rig's space (at the drum's middle, turned as the bay it shows to: the bay is at -Z).
        const float PanelFrontR = 5.6f, PanelCentreY = 6.45f;
        const float KeysY = 6.55f, TopLineY = 7.22f, TimerY = 5.92f, BottomLineY = 5.56f;
        const float TimerBackOffset = 0.015f, TimerFillOffset = 0.05f, TextOffset = 0.08f;
        const float TimerWidth = 7.8f;

        static readonly Color White = new(0.949f, 0.949f, 0.969f);  // #F2F2F7
        static readonly Color Tile = new(0.902f, 0.902f, 0.922f);   // #E6E6EB
        static readonly Color Dark = new(0.122f, 0.122f, 0.141f);   // #1F1F24
        static readonly Color Steel = new(0.788f, 0.804f, 0.824f);  // #C9CDD2
        static readonly Color Blue = new(0.149f, 0.298f, 0.698f);   // #264CB2
        static readonly Color SignBlue = new(0.1f, 0.25f, 0.62f);

        public DynoHallView View { get; private set; }
        public DynoLabRig Rig { get; private set; }

        Transform qteRig;
        Vector3 centre;
        int activeCount = 1;

        // ================= What the mode asks =================

        public Vector3 BayCenter(int bay, int count) => centre + DynoLabLayout.BayOffset(bay, count);
        public Quaternion BayRotation(int bay, int count) => DynoLabLayout.BayRotation(bay, count);

        /// <summary>A place in the bay's own space, in the world: how the mode hangs the bar and peak line on the bay's column.</summary>
        public Vector3 BayPoint(int bay, int count, Vector3 local) => BayCenter(bay, count) + BayRotation(bay, count) * local;

        public static float BarZ => ColumnFront - BarOffset;
        public static float PeakZ => ColumnFront - PeakOffset;

        public Vector3 KeysPosition => qteRig.TransformPoint(new Vector3(0f, KeysY, -PanelFrontR - TextOffset));
        public Vector3 TimerPosition => qteRig.TransformPoint(new Vector3(0f, TimerY, -PanelFrontR - TimerFillOffset));
        /// <summary>The panel's own "to the right", for the key strip's slide.</summary>
        public Vector3 PanelRight => qteRig.right;

        /// <summary>After <see cref="DynoHallView.Configure"/>: the active stations to their places on the arc.</summary>
        public void Arrange(int count)
        {
            activeCount = Mathf.Clamp(count, 1, DynoLabLayout.Capacity);
            var bays = View.Bays;
            for (int i = 0; i < bays.Length; i++)
            {
                if (i >= activeCount) continue;
                bays[i].transform.SetLocalPositionAndRotation(DynoLabLayout.BayOffset(i, activeCount), DynoLabLayout.BayRotation(i, activeCount));
            }
        }

        /// <summary>The key panel looks at this machine's player (each machine has its own view of it). Below 0: the middle.</summary>
        public void FacePlayerBay(int bay)
        {
            if (!qteRig) return;
            qteRig.localRotation = bay >= 0 ? DynoLabLayout.BayRotation(bay, activeCount) : Quaternion.identity;
        }

        public void FocusPose(int bay, int count, out Vector3 position, out Vector3 lookAt) => DynoLabLayout.FocusPose(centre, bay, count, out position, out lookAt);
        public void WidePose(out Vector3 position, out Vector3 lookAt) => DynoLabLayout.WidePose(centre, out position, out lookAt);

        // ================= The building =================

        /// <summary>Builds the whole hall at <see cref="DynoLabLayout.Centre"/>, on every machine alike; destroy its GameObject to take it down.</summary>
        public static DynoLabHall Build()
        {
            var root = ArenaKit.Root("DynoLab");
            root.position = DynoLabLayout.Centre;
            var lab = root.gameObject.AddComponent<DynoLabHall>();
            lab.centre = root.position;
            lab.Rig = root.gameObject.AddComponent<DynoLabRig>();
            lab.View = root.gameObject.AddComponent<DynoHallView>(); // no bays yet: its Awake does nothing
            lab.View.BayWidth = 4.6f;
            lab.BuildShell(root);
            var radar = lab.BuildHub(root);
            var (rotor, proto) = lab.BuildFarSide(root);
            var lampMaterial = ArenaKit.Glow(new Color(0.3f, 0.95f, 1f), 2f);
            lab.BuildStations(root, lampMaterial);
            lab.BuildPanel(root);
            lab.Rig.SetParts(rotor, proto, radar, lampMaterial);
            lab.BuildLights(root);
            return lab;
        }

        // ---- Local helpers: the kit's calls work in world places, the lab thinks in its parents' own space ----

        static GameObject Box(Transform parent, string name, Vector3 local, Vector3 size, Color color, string art, bool shadows = true, Quaternion? turn = null)
        {
            Quaternion r = turn ?? Quaternion.identity;
            var go = ArenaKit.Box(parent, name, parent.TransformPoint(local), size, color, parent.rotation * r, collider: false, art: art);
            if (!shadows)
                foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Transform Empty(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        static void Solid(Transform parent, string name, Vector3 local, Vector3 size, Quaternion? turn = null)
        {
            var t = Empty(parent, name, local);
            t.localRotation = turn ?? Quaternion.identity;
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }

        // ---- The hall: floor, walls, ceiling ----

        void BuildShell(Transform root)
        {
            // The floor's top is at the hall's y = 0 (a 1 m thick box, collider included), and reaches past the wall's foot.
            var floor = ArenaKit.Box(root, "Floor", root.TransformPoint(new Vector3(0f, -0.5f, 0f)), new Vector3(66.4f, 1f, 66.4f), Tile, art: "DynoLabFloor");
            floor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Seen from inside only. It casts no shadow: the sun comes through it, for the cars' soft shadows.
            Box(root, "Shell", new Vector3(0f, DynoLabLayout.HallHeight * 0.5f, 0f), new Vector3(66f, DynoLabLayout.HallHeight, 66f), White, "DynoLabShell", shadows: false);

            // Colliders: a ring of 24 boxes whose inner faces are on the wall (r = 33), full height, and the ceiling.
            const int Segments = 24;
            const float Thick = 2f;
            float r = DynoLabLayout.WallRadius + Thick * 0.5f;
            float width = 2f * (DynoLabLayout.WallRadius + Thick) * Mathf.Tan(Mathf.PI / Segments) + 0.2f;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * 360f / Segments;
                Quaternion turn = Quaternion.Euler(0f, a, 0f);
                Solid(root, "WallCollider", turn * Vector3.forward * r + Vector3.up * 8f, new Vector3(width, 18f, Thick), turn);
            }
            Solid(root, "CeilingCollider", Vector3.up * (DynoLabLayout.HallHeight + 1f), new Vector3(70f, 2f, 70f));

            // Lettering on the walls: short lines, so that their straight ends stay in front of the round wall.
            // On the walls the bays look at across the drum: the far half, and round to both sides.
            Sign(root, -27f, "AR-GE", 0.3f, 5.9f);
            Sign(root, 27f, "AERODİNAMİK", 0.17f, 6.1f);
            Sign(root, -62f, "TEST HÜCRESİ", 0.17f, 6.1f);
            Sign(root, 62f, "EMİSYON", 0.17f, 6.1f);
            Sign(root, -97f, "GÜÇ ÖLÇÜM", 0.17f, 6.1f);
            Sign(root, 97f, "AR-GE", 0.3f, 5.9f);
        }

        // At the compass angle a (0 = far wall, +Z), on the wall, read from the hall's middle.
        static void Sign(Transform root, float a, string text, float size, float y)
        {
            Quaternion turn = Quaternion.Euler(0f, a, 0f);
            Vector3 p = root.TransformPoint(turn * Vector3.forward * 32.3f + Vector3.up * y);
            ArenaKit.Label(root, "WallSign", p, root.rotation * turn, text, size, SignBlue);
        }

        // ---- The hub: the screen drum, the control room on it, the radar on that ----

        Transform BuildHub(Transform root)
        {
            // Props without bottom faces sink a centimetre into the floor. The collider is well inside the model.
            Box(root, "ScreenDrum", new Vector3(0f, DrumTop * 0.5f - 0.01f, 0f), new Vector3(12f, DrumTop, 12f), Dark, "DynoLabScreen");
            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "DrumCollider";
            core.transform.SetParent(root, false);
            core.transform.localPosition = new Vector3(0f, DrumTop * 0.5f, 0f);
            core.transform.localScale = new Vector3(DrumRadius * 2f, DrumTop * 0.5f, DrumRadius * 2f);
            Destroy(core.GetComponent<MeshRenderer>());

            Box(root, "ControlRoom", new Vector3(0f, DrumTop + ControlHeight * 0.5f, 0f), new Vector3(12.8f, ControlHeight, 12.8f), White, "DynoLabControl");
            var glass = Box(root, "ControlGlass", new Vector3(0f, DrumTop + GlassBottom + GlassHeight * 0.5f, 0f), new Vector3(11.64f, GlassHeight, 11.64f), Steel, "DynoLabGlass", shadows: false);
            var pane = ArenaKit.Fade(new Color(0.62f, 0.86f, 1f, 0.22f));
            foreach (var renderer in glass.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = pane;

            // On the room's roof (its top disc at 4.4 m above the drum's top): the radar turns about its own middle.
            // It stands 1.15 m off the mast, its bar 1 m to a side, clear of the mast and the roof's two pods.
            var radar = Empty(root, "Radar", new Vector3(0f, DrumTop + 4.39f, -1.15f));
            Box(radar, "Dish", new Vector3(0f, 0.36f, 0f), new Vector3(0.2f, 0.72f, 2f), White, "DynoLabDish");
            return radar;
        }

        // ---- The far half of the hall: the wind tunnel, cabinets, the prototype ----

        (Transform rotor, Transform proto) BuildFarSide(Transform root)
        {
            // The tunnel against the far wall (its back at z = 32.9, its rotor in its tube, 3.8 m from the wall).
            const float TunnelZ = 30.4f;
            Box(root, "WindTunnel", new Vector3(0f, 6.5f - 0.01f, TunnelZ), new Vector3(16f, 13f, 5f), White, "DynoLabTunnel");
            var rotor = Box(root, "TunnelRotor", new Vector3(0f, 6.5f, TunnelZ + 0.5f), new Vector3(9.6f, 9.6f, 0.6f), Steel, "DynoLabTunnelRotor");

            // Instrument cabinets along the far half's wall, looking in; their backs' corners stay in front of it (r = 32.6).
            const float CabinetR = 32.0f;
            foreach (float a in new[] { -66f, -58f, -50f, -42f, 42f, 50f, 58f, 66f, -86f, -94f, 86f, 94f })
            {
                Quaternion turn = Quaternion.Euler(0f, a, 0f);
                Box(root, "Cabinet", turn * Vector3.forward * CabinetR + Vector3.up * (1.7f - 0.01f), new Vector3(2.4f, 3.4f, 1.13f), White, "DynoLabRack", turn: turn);
            }

            // The prototype on its turntable, in the far half, seen past the drum from the bays in the middle.
            var table = Empty(root, "Prototypes", Vector3.zero);
            Transform protoTurn = null;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 at = new(side * 18.5f, 0f, 14f);
                Box(table, "Turntable", at + Vector3.up * (0.09f - 0.01f), new Vector3(6f, 0.18f, 6f), Steel, "DynoLabTurntable");
                if (side > 0f)
                {
                    protoTurn = Empty(table, "ProtoTurn", at + Vector3.up * 0.17f);
                    Box(protoTurn, "Proto", Vector3.up * 0.7f, new Vector3(2f, 1.4f, 4.6f), Dark, "DynoLabProto");
                }
                else
                {
                    // On the other table: the test engineers' rig, a robot arm working on nothing yet.
                    var arm = Empty(table, "ShowRobot", at + Vector3.up * 0.17f);
                    BuildRobot(arm, Vector3.zero, 2.1f);
                }
            }
            return (rotor.transform, protoTurn);
        }

        // ---- The stations ----

        void BuildStations(Transform root, Material lamp)
        {
            var stations = new DynoBayView[DynoLabLayout.Capacity];
            for (int i = 0; i < stations.Length; i++)
                stations[i] = BuildStation(root, i, lamp);
            View.Bays = stations;
        }

        DynoBayView BuildStation(Transform root, int index, Material lamp)
        {
            var station = Empty(root, $"Station_{index + 1:00}", Vector3.zero);
            var view = station.gameObject.AddComponent<DynoBayView>();

            // The deck is 7.8 m long, 0.34 m high, no bottom, its middle 0.4 m ahead of the bay's: from -3.5 to +4.3.
            Box(station, "Deck", new Vector3(0f, 0.17f - 0.01f, 0.4f), new Vector3(3.3f, 0.34f, 7.8f), White, "DynoLabBay");
            Solid(station, "DeckCollision", new Vector3(0f, 0.18f, -0.15f), new Vector3(2.9f, 0.28f, 5.8f));

            // Two drums an axle, as in the workshop's stations; each spins on its own X. The mode moves each axle's group
            // under the car's wheels, along the bay's own Z.
            view.RearRoller = Axle(station, "RearAxleRollers", -1.25f);
            view.FrontRoller = Axle(station, "FrontAxleRollers", 1.25f);

            // The cooling fan on the deck's front pad: the rotor's middle 0.95 m over the deck, in the housing's hole.
            const float FanZ = 3.8f, DeckTop = 0.34f;
            Box(station, "FanHousing", new Vector3(0f, DeckTop + 1.075f - 0.01f, FanZ), new Vector3(1.9f, 2.15f, 0.8f), White, "DynoLabFan");
            var rotor = Box(station, "FanRotor", new Vector3(0f, DeckTop + 0.95f - 0.01f, FanZ - 0.1f), new Vector3(1.36f, 1.36f, 0.14f), Steel, "DynoLabFanRotor");
            view.FanRotor = rotor.transform;

            // Status strips on the rails, 5 mm clear of the deck's top.
            view.StripLeft = Strip(station, "StripLeft", -1.45f);
            view.StripRight = Strip(station, "StripRight", 1.45f);

            // The robot arm in the gap on the bay's right, halfway to the next bay on the arc.
            float half = DynoLabLayout.StepDegrees * 0.5f * Mathf.Deg2Rad;
            Vector3 gap = new(DynoLabLayout.Radius * Mathf.Sin(half), 0f, DynoLabLayout.Radius * (1f - Mathf.Cos(half)));
            var head = BuildRobot(station, gap, index * 1.37f);
            var tip = ArenaKit.Box(head, "ProbeLamp", head.TransformPoint(new Vector3(0f, 0.52f, 0f)), new Vector3(0.1f, 0.06f, 0.1f), Color.white, head.rotation, collider: false);
            var tipRenderer = tip.GetComponent<Renderer>();
            tipRenderer.sharedMaterial = lamp;
            tipRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The bay's scoreboard on the drum, in the bay's own space (the drum is straight ahead along its +Z).
            float columnZ = ColumnFront + ColumnDepth * 0.5f;
            Box(station, "Column", new Vector3(0f, ColumnBottom + ColumnHeight * 0.5f, columnZ), new Vector3(1.8f, ColumnHeight, ColumnDepth), Dark, "DynoLabColumn", shadows: false);
            float labelZ = ColumnFront - ColumnLabelOffset;
            view.HpLabel = ArenaKit.Label(station, "BayHp", station.TransformPoint(new Vector3(0f, 4.65f, labelZ)), station.rotation, "—", 0.05f, Color.white);
            view.NameLabel = ArenaKit.Label(station, "BayName", station.TransformPoint(new Vector3(0f, 2.45f, labelZ)), station.rotation, "—", 0.04f, new Color(0.7f, 0.85f, 1f));
            var fill = Box(station, "BarFill", new Vector3(0f, BarBottom, BarZ), new Vector3(1.2f, 0.08f, 0.04f), new Color(0.16f, 0.72f, 1f), null, shadows: false);
            var peak = Box(station, "BarPeak", new Vector3(0f, BarBottom, PeakZ), new Vector3(1.32f, 0.04f, 0.02f), new Color(1f, 0.88f, 0.28f), null, shadows: false);
            view.BarFill = fill.transform;
            view.BarRenderer = fill.GetComponent<Renderer>();
            view.PeakMarker = peak.transform;
            view.PeakRenderer = peak.GetComponent<Renderer>();

            station.gameObject.SetActive(false);
            return view;
        }

        Renderer Strip(Transform station, string name, float x)
        {
            var strip = Box(station, name, new Vector3(x, 0.34f + 0.015f, -0.25f), new Vector3(0.06f, 0.02f, 6.5f), new Color(0.16f, 0.72f, 1f), null, shadows: false);
            return strip.GetComponent<Renderer>();
        }

        static Transform Axle(Transform station, string name, float z)
        {
            var axle = Empty(station, name, new Vector3(0f, 0.38f, z));
            foreach (float dz in new[] { -0.23f, 0.23f })
            {
                var drum = Empty(axle, "Drum", new Vector3(0f, 0f, dz));
                var capsule = drum.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = 0;
                capsule.radius = 0.23f;
                capsule.height = 2.35f;
                // The look is a scaled child: a collider on a scaled shape would be scaled with it.
                Box(drum, "DrumLook", Vector3.zero, new Vector3(2.3f, 0.46f, 0.46f), Steel, "DynoLabDrum");
            }
            return axle;
        }

        // A robot arm standing at parent-space "at": base, turret, arm, forearm, head; returns the wrist (the head's hinge).
        Transform BuildRobot(Transform parent, Vector3 at, float phase)
        {
            var robot = Empty(parent, "Robot", at);
            Box(robot, "RobotBase", new Vector3(0f, 0.35f - 0.01f, 0f), new Vector3(1.1f, 0.7f, 1.1f), White, "DynoLabRobotBase");
            var turret = Empty(robot, "Turret", new Vector3(0f, 0.7f, 0f));
            Box(turret, "RobotTurret", new Vector3(0f, 0.31f, 0f), new Vector3(0.68f, 0.62f, 0.68f), White, "DynoLabRobotTurret");
            var shoulder = Empty(turret, "Shoulder", new Vector3(0f, 0.45f, 0f));
            Box(shoulder, "RobotArm", new Vector3(0f, 0.75f, 0f), new Vector3(0.46f, 1.62f, 0.46f), White, "DynoLabRobotArm");
            var elbow = Empty(shoulder, "Elbow", new Vector3(0f, 1.5f, 0f));
            Box(elbow, "RobotFore", new Vector3(0f, 0.6f, 0f), new Vector3(0.36f, 1.32f, 0.36f), White, "DynoLabRobotFore");
            var wrist = Empty(elbow, "Wrist", new Vector3(0f, 1.2f, 0f));
            Box(wrist, "RobotHead", new Vector3(0f, 0.24f, 0f), new Vector3(0.34f, 0.5f, 0.34f), White, "DynoLabRobotHead");
            Rig.AddRobot(turret, shoulder, elbow, wrist, phase);
            return wrist;
        }

        // ---- The key panel: one rig, turned on each machine to its own player ----

        void BuildPanel(Transform root)
        {
            qteRig = Empty(root, "KeyPanel", Vector3.zero);
            // The model's front is 0.8 m in front of its middle (struts run back into the drum behind it).
            Box(qteRig, "Panel", new Vector3(0f, PanelCentreY, -PanelFrontR + 0.8f), new Vector3(9.2f, 2.4f, 1.6f), Dark, "DynoLabQtePanel", shadows: false);
            Vector3 Text(float y) => qteRig.TransformPoint(new Vector3(0f, y, -PanelFrontR - TextOffset));
            View.QteLeft = ArenaKit.Label(qteRig, "QteLeft", Text(TopLineY), qteRig.rotation, "♥ ♥ ♥   ·   " + Loc.T("hud.dyno.gear", ("a", 1)) + "   ·   " + Loc.T("hud.dyno.streak", ("a", 0)), 0.04f, new Color(0.62f, 0.95f, 1f));
            View.QteKeys = ArenaKit.Label(qteRig, "QteKeys", Text(KeysY), qteRig.rotation, Loc.T("hud.dyno.ready"), 0.08f, Color.white);
            View.QteRight = ArenaKit.Label(qteRig, "QteRight", Text(BottomLineY), qteRig.rotation, Loc.T("hud.dyno.now", ("a", 0)) + "   ·   " + Loc.T("hud.dyno.peak", ("a", 0)), 0.04f, new Color(1f, 0.89f, 0.48f));
            Box(qteRig, "TimerBack", new Vector3(0f, TimerY, -PanelFrontR - TimerBackOffset), new Vector3(TimerWidth + 0.14f, 0.26f, 0.02f), new Color(0.04f, 0.05f, 0.08f), null, shadows: false);
            var fill = Box(qteRig, "TimerFill", new Vector3(0f, TimerY, -PanelFrontR - TimerFillOffset), new Vector3(TimerWidth, 0.18f, 0.025f), new Color(0.3f, 0.95f, 0.48f), null, shadows: false);
            View.TimerFill = fill.transform;
            View.TimerRenderer = fill.GetComponent<Renderer>();
            View.TimerWidth = TimerWidth;
        }

        // ---- Light: a bright, cool, clean hall ----

        void BuildLights(Transform root)
        {
            foreach (var at in new[] { new Vector3(0f, 12.5f, -16f), new Vector3(-16f, 12.5f, 8f), new Vector3(16f, 12.5f, 8f) })
            {
                var t = Empty(root, "HallLight", at);
                var light = t.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 42f;
                light.intensity = 1.5f;
                light.color = new Color(0.96f, 0.98f, 1f);
                light.shadows = LightShadows.None;
            }
            // Sun high and from the bays' side: the drum's shadow falls on the far half, away from the cars.
            root.gameObject.AddComponent<DriftAtmosphere>().Within(120f).ClearToSky().Sky(Fx.SkyStyle.Indoor).Configure(
                new Vector3(68f, 18f, 0f), new Color(1f, 0.99f, 0.97f), 1.0f,
                new Color(0.9f, 0.93f, 0.97f), 0.0012f, new Color(0.9f, 0.93f, 0.97f),
                new Color(0.86f, 0.9f, 0.97f), new Color(0.82f, 0.85f, 0.9f), new Color(0.6f, 0.63f, 0.7f), 1.15f);
        }
    }
}
