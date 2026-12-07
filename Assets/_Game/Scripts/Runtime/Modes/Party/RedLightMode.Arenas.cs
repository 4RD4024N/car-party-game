using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Red light's four arenas, same rules: playground strip, Lale Bahçeleri (.RedLightTulip), Şantiye (.RedLightSiteDeck), Gece Müzesi (.RedLightMuseum). Progress follows each arena's route; quarter lines (museum halls) are checkpoints</summary>
    public partial class RedLightMode
    {
        const int Arenas = 4;
        const int PlaygroundArena = 0, SiteArena = 2; // TulipArena (1) and MuseumArena (3) stand with their maps
        static readonly string[] ArenaNames = { "Oyun Parkı", TulipArenaName, "Şantiye", "Gece Müzesi" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.redlight." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 playground, 1 tulip gardens, 2 building site, 3 night museum), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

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
            switch (Arena)
            {
                case TulipArena: BuildTulip(); break;
                case SiteArena: BuildSiteDeck(); break;
                case MuseumArena: BuildMuseum(); break;
                default: BuildStrip(); break;
            }
        }

        // museum corridors need the arena map; the S and zigzag steer along their own route (a grid would pull bots back to the edge)
        public override bool BotsUseGrid => Arena is PlaygroundArena or MuseumArena;

        public override Bounds BotArea => Arena == MuseumArena ? MuseumRoute.BotArea : base.BotArea;


        // metres from the start line: below 0 at the starts, past the mode's length over the finish
        float RouteAlong(Vector3 position) => Arena switch
        {
            TulipArena => TulipAlong(position) + HalfLength,
            SiteArena => SiteDeckAlong(position) * length / RedLightSiteDeckRoute.Length,
            _ => position.z - center.z + HalfLength,
        };

        bool OffRoute(Vector3 position) => Arena switch
        {
            TulipArena => TulipOut(position),
            SiteArena => SiteDeckOffRoute(position),
            _ => position.y - center.y < -10f,
        };

        bool PastFinish(NetworkPlayer p) => Arena == MuseumArena ? MuseumPastFinish(p) : RouteAlong(p.transform.position) > length;

        int RoutePercent(NetworkPlayer p) => Arena == MuseumArena ? MuseumPercent(p)
            : Mathf.Clamp(Mathf.FloorToInt(RouteAlong(p.transform.position) * 100f / length), 0, 99);

        int RouteCheckpoint(NetworkPlayer p) => Arena == MuseumArena ? MuseumCheckpoint(p)
            : Mathf.Clamp(Mathf.FloorToInt(RouteAlong(p.transform.position) / (length / 4f)), 0, 3);

        void PutAtCheckpoint(NetworkPlayer p, int quarter)
        {
            switch (Arena)
            {
                case TulipArena:
                    var flower = TulipCheckpointPose(quarter, p.Slot);
                    p.Teleport(flower.position, flower.rotation);
                    break;
                case SiteArena:
                    var site = SiteDeckCheckpoint(quarter, p.Slot);
                    p.Teleport(site.position, site.rotation);
                    break;
                case MuseumArena:
                    MuseumPutBack(p, quarter);
                    break;
                default:
                    int lane = Mathf.Abs(p.Slot) % lanes;
                    p.Teleport(center + new Vector3(LaneX(lane), 0.6f, -HalfLength + quarter * length / 4f - 4f), Quaternion.identity);
                    break;
            }
        }


        // quarter lines are checkpoints: a chequered flag on a post at each wall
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
