using CarParty.Localization;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What <see cref="DynoMode"/> asks a hall whose bays are not one straight row along X (docs/MapPlan.md 3.22). The mode
    /// keeps its rules, rollers and telemetry; only where things stand comes from here.
    /// </summary>
    public interface IDynoSanayiLayout
    {
        /// <summary>Puts the bays and screen columns for this many players, after <see cref="DynoHallView.Configure"/>.</summary>
        void ApplyLayout(int count);
        /// <summary>World pose of a bay: at its middle, on the floor, looking the way its car looks.</summary>
        Pose BayPose(int bay, int count);
        /// <summary>World point at the foot of the bay's power bar on the screen.</summary>
        Vector3 ColumnBase(int bay, int count);
        float ColumnBarHeight { get; }
        float TimerHeight { get; }
        /// <summary>World camera poses: the player's own view of its bay and the screen, and the wide start of the intro.</summary>
        void CameraPoses(int bay, int count, out Vector3 focusPos, out Vector3 focusLook, out Vector3 sweepPos, out Vector3 sweepLook);
    }

    /// <summary>
    /// DYNO "Mahalle Sanayisi", built at runtime for 1-8 players (no scenes per player count): a street of small shops at
    /// evening, four a side and facing each other across the road, each car half out of its usta's door with its nose to
    /// its rival across the street. The board stands on scaffolding at the street's +Z end, so every camera looks up the
    /// street at it. Shops without a player keep their shutters down; the players' roll up as the countdown starts.
    /// Models: ArtSource/Maps/_build/DynoSanayi.py.
    /// </summary>
    public class DynoSanayiHall : DynoHallView, IDynoSanayiLayout
    {
        // The street (metres from the hall's root, which is on the road's top, in the middle of the eight shops).
        const float DoorX = 6.6f, RowFirstZ = 7.5f, RowStep = 5f;
        const float DoorHeight = 3.4f, ShutterZ = -0.12f;
        // The board: its face at z = 16.85, x +-8.5, y 4.2 .. 12.2 (the model's numbers); things on it stand off in front.
        const float ScreenFaceZ = 16.85f, ScreenTop = 12.2f, ScreenBottom = 4.2f, ScreenHalf = 8.5f;
        const float BarFootY = 5.25f, BarHeight = 2.4f, BarZ = 16.74f, LabelZ = 16.66f;
        const float ColumnSpan = 16f, ColumnMax = 3.2f;
        const float ShutterHalfOpen = 0.75f;

        static readonly string[] ShopNames =
        {
            "HASAN USTA OTO TAMİR", "KARDEŞLER EGZOZ", "YILMAZ LASTİK", "ÖZDEMİR KAPORTA",
            "ŞİMŞEK OTO ELEKTRİK", "DOĞAN TURBO", "ÇELİK RADYATÖR", "BİRLİK MEKANİK",
            "SAĞLAM AMORTİSÖR", "ÖZGÜR YAĞ DEĞİŞİM", "USTA FREN", "MERT ŞANZIMAN", "EFE OTO CAM", "AKIN ROT BALANS",
        };
        static readonly string[] ShopTrades =
        {
            "TAMİR", "EGZOZ", "LASTİK", "KAPORTA", "ELEKTRİK", "TURBO", "RADYATÖR", "MOTOR",
            "AMORTİSÖR", "YAĞ", "FREN", "ŞANZIMAN", "CAM", "BALANS",
        };

        Transform art;
        DynoBayView[] views;
        Transform[] columns;
        TextMesh[] columnHp, columnName;
        Transform[] shutters, lampPivots;
        GameObject[] closedLabels;
        readonly float[] open = new float[8];
        readonly float[] lampPhase = new float[8];
        bool laidOut;
        float rollStartedAt = -1f;
        Material[] flickers;
        float[] flickerSeed;
        Color[] flickerColor;
        Transform[] steam;
        Material[] steamMat;
        Vector3 steamFrom;
        Material paint;
        Font paintFont;

        // ---- where things are

        static int Side(int bay) => bay % 2 == 0 ? -1 : 1;
        static float RowZ(int row) => RowFirstZ - row * RowStep;
        static Quaternion Facing(int side) => Quaternion.LookRotation(new Vector3(-side, 0f, 0f));
        static Vector3 BayLocal(int bay) => new(Side(bay) * DoorX, 0f, RowZ(bay / 2));

        public Pose BayPose(int bay, int count) =>
            new(transform.position + BayLocal(bay), Facing(Side(bay)));

        // Left shops' columns on the board's left, right shops' on its right, nearest shop first on each side.
        float ColumnX(int bay, int count)
        {
            int left = (count + 1) / 2;
            int place = bay % 2 == 0 ? bay / 2 : left + bay / 2;
            return (place - (count - 1) * 0.5f) * ColumnWidth(count);
        }

        static float ColumnWidth(int count) => Mathf.Min(ColumnMax, ColumnSpan / Mathf.Max(1, count));

        public Vector3 ColumnBase(int bay, int count) => transform.position + new Vector3(ColumnX(bay, count), BarFootY, BarZ);

        public float ColumnBarHeight => BarHeight;

        public float TimerHeight => 0.18f;

        public void CameraPoses(int bay, int count, out Vector3 focusPos, out Vector3 focusLook, out Vector3 sweepPos, out Vector3 sweepLook)
        {
            Vector3 o = transform.position;
            int side = Side(bay);
            int row = bay / 2;
            float z = RowZ(row);
            // From the middle of the road, back along the street: the near shops further back, or the board would not fit.
            float back = row == 0 ? 9.5f : row == 1 ? 8f : row == 2 ? 7.5f : 7f;
            Vector3 eye = o + new Vector3(side * 1f, 3f, z - back);
            focusPos = eye;

            // Aimed at the middle of what must show: the car, nose to tail, and the whole board.
            float yawMin = float.MaxValue, yawMax = float.MinValue, pitchMin = float.MaxValue, pitchMax = float.MinValue;
            void See(Vector3 local)
            {
                Vector3 d = o + local - eye;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                yawMin = Mathf.Min(yawMin, yaw);
                yawMax = Mathf.Max(yawMax, yaw);
                pitchMin = Mathf.Min(pitchMin, pitch);
                pitchMax = Mathf.Max(pitchMax, pitch);
            }
            See(new Vector3(side * 4.3f, 0.1f, z));
            See(new Vector3(side * 8.9f, 0.1f, z));
            See(new Vector3(-ScreenHalf, ScreenBottom, ScreenFaceZ));
            See(new Vector3(ScreenHalf, ScreenBottom, ScreenFaceZ));
            See(new Vector3(-ScreenHalf, ScreenTop, ScreenFaceZ));
            See(new Vector3(ScreenHalf, ScreenTop, ScreenFaceZ));
            focusLook = eye + Quaternion.Euler(-(pitchMin + pitchMax) * 0.5f, (yawMin + yawMax) * 0.5f, 0f) * Vector3.forward * 12f;

            // Up high at the street's far end: all eight shops and the board.
            sweepPos = o + new Vector3(0f, 6.5f, -17f);
            sweepLook = o + new Vector3(0f, 3.4f, 8f);
        }

        // ---- building

        /// <summary>Builds the street at <paramref name="center"/>; give the hall's own <see cref="DynoHallView.Configure"/> to the mode as usual.</summary>
        public static DynoSanayiHall Build(Vector3 center)
        {
            var go = new GameObject("DynoSanayiHall");
            go.transform.position = center;
            var hall = go.AddComponent<DynoSanayiHall>();
            hall.Construct(center);
            return hall;
        }

        /// <summary>Takes everything down (the hall and the street art beside it).</summary>
        public void Teardown()
        {
            // Off now, not at the frame's end: its atmosphere gives the light back before the next map's takes it over.
            if (art)
            {
                art.gameObject.SetActive(false);
                Destroy(art.gameObject);
            }
            if (paint) Destroy(paint);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Construct(Vector3 center)
        {
            // The art beside the hall, not under it: DynoHallView.Configure walks everything under it.
            art = ArenaKit.Root("DynoSanayiStreet");
            art.position = center;

            BayWidth = 5f;
            EndWidth = 0f;
            QteKeyPosition = new Vector3(0f, 9.65f, LabelZ);
            TimerPosition = new Vector3(0f, 8.85f, 16.74f);
            // IsModular: the mode then takes the board's key and timer places from the two fields above.
            var flag = new GameObject("ModularFlag").transform;
            flag.SetParent(transform, false);
            StructureSlices = new[] { flag };

            Air(center);
            Ground(center);
            Board(center);

            shutters = new Transform[8];
            closedLabels = new GameObject[8];
            lampPivots = new Transform[8];
            views = new DynoBayView[8];
            columns = new Transform[8];
            columnHp = new TextMesh[8];
            columnName = new TextMesh[8];
            var glows = new System.Collections.Generic.List<(Material m, Color c)>();
            for (int bay = 0; bay < 8; bay++)
            {
                views[bay] = BuildBay(bay, center);
                BuildColumn(bay, center);
                lampPhase[bay] = bay * 1.7f;
            }
            Bays = views;
            // Eight playable shops and six more up the street behind the cameras' backs.
            for (int row = 0; row < 7; row++)
                for (int s = 0; s < 2; s++)
                    Shop(row * 2 + s, row, s == 0 ? -1 : 1, center, glows);
            flickers = new Material[glows.Count];
            flickerSeed = new float[glows.Count];
            flickerColor = new Color[glows.Count];
            for (int i = 0; i < glows.Count; i++)
            {
                flickers[i] = glows[i].m;
                flickerColor[i] = glows[i].c;
                flickerSeed[i] = i * 3.73f;
            }
            Props(center);
        }

        // Evening: a low orange sun from behind the cameras, mauve air and sky, warm ground bounce.
        void Air(Vector3 center)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(art, false);
            at.transform.position = center;
            at.AddComponent<Fx.DriftAtmosphere>().Within(400f).ClearToSky()
                .Configure(new Vector3(13f, 24f, 0f), new Color(1f, 0.6f, 0.34f), 0.85f, new Color(0.6f, 0.43f, 0.47f), 0.0028f,
                    new Color(0.56f, 0.4f, 0.5f), new Color(0.42f, 0.4f, 0.6f), new Color(0.62f, 0.46f, 0.42f), new Color(0.22f, 0.2f, 0.24f), 1f);
        }

        // Text painted on the street's things. ArenaKit's labels draw over everything (the name-tag font shader): right for
        // the board, wrong for fourteen shop signs seen through each other, so these go behind what stands in front of them.
        TextMesh Painted(string name, Vector3 at, Quaternion rotation, string text, float size, Color colour)
        {
            var label = ArenaKit.Label(art, name, at, rotation, text, size, colour);
            if (!paint)
            {
                var shader = Shader.Find("CarParty/Text3D");
                if (!shader) return label;
                paint = new Material(shader) { mainTexture = label.font.material.mainTexture };
                paintFont = label.font;
            }
            label.GetComponent<MeshRenderer>().sharedMaterial = paint;
            return label;
        }

        GameObject Dress(Transform parent, string name, Vector3 at, Vector3 size, Color colour, Quaternion? rotation = null, string key = null) =>
            ArenaKit.Box(parent, name, at, size, colour, rotation, collider: false, art: key);

        void Ground(Vector3 center)
        {
            // Under the model; the collider's top is the road's top (y = 0), the marks a little above it.
            Dress(art, "Street", center + new Vector3(0f, -0.132f, -3f), new Vector3(44f, 0.336f, 50f), new Color(0.2f, 0.2f, 0.22f), key: "DynoSanayiStreet");
            var floor = new GameObject("FloorCollider");
            floor.transform.SetParent(art, false);
            floor.transform.position = center + new Vector3(0f, -0.5f, -3f);
            floor.AddComponent<BoxCollider>().size = new Vector3(60f, 1f, 60f);
            // Far below: the land round it (nothing else there, 2 m under anything).
            ArenaKit.Box(art, "Land", center + new Vector3(0f, -6.5f, 0f), new Vector3(420f, 1f, 420f), new Color(0.14f, 0.12f, 0.14f), collider: false);
            // Nobody leaves: the cars stay on their rollers, but a bad drop never reaches an edge.
            void Shell(string name, Vector3 local, Vector3 size)
            {
                var wall = new GameObject(name);
                wall.transform.SetParent(art, false);
                wall.transform.position = center + local;
                wall.AddComponent<BoxCollider>().size = size;
            }
            Shell("ShellLeft", new Vector3(-14.5f, 6f, -3.5f), new Vector3(1f, 12f, 46f));
            Shell("ShellRight", new Vector3(14.5f, 6f, -3.5f), new Vector3(1f, 12f, 46f));
            Shell("ShellFar", new Vector3(0f, 6f, 18.4f), new Vector3(30f, 12f, 0.8f));
            Shell("ShellNear", new Vector3(0f, 6f, -25.9f), new Vector3(30f, 12f, 1f));
            // The two end blocks and the town beyond them (no colliders, the shell holds).
            var flip = Quaternion.Euler(0f, 180f, 0f);
            Dress(art, "EndBlock", center + new Vector3(0f, 4.99f, 19.6f), new Vector3(44f, 10f, 3.14f), new Color(0.6f, 0.56f, 0.5f), flip, "DynoSanayiEnd");
            Dress(art, "EndBlockNear", center + new Vector3(0f, 4.99f, -26.97f), new Vector3(44f, 10f, 3.14f), new Color(0.6f, 0.56f, 0.5f), null, "DynoSanayiEnd");
            Color dusk = new(0.24f, 0.2f, 0.26f);
            Dress(art, "Skyline", center + new Vector3(0f, 16f, 72f), new Vector3(140f, 42f, 4.1f), dusk, flip, "DynoSanayiSkyline");
            Dress(art, "SkylineLeft", center + new Vector3(-78f, 16f, -3f), new Vector3(140f, 42f, 4.1f), dusk, Quaternion.Euler(0f, 90f, 0f), "DynoSanayiSkyline");
            Dress(art, "SkylineRight", center + new Vector3(78f, 16f, -3f), new Vector3(140f, 42f, 4.1f), dusk, Quaternion.Euler(0f, -90f, 0f), "DynoSanayiSkyline");
            foreach (int s in new[] { -1, 1 })
            {
                Dress(art, "PlazaFence", center + new Vector3(s * 14.1f, 1.59f, 14f), new Vector3(0.26f, 3.2f, 8f), new Color(0.4f, 0.42f, 0.45f), null, "DynoSanayiFence");
                Painted("SiteName", center + new Vector3(s * 15f, 8.9f, 17.9f), Quaternion.identity, "YENİ SANAYİ SİTESİ", 0.1f, new Color(0.24f, 0.2f, 0.2f));
            }
        }

        // The signature piece: the dyno board up on its scaffold. QTE strip above, one column per player below.
        void Board(Vector3 center)
        {
            Dress(art, "Screen", center + new Vector3(0f, 6.49f, 17.205f), new Vector3(18f, 13f, 1.21f), new Color(0.06f, 0.06f, 0.08f), Quaternion.Euler(0f, 180f, 0f), "DynoSanayiScreen");
            Vector3 O(float x, float y, float z) => center + new Vector3(x, y, z);
            var title = ArenaKit.Label(transform, "BoardTitle", O(0f, 11.88f, LabelZ), Quaternion.identity, "MAHALLE SANAYİSİ · DYNO", 0.06f, new Color(1f, 0.62f, 0.26f));
            title.anchor = TextAnchor.MiddleCenter;
            QteRight = ArenaKit.Label(transform, "QteRight", O(0f, 11.2f, LabelZ), Quaternion.identity, Loc.T("hud.dyno.now", ("a", 0)) + "   ·   " + Loc.T("hud.dyno.peak", ("a", 0)), 0.074f, new Color(1f, 0.89f, 0.48f));
            QteLeft = ArenaKit.Label(transform, "QteLeft", O(0f, 10.6f, LabelZ), Quaternion.identity, "♥ ♥ ♥   ·   " + Loc.T("hud.dyno.gear", ("a", 1)) + "   ·   " + Loc.T("hud.dyno.streak", ("a", 0)), 0.076f, new Color(0.62f, 0.95f, 1f));
            QteKeys = ArenaKit.Label(transform, "QteKeys", O(0f, 9.65f, LabelZ), Quaternion.identity, Loc.T("hud.dyno.ready"), 0.14f, Color.white);
            TimerWidth = 9f;
            ArenaKit.Box(transform, "TimerBack", O(0f, 8.85f, 16.79f), new Vector3(TimerWidth + 0.16f, 0.3f, 0.02f), new Color(0.04f, 0.05f, 0.07f), collider: false);
            var fill = ArenaKit.Box(transform, "QteTimerFill", O(0f, 8.85f, 16.74f), new Vector3(TimerWidth, TimerHeight, 0.025f), new Color(0.3f, 0.95f, 0.48f), collider: false);
            TimerFill = fill.transform;
            TimerRenderer = fill.GetComponent<Renderer>();
            // The board's light on the street, cool against the evening.
            var glow = new GameObject("BoardGlow").AddComponent<Light>();
            glow.transform.SetParent(art, false);
            glow.transform.position = O(0f, 7.5f, 13.5f);
            glow.type = LightType.Point;
            glow.range = 20f;
            glow.intensity = 1.6f;
            glow.color = new Color(0.62f, 0.8f, 1f);
            glow.shadows = LightShadows.None;
        }

        void BuildColumn(int bay, Vector3 center)
        {
            var col = new GameObject($"Column_{bay + 1}").transform;
            col.SetParent(transform, false);
            col.position = center;
            columns[bay] = col;
            ArenaKit.Box(col, "MeterBack", center + new Vector3(0f, BarFootY + BarHeight * 0.5f, 16.8f), new Vector3(1.36f, BarHeight + 0.14f, 0.03f), new Color(0.04f, 0.06f, 0.1f), collider: false);
            var fill = ArenaKit.Box(col, "MeterFill", center + new Vector3(0f, BarFootY + 0.04f, BarZ), new Vector3(1.2f, 0.08f, 0.04f), new Color(0.16f, 0.72f, 1f), collider: false);
            var peak = ArenaKit.Box(col, "MeterPeak", center + new Vector3(0f, BarFootY + 0.04f, BarZ - 0.02f), new Vector3(1.32f, 0.06f, 0.05f), new Color(1f, 0.88f, 0.28f), collider: false);
            columnHp[bay] = ArenaKit.Label(col, "ColumnHp", center + new Vector3(0f, 8.05f, LabelZ), Quaternion.identity, "0 HP", 0.062f, Color.white);
            columnName[bay] = ArenaKit.Label(col, "ColumnName", center + new Vector3(0f, 4.85f, LabelZ), Quaternion.identity, "—", 0.055f, new Color(0.68f, 0.73f, 0.82f));
            var view = views[bay];
            view.HpLabel = columnHp[bay];
            view.NameLabel = columnName[bay];
            view.BarFill = fill.transform;
            view.BarRenderer = fill.GetComponent<Renderer>();
            view.PeakMarker = peak.transform;
            view.PeakRenderer = peak.GetComponent<Renderer>();
        }

        // What belongs to a player's bay, in the bay's own frame: +Z is out of the door, towards the road.
        DynoBayView BuildBay(int bay, Vector3 center)
        {
            var station = new GameObject($"Station_{bay + 1:00}").transform;
            station.SetParent(transform, false);
            station.localPosition = BayLocal(bay);
            station.rotation = Facing(Side(bay));
            var view = station.gameObject.AddComponent<DynoBayView>();
            Vector3 At(float x, float y, float z) => station.TransformPoint(new Vector3(x, y, z));
            Quaternion turn = station.rotation;

            // The deck keeps its collider (the workshop's numbers, the car's belly clears it on the rollers).
            ArenaKit.Box(station, "Deck", At(0f, 0.15f, -0.15f), new Vector3(2.9f, 0.32f, 5.8f), new Color(0.3f, 0.31f, 0.33f), turn, collider: true, art: "DynoSanayiRig");
            var rear = new GameObject("RearAxleRollers").transform;
            var front = new GameObject("FrontAxleRollers").transform;
            rear.SetParent(station, false);
            front.SetParent(station, false);
            rear.localPosition = new Vector3(0f, 0.38f, -1.25f);
            front.localPosition = new Vector3(0f, 0.38f, 1.25f);
            foreach (var axle in new[] { rear, front })
                foreach (float z in new[] { -0.23f, 0.23f })
                {
                    // Each drum turns on its own X (the mode spins the group's children).
                    var drum = new GameObject("Drum").transform;
                    drum.SetParent(axle, false);
                    drum.localPosition = new Vector3(0f, 0f, z);
                    var capsule = drum.gameObject.AddComponent<CapsuleCollider>();
                    capsule.direction = 0;
                    capsule.radius = 0.23f;
                    capsule.height = 2.35f;
                    Dress(drum, "Roller", drum.position, new Vector3(2.35f, 0.46f, 0.46f), new Color(0.7f, 0.72f, 0.75f), turn, "DynoSanayiRoller");
                }
            view.RearRoller = rear;
            view.FrontRoller = front;

            // The pedestal fan in front of the nose, on the pavement.
            Dress(station, "Fan", At(0f, 0.865f, 3.65f), new Vector3(1.1f, 1.75f, 0.6f), new Color(0.4f, 0.42f, 0.45f), turn, "DynoSanayiFan");
            var rotor = Dress(station, "FanRotor", At(0f, 1.2f, 3.65f), new Vector3(0.905f, 0.905f, 0.1f), new Color(0.95f, 0.54f, 0.12f), turn, "DynoSanayiFanBlade");
            view.FanRotor = rotor.transform;

            // Status strips either side of the deck, clear of the floor.
            var left = ArenaKit.Box(station, "StatusLeft", At(-1.56f, 0.03f, -0.15f), new Vector3(0.1f, 0.04f, 4.8f), new Color(0.16f, 0.72f, 1f), turn, collider: false);
            var right = ArenaKit.Box(station, "StatusRight", At(1.56f, 0.03f, -0.15f), new Vector3(0.1f, 0.04f, 4.8f), new Color(0.16f, 0.72f, 1f), turn, collider: false);
            view.StripLeft = left.GetComponent<Renderer>();
            view.StripRight = right.GetComponent<Renderer>();

            // A bulb on a cord over the car's back, swaying; the shop's own light goes with it.
            var pivot = new GameObject("LampPivot").transform;
            pivot.SetParent(station, false);
            pivot.localPosition = new Vector3(0f, 3.88f, -2.1f);
            lampPivots[bay] = pivot;
            ArenaKit.Box(pivot, "Cord", pivot.TransformPoint(new Vector3(0f, -0.27f, 0f)), new Vector3(0.02f, 0.54f, 0.02f), new Color(0.1f, 0.1f, 0.1f), turn, collider: false);
            var bulb = ArenaKit.Box(pivot, "Bulb", pivot.TransformPoint(new Vector3(0f, -0.62f, 0f)), new Vector3(0.2f, 0.14f, 0.2f), Color.white, turn, collider: false);
            bulb.GetComponent<Renderer>().sharedMaterial = ArenaKit.Glow(new Color(1f, 0.82f, 0.5f), 3f);
            var shopLight = new GameObject("ShopLight").AddComponent<Light>();
            shopLight.transform.SetParent(pivot, false);
            shopLight.transform.localPosition = new Vector3(0f, -0.8f, 0f);
            shopLight.type = LightType.Point;
            shopLight.range = 11f;
            shopLight.intensity = 2.8f;
            shopLight.color = new Color(1f, 0.78f, 0.5f);
            shopLight.shadows = LightShadows.None;
            return view;
        }

        // A shop's building, sign and shutter; its index runs along the street, the first eight are the bays.
        void Shop(int index, int row, int side, Vector3 center, System.Collections.Generic.List<(Material, Color)> glows)
        {
            Quaternion turn = Facing(side);
            Vector3 door = center + new Vector3(side * DoorX, 0f, RowZ(row));
            Vector3 fwd = turn * Vector3.forward, along = turn * Vector3.right;
            Vector3 At(float x, float y, float z) => door + along * x + Vector3.up * y + fwd * z;

            int kind = (index * 5 + row) % 3;
            string key = kind == 0 ? "DynoSanayiShop" : kind == 1 ? "DynoSanayiShopB" : "DynoSanayiShopC";
            float height = kind == 0 ? 6.43f : kind == 1 ? 7.48f : 5.4f;
            Color wall = kind == 0 ? new Color(0.85f, 0.8f, 0.68f) : kind == 1 ? new Color(0.56f, 0.26f, 0.19f) : new Color(0.38f, 0.4f, 0.42f);
            Dress(art, "Shop", At(0f, height * 0.5f - 0.01f, -3.39f), new Vector3(4.96f, height, 7.22f), wall, turn, key);

            // The fascia board with the usta's name; a neon tube under it unless an awning has the place.
            Dress(art, "Sign", At(0f, 4.3f, 0.07f), new Vector3(4.6f, 0.8f, 0.14f), new Color(0.95f, 0.92f, 0.85f), turn, "DynoSanayiSign");
            var inward = Quaternion.LookRotation(-fwd);
            var ink = index % 3 == 0 ? new Color(0.62f, 0.12f, 0.1f) : index % 3 == 1 ? new Color(0.1f, 0.2f, 0.45f) : new Color(0.12f, 0.12f, 0.14f);
            Painted("ShopName", At(0f, 4.3f, 0.16f), inward, ShopNames[index % ShopNames.Length], 0.058f, ink);
            bool awning = index % 4 == 1;
            if (awning)
                Dress(art, "Canopy", At(0f, 3.75f, 0.6f), new Vector3(4.92f, 0.5f, 1.2f), new Color(0.55f, 0.57f, 0.6f), turn, "DynoSanayiCanopy");
            else
            {
                Color tube = index % 3 == 0 ? new Color(1f, 0.35f, 0.12f) : index % 3 == 1 ? new Color(0.13f, 0.9f, 1f) : new Color(1f, 0.82f, 0.45f);
                var neon = Dress(art, "Neon", At(0f, 3.86f, 0.08f), new Vector3(4.2f, 0.04f, 0.04f), tube, turn);
                var material = ArenaKit.Glow(tube, 2.6f);
                neon.GetComponent<Renderer>().sharedMaterial = material;
                glows.Add((material, tube));
            }
            // A lit box sticking out over the pavement, read along the street (not on the front row: it would cross the board).
            if (row >= 1)
            {
                float z = RowZ(row) - 2.3f;
                Vector3 blade = center + new Vector3(side * (DoorX - 0.7f), 4.95f, z);
                Dress(art, "SignBlade", blade, new Vector3(1.4f, 1.1f, 0.25f), new Color(1f, 0.95f, 0.75f), side < 0 ? (Quaternion?)null : Quaternion.Euler(0f, 180f, 0f), "DynoSanayiSignBlade");
                Painted("Trade", blade + Vector3.back * 0.145f, Quaternion.identity, ShopTrades[index % ShopTrades.Length], 0.036f, new Color(0.5f, 0.1f, 0.08f));
            }

            // The rolling shutter, in the door's reveal. Down for good on the six shops past the bays.
            var shutter = Dress(art, "Shutter", At(0f, DoorHeight * 0.5f + 0.01f, ShutterZ), new Vector3(4.38f, DoorHeight, 0.12f), new Color(0.5f, 0.52f, 0.55f), turn, "DynoSanayiShutter");
            var closed = Painted("Closed", At(0f, 1.9f, -0.03f), inward, index % 2 == 0 ? "KAPALI" : "KİRALIK", 0.09f, new Color(0.9f, 0.9f, 0.88f)).gameObject;
            if (index < 8)
            {
                shutters[index] = shutter.transform;
                closedLabels[index] = closed;
                SetShutter(index, 0f);
            }
        }

        void Props(Vector3 center)
        {
            var flip = Quaternion.Euler(0f, 180f, 0f);
            // The tea corner at the top of the right-hand row: under every line of sight to the board.
            Vector3 tea = center + new Vector3(5f, 1.24f, 12.8f);
            Dress(art, "TeaCorner", tea, new Vector3(2.6f, 2.5f, 1.8f), new Color(0.6f, 0.42f, 0.25f), flip, "DynoSanayiTea");
            steamFrom = center + new Vector3(5.6f, 1.66f, 12.5f);
            steam = new Transform[4];
            steamMat = new Material[4];
            for (int i = 0; i < 4; i++)
            {
                var puff = ArenaKit.Box(art, "Steam", steamFrom, Vector3.one * 0.1f, Color.white, collider: false);
                steamMat[i] = ArenaKit.Fade(new Color(1f, 1f, 1f, 0f));
                puff.GetComponent<Renderer>().sharedMaterial = steamMat[i];
                puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                steam[i] = puff.transform;
            }
            // Yard clutter, away from the cars.
            Color scrap = new(0.3f, 0.3f, 0.32f);
            Dress(art, "Junk", center + new Vector3(-5.2f, 0.59f, 12.6f), new Vector3(2.218f, 1.2f, 1.64f), scrap, flip, "DynoSanayiJunk");
            Dress(art, "Junk", center + new Vector3(5.4f, 0.59f, -11.2f), new Vector3(2.218f, 1.2f, 1.64f), scrap, null, "DynoSanayiJunk");
            Dress(art, "Junk", center + new Vector3(-5.4f, 0.59f, -16f), new Vector3(2.218f, 1.2f, 1.64f), scrap, flip, "DynoSanayiJunk");
            // Street lamps between the shops (never across the board), the arm over the road.
            foreach (float z in new[] { -5f, -15f })
                foreach (int s in new[] { -1, 1 })
                    Lamp(center, s * 4.4f, z, s, true);
            foreach (int s in new[] { -1, 1 }) Lamp(center, s * 10.5f, 13f, s, false);
            // Strings of little flags along the shopfronts up the street.
            foreach (int s in new[] { -1, 1 })
                foreach (float z in new[] { -4.6f, -18f })
                    Dress(art, "Bunting", center + new Vector3(s * 6.42f, 4.93f, z), new Vector3(0.02f, 0.849f, 13.4f), new Color(0.84f, 0.16f, 0.16f), null, "DynoSanayiBunting");
        }

        void Lamp(Vector3 center, float x, float z, int side, bool lit)
        {
            // The model's x runs -0.2 .. 1.9 from its pole, along +X; on the right-hand side it is turned round.
            float mid = side < 0 ? 0.85f : -0.85f;
            Dress(art, "Lamp", center + new Vector3(x + mid, 3.29f, z), new Vector3(2.1f, 6.6f, 0.4f), new Color(0.3f, 0.32f, 0.35f), side < 0 ? (Quaternion?)null : Quaternion.Euler(0f, 180f, 0f), "DynoSanayiLamp");
            if (!lit) return;
            var light = new GameObject("StreetLight").AddComponent<Light>();
            light.transform.SetParent(art, false);
            light.transform.position = center + new Vector3(x - side * 1.65f, 6.2f, z);
            light.type = LightType.Point;
            light.range = 16f;
            light.intensity = 2f;
            light.color = new Color(1f, 0.86f, 0.62f);
            light.shadows = LightShadows.None;
        }

        // ---- for this many players

        public void ApplyLayout(int count)
        {
            count = Mathf.Clamp(count, 1, 8);
            // DynoHallView.Configure has just lined the bays up along X: back to their shops (rotation untouched).
            for (int bay = 0; bay < 8; bay++)
            {
                views[bay].transform.localPosition = BayLocal(bay);
                bool active = bay < count;
                columns[bay].gameObject.SetActive(active);
                if (!active) continue;
                columns[bay].position = transform.position + Vector3.right * ColumnX(bay, count);
                float size = Mathf.Clamp(ColumnWidth(count) * 0.031f, 0.062f, 0.085f);
                columnHp[bay].characterSize = size;
                columnName[bay].characterSize = size * 0.88f;
            }
            if (!laidOut)
            {
                // Before anyone sees it: the players' shutters a car's height up, the rest down.
                for (int bay = 0; bay < 8; bay++)
                {
                    open[bay] = bay < count ? ShutterHalfOpen : 0f;
                    SetShutter(bay, open[bay]);
                }
                laidOut = true;
            }
        }

        // ---- the small life of the street

        void SetShutter(int bay, float amount)
        {
            float height = Mathf.Max(0.06f, (1f - amount) * DoorHeight);
            var t = shutters[bay];
            Vector3 p = t.position;
            p.y = transform.position.y + DoorHeight + 0.01f - height * 0.5f;
            t.position = p;
            var s = t.localScale;
            s.y = height;
            t.localScale = s;
            t.gameObject.SetActive(amount < 0.985f);
            closedLabels[bay].SetActive(amount < 0.02f);
        }

        void Update()
        {
            if (!laidOut) return;
            float now = Time.time, dt = Time.deltaTime;
            // A dynamic font may swap its atlas when it grows.
            if (paint && paintFont && paint.mainTexture != paintFont.material.mainTexture) paint.mainTexture = paintFont.material.mainTexture;

            // Shutters: down without a player; for a player a car's height up, and all the way as the round begins.
            var gm = GameManager.Instance;
            bool rolling = gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            if (rolling && rollStartedAt < 0f) rollStartedAt = now;
            if (!rolling) rollStartedAt = -1f;
            for (int bay = 0; bay < 8; bay++)
            {
                float target = bay >= ActiveCount ? 0f
                    : rolling && now - rollStartedAt >= bay * 0.2f ? 1f : ShutterHalfOpen;
                if (!Mathf.Approximately(open[bay], target))
                {
                    open[bay] = Mathf.MoveTowards(open[bay], target, dt * 0.5f);
                    SetShutter(bay, open[bay]);
                }
                if (bay < ActiveCount)
                    lampPivots[bay].localRotation = Quaternion.Euler(Mathf.Sin(now * 1.3f + lampPhase[bay]) * 5f, 0f, Mathf.Sin(now * 0.9f + lampPhase[bay] * 2f) * 4f);
            }

            // Neon that has seen better days: steady, then a stutter.
            for (int i = 0; i < flickers.Length; i++)
            {
                float t = now * 0.5f + flickerSeed[i];
                bool stutter = Mathf.PerlinNoise(t, flickerSeed[i]) > 0.7f && Mathf.Sin(now * 37f + i) > 0.1f;
                ArenaKit.SetGlow(flickers[i], flickerColor[i], stutter ? 0.5f : 2.6f);
            }

            // Steam off the tea stove.
            for (int i = 0; i < steam.Length; i++)
            {
                float age = Mathf.Repeat(now * 0.42f + i * 0.25f, 1f);
                steam[i].position = steamFrom + new Vector3(Mathf.Sin(age * 5f + i) * 0.07f, age * 0.62f, Mathf.Cos(age * 4f + i * 2f) * 0.05f);
                steam[i].localScale = Vector3.one * Mathf.Lerp(0.06f, 0.22f, age);
                steam[i].rotation = Quaternion.Euler(age * 90f, i * 40f, age * 60f);
                ArenaKit.SetColor(steamMat[i], new Color(1f, 1f, 1f, Mathf.Sin(age * Mathf.PI) * 0.5f));
            }
        }
    }
}
