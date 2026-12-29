using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Players;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Modelled parts: how a choice is written, and that every part in the library goes on its car and comes off again.</summary>
    public class CarPartsTests
    {
        static CarModelLibrary Library => AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");

        [Test]
        public void AChoiceIsKeptByName()
        {
            var parts = new CarParts("exhaust-twin,bonnet-vented");
            Assert.AreEqual("bonnet-vented,exhaust-twin", parts.Text, "in slot order, however it came");
            Assert.AreEqual("bonnet-vented", parts[CarPartSlot.Bonnet]);
            Assert.AreEqual("", parts[CarPartSlot.Spoiler]);
            parts = parts.With(CarPartSlot.Bonnet, "bonnet-scoop").With(CarPartSlot.BumperRear, "bumper_rear-short");
            Assert.AreEqual("bonnet-scoop,bumper_rear-short,exhaust-twin", parts.Text);
            Assert.AreEqual("bumper_rear-short,exhaust-twin", parts.With(CarPartSlot.Bonnet, null).Text);
            Assert.AreEqual(new CarParts(parts.Text), parts);
            Assert.IsTrue(default(CarParts).IsEmpty);
            Assert.AreEqual(default(CarParts), new CarParts(null));
        }

        [Test]
        public void WhatIsNotAPartIsDropped()
        {
            Assert.AreEqual("bonnet-vented", new CarParts("bonnet-vented,bonnet-scoop").Text, "one a slot, the first");
            foreach (string bad in new[] { "wings-big", "bonnet", "bonnet-", "-vented", "Bonnet-vented", "bonnet-<b>", "bonnet-a b", "bonnet-" + new string('a', 60) })
                Assert.IsTrue(new CarParts(bad).IsEmpty, bad);
            string flood = string.Join(",", Enumerable.Repeat("bonnet-vented", 500));
            Assert.AreEqual("bonnet-vented", new CarParts(flood).Text);
            for (int i = 0; i < CarPartSlots.Count; i++)
            {
                Assert.IsTrue(CarPartSlots.TryParse(CarPartSlots.NameOf((CarPartSlot)i) + "-x", out var slot));
                Assert.AreEqual((CarPartSlot)i, slot, "the table is in the enum's order");
            }
            // every slot filled with ordinary names still fits the network value
            string full = string.Join(",", Enumerable.Range(0, CarPartSlots.Count).Select(i => CarPartSlots.NameOf((CarPartSlot)i) + "-a-long-variant-name"));
            Assert.AreEqual(full.Length, new CarParts(full).Text.Length);
        }

        [Test]
        public void OldKitsLoseOnlyTheDrawnParts()
        {
            // spoiler 2, front 1, skirts 1, topper 3, rims 4 as they were packed
            int old = 2 | 1 << 4 | 1 << 8 | 3 << 12 | 4 << 16;
            var kit = new CarKit(old);
            Assert.AreEqual(2, kit.Topper);
            Assert.AreEqual(3, kit.RimStyle);
            Assert.AreEqual(3 << 12 | 4 << 16, kit.Packed);
        }

        [Test]
        public void EveryRimStyleFitsItsSlot()
        {
            Assert.LessOrEqual(CarKit.RimStyleCount, 15, "four bits a slot");
            for (int style = 0; style < CarKit.RimStyleCount; style++)
            {
                Assert.AreEqual(style, new CarKit(new CarKit().With(KitSlot.RimStyle, style).Packed).RimStyle);
                Assert.IsTrue(Localization.Loc.Has(CarKit.SlotKey(KitSlot.RimStyle) + "." + style), "no name for rim style " + style);
            }
        }

        [Test]
        public void ModelledRimsStandClearOfTheCaliper([Values(0.11f, 0.2f, 0.36f)] float width)
        {
            const float R = 0.33f, rimR = 0.22f;
            var caliper = new KitWheels.Caliper { has = true, uMin = 0.01f, uMax = 0.05f, rMin = 0.09f, rMax = 0.17f };
            for (int style = KitRims.FirstModel; style < CarKit.RimStyleCount; style++)
            {
                var face = new KitMesh(KitWheels.SlotCount);
                KitRims.Fit(face, style, 1f, 0.4f * width, rimR, caliper);
                Assert.Greater(face.Vertices.Count, 500, "style " + style);
                foreach (int slot in new[] { KitWheels.RimSlot, KitWheels.DarkSlot, KitWheels.ChromeSlot })
                    foreach (int i in face.Triangles(slot))
                    {
                        Vector3 p = face.Vertices[i];
                        float r = new Vector2(p.y, p.z).magnitude;
                        Assert.Less(r, rimR + 0.015f, "style " + style);
                        if (r > caliper.rMin && r < caliper.rMax) Assert.Greater(p.x, caliper.uMax, "style " + style);
                    }
            }
        }

        [Test]
        public void TheFlagStreamsWithTheWindAndKeepsItsSize([Values(0f, 12f, 60f)] float speed)
        {
            var cloth = new FlagCloth();
            Vector3 hoist = Vector3.down * FlagCloth.Height, wind = Vector3.back * speed + Vector3.right * 0.5f, middle = Vector3.zero;
            for (int f = 0; f < 240; f++)
            {
                // a hard stop on the way
                cloth.Advance(1f / 60f, hoist, wind, f is > 60 and < 70 ? Vector3.back * 50f : Vector3.zero);
                for (int row = 0; row < FlagCloth.Down; row++)
                    for (int i = 1; i < FlagCloth.Across; i++)
                    {
                        int k = row * FlagCloth.Across + i;
                        float share = Vector3.Distance(cloth.Points[k], cloth.Points[k - 1]) / (FlagCloth.Width / (FlagCloth.Across - 1f));
                        Assert.That(share, Is.InRange(0.3f, 1.6f), $"frame {f} point {k}");
                    }
                if (f >= 180) middle += cloth.Points[2 * FlagCloth.Across + FlagCloth.Across - 1] / 60f;
            }
            if (speed > 0f) Assert.Less(middle.z, -0.5f * FlagCloth.Width, "it streams back");
            else Assert.Less(middle.y, -0.5f * FlagCloth.Height - 0.05f, "it hangs");
        }

        [Test]
        public void EveryPartGoesOnAndComesOff()
        {
            var library = Library;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                if (entry.parts.Length == 0) continue;
                var go = Object.Instantiate(prefab);
                try
                {
                    var car = go.GetComponent<CarVisuals>();
                    var look = new CarVisuals.Look { model = i, color = Color.red, rimColor = -1, hat = -1 };
                    car.SetLook(look);
                    var stock = Nodes(go);
                    var materials = Materials(go);
                    foreach (var part in entry.parts)
                    {
                        string what = $"{entry.model.name} {part.id}";
                        Assert.IsTrue(part.model, what);
                        look.parts = new CarParts(part.id);
                        car.SetLook(look);
                        Assert.AreEqual(part.id, car.Parts.Text);
                        var now = Nodes(go);
                        Assert.AreEqual(now.Distinct().Count(), now.Count, what + ": a node is there twice, so the stock one stayed");
                        Assert.IsFalse(stock.SequenceEqual(now) && Meshes(go).SetEquals(StockMeshes(entry)), what + " changed nothing");
                        if (part.slot != CarPartSlot.Engine) Assert.IsTrue(Materials(go).IsSubsetOf(materials), what + " brought materials of its own");
                    }
                    look.parts = default;
                    car.SetLook(look);
                    CollectionAssert.AreEqual(stock, Nodes(go), entry.model.name + ": stock again");
                    look.parts = new CarParts("bonnet-no-such-part");
                    car.SetLook(look);
                    CollectionAssert.AreEqual(stock, Nodes(go), "an unknown part leaves the stock one on");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void EveryCarHasATurboAndASuperchargerUnderItsLid()
        {
            var library = Library;
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                if (!entry.selectable) continue;
                string what = entry.model.name;
                foreach (string id in new[] { "engine-turbo", "engine-supercharger" })
                {
                    var part = entry.PartAt(CarPartSlot.Engine, entry.PartIndex(CarPartSlot.Engine, id));
                    Assert.IsNotNull(part, what + " has no " + id);
                    Assert.IsTrue(entry.PartBox(part, out var box), what + " " + id + ": neither a _turbo nor a _blower node in it");
                    var hull = new Bounds(entry.hullCenter, entry.hullSize);
                    Assert.IsTrue(box.center.z < hull.max.z && box.center.z > hull.min.z, what + " " + id + " stands off the car");
                    Assert.Less(box.size.magnitude, 1.1f, what + " " + id + ": the wrong size");
                    // the file's holders ("body": one triangle without area, for the export's sake) stay behind when the part is
                    // fitted, only what is in them goes on the car; so nothing to be seen may be in a holder itself
                    var filters = part.model.GetComponentsInChildren<MeshFilter>(true);
                    foreach (var holder in filters.Where(f => f.transform.parent == part.model.transform))
                        Assert.Less(holder.sharedMesh.bounds.size.magnitude, 0.001f, $"{what} {id}: a shape in the holder {holder.name}, which never gets on the car");
                    var nodes = filters.Where(f => f.transform.parent != part.model.transform).ToArray();
                    Assert.Greater(nodes.Length, 0, what + " " + id);
                    Assert.IsTrue(nodes.All(n => n.name.StartsWith(CarDamage.InnerPrefix)), what + " " + id + ": drawn with the lid shut");
                    // the lid's own top, in the same space
                    string lid = CarDamage.PanelPrefix + (nodes[0].name.Contains("rear") ? "boot" : "bonnet");
                    var toCar = Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale) * entry.model.transform.worldToLocalMatrix;
                    float top = entry.model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith(lid))
                        .SelectMany(f => f.sharedMesh.vertices.Select(v => (toCar * f.transform.localToWorldMatrix).MultiplyPoint3x4(v).y)).Max();
                    Assert.Less(box.max.y, top, what + " " + id + " stands out of the " + lid);
                }
                Assert.IsTrue(entry.EngineSpot(out _), what);
            }
        }

        [Test]
        public void TheExhaustMouthsAreThoseOfThePipesItWears()
        {
            var library = Library;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            int tried = 0;
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                if (!entry.model.GetComponentsInChildren<Transform>(true).Any(t => t.name == "body_exhaust")) continue;
                var go = Object.Instantiate(prefab);
                try
                {
                    var car = go.GetComponent<CarVisuals>();
                    var look = new CarVisuals.Look { model = i, color = Color.red, rimColor = -1, hat = -1 };
                    car.SetLook(look);
                    SameMouths(entry, CarVisuals.ExhaustMouths(entry.model.transform), CarVisuals.ExhaustMouths(Body(go)), entry.model.name);
                    foreach (var part in entry.parts.Where(p => p.slot == CarPartSlot.Exhaust))
                    {
                        look.parts = new CarParts(part.id);
                        car.SetLook(look);
                        SameMouths(entry, CarVisuals.ExhaustMouths(part.model.transform), CarVisuals.ExhaustMouths(Body(go)), entry.model.name + " " + part.id);
                        tried++;
                    }
                    look.parts = default;
                    car.SetLook(look);
                    SameMouths(entry, CarVisuals.ExhaustMouths(entry.model.transform), CarVisuals.ExhaustMouths(Body(go)), entry.model.name + " stock again");
                }
                finally { Object.DestroyImmediate(go); }
            }
            Assert.Greater(tried, 0);
        }

        static void SameMouths(CarModelLibrary.Entry entry, List<CarVisuals.ExhaustMouth> want, List<CarVisuals.ExhaustMouth> have, string what)
        {
            Assert.Greater(want.Count, 0, what + ": no exhaust mouth marked");
            Assert.AreEqual(want.Count, have.Count, what + ": mouths");
            RearTyres(entry, out float tyreFront, out float tyreSide);
            foreach (var mouth in want)
            {
                Assert.Greater(mouth.radius, 0.01f, what + ": a mouth without its aim");
                Assert.Less((entry.localRotation * mouth.way).z, 0.5f, what + ": a pipe blowing forward");
                // a pipe ends at the tail, or it is one along the sill: that ends behind the car's middle and before the rear wheel,
                // outside the tyre's face, and blows away from the car, so its flame passes the tyre
                Vector3 at = entry.localPosition + entry.localRotation * mouth.at * entry.scale, way = entry.localRotation * mouth.way;
                if (at.z >= -1f)
                {
                    Assert.Less(at.z, 0f, what + ": a mouth too far forward");
                    Assert.Greater(at.z, tyreFront, what + ": a side pipe that does not end before the rear wheel");
                    Assert.Greater(Mathf.Abs(at.x), tyreSide, what + ": a mouth under the car, neither at the tail nor out at the side");
                    Assert.Greater(way.x * Mathf.Sign(at.x), 0.3f, what + ": a side pipe blowing along the car, at its rear wheel");
                }
                Assert.IsTrue(have.Any(h => (h.at - mouth.at).magnitude < 0.002f && (h.way - mouth.way).magnitude < 0.01f), what + ": a mouth moved");
            }
        }

        // car space: where the stock rear tyres begin (z) and how far out they reach (x)
        static void RearTyres(CarModelLibrary.Entry entry, out float front, out float side)
        {
            var toCar = Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale) * entry.model.transform.worldToLocalMatrix;
            front = float.MinValue;
            side = 0f;
            foreach (var wheel in entry.model.GetComponentsInChildren<Transform>(true).Where(t => entry.wheelNodes.Contains(t.name)))
            {
                var points = wheel.GetComponentsInChildren<MeshFilter>(true)
                    .SelectMany(f => f.sharedMesh.vertices.Select(v => (toCar * f.transform.localToWorldMatrix).MultiplyPoint3x4(v))).ToArray();
                if (points.Length == 0 || points.Average(p => p.z) > 0f) continue;
                front = Mathf.Max(front, points.Max(p => p.z));
                side = Mathf.Max(side, points.Max(p => Mathf.Abs(p.x)));
            }
            Assert.Greater(side, 0f, entry.model.name + ": no rear wheels found");
        }

        [Test]
        public void ABumperWithItsOwnLipTakesNoOther()
        {
            var bumper = new CarPart { id = "bumper_front-a", slot = CarPartSlot.BumperFront, without = new[] { CarPartSlot.Lip } };
            var entry = new CarModelLibrary.Entry { parts = new[] { bumper, new CarPart { id = "lip-a", slot = CarPartSlot.Lip } } };
            Assert.IsTrue(entry.PartBlocked(CarPartSlot.Lip, new CarParts("bumper_front-a,lip-a")));
            Assert.IsFalse(entry.PartBlocked(CarPartSlot.Lip, new CarParts("lip-a")));
            Assert.IsFalse(entry.PartBlocked(CarPartSlot.Bonnet, new CarParts("bumper_front-a")));
        }

        [Test]
        public void APresetKeepsItsParts()
        {
            var preset = new CarPreset { model = 3, color = 1, kit = 3 << 12, parts = new CarParts("bonnet-vented,exhaust-twin") };
            Assert.IsTrue(CarPreset.Read(preset.Write(), out var back));
            Assert.AreEqual(preset, back);
            Assert.IsTrue(CarPreset.Read("3,1,0,0,0,0,0,0", out var old), "from before parts");
            Assert.IsTrue(old.parts.IsEmpty);
        }

        static Transform Body(GameObject go) => go.transform.Find("Body");
        static List<string> Nodes(GameObject go) => Body(go).GetComponentsInChildren<Transform>(true).Select(t => t.name).OrderBy(n => n).ToList();
        static HashSet<Material> Materials(GameObject go) => Body(go).GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).ToHashSet();
        static HashSet<Mesh> Meshes(GameObject go) => Body(go).GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToHashSet();
        static HashSet<Mesh> StockMeshes(CarModelLibrary.Entry e) => e.model.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToHashSet();
    }
}
