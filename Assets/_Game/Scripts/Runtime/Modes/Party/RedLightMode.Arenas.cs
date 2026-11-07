using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The red light's four arenas, the same rules on each: the playground (the straight strip, pink walls, hay bales),
    /// Lale Bahçeleri (an S over a canal, a windmill for a watcher, see the .RedLightTulip part), Şantiye (a zigzag up
    /// onto a scaffold deck under swinging loads, the .RedLightSiteDeck part) and Gece Müzesi (three parallel corridors
    /// between checkpoint halls, the .RedLightMuseum part). Progress is measured along each arena's own route, not along
    /// z, and on every one the quarter lines (the museum's halls) are checkpoints: a car caught on red goes back to the
    /// last one it passed.
    /// </summary>
    public partial class RedLightMode
    {
        const int Arenas = 4;
        const int PlaygroundArena = 0, SiteArena = 2; // TulipArena (1) and MuseumArena (3) stand with their maps
        static readonly string[] ArenaNames = { "Oyun Parkı", TulipArenaName, "Şantiye", "Gece Müzesi" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 playground, 1 tulip gardens, 2 building site, 3 night museum), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another arena than last time.</summary>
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

        // The museum's corridors want the map of the arena; the strip has always had one round its start. The S and the
        // zigzag steer along their own route themselves (a grid round their start would pull a bot past it back to its edge,
        // and the zigzag's deck stands over a floor the grid would take for the road).
        public override bool BotsUseGrid => Arena is PlaygroundArena or MuseumArena;

        public override Bounds BotArea => Arena == MuseumArena ? MuseumRoute.BotArea : base.BotArea;

        // ================= Progress along the arena's route =================

        // Metres on from the start line: below 0 at the starts, past the mode's length over the finish.
        float RouteAlong(Vector3 position) => Arena switch
        {
            TulipArena => TulipAlong(position) + HalfLength,
            SiteArena => SiteDeckAlong(position) * length / RedLightSiteDeckRoute.Length,
            _ => position.z - center.z + HalfLength,
        };

        // Off the road for good: fallen, or somewhere no driving can bring a car.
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

        // Back to checkpoint number quarter (1..3), never the start.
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

        // ================= The strip's parts =================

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
