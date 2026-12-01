using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// What the track is made of at any point, without textures or extra colliders: the generator bakes each sample's frame
    /// and band widths in here, and a query finds the nearest sample (a horizontal grid narrows the search; height picks the
    /// right level where the road crosses itself), measures the point's sideways offset from the centre line and reads off
    /// the band at that offset. Saved with the scene, so it works in play mode and in builds.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackSurfaceMap : MonoBehaviour
    {
        [SerializeField, HideInInspector] Vector3[] positions = Array.Empty<Vector3>();
        [SerializeField, HideInInspector] Vector3[] rights = Array.Empty<Vector3>();
        [SerializeField, HideInInspector] float[] widthLeft = Array.Empty<float>(), widthRight = Array.Empty<float>();
        [SerializeField, HideInInspector] CrossSection[] sections = Array.Empty<CrossSection>();
        [SerializeField, HideInInspector] float reach;

        const float CellSize = 16f;
        Dictionary<Vector2Int, List<int>> grid;

        public int SampleCount => positions.Length;

        public void Bake(TrackSample[] samples, CrossSection[] crossSections)
        {
            int n = samples?.Length ?? 0;
            positions = new Vector3[n];
            rights = new Vector3[n];
            widthLeft = new float[n];
            widthRight = new float[n];
            sections = new CrossSection[n];
            reach = 0f;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                positions[i] = s.position;
                rights[i] = s.right;
                widthLeft[i] = s.widthLeft;
                widthRight[i] = s.widthRight;
                sections[i] = crossSections != null && i < crossSections.Length ? crossSections[i] : default;
                reach = Mathf.Max(reach, s.widthLeft + sections[i].left.Beyond + sections[i].left.barrierGap,
                    s.widthRight + sections[i].right.Beyond + sections[i].right.barrierGap);
            }
            grid = null;
        }

        /// <summary>
        /// The band under <paramref name="worldPoint"/>, its sideways offset from the centre line (m, + right) and the nearest
        /// sample. <see cref="BandType.None"/> (and false) off the track or past its barriers.
        /// </summary>
        public bool TryGetBand(Vector3 worldPoint, out BandType band, out float lateral, out int sample)
        {
            band = BandType.None;
            lateral = 0f;
            sample = -1;
            if (positions.Length == 0) return false;
            if (grid == null) BuildGrid();

            Vector3 p = transform.InverseTransformPoint(worldPoint);
            var cell = Cell(p);
            int span = Mathf.CeilToInt((reach + 2f) / CellSize);
            float best = float.MaxValue;
            for (int dx = -span; dx <= span; dx++)
            for (int dz = -span; dz <= span; dz++)
            {
                if (!grid.TryGetValue(new Vector2Int(cell.x + dx, cell.y + dz), out var list)) continue;
                foreach (int i in list)
                {
                    // Horizontal distance, with height weighed in strongly so the right level of a crossing wins.
                    Vector3 d = p - positions[i];
                    float score = d.x * d.x + d.z * d.z + 25f * d.y * d.y;
                    if (score < best)
                    {
                        best = score;
                        sample = i;
                    }
                }
            }
            if (sample < 0) return false;

            lateral = Vector3.Dot(p - positions[sample], rights[sample]);
            band = BandAt(sample, lateral);
            return band != BandType.None;
        }

        /// <summary>The band at a sideways offset from the centre line at a sample.</summary>
        public BandType BandAt(int sample, float lateral)
        {
            bool right = lateral >= 0f;
            float a = Mathf.Abs(lateral);
            float road = right ? widthRight[sample] : widthLeft[sample];
            var side = right ? sections[sample].right : sections[sample].left;
            if (a <= road - side.line) return BandType.Asphalt;
            if (a <= road) return BandType.EdgeLine;
            a -= road;
            if (a <= side.kerb) return BandType.Kerb;
            a -= side.kerb;
            if (a <= side.grass) return BandType.Grass;
            a -= side.grass;
            if (a <= side.outer) return side.outerType == BandType.None ? BandType.Grass : side.outerType;
            return BandType.None;
        }

        void BuildGrid()
        {
            grid = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < positions.Length; i++)
            {
                var key = Cell(positions[i]);
                if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                list.Add(i);
            }
        }

        static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
    }

    /// <summary>
    /// A step that runs after the generator has built the track: put one on the generator's GameObject and it is called with
    /// the result and the road chunks. How systems outside the generator (the game's surface physics, say) hook in without
    /// the generator knowing about them.
    /// </summary>
    public interface ITrackBuildStep
    {
        void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks);
    }
}
