using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The minefield's maps: the recipes' courses (ArtSource/Maps/_build/PartyMine.py), then one more for each of mapScenes (the front generator's)</summary>
    public partial class MineRaceMode
    {
        static readonly string[] Recipes = { "mine_front", "mine_fort", "mine_beach", "mine_pass" };
        int Arenas => Recipes.Length + MapSceneCount;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => option < Recipes.Length ? "map.mine." + option : "map." + MapSceneAt(option - Recipes.Length);
        protected override bool BuildsOverSceneFor(int choice) => Mathf.Abs(choice) % Arenas >= Recipes.Length;
        protected override int SceneIndexFor(int choice) => Mathf.Max(0, Mathf.Abs(choice) % Arenas - Recipes.Length);
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => Generated ? MapSceneAt(Arena - Recipes.Length) : Recipes[Arena];
        int lastArena = -1;
        [Tooltip("Always this map (0 no man's land, 1 desert fort, 2 landing beach, 3 snow pass, 4+ the generated scenes in mapScenes order), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        bool Generated => Arena >= Recipes.Length;

        // the map this round is on, and the bots' ways over it
        MineField field;
        MineRoute route;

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
            if (Generated)
            {
                AttachFront();
                return;
            }
            root = ArenaKit.Root("MineCourse");
            var map = PartyMap.Load(ArenaName, root, center);
            var course = map ? MineCourse.On(map, ArenaName) : null;
            if (!course) return;
            PartyGate.Chequered(root, "FinishGate", course.Finish, course.Facing(course.Finish), course.FinishHalf + 1.2f);
            Attach(course);
        }

        // the scene brings the map; this side only draws on it. Nothing while the scene is not up yet
        void AttachFront()
        {
            if (!MapShown || !MineFront.Current) return;
            root = ArenaKit.Root("MineFrontMarks");
            Attach(MineFront.Current);
        }

        void Attach(MineField on)
        {
            field = on;
            shown = new byte[CellCount];
            BuildTyreTrails();
        }

        string ArenaInstructions => Loc.T(Generated ? "mode.mine.rules" : "mode.mine.rules.fork");
    }
}
