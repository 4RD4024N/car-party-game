using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes.Hud
{
    public enum HudMapKind
    {
        /// <summary>A car of the player's own side.</summary>
        Mate,
        /// <summary>A rival in view.</summary>
        Rival,
        /// <summary>The place a rival was last seen at.</summary>
        LastSeen,
        Money,
        /// <summary>Where to go now.</summary>
        Goal,
        /// <summary>It may be there: an outline only.</summary>
        MaybeGoal,
    }

    public struct HudMapMark
    {
        public HudMapKind Kind;
        public Vector3 Position;
        /// <summary>Where a car's nose points.</summary>
        public Vector3 Forward;
        /// <summary>0..1: how strongly it is drawn (a last place fades).</summary>
        public float Strength;
        /// <summary>Off the map it waits at the rim, towards where it is.</summary>
        public bool Pinned;
        public Color Tint;
    }

    /// <summary>What the minimap shows beside the streets.</summary>
    public sealed class HudMap
    {
        /// <summary>From the middle to the rim (m).</summary>
        public float Range = 120f;
        public readonly List<HudMapMark> Marks = new();

        public void Clear() => Marks.Clear();
    }
}
