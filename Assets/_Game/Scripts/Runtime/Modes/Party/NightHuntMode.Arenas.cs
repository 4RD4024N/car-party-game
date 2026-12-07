using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The hunt's four nights, built in code at the mode's centre into the same lists (starts, hiding places, patrol); all fit inside InVillage's reach</summary>
    public partial class NightHuntMode
    {
        const int Arenas = 4;
        const int VillageArena = 0, ZooArena = 1, ShroomArena = 2, DrownArena = 3;
        static readonly string[] ArenaNames = { "Lanetli Köy", HauntZooArena.ArenaName, "Dev Mantar Ormanı", "Sular Altındaki Kasaba" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.night." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this map (0 cursed village, 1 zoo, 2 mushroom forest, 3 drowned town), to try one out; -1: another each time.")]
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
            ApplyNightLook();
            switch (Arena)
            {
                case ZooArena:
                    root = ArenaKit.Root("NightHuntZoo");
                    HauntZooArena.Build(root, center, hiderSpots, hunterSpots, hidingPlaces, patrol, lamps);
                    break;
                case ShroomArena:
                    BuildShroomForest();
                    break;
                case DrownArena:
                    root = HauntDrownArena.Build(center, hiderSpots, hunterSpots, hidingPlaces, patrol);
                    break;
                default:
                    BuildVillage();
                    break;
            }
        }

        // the village's night as set in the fields, to return to after the zoo
        (Color fog, float density, Color ambient, Color hunterFog, float hunterDensity, Color hunterAmbient)? fieldNight;

        // read by SetNight, whose night is off while a map is built; mushrooms and town set their own fog each frame, the zoo keeps these
        void ApplyNightLook()
        {
            fieldNight ??= (fogColor, fogDensity, ambient, hunterFogColor, hunterFogDensity, hunterAmbient);
            (fogColor, fogDensity, ambient, hunterFogColor, hunterFogDensity, hunterAmbient) =
                Arena == ZooArena ? HauntZooArena.Night : fieldNight.Value;
        }
    }
}
