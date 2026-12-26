using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Track surface as chunks of vertex columns across each sample, one submesh per <see cref="BandType"/>.
    /// A zero-width band collapses to zero-area triangles so the topology stays constant round the lap.
    /// UV0 is metres (x across from centre, y along); UV1 is x normalised to the road, y 0..1 over the lap.
    /// UV2 (tracks with bands): metres past the seam between verge and outer band (negative on the verge), metres in from the outer
    /// band's far edge, and what lies beyond the seam (0 nothing or no verge, 1 gravel, 2 paved), for the ragged edges the shaders draw.
    /// Normals come from the banked samples, not the triangles, so seams don't crease.
    /// </summary>
    public static class RoadMeshBuilder
    {
        public const int BandSubmeshCount = 6;

        public const int KerbSegments = 4;

        // narrower kerbs get a proportionally lower crown so their ends ramp in (m)
        const float FullCrownWidth = 0.6f;

        /// <summary>Kerb crown height at <paramref name="t"/> across it (0 road edge, 1 outer): flat at both edges.</summary>
        public static float KerbCrown(float t, float height) => height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * Mathf.Clamp01(t)));

        static float KerbCrownSlope(float t, float height, float width) =>
            width > 1e-4f ? height * Mathf.PI * Mathf.Sin(2f * Mathf.PI * Mathf.Clamp01(t)) / width : 0f;

        public static float CrownFor(float kerbWidth, float height) => height * Mathf.Clamp01(kerbWidth / FullCrownWidth);

        public struct Chunk
        {
            public Mesh mesh;
            // band per submesh, null for a road-only mesh
            public BandType[] bands;
            // on a closed track the last chunk ends at sample 0 again
            public int fromSample, toSample;
        }

        public struct BandHeights
        {
            public float kerb, gravel;
            public bool skipGrass;
        }

        public static List<Chunk> Build(TrackSample[] samples, bool closed, float totalLength, RoadMeshSettings settings,
            string name = "Road") =>
            Build(samples, null, default, closed, totalLength, settings, name);

        public static List<Chunk> Build(TrackSample[] samples, CrossSection[] sections, BandHeights heights, bool closed,
            float totalLength, RoadMeshSettings settings, string name = "Road")
        {
            var chunks = new List<Chunk>();
            int n = samples.Length;
            if (n < 2) return chunks;

            // a closed lap repeats the first sample at the end, at lap length for the UVs
            int rowCount = closed ? n + 1 : n;
            float chunkLength = Mathf.Max(1f, settings.chunkLength);
            var layout = new Layout(samples, sections, heights, totalLength, settings.lateralSegments);

            int start = 0;
            while (start < rowCount - 1)
            {
                int end = start + 1;
                while (end < rowCount - 1 && layout.RowDistance(end) - layout.RowDistance(start) < chunkLength)
                    end++;
                // fold a stub shorter than a third of a chunk into this one
                if (end < rowCount - 1 && layout.RowDistance(rowCount - 1) - layout.RowDistance(end) < chunkLength / 3f)
                    end = rowCount - 1;

                var mesh = layout.BuildRange(start, end, $"{name}_{chunks.Count:00}");
                chunks.Add(new Chunk
                {
                    mesh = mesh,
                    bands = sections != null ? DropEmptySubmeshes(mesh) : null,
                    fromSample = start,
                    toSample = end % n,
                });
                start = end;
            }
            return chunks;
        }

        // empty submeshes still cost a material slot, so keep only those with triangles
        static BandType[] DropEmptySubmeshes(Mesh mesh)
        {
            var kept = new List<(BandType band, int[] triangles)>();
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetIndexCount(i) > 0) kept.Add(((BandType)i, mesh.GetTriangles(i)));
            mesh.subMeshCount = kept.Count;
            var bands = new BandType[kept.Count];
            for (int i = 0; i < kept.Count; i++)
            {
                mesh.SetTriangles(kept[i].triangles, i, false);
                bands[i] = kept[i].band;
            }
            mesh.RecalculateBounds();
            return bands;
        }

        public static Mesh BuildSingle(TrackSample[] samples, bool closed, float totalLength, int lateralSegments, string name = "Road") =>
            BuildSingle(samples, null, default, closed, totalLength, lateralSegments, name);

        public static Mesh BuildSingle(TrackSample[] samples, CrossSection[] sections, BandHeights heights, bool closed,
            float totalLength, int lateralSegments, string name = "Road")
        {
            int rows = closed ? samples.Length + 1 : samples.Length;
            return new Layout(samples, sections, heights, totalLength, lateralSegments).BuildRange(0, rows - 1, name);
        }

        readonly struct Layout
        {
            readonly TrackSample[] samples;
            readonly CrossSection[] sections;
            readonly BandHeights heights;
            readonly float totalLength;
            readonly int asphaltSegments;

            // per side outside the asphalt: outer end, grass end, kerb columns, road edge; with the land as the verge,
            // three more for the apron feet
            int SideColumns => heights.skipGrass ? KerbSegments + 6 : KerbSegments + 3;

            // reach and drop of an apron (m): the heightmap can sit a hand low beside a mesh edge, so a wheel rolls up a ramp instead of hitting a lip
            const float ApronWidth = 1.2f, ApronDrop = 0.3f;

            public Layout(TrackSample[] samples, CrossSection[] sections, BandHeights heights, float totalLength, int lateralSegments)
            {
                this.samples = samples;
                this.sections = sections != null && sections.Length == samples.Length ? sections : null;
                this.heights = heights;
                this.totalLength = totalLength;
                asphaltSegments = Mathf.Max(1, lateralSegments);
            }

            bool Banded => sections != null;

            public int Columns => Banded ? asphaltSegments + 1 + 2 * SideColumns : asphaltSegments + 1;

            public float RowDistance(int row) => row < samples.Length ? samples[row].distance : totalLength;

            // per column at a sample: lateral offset (m, + right), height above surface, rise per metre (for the normal)
            void Row(int sampleIndex, float[] lateral, float[] lift, float[] slope)
            {
                var s = samples[sampleIndex];
                if (!Banded)
                {
                    float width = s.widthLeft + s.widthRight;
                    for (int c = 0; c <= asphaltSegments; c++)
                    {
                        lateral[c] = -s.widthLeft + width * c / asphaltSegments;
                        lift[c] = 0f;
                        slope[c] = 0f;
                    }
                    return;
                }

                var sec = sections[sampleIndex];
                int k = 0;
                var l = sec.left;
                float leftCrown = CrownFor(l.kerb, heights.kerb);
                if (heights.skipGrass) Column(-(s.widthLeft + l.kerb + l.grass + l.outer + OuterApron(l)), OuterLift(l) - Drop(OuterApron(l)), 0f);
                Column(-(s.widthLeft + l.kerb + l.grass + l.outer), OuterLift(l), 0f);
                Column(-(s.widthLeft + l.kerb + l.grass), 0f, 0f);
                if (heights.skipGrass)
                {
                    Column(-(s.widthLeft + l.kerb + l.grass - InnerApron(l)), -Drop(InnerApron(l)), 0f);
                    Column(-(s.widthLeft + l.kerb + VergeApron(l)), -Drop(VergeApron(l)), 0f);
                }
                for (int j = KerbSegments; j >= 1; j--)
                {
                    float t = (float)j / KerbSegments;
                    Column(-(s.widthLeft + l.kerb * t), KerbCrown(t, leftCrown), -KerbCrownSlope(t, leftCrown, l.kerb));
                }
                Column(-s.widthLeft, 0f, 0f);
                float innerLeft = -s.widthLeft + l.line;
                var r = sec.right;
                float innerRight = s.widthRight - r.line;
                for (int c = 0; c <= asphaltSegments; c++) Column(Mathf.Lerp(innerLeft, innerRight, (float)c / asphaltSegments), 0f, 0f);
                float rightCrown = CrownFor(r.kerb, heights.kerb);
                Column(s.widthRight, 0f, 0f);
                for (int j = 1; j <= KerbSegments; j++)
                {
                    float t = (float)j / KerbSegments;
                    Column(s.widthRight + r.kerb * t, KerbCrown(t, rightCrown), KerbCrownSlope(t, rightCrown, r.kerb));
                }
                if (heights.skipGrass)
                {
                    Column(s.widthRight + r.kerb + VergeApron(r), -Drop(VergeApron(r)), 0f);
                    Column(s.widthRight + r.kerb + r.grass - InnerApron(r), -Drop(InnerApron(r)), 0f);
                }
                Column(s.widthRight + r.kerb + r.grass, 0f, 0f);
                Column(s.widthRight + r.kerb + r.grass + r.outer, OuterLift(r), 0f);
                if (heights.skipGrass) Column(s.widthRight + r.kerb + r.grass + r.outer + OuterApron(r), OuterLift(r) - Drop(OuterApron(r)), 0f);

                void Column(float x, float y, float rise)
                {
                    lateral[k] = x;
                    lift[k] = y;
                    slope[k] = rise;
                    k++;
                }
            }

            float OuterLift(SideBands side) => side.outerType == BandType.Gravel ? -heights.gravel : 0f;

            static bool HasOuter(SideBands side) => side.outerType != BandType.None && side.outer > 1e-3f;

            // apron widths, 0 folds the columns onto the edge: kerb to verge, verge to outer band, outer band to barrier
            static float VergeApron(SideBands side) => Mathf.Min(ApronWidth, side.grass * (HasOuter(side) ? 0.45f : 0.9f));
            static float InnerApron(SideBands side) => HasOuter(side) ? Mathf.Min(ApronWidth, side.grass * 0.45f) : 0f;
            static float OuterApron(SideBands side) => HasOuter(side) ? Mathf.Min(ApronWidth, side.barrierGap * 0.8f) : 0f;
            static float Drop(float apron) => apron > 1e-3f ? ApronDrop * apron / ApronWidth : 0f;

            BandType Strip(int sampleIndex, int c)
            {
                if (!Banded) return BandType.Asphalt;
                var sec = sections[sampleIndex];
                int strips = Columns - 1;
                int fromRight = strips - 1 - c;
                bool aprons = heights.skipGrass;
                if (c < SideColumns) return SideStrip(sec.left, c, aprons);
                if (fromRight < SideColumns) return SideStrip(sec.right, fromRight, aprons);
                return BandType.Asphalt;

                // strips counted from the outside; with the land as verge: apron, outer, apron, verge, apron, kerb, line
                static BandType SideStrip(SideBands side, int i, bool aprons)
                {
                    if (aprons)
                    {
                        if (i == 1) return side.outerType == BandType.None ? BandType.Grass : side.outerType;
                        if (i <= 4) return BandType.Grass;
                        return i < 5 + KerbSegments ? BandType.Kerb : BandType.EdgeLine;
                    }
                    return i == 0 ? (side.outerType == BandType.None ? BandType.Grass : side.outerType)
                        : i == 1 ? BandType.Grass
                        : i < 2 + KerbSegments ? BandType.Kerb
                        : BandType.EdgeLine;
                }
            }

            bool LeftToLand(int sampleIndex, int c)
            {
                if (!Banded || !heights.skipGrass) return false;
                int fromRight = Columns - 2 - c;
                int i = c < SideColumns ? c : fromRight < SideColumns ? fromRight : -1;
                if (i < 0) return false;
                var side = c < SideColumns ? sections[sampleIndex].left : sections[sampleIndex].right;
                return i == 3 || (i == 1 && !HasOuter(side));
            }

            public Mesh BuildRange(int fromRow, int toRow, string name)
            {
                int columns = Columns;
                int rows = toRow - fromRow + 1;
                int vertexCount = rows * columns;

                var vertices = new Vector3[vertexCount];
                var normals = new Vector3[vertexCount];
                var uv0 = new Vector2[vertexCount];
                var uv1 = new Vector2[vertexCount];
                var seams = Banded ? new Vector3[vertexCount] : null;
                var lateral = new float[columns];
                var lift = new float[columns];
                var slope = new float[columns];
                var across = new float[vertexCount]; // lateral offsets of every row, to drop zero-width strips

                for (int r = 0; r < rows; r++)
                {
                    int row = fromRow + r;
                    int si = row % samples.Length;
                    var s = samples[si];
                    Row(si, lateral, lift, slope);
                    System.Array.Copy(lateral, 0, across, r * columns, columns);
                    float distance = RowDistance(row);
                    float roadWidth = Mathf.Max(0.01f, s.widthLeft + s.widthRight);
                    for (int c = 0; c < columns; c++)
                    {
                        int v = r * columns + c;
                        vertices[v] = s.PointAt(lateral[c]) + s.up * lift[c];
                        normals[v] = slope[c] == 0f ? s.up : (s.up - s.right * slope[c]).normalized;
                        uv0[v] = new Vector2(lateral[c], distance);
                        uv1[v] = new Vector2((lateral[c] + s.widthLeft) / roadWidth, totalLength > 0f ? distance / totalLength : 0f);
                        if (seams != null) seams[v] = Seam(si, lateral[c]);
                    }
                }

                // two triangles per quad, clockwise from above
                int submeshes = Banded ? BandSubmeshCount : 1;
                var triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) triangles[i] = new List<int>();
                for (int r = 0; r < rows - 1; r++)
                {
                    int si = (fromRow + r) % samples.Length;
                    int sj = (fromRow + r + 1) % samples.Length;
                    for (int c = 0; c < columns - 1; c++)
                    {
                        // a strip changing band between rows takes the band of the row where it is wider
                        int a = r * columns + c;
                        int b = a + 1;
                        int d = a + columns;
                        int e = d + 1;
                        if (across[b] - across[a] < 1e-4f && across[e] - across[d] < 1e-4f) continue;
                        var band = Strip(si, c);
                        var next = Strip(sj, c);
                        if (band != next && Width(sj, c) > Width(si, c)) band = next;
                        if (Banded && heights.skipGrass ? LeftToLand(si, c) && LeftToLand(sj, c) : false) continue;
                        var list = triangles[Banded ? (int)band : 0];

                        list.Add(a); list.Add(d); list.Add(b);
                        list.Add(b); list.Add(d); list.Add(e);
                    }
                }

                var mesh = new Mesh { name = name };
                if (vertexCount > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.uv = uv0;
                mesh.uv2 = uv1;
                if (seams != null) mesh.SetUVs(2, seams);
                mesh.subMeshCount = submeshes;
                for (int i = 0; i < submeshes; i++) mesh.SetTriangles(triangles[i], i, false);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }

            Vector3 Seam(int sampleIndex, float x)
            {
                bool right = x >= 0f;
                var side = sections[sampleIndex].Side(right);
                float past = Mathf.Abs(x) - (right ? samples[sampleIndex].widthRight : samples[sampleIndex].widthLeft) - side.kerb - side.grass;
                float kind = !HasOuter(side) || side.grass < 0.3f ? 0f : side.outerType == BandType.Gravel ? 1f : 2f;
                return new Vector3(past, side.outer - past, kind);
            }

            float Width(int sampleIndex, int c)
            {
                var lateral = new float[Columns];
                var lift = new float[Columns];
                Row(sampleIndex, lateral, lift, new float[Columns]);
                return lateral[c + 1] - lateral[c];
            }
        }
    }
}
