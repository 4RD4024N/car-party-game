using System.Linq;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Derby arena list (dirt oval, farm figure-8, colosseum, skate park).</summary>
    public partial class DerbyMode
    {
        const int Arenas = 4;
        const int FarmArena = 1;
        static readonly string[] ArenaNames = { "Toprak Arena", "Çiftlik Çamuru", ColosseumArenaName, "Kaykay Parkı" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.derby." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 dirt, 1 farm, 2 colosseum, 3 skate park), to try one out; -1: another each time.")]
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
                case FarmArena: BuildFarmEight(); break;
                case ColosseumArena: BuildColosseum(); break;
                case DerbySkateIndex: BuildDerbySkate(); break;
                default: BuildBowl(); break;
            }
        }

        PartyMap map;
        Pose[] starts = System.Array.Empty<Pose>();

        /// <summary>One of the recipe maps (ArtSource/Maps/_build/PartyDerby.py). Its high walls and lid stop cars, not the camera.</summary>
        void LoadMap(string id, string name)
        {
            root = ArenaKit.Root(name);
            map = PartyMap.Load(id, root, center);
            if (!map) return;
            starts = map.Points("start").ToArray();
            foreach (var wall in map.GetComponentsInChildren<Collider>())
                if (wall.name.StartsWith("COL_shut")) wall.gameObject.AddComponent<Cameras.CameraPassThrough>();
        }
    }
}
