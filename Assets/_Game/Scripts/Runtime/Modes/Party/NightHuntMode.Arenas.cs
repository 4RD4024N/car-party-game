using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The hunt's four nights, all built in code at the mode's centre and filling the same lists (the starts, the hiding
    /// places, the patrol): the cursed village, the zoo after closing (<see cref="HauntZooArena"/>), the forest of giant
    /// mushrooms (<see cref="HauntShroomArena"/>) and the half-drowned town (<see cref="HauntDrownArena"/>). All of them
    /// fit inside <see cref="InVillage"/>'s reach, so the night and the fall check are the same on each.
    /// </summary>
    public partial class NightHuntMode
    {
        const int Arenas = 4;
        const int VillageArena = 0, ZooArena = 1, ShroomArena = 2, DrownArena = 3;
        static readonly string[] ArenaNames = { "Lanetli Köy", HauntZooArena.ArenaName, "Dev Mantar Ormanı", "Sular Altındaki Kasaba" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this map (0 cursed village, 1 zoo, 2 mushroom forest, 3 drowned town), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another night than last time.</summary>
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

        // The village's night as set in the fields, kept for going back to it after the zoo.
        (Color fog, float density, Color ambient, Color hunterFog, float hunterDensity, Color hunterAmbient)? fieldNight;

        // Read by SetNight, whose night is off while a map is built (ClearMap turns it off). The mushrooms and the town
        // set their own fog over this each frame, the zoo keeps to these values.
        void ApplyNightLook()
        {
            fieldNight ??= (fogColor, fogDensity, ambient, hunterFogColor, hunterFogDensity, hunterAmbient);
            (fogColor, fogDensity, ambient, hunterFogColor, hunterFogDensity, hunterAmbient) =
                Arena == ZooArena ? HauntZooArena.Night : fieldNight.Value;
        }

        // What the hunters are told while they wait, and each map's own hint for the instructions.
        string DenText => Arena switch
        {
            ZooArena => "Bekçi ofisindesin.",
            ShroomArena => "Ana mantarın dibindesin.",
            DrownArena => "Kilise adasındasın.",
            _ => "Şapeldesin.",
        };

        string ArenaHint => Arena switch
        {
            ZooArena => " Göldeki su arabayı yavaşlatır, akvaryum tünelinin ışığı seni ele verir.",
            ShroomArena => " Mantar ışığında durma, spor bulutlarında saklan.",
            DrownArena => " Sığ su arabayı yavaşlatır, dar iskeleler tek geçittir.",
            _ => string.Empty,
        };
    }
}
