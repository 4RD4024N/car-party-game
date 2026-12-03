using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Builds the track surface from the samples: a grid of vertex columns across each sample, cut into chunks about
    /// <c>chunkLength</c> long so the camera can cull what it does not see.
    /// <para>
    /// Road only (no cross-sections): <c>lateralSegments + 1</c> columns across the asphalt, one submesh. With
    /// cross-sections: the same asphalt columns between the edge lines, plus on each side the road's edge and the outer ends
    /// of kerb, grass and run-off. Every strip between two columns is one band, and each band type is its own submesh (in
    /// <see cref="BandType"/> order) so it takes its own material. A band that is 0 m wide at a sample collapses to
    /// zero-area triangles there, which keeps the column count, and so the mesh topology, the same all round the lap.
    /// </para>
    /// <para>
    /// UV0 is in metres (x across from the centre, y along the line), so tiling textures keep their proportions everywhere and
    /// kerb stripes can be laid out by distance. UV1 is x across normalised to the road (0 left edge, 1 right edge, beyond
    /// that outside) and y 0..1 over the lap.
    /// </para>
    /// <para>
    /// Normals are the samples' banked surface normals, not recalculated from the triangles: exact, and chunk and lap seams get
    /// the same normal on both sides, so no lighting crease shows.
    /// </para>
    /// </summary>
    public static class RoadMeshBuilder
    {
        public const int BandSubmeshCount = 6;

        /// <summary>Strips across a kerb: enough for its rounded crown to read in light and to be felt by a tyre.</summary>
        public const int KerbSegments = 4;

        /// <summary>Kerbs narrower than this carry a proportionally lower crown (their ends ramp in), never a step (m).</summary>
        const float FullCrownWidth = 0.6f;

        /// <summary>
        /// The kerb's crown at <paramref name="t"/> across it (0 road edge, 1 outer edge): a smooth hump, flat where it meets
        /// the road and the verge (so neither edge creases), highest in the middle. Height in metres.
        /// </summary>
        public static float KerbCrown(float t, float height) => height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * Mathf.Clamp01(t)));

        /// <summary>The crown's rise per metre across the kerb at <paramref name="t"/> (its slope, for the normal).</summary>
        static float KerbCrownSlope(float t, float height, float width) =>
            width > 1e-4f ? height * Mathf.PI * Mathf.Sin(2f * Mathf.PI * Mathf.Clamp01(t)) / width : 0f;

        /// <summary>The crown height a kerb of this width gets: full from <see cref="FullCrownWidth"/>, less below.</summary>
        public static float CrownFor(float kerbWidth, float height) => height * Mathf.Clamp01(kerbWidth / FullCrownWidth);

        public struct Chunk
        {
            public Mesh mesh;
            /// <summary>The band of each of the mesh's submeshes (only those with triangles), or null for a road-only mesh.</summary>
            public BandType[] bands;
            /// <summary>First and last sample it covers; on a closed track the last chunk ends at sample 0 again.</summary>
            public int fromSample, toSample;
        }

        /// <summary>Vertical shape of the bands (kerb lip, gravel dip), and whether the verge is left to the land.</summary>
        public struct BandHeights
        {
            public float kerb, gravel;
            /// <summary>No grass strip: the terrain is the verge (one ground from the kerb out, see TrackTerrainSettings).</summary>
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

            // Rows in order; a closed lap repeats the first sample at the end (at distance = lap length, for UVs).
            int rowCount = closed ? n + 1 : n;
            float chunkLength = Mathf.Max(1f, settings.chunkLength);
            var layout = new Layout(samples, sections, heights, totalLength, settings.lateralSegments);

            int start = 0;
            while (start < rowCount - 1)
            {
                int end = start + 1;
                while (end < rowCount - 1 && layout.RowDistance(end) - layout.RowDistance(start) < chunkLength)
                    end++;
                // Do not leave a stub shorter than a third of a chunk at the end: fold it into this one.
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

        /// <summary>
        /// Keeps only the submeshes with triangles (a chunk on a straight has no gravel or run-off; with the land drawing the
        /// verge, no chunk has grass) and says which band each kept one is. An empty submesh still costs its renderer a
        /// material slot; dropping them takes the road from six slots a chunk to the two to four it uses.
        /// </summary>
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

        /// <summary>The whole road as one mesh (tests, previews).</summary>
        public static Mesh BuildSingle(TrackSample[] samples, bool closed, float totalLength, int lateralSegments, string name = "Road") =>
            BuildSingle(samples, null, default, closed, totalLength, lateralSegments, name);

        public static Mesh BuildSingle(TrackSample[] samples, CrossSection[] sections, BandHeights heights, bool closed,
            float totalLength, int lateralSegments, string name = "Road")
        {
            int rows = closed ? samples.Length + 1 : samples.Length;
            return new Layout(samples, sections, heights, totalLength, lateralSegments).BuildRange(0, rows - 1, name);
        }

        /// <summary>The column layout across a row, and the band of each strip between columns.</summary>
        readonly struct Layout
        {
            readonly TrackSample[] samples;
            readonly CrossSection[] sections;
            readonly BandHeights heights;
            readonly float totalLength;
            readonly int asphaltSegments;

            // Columns per side outside the asphalt: outer end, grass end, the kerb's columns (outer edge in), road edge. With
            // the land as the verge, three more: the feet of the aprons that slope down into it from the outer band's outer
            // edge, from its inner edge and from the kerb (or the road's edge).
            int SideColumns => heights.skipGrass ? KerbSegments + 6 : KerbSegments + 3;

            /// <summary>
            /// How far an apron reaches into the land, and how far it drops over that (m). The land's heightmap points are a
            /// metre or two apart, so beside a mesh edge it can sit a hand's width low; the apron is a ramp a wheel rolls up
            /// instead of a lip it hits. Where the land is where it should be, the apron is just under it, out of sight.
            /// </summary>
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

            /// <summary>Columns across a row.</summary>
            public int Columns => Banded ? asphaltSegments + 1 + 2 * SideColumns : asphaltSegments + 1;

            // A row past the last sample is the first sample again, one lap on.
            public float RowDistance(int row) => row < samples.Length ? samples[row].distance : totalLength;

            /// <summary>
            /// Lateral offset (m, + right), height above the surface and its rise per metre to the right (for the normal)
            /// of each column at a sample.
            /// </summary>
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
                // Left side, outermost first; across it to the right the crown is crossed from its outer edge in.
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
                // Asphalt between the lines (its first and last columns are the lines' inner edges).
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

            // The aprons' widths (0: none, its columns fold onto the edge): out of the kerb into the verge, back up the verge
            // to the outer band's inner edge (the two share the verge, never meeting), and out past the outer band towards
            // the barrier (never as far as it).
            static float VergeApron(SideBands side) => Mathf.Min(ApronWidth, side.grass * (HasOuter(side) ? 0.45f : 0.9f));
            static float InnerApron(SideBands side) => HasOuter(side) ? Mathf.Min(ApronWidth, side.grass * 0.45f) : 0f;
            static float OuterApron(SideBands side) => HasOuter(side) ? Mathf.Min(ApronWidth, side.barrierGap * 0.8f) : 0f;
            static float Drop(float apron) => apron > 1e-3f ? ApronDrop * apron / ApronWidth : 0f;

            /// <summary>The band of the strip right of column <paramref name="c"/> at a sample.</summary>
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

                // Strip i counted from the outside: outer, grass, the kerb's strips, then the line. With the land as the
                // verge: apron, outer, apron, the verge, apron, the kerb's strips, the line.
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

            /// <summary>
            /// True for a strip the land draws (with the land as the verge): the verge between the aprons, and an outer band
            /// there is none of.
            /// </summary>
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
                var lateral = new float[columns];
                var lift = new float[columns];
                var slope = new float[columns];
                var across = new float[vertexCount]; // every row's lateral offsets, to drop strips with no width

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
                        // The banked surface normal, tipped by the kerb crown's slope where there is one.
                        normals[v] = slope[c] == 0f ? s.up : (s.up - s.right * slope[c]).normalized;
                        uv0[v] = new Vector2(lateral[c], distance);
                        uv1[v] = new Vector2((lateral[c] + s.widthLeft) / roadWidth, totalLength > 0f ? distance / totalLength : 0f);
                    }
                }

                // Two triangles per quad, clockwise seen from above (Unity's front face), into the submesh of its band.
                int submeshes = Banded ? BandSubmeshCount : 1;
                var triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) triangles[i] = new List<int>();
                for (int r = 0; r < rows - 1; r++)
                {
                    int si = (fromRow + r) % samples.Length;
                    int sj = (fromRow + r + 1) % samples.Length;
                    for (int c = 0; c < columns - 1; c++)
                    {
                        // A strip that changes band between the two rows (gravel to run-off, say) takes the band of
                        // whichever row has it wider; a strip with nothing beyond the grass is grass.
                        int a = r * columns + c;  // this row, left
                        int b = a + 1;            // this row, right
                        int d = a + columns;      // next row, left
                        int e = d + 1;            // next row, right
                        // Nothing there on either row (a band this stretch has none of, an apron folded away).
                        if (across[b] - across[a] < 1e-4f && across[e] - across[d] < 1e-4f) continue;
                        var band = Strip(si, c);
                        var next = Strip(sj, c);
                        if (band != next && Width(sj, c) > Width(si, c)) band = next;
                        if (Banded && heights.skipGrass ? LeftToLand(si, c) && LeftToLand(sj, c) : false) continue; // the land is the verge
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
                mesh.subMeshCount = submeshes;
                for (int i = 0; i < submeshes; i++) mesh.SetTriangles(triangles[i], i, false);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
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
