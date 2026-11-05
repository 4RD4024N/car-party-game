using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The flag's three fields, all laid out alike (the bases, the middle cover, the flank cover and the ramps where they
    /// always were, so neither team and no bot is the worse for any): the sky meadow, the forest camp (a log palisade,
    /// a boulder and log piles for cover, plank ramps, tents and campfires by the bases, pines all round) and the base
    /// on the red planet (metal barriers, a habitat module, crates and solar panels, landing pads for bases, domes,
    /// rovers and antennas outside, a rusty sky).
    /// </summary>
    public partial class CaptureTheFlagMode
    {
        const int Arenas = 3;
        const int MeadowArena = 0, ForestArena = 1, MarsArena = 2;
        static readonly string[] ArenaNames = { "Gökyüzü Çayırı", "Orman Kampı", "Mars Üssü" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this field (0 meadow, 1 forest camp, 2 Mars base), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another field than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            if (Arena == MeadowArena) BuildArena();
            else BuildThemed(Arena == ForestArena ? "Forest" : "Mars");
        }

        void BuildThemed(string theme)
        {
            bool forest = theme == "Forest";
            root = ArenaKit.Root("FlagArena_" + theme);
            Color floor = forest ? new Color(0.43f, 0.66f, 0.29f) : new Color(0.78f, 0.42f, 0.27f);
            Color wall = forest ? new Color(0.42f, 0.29f, 0.18f) : new Color(0.56f, 0.59f, 0.62f);
            Color block = forest ? new Color(0.55f, 0.52f, 0.47f) : new Color(0.9f, 0.9f, 0.92f);
            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(size.x, 1f, size.y), floor, art: $"Ctf{theme}Floor");

            // The walls in pieces of about 10 m (each its own model), built along their local Z.
            const float h = 3f;
            void WallRun(Vector3 middle, float length, bool alongX)
            {
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
                float each = length / pieces;
                var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                Vector3 along = alongX ? Vector3.right : Vector3.forward;
                for (int i = 0; i < pieces; i++)
                    ArenaKit.Box(root, "Wall", middle + along * ((i + 0.5f) * each - length * 0.5f) + Vector3.up * h * 0.5f,
                        new Vector3(1f, h, each + 0.02f), wall, turn, art: $"Ctf{theme}Wall");
            }
            WallRun(center + new Vector3(0f, 0f, size.y * 0.5f), size.x + 2f, true);
            WallRun(center + new Vector3(0f, 0f, -size.y * 0.5f), size.x + 2f, true);
            WallRun(center + new Vector3(size.x * 0.5f, 0f, 0f), size.y, false);
            WallRun(center + new Vector3(-size.x * 0.5f, 0f, 0f), size.y, false);

            // The cover and the ramps, where the meadow has them.
            ArenaKit.Box(root, "Middle", center + new Vector3(0f, 1.5f, 0f), new Vector3(8f, 3f, 14f), block, art: $"Ctf{theme}Middle");
            for (int side = -1; side <= 1; side += 2)
            {
                ArenaKit.Box(root, "Flank", center + new Vector3(side * 26f, 1.5f, side * 16f), new Vector3(14f, 3f, 4f), block, art: $"Ctf{theme}FlankLong");
                ArenaKit.Box(root, "Flank", center + new Vector3(-side * 26f, 1.5f, side * 16f), new Vector3(4f, 3f, 10f), block, art: $"Ctf{theme}FlankShort");
                ArenaKit.Box(root, "Ramp", center + new Vector3(side * 10f, 0.6f, side * -25f), new Vector3(10f, 0.5f, 8f),
                    new Color(0.95f, 0.75f, 0.25f), Quaternion.Euler(0f, 0f, side * 12f), art: $"Ctf{theme}Ramp");
            }

            // The bases: the team's ring on the floor's clearing or landing pad.
            foreach (var team in new[] { RedTeam, BlueTeam })
            {
                Color c = team == RedTeam ? (Color)Red : Blue;
                ArenaKit.Cylinder(root, $"Base_{team}", BaseOf(team) + Vector3.up * 0.03f, captureRadius * 2f, 0.06f, c,
                    art: team == RedTeam ? "CtfBase_Red" : "CtfBase_Blue");
            }
            redVisual = FlagVisual(Red, "Flag_Red");
            blueVisual = FlagVisual(Blue, "Flag_Blue");

            if (forest) ForestScenery();
            else MarsScenery();
        }

        // A prop for looks, outside the field or out of the way: no collider.
        GameObject Prop(string name, Vector3 at, Vector3 boxSize, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * boxSize.y * 0.5f, boxSize, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        void ForestScenery()
        {
            var random = new System.Random(41);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // The ground the field stands on goes on out under the trees.
            ArenaKit.Box(root, "Ground", center - Vector3.up * 0.55f, new Vector3(size.x + 120f, 1f, size.y + 120f), new Color(0.31f, 0.48f, 0.27f),
                collider: false);
            // Pines all round, thick near the walls.
            for (int i = 0; i < 70; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                float rx = size.x * 0.5f + R(6f, 50f), rz = size.y * 0.5f + R(6f, 50f);
                Vector3 at = center + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
                float k = R(0.8f, 1.35f);
                Prop("Pine", at, new Vector3(6f * k, 11f * k, 6f * k), new Color(0.2f, 0.36f, 0.16f), R(0f, 360f), "CtfForestTree");
            }
            // Each team's camp behind its base, by the end wall: two tents and a fire.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 camp = center + new Vector3(s * (size.x * 0.5f - 6f), 0f, 0f);
                Prop("Tent", camp + new Vector3(0f, 0f, 16f), new Vector3(4f, 3f, 4f), new Color(0.85f, 0.78f, 0.55f), s > 0 ? 90f : -90f, "CtfForestTent");
                Prop("Tent", camp + new Vector3(0f, 0f, -16f), new Vector3(4f, 3f, 4f), new Color(0.85f, 0.78f, 0.55f), s > 0 ? 90f : -90f, "CtfForestTent");
                var fire = Prop("Campfire", camp + new Vector3(-s * 1f, 0f, 24f), new Vector3(2f, 1.2f, 2f), new Color(0.5f, 0.4f, 0.3f), 0f, "CtfForestCampfire");
                FxEmitters.SmokeColumn(root, fire.transform.position + Vector3.up * 0.4f, 0.35f);
            }
            Air(new Vector3(48f, -40f, 0f), new Color(1f, 0.94f, 0.82f), 1.5f, new Color(0.72f, 0.82f, 0.78f), 0.0035f,
                new Color(0.55f, 0.74f, 0.92f), new Color(0.55f, 0.7f, 0.95f), new Color(0.82f, 0.88f, 0.78f), new Color(0.4f, 0.46f, 0.3f), 1.05f);
        }

        void MarsScenery()
        {
            var random = new System.Random(77);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            ArenaKit.Box(root, "Ground", center - Vector3.up * 0.55f, new Vector3(size.x + 400f, 1f, size.y + 400f), new Color(0.77f, 0.42f, 0.27f),
                collider: false);
            for (int i = 0; i < 40; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                float rx = size.x * 0.5f + R(8f, 180f), rz = size.y * 0.5f + R(8f, 180f);
                float k = R(0.6f, 3f);
                Prop("Rock", center + new Vector3(Mathf.Cos(a) * rx, -0.3f, Mathf.Sin(a) * rz), new Vector3(6f * k, 3f * k, 6f * k),
                    new Color(0.55f, 0.32f, 0.22f), R(0f, 360f), "CtfMarsRock");
            }
            foreach (var (x, z, k) in new[] { (-30f, 70f, 1.3f), (25f, 72f, 1f), (40f, -68f, 1.5f), (-45f, -66f, 1f) })
                Prop("Dome", center + new Vector3(x, 0f, z), new Vector3(16f * k, 8f * k, 16f * k), new Color(0.9f, 0.9f, 0.92f), x * 3f, "CtfMarsDome");
            foreach (var (x, z, yaw) in new[] { (-88f, 20f, 30f), (90f, -18f, 200f), (10f, 55f, 100f) })
                Prop("Rover", center + new Vector3(x, 0f, z), new Vector3(3f, 2.2f, 5f), new Color(0.9f, 0.9f, 0.92f), yaw, "CtfMarsRover");
            foreach (var (x, z) in new[] { (-80f, -45f), (82f, 46f) })
                Prop("Antenna", center + new Vector3(x, 0f, z), new Vector3(3f, 10f, 3f), new Color(0.56f, 0.59f, 0.62f), 0f, "CtfMarsAntenna");
            // A thin rusty sky, a small pale sun, dusty haze.
            Air(new Vector3(35f, -20f, 0f), new Color(1f, 0.86f, 0.72f), 1.35f, new Color(0.8f, 0.56f, 0.4f), 0.004f,
                new Color(0.82f, 0.6f, 0.45f), new Color(0.85f, 0.62f, 0.48f), new Color(0.9f, 0.62f, 0.45f), new Color(0.55f, 0.3f, 0.2f), 1.1f);
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
        }
    }
}
