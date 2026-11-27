using CarParty.Localization;
using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What <see cref="DynoMode"/> asks a hall that does not stand its bays in one row along X facing +Z.
    /// All points are world points; <c>count</c> is the round's bay count.
    /// </summary>
    public interface IDynoUnderLayout
    {
        Vector3 BayCenter(int bay, int count);
        Quaternion BayFacing(int bay, int count);
        /// <summary>The foot of the bay's power bar on the screen (its x and z; y is the hall's floor).</summary>
        Vector3 ScreenColumn(int bay, int count);
        /// <summary>The bars' foot above the hall's floor, and their full height.</summary>
        float BarBottomY { get; }
        float BarHeight { get; }
        Vector3 ScreenCenter(int count);
        Vector3 QtePosition(int count);
        Vector3 TimerPosition(int count);
        void CameraPoses(int bay, int count, out Vector3 focusPos, out Vector3 focusLookAt, out Vector3 sweepPos, out Vector3 sweepLookAt, out float focusFov);
    }

    /// <summary>
    /// DYNO's <b>Yeraltı Tuning Garajı</b> (docs/MapPlan.md 3.22.4), built in code when its round's map goes up: a concrete
    /// basement at night, two rows of bays facing each other across an aisle, nose to nose, with the megascreen on the
    /// end wall (+Z). Even bays stand on the left wall (x &lt; 0), odd ones on the right; the hall is as long as the rows.
    /// An odd count leaves the last right slot to a project car under a tarp on its own plate, so the gap reads as a
    /// choice. The floor's top is the root's y (DynoMode's center), the hall is closed on every side.
    /// Bays is a list of empty stand-ins: DynoHallView.Configure only moves and hides those, the stations stay where
    /// this class puts them (see <see cref="Sync"/>).
    /// </summary>
    public class DynoUnderHall : DynoHallView, IDynoUnderLayout
    {
        // The plan of the hall (m, from the root; x across, z along the rows).
        const float Spacing = 5.6f, RowX = 7f, HalfWidth = 11.2f, Height = 9.4f;
        const float ScreenGap = 7f, BackGap = 8.5f;
        const float ScreenFront = 0.36f; // the screen's front off the end wall
        const float ColumnsWidth = 19.2f;
        const float BarBottom = 3.1f, BarFull = 2f;
        const float QteY = 6.6f, TimerY = 5.95f;

        static readonly Color[] Underglow =
        {
            new(1f, 0.17f, 0.84f), new(0.13f, 0.9f, 1f), new(0.48f, 0.24f, 1f), new(1f, 0.35f, 0.1f),
            new(0.3f, 0.6f, 1f), new(0.95f, 0.15f, 0.55f), new(0.2f, 1f, 0.6f), new(1f, 0.85f, 0.2f),
        };
        static readonly Color Concrete = new(0.27f, 0.27f, 0.3f), Steel = new(0.23f, 0.24f, 0.26f);

        readonly List<Transform> stations = new();
        readonly List<(Transform bg, TextMesh hp, TextMesh name)> columns = new();
        Transform screenRoot, shell;
        DynoUnderRig stationRig;
        int arranged;

        Vector3 Origin => transform.position;
        static int Rows(int count) => (Mathf.Clamp(count, 1, 8) + 1) / 2;
        static float FrontZ(int count) => (Rows(count) - 1) * 0.5f * Spacing;
        static float WallZ(int count) => FrontZ(count) + ScreenGap;
        static float BackZ(int count) => -FrontZ(count) - BackGap;
        static float Side(int bay) => bay % 2 == 0 ? -1f : 1f;
        static float BayZ(int bay, int count) => FrontZ(count) - bay / 2 * Spacing;
        static float ColumnWidth(int count) => Mathf.Min(4.6f, ColumnsWidth / Mathf.Clamp(count, 1, 8));

        // ================= What the mode asks =================

        public Vector3 BayCenter(int bay, int count)
        {
            Sync(count);
            return Origin + new Vector3(Side(bay) * RowX, 0f, BayZ(bay, count));
        }

        public Quaternion BayFacing(int bay, int count) => Quaternion.Euler(0f, -Side(bay) * 90f, 0f);

        public Vector3 ScreenColumn(int bay, int count) =>
            Origin + new Vector3((bay - (Mathf.Clamp(count, 1, 8) - 1) * 0.5f) * ColumnWidth(count), 0f, WallZ(count) - ScreenFront - 0.08f);

        public float BarBottomY => BarBottom;
        public float BarHeight => BarFull;

        public Vector3 ScreenCenter(int count) => Origin + new Vector3(0f, 5.2f, WallZ(count) - ScreenFront);
        public Vector3 QtePosition(int count) => Origin + new Vector3(0f, QteY, WallZ(count) - ScreenFront - 0.14f);
        public Vector3 TimerPosition(int count) => Origin + new Vector3(0f, TimerY, WallZ(count) - ScreenFront - 0.08f);

        /// <summary>
        /// Behind the car and out towards its wall, above it: the car low in the frame, the screen across the hall above
        /// the row's other cars (high enough to clear them from the farthest bay). Narrower and lower the farther back.
        /// </summary>
        public void CameraPoses(int bay, int count, out Vector3 focusPos, out Vector3 focusLookAt, out Vector3 sweepPos, out Vector3 sweepLookAt, out float focusFov)
        {
            Vector3 car = BayCenter(bay, count);
            float far = Mathf.Clamp01(bay / 2 / 3f);
            float side = Side(bay);
            focusPos = car + new Vector3(side * 2f, 3.3f, -5.6f);
            focusLookAt = Vector3.Lerp(car + Vector3.up * 0.9f, ScreenCenter(count), Mathf.Lerp(0.45f, 0.3f, far));
            focusFov = Mathf.Lerp(50f, 43f, far);
            // The opening: from the roller door, low down the aisle.
            sweepPos = Origin + new Vector3(side * 1.4f, 2.2f, BackZ(count) + 2.2f);
            sweepLookAt = Origin + new Vector3(0f, 2.4f, FrontZ(count));
        }

        // ================= Building =================

        /// <summary>The whole hall at <paramref name="center"/> (the floor's top); the mode destroys its GameObject after the round's map goes.</summary>
        public static DynoUnderHall Build(Vector3 center)
        {
            var go = new GameObject("DynoUnderHall");
            go.transform.position = center;
            return go.AddComponent<DynoUnderHall>();
        }

        void Awake()
        {
            BayWidth = Spacing;
            BuildStations();
            BuildScreen();
            var proxies = new DynoBayView[8];
            for (int i = 0; i < 8; i++)
            {
                proxies[i] = FillView(i);
            }
            Bays = proxies;
            TimerWidth = 7.8f;

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(transform, false);
            // A basement at night: almost no sun, a violet dark for the fog and the clear colour, the ambient kept up so
            // the cars read between the neon.
            air.AddComponent<Fx.DriftAtmosphere>().Within(120f).ClearToSky().Sky(Fx.SkyStyle.Indoor).Configure(new Vector3(62f, -30f, 0f), new Color(0.55f, 0.5f, 0.9f), 0.12f,
                new Color(0.05f, 0.035f, 0.08f), 0.012f, new Color(0.02f, 0.015f, 0.03f),
                new Color(0.34f, 0.3f, 0.46f), new Color(0.28f, 0.24f, 0.32f), new Color(0.12f, 0.1f, 0.14f), 1f);

            Configure(Mathf.Clamp(NetworkPlayer.All.Count, 1, 8));
            Sync(ActiveCount);
        }

        void LateUpdate() => Sync(ActiveCount);

        Vector3 Pt(Transform node, float x, float y, float z) => node.TransformPoint(new Vector3(x, y, z));

        DynoBayView FillView(int i)
        {
            var go = new GameObject($"BayRef_{i + 1}");
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<DynoBayView>();
            var station = stations[i];
            view.RearRoller = station.Find("RollerRear");
            view.FrontRoller = station.Find("RollerFront");
            view.FanRotor = station.Find("FanRotor");
            view.StripLeft = station.Find("StripL").GetComponent<Renderer>();
            view.StripRight = station.Find("StripR").GetComponent<Renderer>();
            var column = columns[i];
            view.HpLabel = column.hp;
            view.NameLabel = column.name;
            var fill = screenRoot.Find($"Fill_{i}");
            var peak = screenRoot.Find($"Peak_{i}");
            view.BarFill = fill;
            view.BarRenderer = fill.GetComponent<Renderer>();
            view.PeakMarker = peak;
            view.PeakRenderer = peak.GetComponent<Renderer>();
            return view;
        }

        void BuildStations()
        {
            stationRig = gameObject.AddComponent<DynoUnderRig>();
            for (int i = 0; i < 8; i++)
            {
                var station = new GameObject($"Station_{i + 1}").transform;
                station.SetParent(transform, false);
                Color neon = Underglow[i];
                Plate(station);
                var glow = stationRig.Neon(neon, 3.2f, 0.25f);
                foreach (float s in new[] { -1f, 1f })
                {
                    var strip = ArenaKit.Box(station, s < 0f ? "StripL" : "StripR", Pt(station, s * 1.6f, 0.3f, 0f), new Vector3(0.12f, 0.03f, 4.8f),
                        new Color(0.16f, 0.72f, 1f), station.rotation, collider: false);
                    strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var under = ArenaKit.Box(station, "Underglow", Pt(station, s * 1.44f, 0.14f, 0f), new Vector3(0.05f, 0.05f, 4.4f), neon, station.rotation, collider: false);
                    Glowing(under, glow);
                }
                Roller(station, "RollerRear", -1.25f);
                Roller(station, "RollerFront", 1.25f);

                // The fan at the nose, blowing back at the car; its rotor's axle is the station's z.
                ArenaKit.Box(station, "FanStand", Pt(station, 0f, 0.28f + 0.755f, 3.6f), new Vector3(1.6f, 1.51f, 0.73f), Steel, station.rotation, collider: false, art: "DynoUnderFan");
                ArenaKit.Box(station, "FanRotor", Pt(station, 0f, 0.28f + 0.85f, 3.615f), new Vector3(0.99f, 0.996f, 0.16f), new Color(1f, 0.55f, 0.12f), station.rotation, collider: false, art: "DynoUnderFanRotor");

                // At the wall behind the car: the tool chest and a stack of tyres.
                ArenaKit.Box(station, "Chest", Pt(station, i % 4 < 2 ? 1.25f : -1.25f, 0.6f, -3.58f), new Vector3(1.7f, 1.2f, 0.73f), new Color(0.6f, 0.15f, 0.12f), station.rotation, collider: false, art: "DynoUnderChest");
                ArenaKit.Box(station, "Tyres", Pt(station, i % 4 < 2 ? -1.7f : 1.7f, 0.675f, -3.65f), new Vector3(0.9f, 1.35f, 0.85f), new Color(0.08f, 0.08f, 0.09f), station.rotation, collider: false, art: "DynoUnderTyres");

                var light = new GameObject("UnderglowLight").AddComponent<Light>();
                light.transform.SetParent(station, false);
                light.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                light.type = LightType.Point;
                light.color = neon;
                light.range = 6.5f;
                light.intensity = 4.2f;
                light.shadows = LightShadows.None;
                station.gameObject.SetActive(false);
                stations.Add(station);
            }
        }

        static void Plate(Transform station) =>
            ArenaKit.Box(station, "Plate", station.TransformPoint(new Vector3(0f, 0.17f, 0.6f)), new Vector3(4.6f, 0.34f, 7.6f), Steel, station.rotation, collider: false, art: "DynoUnderBay");

        // An axle group (the mode moves it under the car's axle, world position): a drum along x, with the capsule the
        // wheels stand on; the mode spins every child about its own x.
        static void Roller(Transform station, string name, float z)
        {
            var group = new GameObject(name);
            group.transform.SetParent(station, false);
            group.transform.localPosition = new Vector3(0f, 0.38f, z);
            var capsule = group.AddComponent<CapsuleCollider>();
            capsule.direction = 0;
            capsule.radius = 0.23f;
            capsule.height = 2.4f;
            ArenaKit.Box(group.transform, "Drum", group.transform.position, new Vector3(2.4f, 0.46f, 0.46f), new Color(0.55f, 0.57f, 0.6f), group.transform.rotation, collider: false, art: "DynoUnderRoller");
        }

        static void Glowing(GameObject shape, Material glow)
        {
            foreach (var r in shape.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = glow;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // The screen and all that goes on it, built round z = 0 at the end wall's face (the group moves with the wall).
        void BuildScreen()
        {
            screenRoot = new GameObject("Screen").transform;
            screenRoot.SetParent(transform, false);
            Vector3 o = Origin;
            float front = -ScreenFront;
            ArenaKit.Box(screenRoot, "Panel", o + new Vector3(0f, 5.25f, -0.185f), new Vector3(20.6f, 6.4f, 0.35f), new Color(0.05f, 0.08f, 0.14f),
                Quaternion.Euler(0f, 180f, 0f), collider: false, art: "DynoUnderScreen");

            QteLeft = ArenaKit.Label(screenRoot, "QteLeft", o + new Vector3(0f, 7.85f, front - 0.14f), Quaternion.identity, "♥ ♥ ♥   ·   " + Loc.T("hud.dyno.gear", ("a", 1)) + "   ·   " + Loc.T("hud.dyno.streak", ("a", 0)), 0.09f, new Color(0.62f, 0.95f, 1f));
            QteRight = ArenaKit.Label(screenRoot, "QteRight", o + new Vector3(0f, 7.35f, front - 0.14f), Quaternion.identity, Loc.T("hud.dyno.now", ("a", 0)) + "   ·   " + Loc.T("hud.dyno.peak", ("a", 0)), 0.08f, new Color(1f, 0.89f, 0.48f));
            QteKeys = ArenaKit.Label(screenRoot, "QteKeys", o + new Vector3(0f, QteY, front - 0.14f), Quaternion.identity, Loc.T("hud.dyno.ready"), 0.17f, Color.white);
            ArenaKit.Box(screenRoot, "TimerBg", o + new Vector3(0f, TimerY, front - 0.05f), new Vector3(7.96f, 0.24f, 0.04f), new Color(0.04f, 0.05f, 0.08f), collider: false);
            var timer = ArenaKit.Box(screenRoot, "TimerFill", o + new Vector3(0f, TimerY, front - 0.08f), new Vector3(7.8f, 0.18f, 0.025f), new Color(0.3f, 0.95f, 0.48f), collider: false);
            TimerFill = timer.transform;
            TimerRenderer = timer.GetComponent<Renderer>();

            for (int i = 0; i < 8; i++)
            {
                var bg = ArenaKit.Box(screenRoot, $"Bg_{i}", o + new Vector3(0f, BarBottom + BarFull * 0.5f, front - 0.05f), new Vector3(1.36f, BarFull + 0.14f, 0.04f), new Color(0.04f, 0.06f, 0.1f), collider: false);
                ArenaKit.Box(screenRoot, $"Fill_{i}", o + new Vector3(0f, BarBottom, front - 0.08f), new Vector3(1.2f, 0.08f, 0.04f), new Color(0.16f, 0.72f, 1f), collider: false);
                ArenaKit.Box(screenRoot, $"Peak_{i}", o + new Vector3(0f, BarBottom, front - 0.1f), new Vector3(1.32f, 0.06f, 0.05f), new Color(1f, 0.88f, 0.28f), collider: false);
                var hp = ArenaKit.Label(screenRoot, $"Hp_{i}", o + new Vector3(0f, 5.42f, front - 0.14f), Quaternion.identity, "0 HP", 0.082f, Color.white);
                var name = ArenaKit.Label(screenRoot, $"Name_{i}", o + new Vector3(0f, 2.72f, front - 0.14f), Quaternion.identity, "—", 0.062f, new Color(0.68f, 0.73f, 0.82f));
                columns.Add((bg.transform, hp, name));
            }
            foreach (var r in screenRoot.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The hall for this many bays: the stations and the screen's columns put in place, the room built to the rows' length.</summary>
        void Sync(int count)
        {
            if (count < 1 || count == arranged || stations.Count == 0) return;
            arranged = count;
            for (int i = 0; i < stations.Count; i++)
            {
                bool on = i < count;
                stations[i].gameObject.SetActive(on);
                if (on)
                {
                    stations[i].SetPositionAndRotation(Origin + new Vector3(Side(i) * RowX, 0f, BayZ(i, count)), BayFacing(i, count));
                }
                var column = columns[i];
                column.bg.gameObject.SetActive(on);
                column.hp.gameObject.SetActive(on);
                column.name.gameObject.SetActive(on);
                screenRoot.Find($"Fill_{i}").gameObject.SetActive(on);
                screenRoot.Find($"Peak_{i}").gameObject.SetActive(on);
                if (!on) continue;
                float x = (i - (count - 1) * 0.5f) * ColumnWidth(count);
                SetX(column.bg, x);
                SetX(column.hp.transform, x);
                SetX(column.name.transform, x);
                column.hp.characterSize = count > 5 ? 0.066f : 0.082f;
                column.name.characterSize = count > 5 ? 0.052f : 0.062f;
            }
            screenRoot.position = Origin + new Vector3(0f, 0f, WallZ(count));
            BuildShell(count);
        }

        static void SetX(Transform node, float x)
        {
            var p = node.localPosition;
            p.x = x;
            node.localPosition = p;
        }

        // ================= The room (rebuilt when the count changes: only ever between rounds) =================

        void BuildShell(int count)
        {
            if (shell)
            {
                shell.gameObject.SetActive(false);
                Destroy(shell.gameObject);
            }
            shell = new GameObject("Shell").transform;
            shell.SetParent(transform, false);
            var rig = shell.gameObject.AddComponent<DynoUnderRig>();
            Vector3 o = Origin;
            int rows = Rows(count);
            float wallZ = WallZ(count), backZ = BackZ(count), length = wallZ - backZ, midZ = (wallZ + backZ) * 0.5f;
            int tiles = rows + 2;
            float tile = length / tiles;

            // Solid, unseen: floor (top at the root's y), walls, ceiling. Nobody can leave; the mode's fall check is behind this.
            Solid("FloorSolid", o + new Vector3(0f, -0.5f, midZ), new Vector3(HalfWidth * 2f + 2f, 1f, length + 2f));
            Solid("CeilingSolid", o + new Vector3(0f, Height + 0.5f, midZ), new Vector3(HalfWidth * 2f + 2f, 1f, length + 2f));
            foreach (float s in new[] { -1f, 1f })
                Solid("WallSolid", o + new Vector3(s * (HalfWidth + 0.5f), Height * 0.5f, midZ), new Vector3(1f, Height + 2f, length + 2f));
            Solid("EndSolid", o + new Vector3(0f, Height * 0.5f, wallZ + 0.5f), new Vector3(HalfWidth * 2f + 2f, Height + 2f, 1f));
            Solid("BackSolid", o + new Vector3(0f, Height * 0.5f, backZ - 0.5f), new Vector3(HalfWidth * 2f + 2f, Height + 2f, 1f));

            // Tiles: their models have no end caps, laid at exactly their own length.
            var aisle = rig.Neon(new Color(0.48f, 0.3f, 1f), 3.4f, 0.5f);
            var aisleB = rig.Neon(new Color(0.15f, 0.85f, 1f), 3.2f, 0.5f);
            for (int i = 0; i < tiles; i++)
            {
                float z = backZ + (i + 0.5f) * tile;
                ArenaKit.Box(shell, "Floor", o + new Vector3(0f, 0.03f, z), new Vector3(HalfWidth * 2f, 0.06f, tile), Concrete,
                    i % 2 == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), collider: false, art: "DynoUnderFloor");
                ArenaKit.Box(shell, "Ceiling", o + new Vector3(0f, Height - 0.45f, z), new Vector3(HalfWidth * 2f, 0.9f, tile), Concrete, collider: false, art: "DynoUnderCeiling");
                foreach (float s in new[] { -1f, 1f })
                    ArenaKit.Box(shell, "Wall", o + new Vector3(s * (HalfWidth - 0.125f), Height * 0.5f, z), new Vector3(0.25f, Height, tile), Concrete,
                        s < 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), collider: false,
                        art: (i + (s < 0f ? 0 : 1)) % 2 == 0 ? "DynoUnderWall" : "DynoUnderWallTag");
                // The aisle's strip light, each length its own colour, hung under the cable tray.
                Glowing(ArenaKit.Box(shell, "AisleTube", o + new Vector3(0f, 8.52f, z), new Vector3(0.14f, 0.06f, tile * 0.86f), Color.white, collider: false), i % 2 == 0 ? aisle : aisleB);
                Lamp(rig, o + new Vector3(0f, 8f, z), new Color(0.56f, 0.6f, 1f), 16f, 1.3f);
            }

            ArenaKit.Box(shell, "EndWall", o + new Vector3(0f, Height * 0.5f, wallZ - 0.11f), new Vector3(HalfWidth * 2f, Height, 0.22f), Concrete, Quaternion.Euler(0f, 180f, 0f), collider: false, art: "DynoUnderEndWall");
            ArenaKit.Box(shell, "BackWall", o + new Vector3(0f, Height * 0.5f, backZ + 0.09f), new Vector3(HalfWidth * 2f, Height, 0.46f), Concrete, collider: false, art: "DynoUnderBackWall");

            // Pillars between the bays, against the walls (never between a camera and the screen).
            for (int j = 0; j <= rows; j++)
                foreach (float s in new[] { -1f, 1f })
                    ArenaKit.Box(shell, "Column", o + new Vector3(s * 10.8f, Height * 0.5f, FrontZ(count) + Spacing * 0.5f - j * Spacing), new Vector3(0.8f, Height, 0.8f), Concrete, collider: true, art: "DynoUnderColumn");

            // The neon that runs the length of both walls above the bays, and along the aisle's floor lanes.
            var runL = rig.Neon(new Color(1f, 0.17f, 0.84f), 3f, 0.3f);
            var runR = rig.Neon(new Color(0.13f, 0.9f, 1f), 3f, 0.3f);
            foreach (float s in new[] { -1f, 1f })
            {
                Glowing(ArenaKit.Box(shell, "WallRun", o + new Vector3(s * (HalfWidth - 0.04f), 7.72f, midZ), new Vector3(0.05f, 0.05f, length - 0.8f), Color.white, collider: false), s < 0f ? runL : runR);
                Glowing(ArenaKit.Box(shell, "LaneGlow", o + new Vector3(s * 2.12f, 0.035f, midZ), new Vector3(0.04f, 0.03f, length - 1.2f), Color.white, collider: false), s < 0f ? runR : runL);
            }

            for (int j = 0; j < rows; j++)
            {
                float z = FrontZ(count) - j * Spacing;
                DressWall(rig, -1f, j, z);
                DressWall(rig, 1f, j, z);
            }

            EndWallKit(rig, count);
            BackWallKit(rig, backZ);
            if (count % 2 == 1) ProjectCar(rig, count);

            foreach (var r in shell.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Solid(string name, Vector3 center, Vector3 size)
        {
            var go = ArenaKit.Box(shell, name, center, size, Concrete);
            go.GetComponent<Renderer>().enabled = false;
        }

        void Lamp(DynoUnderRig rig, Vector3 at, Color color, float range, float intensity)
        {
            var light = new GameObject("Lamp").AddComponent<Light>();
            light.transform.SetParent(shell, false);
            light.transform.position = at;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        // On a wall: width along the wall, height up, depth into the room; the model's front (+Y) faces the room.
        GameObject OnWall(string name, float s, float z, float y, float off, Vector3 size, Color color, string art)
        {
            var at = Origin + new Vector3(s * (HalfWidth - off), y, z);
            return ArenaKit.Box(shell, name, at, size, color, Quaternion.Euler(0f, -s * 90f, 0f), collider: false, art: art);
        }

        static readonly string[] Posters = { "DynoUnderPoster", "DynoUnderPosterB", "DynoUnderPosterC" };

        // Each slot's stretch of wall, in turn: a neon sign over a row of posters, a vent over two, or a poster wall.
        void DressWall(DynoUnderRig rig, float s, int row, float z)
        {
            int kind = (row + (s < 0f ? 0 : 1)) % 3;
            Color wash = s < 0f ? new Color(1f, 0.2f, 0.8f) : new Color(0.15f, 0.85f, 1f);
            if (kind == 0)
            {
                OnWall("NeonBoard", s, z, 6.2f, 0.07f, new Vector3(4.4f, 2f, 0.12f), new Color(0.1f, 0.1f, 0.12f), "DynoUnderNeon");
                Glowing(OnWall("NeonFrame", s, z, 6.2f, 0.17f, new Vector3(3.96f, 1.56f, 0.06f), new Color(1f, 0.17f, 0.84f), "DynoUnderNeonTubeA"), rig.Neon(new Color(1f, 0.17f, 0.84f), 3.6f, 1f));
                Glowing(OnWall("NeonEmblem", s, z, 6.2f, 0.17f, new Vector3(3.644f, 1.32f, 0.06f), new Color(0.13f, 0.9f, 1f), "DynoUnderNeonTubeB"), rig.Neon(new Color(0.13f, 0.9f, 1f), 3.6f, 1f));
                for (int k = -1; k <= 1; k++)
                    OnWall("Poster", s, z + k * 1.45f, 3.6f, 0.025f, new Vector3(1.2f, 1.7f, 0.03f), Color.gray, Posters[(row + k + 2) % 3]);
                Lamp(rig, Origin + new Vector3(s * (HalfWidth - 1.6f), 6.2f, z), wash, 8f, 2.2f);
            }
            else if (kind == 1)
            {
                OnWall("Vent", s, z, 6.5f, 0.135f, new Vector3(1.6f, 1.6f, 0.25f), Steel, "DynoUnderVent");
                rig.Rotor(OnWall("VentRotor", s, z, 6.5f, 0.15f, new Vector3(1.2f, 1.2f, 0.1f), new Color(0.6f, 0.6f, 0.62f), "DynoUnderFanRotor").transform, s * 110f);
                foreach (float k in new[] { -0.8f, 0.8f })
                    OnWall("Poster", s, z + k, 3.7f, 0.025f, new Vector3(1.2f, 1.7f, 0.03f), Color.gray, Posters[(row + (k < 0f ? 1 : 2)) % 3]);
                Lamp(rig, Origin + new Vector3(s * (HalfWidth - 1.6f), 5f, z), wash, 6.5f, 1.2f);
            }
            else
            {
                for (int a = 0; a < 2; a++)
                    for (int k = -1; k <= 1; k++)
                        OnWall("Poster", s, z + k * 1.35f, a == 0 ? 3.4f : 5.3f, 0.025f + a * 0.002f, new Vector3(1.2f, 1.7f, 0.03f), Color.gray, Posters[(row + k + a + 4) % 3]);
                Lamp(rig, Origin + new Vector3(s * (HalfWidth - 1.6f), 4.8f, z), wash, 6.5f, 1.3f);
            }
        }

        // Under the screen: the bass wall, the tuner's bench, the fog machines.
        void EndWallKit(DynoUnderRig rig, int count)
        {
            Vector3 o = Origin;
            float wallZ = WallZ(count);
            var turned = Quaternion.Euler(0f, 180f, 0f);
            foreach (float x in new[] { -8.6f, -6.4f, 6.4f, 8.6f })
            {
                float cz = wallZ - 0.025f - 0.456f;
                ArenaKit.Box(shell, "Speaker", o + new Vector3(x, 1f, cz), new Vector3(2f, 2f, 0.912f), new Color(0.13f, 0.13f, 0.16f), turned, collider: false, art: "DynoUnderSpeaker");
                foreach (float y in new[] { 0.54f, 1.46f })
                    rig.Cone(ArenaKit.Box(shell, "Cone", o + new Vector3(x, y, cz - 0.54f), new Vector3(0.8f, 0.78f, 0.18f), new Color(0.13f, 0.13f, 0.16f), turned, collider: false, art: "DynoUnderSpeakerCone").transform);
            }
            ArenaKit.Box(shell, "Desk", o + new Vector3(0f, 0.625f, wallZ - 1.15f), new Vector3(4.2f, 1.25f, 1f), new Color(0.3f, 0.24f, 0.18f), turned, collider: false, art: "DynoUnderDesk");
            foreach (float x in new[] { -3.5f, 3.5f })
            {
                var at = o + new Vector3(x, 0.3f, wallZ - 1.1f);
                ArenaKit.Box(shell, "SmokeMachine", at, new Vector3(0.92f, 0.6f, 0.61f), new Color(0.14f, 0.14f, 0.16f), turned, collider: false, art: "DynoUnderSmoke");
                rig.Smoke(shell, at + new Vector3(0f, 0.2f, -0.35f), Vector3.back);
            }
            // The screen's own light, so what is on it (lit bars on a dark panel) reads in the dark.
            Lamp(rig, o + new Vector3(0f, 5.2f, wallZ - 3f), new Color(0.75f, 0.85f, 1f), 12f, 2.8f);
        }

        // The roller door the cars came down, a sign over it, one more fog machine.
        void BackWallKit(DynoUnderRig rig, float backZ)
        {
            Vector3 o = Origin;
            ArenaKit.Box(shell, "BackSign", o + new Vector3(0f, 7f, backZ + 0.08f), new Vector3(4.4f, 2f, 0.12f), new Color(0.1f, 0.1f, 0.12f), collider: false, art: "DynoUnderNeon");
            var turned = Quaternion.Euler(0f, 180f, 0f);
            ArenaKit.Label(shell, "BackTitle", o + new Vector3(0f, 7.3f, backZ + 0.19f), turned, "YERALTI", 0.19f, new Color(1f, 0.3f, 0.86f));
            ArenaKit.Label(shell, "BackTitleB", o + new Vector3(0f, 6.6f, backZ + 0.19f), turned, "TUNING GARAJI", 0.095f, new Color(0.3f, 0.92f, 1f));
            var at = o + new Vector3(-6f, 0.3f, backZ + 1.1f);
            ArenaKit.Box(shell, "SmokeMachine", at, new Vector3(0.92f, 0.6f, 0.61f), new Color(0.14f, 0.14f, 0.16f), collider: false, art: "DynoUnderSmoke");
            rig.Smoke(shell, at + new Vector3(0f, 0.2f, 0.35f), Vector3.forward);
            Lamp(rig, o + new Vector3(0f, 6f, backZ + 2f), new Color(1f, 0.3f, 0.75f), 10f, 2f);
        }

        // An odd count's empty slot, across from the last bay: a build in progress under a tarp, with a work lamp on it.
        void ProjectCar(DynoUnderRig rig, int count)
        {
            var slot = new GameObject("ProjectSlot").transform;
            slot.SetParent(shell, false);
            slot.SetPositionAndRotation(Origin + new Vector3(RowX, 0f, FrontZ(count) - (Rows(count) - 1) * Spacing), Quaternion.Euler(0f, -90f, 0f));
            Plate(slot);
            ArenaKit.Box(slot, "Tarp", Pt(slot, 0f, 0.28f + 0.825f, 0f), new Vector3(2.06f, 1.65f, 4.45f), new Color(0.24f, 0.45f, 0.26f), slot.rotation, collider: true, art: "DynoUnderTarp");
            ArenaKit.Box(slot, "Chest", Pt(slot, 1.25f, 0.6f, -3.58f), new Vector3(1.7f, 1.2f, 0.73f), new Color(0.6f, 0.15f, 0.12f), slot.rotation, collider: false, art: "DynoUnderChest");
            ArenaKit.Box(slot, "Tyres", Pt(slot, -1.7f, 0.675f, -3.65f), new Vector3(0.9f, 1.35f, 0.85f), new Color(0.08f, 0.08f, 0.09f), slot.rotation, collider: false, art: "DynoUnderTyres");
            ArenaKit.Box(slot, "TyresB", Pt(slot, 1.85f, 0.955f, 3.4f), new Vector3(0.9f, 1.35f, 0.85f), new Color(0.08f, 0.08f, 0.09f), slot.rotation, collider: false, art: "DynoUnderTyres");
            var glow = rig.Neon(new Color(1f, 0.85f, 0.45f), 3f, 0.8f);
            foreach (float s in new[] { -1f, 1f })
                Glowing(ArenaKit.Box(slot, "Underglow", Pt(slot, s * 1.44f, 0.14f, 0f), new Vector3(0.05f, 0.05f, 4.4f), Color.white, slot.rotation, collider: false), glow);
            ArenaKit.Label(slot, "ProjectTag", Pt(slot, 0f, 2.1f, -4.1f), slot.rotation * Quaternion.Euler(0f, 180f, 0f), "PROJE", 0.14f, new Color(1f, 0.85f, 0.45f));
            Lamp(rig, Pt(slot, 0f, 3.2f, 0.3f), new Color(1f, 0.82f, 0.55f), 7.5f, 3.2f);
        }
    }
}
