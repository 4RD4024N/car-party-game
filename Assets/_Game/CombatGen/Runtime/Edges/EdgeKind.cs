using System;
using System.Collections.Generic;

namespace CarParty.CombatGen
{
    /// <summary>What a stretch of edge is like where it is planned: the planner asks each kind how well it fits.</summary>
    public readonly struct EdgeContext
    {
        public readonly float along;      // m from the start
        public readonly bool outsideOfBend;
        public readonly float bendness;   // 0 straight .. 1 tight bend
        public readonly float grade;

        public EdgeContext(float along, bool outsideOfBend, float bendness, float grade)
        {
            this.along = along;
            this.outsideOfBend = outsideOfBend;
            this.bendness = bendness;
            this.grade = grade;
        }
    }

    /// <summary>A kind's numbers for one stretch, rolled when the stretch is planned.</summary>
    [Serializable]
    public struct EdgeParams
    {
        public float height;
        public float width;
        public float steepness; // rise over run
    }

    /// <summary>
    /// One way the play area ends past the verge: a rising slope, a berm, a cluster of trees... A kind is a class with
    /// <see cref="EdgeKindAttribute"/>; it is found by reflection, so a new kind is a new file and nothing else.
    /// </summary>
    public interface IEdgeKind
    {
        /// <summary>How much the planner wants this kind here (0: never).</summary>
        float Weight(in EdgeContext context);

        EdgeParams Roll(System.Random random, in EdgeContext context);

        /// <summary>Land above the verge's level at <paramref name="x"/> m past the verge's outer end (x ≥ 0).</summary>
        float Height(float x, in EdgeParams p);

        /// <summary>How far past the verge the shape runs before the land takes over (m).</summary>
        float Reach(in EdgeParams p);
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class EdgeKindAttribute : Attribute
    {
        public readonly string id;
        public EdgeKindAttribute(string id) => this.id = id;
    }

    /// <summary>Every edge kind in the loaded assemblies, by id.</summary>
    public static class EdgeKinds
    {
        public static IReadOnlyList<(string id, IEdgeKind item)> All => Registry<IEdgeKind, EdgeKindAttribute>.All(a => a.id);

        public static int IndexOf(string id)
        {
            var list = All;
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) return i;
            return -1;
        }

        public static IEdgeKind At(int index) => index >= 0 && index < All.Count ? All[index].item : null;
        public static string IdAt(int index) => index >= 0 && index < All.Count ? All[index].id : null;
    }
}
