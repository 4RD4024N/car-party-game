using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The red light's three strips, the same lanes, light and watcher on each: the playground (pink walls, hay bales),
    /// the city avenue (a sidewalk with railings and planters for walls, road barriers and cone clusters on the way,
    /// buildings, trees and street lamps along it, noon) and the building site (barrier panels and mesh fence, concrete
    /// pipes and brick pallets on the way, tower cranes, a half-built block, gravel heaps and diggers, a dusty
    /// afternoon). The obstacles stand in the same places on all three (the same seed). On every strip the yellow
    /// quarter lines are checkpoints (flags at the walls): a car caught on red goes back to the last one it passed.
    /// </summary>
    public partial class RedLightMode
    {
        const int Arenas = 3;
        const int PlaygroundArena = 0, CityArena = 1, SiteArena = 2;
        static readonly string[] ArenaNames = { "Oyun Parkı", "Şehir Caddesi", "Şantiye" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this strip (0 playground, 1 city avenue, 2 building site), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another strip than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap() => BuildStrip();

        string ThemeArt(string part) => Arena switch
        {
            CityArena => "RedLightCity" + part,
            SiteArena => "RedLightSite" + part,
            _ => "RedLight" + part,
        };

        Color ThemeFloorColor => Arena switch { CityArena => new Color(0.2f, 0.2f, 0.22f), SiteArena => new Color(0.55f, 0.5f, 0.42f), _ => Asphalt };
        Color ThemeWallColor => Arena switch { CityArena => new Color(0.72f, 0.72f, 0.7f), SiteArena => new Color(0.85f, 0.45f, 0.1f), _ => Wall };

        // A side wall the length of the strip: one stretched piece on the playground, pieces of about 10 m on the others
        // (their models are that long).
        void SideWall(Vector3 middle, float total, float side)
        {
            if (Arena == PlaygroundArena)
            {
                ArenaKit.Box(root, "Wall", middle, new Vector3(1.2f, 2.4f, total), Wall, art: "RedLightWall");
                return;
            }
            int pieces = Mathf.Max(1, Mathf.RoundToInt(total / 10f));
            float each = total / pieces;
            for (int i = 0; i < pieces; i++)
                ArenaKit.Box(root, "Wall", middle + Vector3.forward * ((i + 0.5f) * each - total * 0.5f), new Vector3(1.2f, 2.4f, each + 0.02f),
                    ThemeWallColor, Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f), art: ThemeArt("Wall")); // the inner face to the road
        }

        // An obstacle on the way (number i of the strip's, standing on the road at foot): a hay bale, or the theme's.
        void Obstacle(int i, Vector3 foot, System.Random random)
        {
            switch (Arena)
            {
                case CityArena:
                    if (i % 3 == 0)
                        ArenaKit.Box(root, "Cones", foot + Vector3.up * 0.6f, new Vector3(3f, 1.2f, 3f), new Color(1f, 0.45f, 0.1f),
                            Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), art: "RedLightCityCones");
                    else
                        ArenaKit.Box(root, "Barrier", foot + Vector3.up * 0.6f, new Vector3(4f, 1.2f, 1.2f), new Color(0.85f, 0.2f, 0.2f),
                            Quaternion.Euler(0f, ((float)random.NextDouble() - 0.5f) * 30f, 0f), art: "RedLightCityBarrier");
                    break;
                case SiteArena:
                    if (i % 2 == 0)
                        ArenaKit.Box(root, "Pipe", foot + Vector3.up * 1.2f, new Vector3(2.4f, 2.4f, 4f), new Color(0.6f, 0.6f, 0.58f),
                            Quaternion.Euler(0f, ((float)random.NextDouble() - 0.5f) * 50f, 0f), art: "RedLightSitePipe");
                    else
                        ArenaKit.Box(root, "Pallet", foot + Vector3.up * 0.8f, new Vector3(3f, 1.6f, 3f), new Color(0.71f, 0.33f, 0.24f),
                            Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f), art: "RedLightSitePallet");
                    break;
                default:
                    var bale = ArenaKit.Cylinder(root, "HayBale", foot + Vector3.up * 1.1f, 2.2f, 2.6f, Straw, collider: true, art: "RedLightHayBale");
                    bale.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    break;
            }
        }

        // The quarter lines are checkpoints: a chequered flag on a post at each wall, so they read as more than paint.
        void Checkpoints()
        {
            for (int q = 1; q < 4; q++)
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 at = center + new Vector3(s * (HalfWidth + 0.6f), 0f, -HalfLength + q * length / 4f);
                    ArenaKit.Box(root, "CheckpointPost", at + Vector3.up * 3.2f, new Vector3(0.3f, 4f, 0.3f), new Color(0.15f, 0.15f, 0.17f), collider: false);
                    for (int k = 0; k < 4; k++)
                        for (int r = 0; r < 2; r++)
                            ArenaKit.Box(root, "CheckpointFlag", at + new Vector3(-s * (0.5f + k * 0.5f), 4.6f + r * 0.5f, 0f), new Vector3(0.5f, 0.5f, 0.05f),
                                (k + r) % 2 == 0 ? Color.white : new Color(0.1f, 0.1f, 0.1f), collider: false);
                }
        }

        GameObject Prop(string name, Vector3 at, Vector3 size, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * size.y * 0.5f, size, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        void ThemeScenery()
        {
            if (Arena == CityArena) City();
            else if (Arena == SiteArena) Site();
        }

        void City()
        {
            float total = length + 70f;
            ArenaKit.Box(root, "Pavement", center + new Vector3(0f, -0.55f, 5f), new Vector3(HalfWidth * 2f + 120f, 1f, total + 160f), new Color(0.69f, 0.69f, 0.66f),
                collider: false);
            var random = new System.Random(17);
            foreach (float s in new[] { -1f, 1f })
            {
                // Buildings along both sides, a street of them; trees and lamps on the sidewalk between.
                for (float z = -HalfLength - 40f; z < HalfLength + 80f; z += 34f)
                {
                    float k = 0.8f + (float)random.NextDouble() * 0.6f;
                    Prop("Building", center + new Vector3(s * (HalfWidth + 24f), 0f, z), new Vector3(30f, 44f * k, 30f), new Color(0.6f, 0.58f, 0.55f),
                        s > 0 ? -90f : 90f, "RedLightCityBlock");
                }
                for (float z = -HalfLength - 20f; z < HalfLength + 30f; z += 24f)
                {
                    Prop("Tree", center + new Vector3(s * (HalfWidth + 5f), 0f, z), new Vector3(4f, 7f, 4f), new Color(0.3f, 0.5f, 0.25f), z * 7f, "RedLightCityTree");
                    Prop("Lamp", center + new Vector3(s * (HalfWidth + 3f), 0f, z + 12f), new Vector3(1f, 8f, 3f), new Color(0.3f, 0.3f, 0.32f),
                        s > 0 ? 90f : -90f, "RedLightCityLamp");
                }
            }
            Air(new Vector3(58f, -30f, 0f), new Color(1f, 0.96f, 0.88f), 1.55f, new Color(0.78f, 0.84f, 0.9f), 0.0018f,
                new Color(0.52f, 0.72f, 0.95f), new Color(0.55f, 0.7f, 0.95f), new Color(0.9f, 0.9f, 0.88f), new Color(0.45f, 0.45f, 0.45f), 1.05f);
        }

        void Site()
        {
            float total = length + 70f;
            ArenaKit.Box(root, "Ground", center + new Vector3(0f, -0.55f, 5f), new Vector3(HalfWidth * 2f + 200f, 1f, total + 200f), new Color(0.55f, 0.5f, 0.42f),
                collider: false);
            foreach (var (x, z, yaw) in new[] { (-60f, -120f, 30f), (70f, 40f, 200f), (-65f, 150f, 120f) })
                Prop("Crane", center + new Vector3(x, 0f, z), new Vector3(24f, 60f, 24f), new Color(0.96f, 0.8f, 0.1f), yaw, "RedLightSiteCrane");
            foreach (var (x, z) in new[] { (-50f, -60f), (52f, -150f), (50f, 120f), (-48f, 80f) })
                Prop("Scaffold", center + new Vector3(x, 0f, z), new Vector3(20f, 20f, 6f), new Color(0.6f, 0.6f, 0.6f), x > 0 ? -90f : 90f, "RedLightSiteScaffold");
            foreach (var (x, z, k) in new[] { (-36f, -10f, 1f), (38f, -80f, 1.3f), (34f, 170f, 0.9f), (-34f, 130f, 1.1f), (40f, 10f, 0.8f) })
                Prop("Gravel", center + new Vector3(x, 0f, z), new Vector3(10f, 5f, 10f) * k, new Color(0.55f, 0.5f, 0.42f), x * 9f, "QuarryGravelPile");
            foreach (var (x, z, yaw) in new[] { (-34f, 40f, 60f), (36f, -30f, 250f) })
                Prop("Digger", center + new Vector3(x, 0f, z), new Vector3(4.5f, 5f, 9f), new Color(0.9f, 0.7f, 0.12f), yaw, "QuarryExcavator");
            Air(new Vector3(36f, -70f, 0f), new Color(1f, 0.9f, 0.74f), 1.5f, new Color(0.86f, 0.8f, 0.68f), 0.0028f,
                new Color(0.62f, 0.74f, 0.88f), new Color(0.6f, 0.68f, 0.86f), new Color(0.95f, 0.86f, 0.72f), new Color(0.5f, 0.44f, 0.34f), 1.05f);
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(Mathf.Max(450f, length)).ClearToSky()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
        }
    }
}
