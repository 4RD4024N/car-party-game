using System;
using System.Collections.Generic;

namespace CarParty.CombatGen
{
    /// <summary>A set piece placed on a stretch of the lap (from the recipe or moved by hand in the editor).</summary>
    [Serializable]
    public struct PieceSpan
    {
        public string piece;    // ICombatPiece id
        public float from, to;  // m along the lap
        public bool right;      // for pieces with a side
        public int seed;        // the piece's own random stream
    }

    /// <summary>
    /// A set piece: canyon, crest jump, combat zone... A class with <see cref="CombatPieceAttribute"/> is found by
    /// reflection, so a new piece is a new file. Pieces never know each other: they talk through the plan (spans, edges,
    /// widths) and the build (what is placed where).
    /// </summary>
    public interface ICombatPiece
    {
        /// <summary>Its length on the lap (m): rolled from the recipe's wish, or its own.</summary>
        float Length(System.Random random, UnityEngine.Vector2 wish);

        /// <summary>How well the stretch suits the piece (0: not at all).</summary>
        float Fits(CombatPlan plan, float from, float to);

        /// <summary>Changes the plan on its stretch: road widths, heights, edges, surface. Runs before the land is made.</summary>
        void Shape(CombatPlan plan, PieceSpan span);

        /// <summary>Places its things once the road and land exist.</summary>
        void Build(CombatBuild build, PieceSpan span);
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CombatPieceAttribute : Attribute
    {
        public readonly string id;
        public CombatPieceAttribute(string id) => this.id = id;
    }

    public static class CombatPieces
    {
        public static IReadOnlyList<(string id, ICombatPiece item)> All => Registry<ICombatPiece, CombatPieceAttribute>.All(a => a.id);

        public static ICombatPiece Get(string id)
        {
            foreach (var (pieceId, item) in All)
                if (pieceId == id) return item;
            return null;
        }
    }
}
