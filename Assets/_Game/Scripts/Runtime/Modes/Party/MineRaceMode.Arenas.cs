using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The minefield's four maps: strip, square, Savana (Y-split), Tuz Gölü (S-curve)</summary>
    public partial class MineRaceMode
    {
        const int Arenas = 4;
        const int MineRetroIndex = 1, SavannaArena = 2, SaltArena = 3;
        static readonly string[] ArenaNames = { "Cephe Hattı", "Dev Mayın Avcısı", "Savana", "Tuz Gölü" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.mine." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this map (0 Cephe Hattı, 1 Dev Mayın Avcısı, 2 Savana, 3 Tuz Gölü), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        bool Savanna => Arena == SavannaArena;

        // scene's strip grid, replaced by other maps while up
        (Vector3 center, int columns, int rows, float cell)? stripGrid;
        // Tuz Gölü S-curve, null on other maps
        MineSaltArena salt;
        bool planPrefersRisk;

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

        void BuildFieldViews()
        {
            BuildSand();
            BuildTyreTrails();
            marks = new GameObject[CellCount];
            shown = new byte[CellCount];
        }

        string ArenaInstructions => Arena switch
        {
            MineRetroIndex => Loc.T(MineRetroInstructions),
            SavannaArena => Loc.T("mode.mine.rules.savanna"),
            SaltArena => Loc.T("mode.mine.rules.salt"),
            _ => Loc.T("mode.mine.rules"),
        };

        float TrailLift => salt != null ? MineSaltArena.TrailLift : 0.035f;

        bool InCellMask(int index) => Savanna ? MineSavannaLayout.InMask(index) : salt == null || salt.Field.IsField(index);

        bool PastFinish(Vector3 position) =>
            MineRetroOn ? MineRetroAtFinish(position)
            : salt != null ? MineSaltField.PastFinish(position)
            : position.z > center.z + HalfLength;

        int ProgressAt(int index, Vector3 position) =>
            MineRetroOn ? MineRetroGrid.Progress(index)
            : salt != null ? MineSaltField.Percent(position)
            : Mathf.Min(99, (index / columns) * 100 / rows);

        Quaternion RespawnFacing(Vector3 position) =>
            MineRetroOn ? Quaternion.Euler(0f, 45f, 0f)
            : salt != null ? MineSaltField.Facing(position)
            : Quaternion.identity;
    }
}
