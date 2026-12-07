using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The king's four courtyards, each built in code in its own partial; castles sit in the same place on all four.</summary>
    public partial class KingCarMode
    {
        const int Arenas = 4;
        const int JoustArena = 0, DesertArena = 1, ToyArena = 2;
        static readonly string[] ArenaNames = { JoustName, "Çöl Kalesi", KingToyName, "Batık Atlantis" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.king." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this courtyard (0 tournament, 1 desert, 2 toy room, 3 Atlantis), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        static readonly Color Sand = new(0.902f, 0.827f, 0.659f);
        static readonly Color Adobe = new(0.851f, 0.78f, 0.62f);
        static readonly Color Bark = new(0.478f, 0.353f, 0.188f);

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
                case DesertArena: BuildKingDesertWadi(); break;
                case ToyArena: BuildKingToy(); break;
                case AtlantisArena: BuildAtlantis(); break;
                case JoustArena:
                default: BuildKingJoust(); break;
            }
        }

        // the wadi and Atlantis have their own graphs (see Navigation); these two lie flat

        IEnumerable<(float x, float z)> ArenaRoadPoints() => Arena == ToyArena ? KingToyRoadPoints : JoustRoadPoints;

        IEnumerable<(float x, float z)> ArenaHalfPoints() => Arena == ToyArena ? KingToyHalfPoints : JoustHalfPoints;

        void Shadowless()
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
