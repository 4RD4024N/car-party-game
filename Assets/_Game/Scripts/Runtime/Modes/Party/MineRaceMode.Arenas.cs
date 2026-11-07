using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The minefield's four maps, built in code on every machine alike: Cephe Hattı (the walled strip), Dev Mayın Avcısı
    /// (a square raced corner to corner), Savana (a Y-split with a short lane of many mines and a long one of few) and
    /// Tuz Gölü (an S-curve). Each is a cell mask on a grid of its own: the mine layout, the floor and the bots' costs
    /// keep to the mask, and only its squares count as crossed.
    /// </summary>
    public partial class MineRaceMode
    {
        const int Arenas = 4;
        const int MineRetroIndex = 1, SavannaArena = 2, SaltArena = 3;
        static readonly string[] ArenaNames = { "Cephe Hattı", "Dev Mayın Avcısı", "Savana", "Tuz Gölü" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this map (0 Cephe Hattı, 1 Dev Mayın Avcısı, 2 Savana, 3 Tuz Gölü), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        bool Savanna => Arena == SavannaArena;

        // The strip's own grid, as the scene set it: every other map replaces it while it is up.
        (Vector3 center, int columns, int rows, float cell)? stripGrid;
        // Tuz Gölü, the S-curve: null on every other map. It answers everything the strip's straight rows can't.
        MineSaltArena salt;
        // Savana, for the bot planning now: is the short lane its choice.
        bool planPrefersRisk;

        /// <summary>Host, before a round: another map than last time.</summary>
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
            stripGrid ??= (center, columns, rows, cell);
            (center, columns, rows, cell) = stripGrid.Value;
            switch (Arena)
            {
                case MineRetroIndex: BuildMineRetro(); break;
                case SavannaArena: BuildSavanna(); break;
                case SaltArena: BuildSalt(); break;
                default: BuildTrack(); break;
            }
        }

        void BuildSavanna()
        {
            (columns, rows, cell) = (MineSavannaLayout.Columns, MineSavannaLayout.Rows, MineSavannaLayout.Cell);
            root = ArenaKit.Root("MineSavanna");
            MineSavannaArena.Build(root, center);
            BuildFieldViews();
        }

        void BuildSalt()
        {
            (center, columns, rows, cell) = (MineSaltField.Center, MineSaltField.Columns, MineSaltField.Rows, MineSaltField.CellSize);
            root = ArenaKit.Root("MineSalt");
            salt = new MineSaltArena(root);
            BuildFieldViews();
        }

        // What every sand map shares: the height field, the tyre tracks, the squares as last shown.
        void BuildFieldViews()
        {
            BuildSand();
            BuildTyreTrails();
            marks = new GameObject[CellCount];
            shown = new byte[CellCount];
        }

        string ArenaInstructions => Arena switch
        {
            MineRetroIndex => MineRetroInstructions,
            SavannaArena => "Bitişe ilk sen var! Yol ikiye ayrılıyor: kısa yolda çok, uzun yolda az mayın var. Teker izlerini takip et.",
            SaltArena => "Bitişe ilk sen var! Tuz kabuğunda gizli mayınlara dikkat et; güvenli yolu bulmak için teker izlerini takip et.",
            _ => "Bitişe ilk sen var! Kumda gizli mayınlara dikkat et; güvenli yolu bulmak için teker izlerini takip et.",
        };

        float TrailLift => salt != null ? MineSaltArena.TrailLift : 0.035f;

        /// <summary>A square of this map's field (its mask), not just of the grid's box round it.</summary>
        bool InCellMask(int index) => Savanna ? MineSavannaLayout.InMask(index) : salt == null || salt.Field.IsField(index);

        bool PastFinish(Vector3 position) =>
            MineRetroOn ? MineRetroAtFinish(position)
            : salt != null ? MineSaltField.PastFinish(position)
            : position.z > center.z + HalfLength;

        int ProgressAt(int index, Vector3 position) =>
            MineRetroOn ? MineRetroGrid.Progress(index)
            : salt != null ? MineSaltField.Percent(position)
            : Mathf.Min(99, (index / columns) * 100 / rows);

        // A car put back faces on along the way, not at a wall.
        Quaternion RespawnFacing(Vector3 position) =>
            MineRetroOn ? Quaternion.Euler(0f, 45f, 0f)
            : salt != null ? MineSaltField.Facing(position)
            : Quaternion.identity;
    }
}
