using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Sayı Kapmaca's quiz studio: four podiums at 0, +0.6, +1.2, +0.6 m joined by ramp cells, in a looks-only hall at -9 m.</summary>
    public static class NumberStudio
    {
        const float SlopeRisePerLine = 0.3f; // 0.3 / 5 m is 3.4°, a car can sit on it

        // corner height is LineRise(i) + LineRise(j), so each cell's four corners are coplanar: 0 / +0.6 / +1.2 / +0.6 in the quadrant middles
        static float LineRise(int line, int side)
        {
            int middle = side / 2;
            return line <= middle - 1 ? 0f : line == middle ? SlopeRisePerLine : SlopeRisePerLine * 2f;
        }

        static float CellRise(int column, int side) => (LineRise(column, side) + LineRise(column + 1, side)) * 0.5f;

        static bool Slopes(int column, int side) => column == side / 2 - 1 || column == side / 2;

        public static float CellHeight(int index, int side) => CellRise(index % side, side) + CellRise(index / side, side);

        public static Quaternion CellTilt(int index, int side, float cellSize)
        {
            float slope = SlopeRisePerLine / cellSize;
            Vector3 normal = new(Slopes(index % side, side) ? -slope : 0f, 1f, Slopes(index / side, side) ? -slope : 0f);
            return Quaternion.FromToRotation(Vector3.up, normal.normalized);
        }

        public static Quaternion CellRotation(int index, int side, float cellSize)
        {
            bool alongX = Slopes(index % side, side) && !Slopes(index / side, side);
            return CellTilt(index, side, cellSize) * Quaternion.Euler(0f, alongX ? 90f : 0f, 0f);
        }

        public static string CellArt(int index, int side)
        {
            int x = index % side, z = index / side;
            bool slopeX = Slopes(x, side), slopeZ = Slopes(z, side);
            if (slopeX && slopeZ) return "NumberStudioRampCorner";
            if (slopeX || slopeZ) return "NumberStudioRampCell";
            int high = (x >= side / 2 ? 1 : 0) + (z >= side / 2 ? 1 : 0);
            return high == 0 ? "NumberStudioCell" : high == 1 ? "NumberStudioCellMid" : "NumberStudioCellTop";
        }

        const float FloorY = -9.01f; // a centimetre into the hall floor (-9 m)

        /// <summary>The whole set round the floor, its light and its show.</summary>
        public static NumberStudioShow Build(Transform root, Vector3 center, GameMode mode, int cellCount)
        {
            var holder = new GameObject("NumberStudioSet");
            holder.transform.SetParent(root, false);
            holder.transform.position = center;
            var show = holder.AddComponent<NumberStudioShow>();
            show.Begin(mode, center, cellCount);
            Transform set = holder.transform;

            Prop(set, "Hall", center + Vector3.up * -9f, new Vector3(124f, 43f, 124f), 0f, "NumberStudioHall", new Color(0.12f, 0.18f, 0.35f));
            Prop(set, "Base", center + Vector3.up * FloorY, new Vector3(50.8f, 10.17f, 50.8f), 0f, "NumberStudioBase", new Color(0.15f, 0.28f, 0.72f));
            Prop(set, "Truss", center + Vector3.up * 26f, new Vector3(97.6f, 8f, 97.6f), 0f, "NumberStudioTruss", new Color(0.55f, 0.58f, 0.62f));

            Prop(set, "Stage", center + new Vector3(0f, FloorY, 39f), new Vector3(30f, 13f, 14f), 0f, "NumberStudioPodium", new Color(0.15f, 0.28f, 0.72f));
            var host = Prop(set, "Host", center + new Vector3(0f, -0.02f, 40f), new Vector3(2.25f, 4f, 0.79f), 0f, "NumberStudioHost", new Color(0.12f, 0.18f, 0.32f));
            show.Host(host.transform);

            foreach (float z in new[] { 27f, -27f })
            {
                Audience(show, set, center + new Vector3(53.5f, FloorY, z), new Vector3(13f, 24.2f, 52f), 0f);
                Audience(show, set, center + new Vector3(-53.5f, FloorY, z), new Vector3(13f, 24.2f, 52f), 180f);
            }
            foreach (float x in new[] { 23f, -23f })
                Audience(show, set, center + new Vector3(x, FloorY, -53.5f), new Vector3(13f, 24.2f, 44f), 90f);

            show.Screen(Screen(set, center + new Vector3(0f, 15f, 60.5f), 0f, 2f));
            show.Bulbs();
            foreach (var (offset, yaw) in new[] { (new Vector3(61f, 0f, 0f), 90f), (new Vector3(-61f, 0f, 0f), -90f), (new Vector3(0f, 0f, -61f), 180f) })
            {
                show.Screen(Screen(set, center + offset + Vector3.up * 23f, yaw, 1f));
                Applause(show, set, center + offset * 1.003f + Vector3.up * 16.6f, yaw);
            }

            foreach (var (x, z) in new[] { (-38f, -38f), (38f, -38f), (-38f, 38f), (38f, 38f), (-38f, 0f), (38f, 0f), (0f, -38f) })
            {
                float yaw = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
                Vector3 at = center + new Vector3(x, FloorY, z);
                Prop(set, "ConfettiCannon", at, new Vector3(3.6f, 12.53f, 3.6f), yaw, "NumberStudioConfetti", new Color(0.8f, 0.15f, 0.15f));
                Vector3 toFloor = new Vector3(-x, 0f, -z).normalized;
                show.Cannon(at + Vector3.up * 12.6f + toFloor, (Vector3.up + toFloor * 0.8f).normalized, 26f, 42f, 16f, 0.5f, 4f, 6.5f);
            }
            foreach (var (x, z) in new[] { (-14f, -14f), (14f, -14f), (-14f, 14f), (14f, 14f) })
                show.Cannon(center + new Vector3(x, 24f, z), Vector3.down, 6f, 14f, 50f, 3f, 7f, 9f);

            foreach (var (x, z) in new[] { (-43f, -43f), (43f, -43f), (-43f, 43f), (43f, 43f) })
            {
                float yaw = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
                var camera = Prop(set, "TvCamera", center + new Vector3(x, FloorY, z), new Vector3(4f, 16f, 7f), yaw, "NumberStudioTvCam", new Color(0.15f, 0.15f, 0.18f));
                show.TvCamera(camera.transform, yaw);
            }

            int k = 0;
            foreach (var (x, z) in new[] { (-48f, -24f), (48f, -24f), (-48f, 24f), (48f, 24f), (-24f, -48f), (24f, -48f), (-24f, 48f), (24f, 48f) })
                show.Lamp(Lamp(set, center + new Vector3(x, 25.3f, z)), k++);

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(set, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(400f).ClearToSky().Sky(Fx.SkyStyle.Indoor).Configure(new Vector3(62f, 25f, 0f), new Color(1f, 0.97f, 0.92f), 1.25f,
                new Color(0.07f, 0.09f, 0.2f), 0.0016f, new Color(0.04f, 0.05f, 0.12f),
                new Color(0.75f, 0.78f, 0.95f), new Color(0.65f, 0.6f, 0.75f), new Color(0.3f, 0.28f, 0.45f), 1.1f);
            return show;
        }

        /// <summary>No collider, no shadow (the hall would shade the floor).</summary>
        internal static GameObject Prop(Transform parent, string name, Vector3 at, Vector3 size, float yaw, string art, Color colour)
        {
            var go = ArenaKit.Box(parent, name, at + Vector3.up * size.y * 0.5f, size, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            NoShadow(go);
            return go;
        }

        internal static void NoShadow(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Audience(NumberStudioShow show, Transform set, Vector3 at, Vector3 size, float yaw)
        {
            var block = Prop(set, "Audience", at, size, yaw, "NumberStudioAudience", new Color(0.2f, 0.2f, 0.3f));
            show.Crowd(block.transform);
        }

        static Transform Screen(Transform set, Vector3 middle, float yaw, float scale)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var model = ArenaKit.Box(set, "Screen", middle, new Vector3(16f, 9f, 1f) * scale, new Color(0.08f, 0.08f, 0.1f), rotation, collider: false, art: "NumberStudioScreen");
            NoShadow(model);
            var face = new GameObject("ScreenFace").transform;
            face.SetParent(set, false);
            face.SetPositionAndRotation(middle, rotation);
            face.localScale = Vector3.one * scale;
            return face;
        }

        static void Applause(NumberStudioShow show, Transform set, Vector3 middle, float yaw)
        {
            const float scale = 1.5f;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var board = ArenaKit.Box(set, "ApplauseSign", middle, new Vector3(9f, 2.2f, 0.6f) * scale, new Color(0.1f, 0.1f, 0.1f), rotation, collider: false, art: "NumberStudioApplause");
            NoShadow(board);
            // word sits in the board's recess (front at local -0.2, frame at -0.3)
            Vector3 front = middle + rotation * new Vector3(0f, 0f, -0.235f * scale);
            var word = ArenaKit.Box(set, "ApplauseWord", front, new Vector3(5.365f, 1.765f, 0.05f) * scale, Color.red, rotation, collider: false, art: "NumberStudioApplauseText");
            NoShadow(word);
            if (ArenaKit.HasModel("NumberStudioApplauseText")) show.ApplauseWord(ArenaKit.Look(word));
            else word.SetActive(false);
        }

        // +Z is where it shines; the models' +Z (Blender up) lies along it
        static Transform Lamp(Transform set, Vector3 at)
        {
            var pivot = new GameObject("MovingHead").transform;
            pivot.SetParent(set, false);
            pivot.position = at;
            return pivot;
        }
    }
}
