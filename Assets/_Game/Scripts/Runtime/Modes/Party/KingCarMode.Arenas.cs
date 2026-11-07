using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The king's four courtyards, each built in code on every machine alike by its own part of this class: the jousting
    /// tournament (<see cref="BuildKingJoust"/>), the desert kasbah's wadi (<see cref="BuildKingDesertWadi"/>), the toy room
    /// (<see cref="BuildKingToy"/>) and sunken Atlantis (<see cref="BuildAtlantis"/>). Each has a castle at either end in
    /// the same place, so the kings' starts and the castle roads hold on all four; the field between is each one's own.
    /// </summary>
    public partial class KingCarMode
    {
        const int Arenas = 4;
        const int JoustArena = 0, DesertArena = 1, ToyArena = 2; // AtlantisArena = 3: with its map
        static readonly string[] ArenaNames = { JoustName, "Çöl Kalesi", KingToyName, "Batık Atlantis" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this courtyard (0 tournament, 1 desert, 2 toy room, 3 Atlantis), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        static readonly Color Sand = new(0.902f, 0.827f, 0.659f);       // #E6D3A8
        static readonly Color Adobe = new(0.851f, 0.78f, 0.62f);        // #D9C79E
        static readonly Color Bark = new(0.478f, 0.353f, 0.188f);       // #7A5A30

        /// <summary>Host, before a round: another courtyard than last time.</summary>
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

        // ================= Bot roads: the field's own =================
        // The wadi and Atlantis have levels of their own and a whole graph each (see Navigation); these two lie flat.

        // Points on the middle line (x, z), once.
        IEnumerable<(float x, float z)> ArenaRoadPoints() => Arena == ToyArena ? KingToyRoadPoints : JoustRoadPoints;

        // Points on one half of the field (x, z > 0), mirrored to the other.
        IEnumerable<(float x, float z)> ArenaHalfPoints() => Arena == ToyArena ? KingToyHalfPoints : JoustHalfPoints;

        // Flat markings cast no shadow.
        void Shadowless()
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
