using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// TRON's four arenas, built in code on every machine alike, and what differs between them: the shape the deadly edge
    /// closes in as (square, circle, hexagon, square) and the solid obstacles on the floor. The trails, the clock and the
    /// bots' way of choosing stay the mode's own; here are only the questions those ask of the arena in play.
    /// All positions are (x, z) from the arena's middle.
    /// </summary>
    public partial class TronMode
    {
        const int Arenas = 4;
        const int GridArena = 0, AbyssArena = 1, RetroArena = 2, AuroraArena = 3;
        static readonly string[] ArenaNames = { "Sanal Izgara", "Derin Okyanus Çukuru", TronRetroArena.DisplayName, TronAuroraArena.ArenaName };
        // One short line for the instructions: an arena's obstacles are walls like any other.
        static readonly string[] ArenaWarnings = { string.Empty, " Mercanlara da değme.", " Neon sütunlara da değme.", " Dikili taşlara da değme." };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        bool IsRetro => Arena == RetroArena;
        bool IsAurora => Arena == AuroraArena;
        Color EdgeTint => IsAurora ? TronAuroraArena.EdgeColor : Edge;
        int lastArena = -1;
        [Tooltip("Always this arena (0 neon grid, 1 deep sea, 2 retrowave, 3 aurora stones), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        // The hexagon's rig, which moves its own six edge walls.
        TronRetroArena retro;

        /// <summary>Host, before a round: another arena than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        /// <summary>Is this point past the deadly edge at this distance from the middle?</summary>
        bool PastEdge(Vector2 p, float edge) => Arena switch
        {
            AbyssArena => TronAbyssArena.PastEdge(p, edge),
            RetroArena => TronRetroArena.Outside(p, edge),
            _ => Mathf.Abs(p.x) > edge || Mathf.Abs(p.y) > edge,
        };

        /// <summary>Has the car touched one of the arena's obstacles? A crash, like any other wall.</summary>
        bool HitsObstacle(Vector2 nose, Vector2 middle) => Arena switch
        {
            AbyssArena => TronAbyssArena.HitsCoral(nose),
            RetroArena => TronRetroArena.HitsPillar(nose) || TronRetroArena.HitsPillar(middle),
            AuroraArena => TronAuroraArena.HitsStone(nose),
            _ => false,
        };

        /// <summary>Metres from this point in to the edge (negative: past it).</summary>
        float RoomToEdge(Vector2 p, float edge) => Arena switch
        {
            AbyssArena => TronAbyssArena.EdgeRoom(p, edge),
            RetroArena => TronRetroArena.Room(p, edge),
            _ => edge - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)),
        };

        /// <summary>Bots: how far along a ray (d normalised) until the edge or an obstacle, up to <paramref name="best"/>.</summary>
        float RayFree(Vector2 p, Vector2 d, float edge, float best)
        {
            switch (Arena)
            {
                case AbyssArena:
                    return TronAbyssArena.FreeAlong(p, d, edge, best);
                case RetroArena:
                    best = Mathf.Min(best, TronRetroArena.RayToEdge(p, d, edge));
                    return Mathf.Min(best, TronRetroArena.RayToPillar(p, d));
                case AuroraArena:
                    return TronAuroraArena.StoneDistance(p, d, RayToSquare(p, d, edge, best));
                default:
                    return RayToSquare(p, d, edge, best);
            }
        }

        static float RayToSquare(Vector2 p, Vector2 d, float edge, float best)
        {
            if (d.x > 1e-4f) best = Mathf.Min(best, (edge - p.x) / d.x);
            if (d.x < -1e-4f) best = Mathf.Min(best, (-edge - p.x) / d.x);
            if (d.y > 1e-4f) best = Mathf.Min(best, (edge - p.y) / d.y);
            if (d.y < -1e-4f) best = Mathf.Min(best, (-edge - p.y) / d.y);
            return best;
        }
    }
}
