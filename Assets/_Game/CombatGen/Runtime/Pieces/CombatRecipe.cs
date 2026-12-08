using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// An ordered wish list of set pieces. Placed in order round the lap, each on the first stretch that suits it (the
    /// pieces judge the geometry); the seed decides the rest. The start is always first, at the line.
    /// </summary>
    [CreateAssetMenu(menuName = "Car Party/Combat Generator/Recipe", fileName = "Recipe")]
    public class CombatRecipe : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("Piece id (see the pieces' CombatPiece attributes).")]
            public string piece;
            [Tooltip("Length wished for (m); pieces with a length of their own ignore it.")]
            public Vector2 length = new(120f, 160f);
            [Tooltip("Without it the map is not made (an error); else it is left out with a warning.")]
            public bool required = true;
        }

        public List<Entry> entries = new();

        [Tooltip("Road between two pieces, at least (m).")]
        [Range(0f, 200f)] public float breathing = 60f;
    }
}
