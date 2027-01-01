using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A minefield to cross: squares that may hide a mine, how far on each one is, and the ground the mines blow holes in. Every machine has the same one;
    /// which squares are mined only the host knows. A recipe's course is a <see cref="MineCourse"/>, a generated scene's strip a <see cref="MineFront"/>.</summary>
    public abstract class MineField : MonoBehaviour
    {
        /// <summary>What the tyres leave and throw up here.</summary>
        public Color Trail { get; protected set; }
        public Color Dust { get; protected set; }

        // ---- the squares

        public abstract int Count { get; }
        /// <summary>From the start line to the finish line (m).</summary>
        public abstract float Length { get; }
        public abstract Vector3 Middle(int index);
        /// <summary>The square a place is in, -1 off them all.</summary>
        public abstract int CellAt(Vector3 world);
        /// <summary>Metres from the start line to a square along its way; less than 0 before it.</summary>
        public abstract float Along(int index);
        /// <summary>The square beside another one in the grid, -1 where there is none.</summary>
        public abstract int Beside(int index, int across, int up);
        public abstract Vector3 MinePosition(int index, int seed);
        /// <summary>Host: a round's mines. Some ways through are always left free, one of them along each branch.</summary>
        public abstract bool[] LayMines(float share, int seed);

        // ---- the ground

        /// <summary>The ground under a place, holes included.</summary>
        public abstract Vector3 OnGround(Vector3 world);
        public abstract Vector3 Normal(Vector3 world);
        /// <summary>Ground that tyres mark and mines lie in.</summary>
        public abstract bool Covers(Vector3 world);
        /// <summary>0..1: how deep in the hole of one square a place is.</summary>
        public abstract float Bowl(int index, Vector3 world);
        /// <summary>Digs the mines of <paramref name="blown"/> and fills in those of <paramref name="whole"/>.</summary>
        public abstract void Dig(IReadOnlyList<int> blown, IReadOnlyList<int> whole, int seed);

        // ---- the race

        public abstract Pose Start(int slot);
        /// <summary>A place to stand behind the finish line.</summary>
        public abstract Vector3 Rest(int slot);
        public abstract bool PastFinish(Vector3 world);
        /// <summary>The way on at a place.</summary>
        public abstract Quaternion Facing(Vector3 world);
        /// <summary>Under the land, or thrown over the border: no way back in on its own.</summary>
        public abstract bool Lost(Vector3 world);
        /// <summary>Where to drive once no square lies ahead.</summary>
        public abstract Vector3 Onward(Vector3 world);

        /// <summary>0..99: how much of the way is done in a square.</summary>
        public int Percent(int index) => Mathf.Clamp(Mathf.FloorToInt(Along(index) / Mathf.Max(1f, Length) * 100f), 0, 99);

        /// <summary>The square whose middle is nearest.</summary>
        public int Nearest(Vector3 world)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                var to = Middle(i) - world;
                float far = to.x * to.x + to.z * to.z;
                if (far < least) (best, least) = (i, far);
            }
            return best;
        }
    }
}
