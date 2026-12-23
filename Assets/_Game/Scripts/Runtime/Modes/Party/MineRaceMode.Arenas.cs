using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The minefield's maps: four built in code (strip, square, Savana's Y-split, Tuz Gölü's S-curve), then one more for each of mapScenes (the front generator's)</summary>
    public partial class MineRaceMode
    {
        const int CodeArenas = 4;
        int Arenas => CodeArenas + MapSceneCount;
        const int MineRetroIndex = 1, SavannaArena = 2, SaltArena = 3;
        static readonly string[] ArenaNames = { "Cephe Hattı", "Dev Mayın Avcısı", "Savana", "Tuz Gölü" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => option < CodeArenas ? "map.mine." + option : "map." + MapSceneAt(option - CodeArenas);
        protected override bool BuildsOverSceneFor(int choice) => Mathf.Abs(choice) % Arenas >= CodeArenas;
        protected override int SceneIndexFor(int choice) => Mathf.Max(0, Mathf.Abs(choice) % Arenas - CodeArenas);
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => Generated ? MapSceneAt(Arena - CodeArenas) : ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this map (0 Cephe Hattı, 1 Dev Mayın Avcısı, 2 Savana, 3 Tuz Gölü, 4+ the generated scenes in mapScenes order), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        bool Savanna => Arena == SavannaArena;
        bool Generated => Arena >= CodeArenas;

        // the generated map this round is on, null on the ones built in code
        MineFront front;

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
            if (Generated)
            {
                AttachFront();
                return;
            }
            switch (Arena)
            {
                case MineRetroIndex: BuildMineRetro(); break;
                case SavannaArena: BuildSavanna(); break;
                case SaltArena: BuildSalt(); break;
                default: BuildTrack(); break;
            }
        }

        // the scene brings the map; this side only draws on it. False while the scene is not up yet
        bool AttachFront()
        {
            if (!MapShown || !MineFront.Current) return false;
            front = MineFront.Current;
            var lane = front.Lane;
            (center, columns, rows, cell) = (front.transform.position, lane.columns, lane.rows, lane.cell);
            root = ArenaKit.Root("MineFrontMarks");
            BuildTyreTrails();
            marks = new GameObject[CellCount];
            shown = new byte[CellCount];
            return true;
        }

        // under the land, or thrown over the wire: no way back in on its own
        bool OffTheFront(Vector3 position)
        {
            float ground = front.Height(position);
            return position.y < ground - 6f || front.Outside(position) > 1.5f && position.y < ground + 2f;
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
            : front ? front.Lane.Facing(position.z - center.z)
            : Quaternion.identity;
    }
}
