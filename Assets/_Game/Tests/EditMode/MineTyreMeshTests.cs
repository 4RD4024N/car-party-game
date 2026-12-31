using System.Collections.Generic;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class MineTyreMeshTests
    {
        static TyreSegment Piece(int n) => new()
        {
            a = new Vector3(n, 0f, 0f), b = new Vector3(n, 0f, 1f), c = new Vector3(n + 1, 0f, 0f), d = new Vector3(n + 1, 0f, 1f),
            center = new Vector3(n + 0.5f, 0f, 0.5f), v0 = n, v1 = n + 1, intensity = 1f,
        };

        // which pieces the uploaded mesh draws
        static SortedSet<int> Drawn(MineTyreMesh tyres)
        {
            var vertices = tyres.Mesh.vertices;
            var triangles = tyres.Mesh.GetTriangles(0);
            var found = new SortedSet<int>();
            for (int i = 0; i < triangles.Length; i += 6) found.Add(Mathf.RoundToInt(vertices[triangles[i]].x));
            return found;
        }

        [TestCase(10, 3)]
        [TestCase(4000, 7)]
        [TestCase(4003, 7)]
        [TestCase(9001, 64)]
        [TestCase(9001, 5000)]
        public void DrawsTheNewestPieces(int total, int perFrame)
        {
            var tyres = new MineTyreMesh();
            for (int n = 0; n < total; n++)
            {
                tyres.Add(Piece(n));
                if (n % perFrame == perFrame - 1) tyres.Upload();
            }
            tyres.Upload();
            int kept = Mathf.Min(total, 4000);
            Assert.AreEqual(kept, tyres.Count);
            Assert.AreEqual(total - kept, Mathf.RoundToInt(tyres[0].a.x), "oldest first");
            Assert.AreEqual(total - 1, Mathf.RoundToInt(tyres[kept - 1].a.x), "newest last");
            var drawn = Drawn(tyres);
            Assert.AreEqual(kept, drawn.Count);
            Assert.AreEqual(total - kept, drawn.Min);
            Assert.AreEqual(total - 1, drawn.Max);
            Assert.IsTrue(tyres.Mesh.bounds.Contains(new Vector3(total, 0f, 1f)));
            Object.DestroyImmediate(tyres.Mesh);
        }

        [Test]
        public void ClearAndReplaceStartOver()
        {
            var tyres = new MineTyreMesh();
            for (int n = 0; n < 4100; n++) tyres.Add(Piece(n));
            tyres.Upload();
            tyres.Clear();
            Assert.AreEqual(0, Drawn(tyres).Count);
            tyres.Replace(new List<TyreSegment> { Piece(5), Piece(6) });
            CollectionAssert.AreEqual(new[] { 5, 6 }, Drawn(tyres));
            Object.DestroyImmediate(tyres.Mesh);
        }
    }
}
