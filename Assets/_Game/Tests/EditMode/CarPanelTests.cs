using System.Collections.Generic;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Split models (body_panel_* nodes, ArtSource/RealCars/ARABA_MODELI_TEKNIK.md §3) and the pieces they give the damage.</summary>
    public class CarPanelTests
    {
        readonly List<Object> made = new();

        [TearDown]
        public void CleanUp()
        {
            foreach (var o in made)
            {
                if (o is GameObject go)
                    foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
                        if (f.sharedMesh) Object.DestroyImmediate(f.sharedMesh);
                if (o) Object.DestroyImmediate(o);
            }
            made.Clear();
        }

        [Test]
        public void NodeNames_GiveTheirPiece()
        {
            Assert.IsTrue(CarDamage.PanelPieceOf("body_panel_door_L", out var piece));
            Assert.AreEqual(CarPiece.DoorLeft, piece);
            Assert.IsTrue(CarDamage.PanelPieceOf("body_panel_door_L_glass", out piece), "a door's glass goes with the door");
            Assert.AreEqual(CarPiece.DoorLeft, piece);
            Assert.IsTrue(CarDamage.PanelPieceOf("body_panel_bumper_rear.001", out piece));
            Assert.AreEqual(CarPiece.BumperRear, piece);
            Assert.IsTrue(CarDamage.PanelPieceOf("body_panel_boot", out piece));
            Assert.AreEqual(CarPiece.Boot, piece);
            Assert.IsTrue(CarDamage.PanelPieceOf("body_panel_headlamp_R", out piece));
            Assert.AreEqual(CarPiece.HeadlampRight, piece);
            Assert.IsFalse(CarDamage.PanelPieceOf("body", out _));
            Assert.IsFalse(CarDamage.PanelPieceOf("body_panel_spoiler", out _));
            Assert.IsFalse(CarDamage.PanelPieceOf("Headlight_L", out _));
        }

        [Test]
        public void OldPieces_KeepTheirNumbers()
        {
            Assert.AreEqual(8, (int)CarPiece.WheelRearRight);
            Assert.AreEqual(9, (int)CarPiece.Boot);
        }

        [Test]
        public void SplitModel_LosesOnlyItsOwnPanels()
        {
            var (damage, body) = Car();
            Box(body, "body", Vector3.zero, new Vector3(1.8f, 1.2f, 4.4f));
            var door = Box(body, "body_panel_door_L", new Vector3(-0.92f, 0f, 0f), new Vector3(0.06f, 0.8f, 1.1f));
            Box(door, "body_panel_door_L_glass", new Vector3(0f, 0.5f, 0f), new Vector3(0.03f, 0.3f, 0.9f));
            // named for the right but sitting left: the side comes from where it is
            Box(body, "body_panel_mirror_R", new Vector3(-1f, 0.45f, 0.7f), new Vector3(0.2f, 0.12f, 0.1f));
            Box(body, "body_panel_boot", new Vector3(0f, 0.55f, -1.9f), new Vector3(1.4f, 0.06f, 0.6f));
            damage.Bind(body, System.Array.Empty<string>());

            Assert.IsTrue(damage.PieceState(CarPiece.DoorLeft, out _, out bool lost));
            Assert.IsFalse(lost);
            Assert.IsTrue(damage.PieceState(CarPiece.MirrorLeft, out _, out _));
            Assert.IsFalse(damage.PieceState(CarPiece.MirrorRight, out _, out _));
            Assert.IsTrue(damage.PieceState(CarPiece.Boot, out _, out _));
            Assert.IsFalse(damage.PieceState(CarPiece.Bonnet, out _, out _), "a split model has no cut-out bonnet");
            Assert.IsFalse(damage.PieceState(CarPiece.DoorRight, out _, out _));
        }

        [Test]
        public void OnePieceModel_KeepsItsRegions()
        {
            var (damage, body) = Car();
            Box(body, "body", Vector3.zero, new Vector3(1.8f, 1.2f, 4.4f));
            damage.Bind(body, System.Array.Empty<string>());
            foreach (var piece in new[] { CarPiece.BumperFront, CarPiece.BumperRear, CarPiece.Bonnet, CarPiece.DoorLeft, CarPiece.DoorRight })
                Assert.IsTrue(damage.PieceState(piece, out _, out _), piece.ToString());
            Assert.IsFalse(damage.PieceState(CarPiece.Boot, out _, out _));
            Assert.IsFalse(damage.PieceState(CarPiece.HeadlampLeft, out _, out _));
        }

        [Test]
        public void BlownApart_ComesBackWhole()
        {
            var (damage, body) = Car();
            var shell = Box(body, "body", Vector3.zero, new Vector3(1.8f, 1.2f, 4.4f)).GetComponent<MeshFilter>();
            var door = Box(body, "body_panel_door_L", new Vector3(-0.92f, 0f, 0f), new Vector3(0.06f, 0.8f, 1.1f));
            damage.Bind(body, System.Array.Empty<string>());
            bool partsComeOff = CarDamage.PartsComeOff;
            CarDamage.PartsComeOff = false;   // the pieces fly over several frames of play; here only the shell burns
            try { damage.BlowApart(); }
            finally { CarDamage.PartsComeOff = partsComeOff; }
            var soot = new List<Vector2>();
            shell.sharedMesh.GetUVs(3, soot);
            Assert.IsTrue(soot.Count > 0 && soot.TrueForAll(s => s.y > 0.5f), "burnt black");

            damage.Repair();
            shell.sharedMesh.GetUVs(3, soot);
            Assert.IsTrue(soot.TrueForAll(s => s == Vector2.zero), "clean again");
            Assert.IsTrue(door.gameObject.activeSelf);
            Assert.IsFalse(damage.AnyPieceWorn);
            Assert.AreEqual(1, damage.transform.childCount, "no fire left on it");
        }

        [Test]
        public void PartKnockedLoose_LeavesASharedMeshWhole()
        {
            var (damage, body) = Car();
            Box(body, "body", Vector3.zero, new Vector3(1.8f, 1.2f, 4.4f));
            damage.Bind(body, System.Array.Empty<string>());
            // as the police light bar: put on after the body is bound, in a mesh the map's walls are drawn with too
            var bar = Box(body, "Housing", new Vector3(0f, 0.7f, 0f), new Vector3(1.1f, 0.1f, 0.28f)).GetComponent<MeshFilter>();
            var wall = Box(damage.transform, "Wall", new Vector3(0f, 0f, 20f), Vector3.one).GetComponent<MeshFilter>();
            wall.sharedMesh = bar.sharedMesh;
            var shared = wall.sharedMesh;
            var before = shared.triangles;
            Assert.Greater(before.Length, 0);

            // edit mode calls neither by itself
            var breakaway = damage.gameObject.AddComponent<CarBreakaway>();
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(CarBreakaway).GetMethod("Awake", own).Invoke(breakaway, null);
            typeof(CarBreakaway).GetMethod("OnEnable", own).Invoke(breakaway, null);
            damage.Hit(bar.transform.position, 12f);

            Assert.IsNotNull(damage.GetComponentInChildren<LoosePart>(), "a part hangs loose");
            Assert.AreEqual(before, shared.triangles, "the wall is still there");
            Assert.AreNotSame(shared, bar.sharedMesh);
        }

        (CarDamage damage, Transform body) Car()
        {
            var car = new GameObject("Car");
            made.Add(car);
            var damage = car.AddComponent<CarDamage>();
            var body = new GameObject("Body").transform;
            body.SetParent(car.transform, false);
            return (damage, body);
        }

        Transform Box(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = parent.position + at;
            var h = size * 0.5f;
            var mesh = new Mesh { name = name };
            made.Add(mesh);
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
            mesh.vertices = v;
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            return go.transform;
        }
    }
}
