using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A stunt course standing in the world (<see cref="StuntCourseRoad"/> builds it): its checkpoints (ends of pieces, on flat road), the
    /// centre line bots and standings go by, and its obstacles.</summary>
    public class StuntTrack
    {
        public struct Checkpoint
        {
            public Vector3 position;
            public Quaternion rotation;
            public int lineIndex;
            public float minY;
        }

        public readonly List<Checkpoint> Checkpoints = new();
        /// <summary>For each checkpoint, its arch's opening.</summary>
        public readonly List<GateOpening> Gates = new();
        /// <summary>For each checkpoint, its arch's light (none over the start and the finish).</summary>
        public readonly List<Renderer> Lights = new();

        /// <summary>A car drove through a checkpoint's arch between two looks, the way the course goes.</summary>
        public bool WentThrough(int checkpoint, Vector3 from, Vector3 to) =>
            checkpoint < Gates.Count && Gates[checkpoint] && Gates[checkpoint].Crossed(from, to, forward: true);

        public readonly List<Vector3> Line = new();
        /// <summary>For each <see cref="Line"/> point, the road's up there (tipped in a bank, on its side on a wall ride).</summary>
        public readonly List<Vector3> LineUp = new();
        /// <summary>For each <see cref="Line"/> point, about the fastest a bot takes it (m/s): a banked turn's, or no limit.</summary>
        public readonly List<float> LineSpeed = new();
        /// <summary>For each <see cref="Line"/> point, whether cars can stand side by side there: level, not rolled up, out of
        /// every obstacle's reach.</summary>
        public readonly List<bool> LineRoom = new();
        /// <summary>Stretches with moving obstacles that can be worked out ahead (StuntCourseRoad), and the bodies that show them.</summary>
        public readonly List<StuntHazardRun> Runs = new();
        public readonly List<StuntHazardMover> Movers = new();
        const float RowLong = 5.5f, LaneWide = 2.4f;

        /// <summary>Places to put a car back at a checkpoint, rows of four from the back: up to runway metres behind it along flat unbroken road,
        /// never over a jump gap, up a wall ride, in a tube's wall or among obstacles.</summary>
        public List<Pose> PutBack(int checkpoint, float runway)
        {
            var at = Checkpoints[checkpoint];
            int index = at.lineIndex, floor = checkpoint > 0 ? Mathf.Max(0, Checkpoints[checkpoint - 1].lineIndex + 1) : 0;
            float back = 0f;
            while (index - 1 >= floor && index - 1 < LineUp.Count && back < runway)
            {
                float step = Vector3.Distance(Line[index], Line[index - 1]);
                if (step > 4f || LineUp[index - 1].y < 0.98f || Mathf.Abs(Line[index - 1].y - at.position.y) > 4f || !LineRoom[index - 1]) break;
                back += step;
                index--;
            }
            // hardly any behind it (a tube's end): the rows go on past it
            float room = back;
            for (int i = at.lineIndex; i + 1 < Line.Count && LineRoom[i + 1] && room < RowLong * 2f; i++)
                room += Vector3.Distance(Line[i], Line[i + 1]);
            Vector3 along = index + 1 < Line.Count ? Line[index + 1] - Line[index] : at.rotation * Vector3.forward;
            along.y = 0f;
            var rotation = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along.normalized) : at.rotation;
            var spots = new List<Pose>();
            int rows = Mathf.Clamp(Mathf.FloorToInt(room / RowLong) + 1, 1, 3), point = index;
            for (int row = 0; row < rows; row++)
            {
                Vector3 middle = Line[index] + rotation * Vector3.forward * (row * RowLong);
                while (point + 1 < Line.Count && (Line[point + 1] - middle).sqrMagnitude < (Line[point] - middle).sqrMagnitude) point++;
                middle.y = Line[point].y;
                for (int lane = 0; lane < 4; lane++) spots.Add(new Pose(middle + Vector3.up * 0.6f + rotation * Vector3.right * ((lane - 1.5f) * LaneWide), rotation));
            }
            return spots;
        }

        public float LowestY = float.MaxValue;
        public Transform Root { get; }

        /// <summary>About how far apart (m) the road's centre-line points are (<see cref="Line"/>).</summary>
        public const float SampleStep = 1f;

        public StuntTrack(string name, Vector3 start, Vector3 direction)
        {
            Root = ArenaKit.Root(name);
            direction.y = 0f;
            Checkpoints.Add(new Checkpoint
            {
                position = start + Vector3.up * 0.6f,
                rotation = Quaternion.LookRotation(direction),
                lineIndex = 0,
                minY = start.y,
            });
        }
    }
}
