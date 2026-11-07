using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>TRON's <see cref="TronAbyssArena">Derin Okyanus Çukuru</see>: a circle that closes in as a circle round four coral pillars.</summary>
    public partial class TronMode
    {
        bool IsAbyss => Arena == AbyssArena;

        // Every machine. The edge's colour stays ShowEdge's work (edgeGlow); its circle follows EdgeHalf in the arena's rig.
        void BuildAbyss()
        {
            edgeGlow = ArenaKit.Fade(new Color(Edge.r, Edge.g, Edge.b, 0.75f));
            root = TronAbyssArena.Build(center, half, wallHeight, edgeGlow, () => EdgeHalf);
        }
    }
}
