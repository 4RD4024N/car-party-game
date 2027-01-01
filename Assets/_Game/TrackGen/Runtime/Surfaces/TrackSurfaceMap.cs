using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Band lookup for any point on the track: baked sample frames and widths, nearest-sample query through a grid.
    /// Saved with the scene, so it works in play mode and builds.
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
            distances = null;
        }

        /// <summary>Band under a world point, its offset from the centre line (m, + right) and nearest sample; false off the track or past the barriers.</summary>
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
                    // height weighs heavily so the right level of a crossing wins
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

        /// <summary>Across the road 0..1 and metres along the lap, as the road's mesh carries them in its UVs; false off the asphalt and where it is too steep for water to stand.</summary>
        public bool TryGetPlace(Vector3 worldPoint, out float side, out float along)
        {
            side = along = 0f;
            if (!TryGetBand(worldPoint, out var band, out float lateral, out int i) || band is not (BandType.Asphalt or BandType.EdgeLine or BandType.Runoff)) return false;
            if (distances == null || distances.Length != positions.Length)
            {
                distances = new float[positions.Length];
                for (int k = 1; k < positions.Length; k++) distances[k] = distances[k - 1] + Vector3.Distance(positions[k - 1], positions[k]);
            }
            side = (lateral + widthLeft[i]) / Mathf.Max(0.01f, widthLeft[i] + widthRight[i]);
            Vector3 way = positions[Mathf.Min(i + 1, positions.Length - 1)] - positions[Mathf.Max(i - 1, 0)];
            along = distances[i] + Vector3.Dot(transform.InverseTransformPoint(worldPoint) - positions[i], way.normalized);
            return Vector3.Cross(way.normalized, rights[i]).y > 0.9905f;
        }

        float[] distances;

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
            // the turf creeps this far over a gravel trap's edge (Race Ground Strip draws it so)
            if (a <= side.grass + (side.outerType == BandType.Gravel && side.grass > 0.3f ? 0.4f : 0f)) return BandType.Grass;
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

    /// <summary>Runs after each build when put on the generator's GameObject; how outside systems hook in.</summary>
    public interface ITrackBuildStep
    {
        void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks);
    }
}
