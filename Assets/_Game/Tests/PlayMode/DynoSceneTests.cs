#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    public class DynoSceneTests
    {
        /// <summary>
        /// The workshop's baked probes are loaded and light its floor. Unity 6.3's LightmapSettings.lightProbes holds only
        /// the active scene's probes (the Playground has none), so an additive map's are read from its own scene.
        /// </summary>
        public static void AssertProbesLight(Scene scene,DynoHallView hall)
        {
            var probes=LightProbes.GetInstantiatedLightProbesForScene(scene);
            Assert.IsNotNull(probes,"the workshop's baked light probes");
            Assert.Greater(probes.count,0);
            LightProbes.GetInterpolatedProbe(hall.transform.position+Vector3.up,null,out var light);
            Assert.Greater(Sh(light),0f,"the probes light the floor");
        }

        static float Sh(UnityEngine.Rendering.SphericalHarmonicsL2 sh)
        {
            var colors=new Color[1];
            sh.Evaluate(new[]{Vector3.up},colors);
            return colors[0].r+colors[0].g+colors[0].b;
        }

        [UnityTest]
        public IEnumerator DynoBakedLayouts_LoadLightingForEveryPlayerCount()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            for(int count=1;count<=8;count++)
            {
                string name=$"Map_Dyno_{count:00}";
                yield return SceneManager.LoadSceneAsync(name,LoadSceneMode.Additive);
                yield return null; // Start rebuilds the additive light-probe tessellation.
                var scene=SceneManager.GetSceneByName(name);
                var hall=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoHallView>(true)).Single();
                Assert.AreEqual(count,hall.BakedPlayerCount);
                Assert.AreEqual(count,hall.Capacity);
                Assert.AreEqual(count,hall.ActiveCount);
                Assert.IsTrue(MapLinks.IsReady(name));
                Assert.Greater(LightmapSettings.lightmaps.Length,0);
                AssertProbesLight(scene,hall);
                Assert.IsNotNull(hall.WorkshopReflection.texture);
                Assert.IsTrue(hall.GetComponentsInChildren<MeshRenderer>().Any(r=>r.lightmapIndex>=0&&r.lightmapIndex<LightmapSettings.lightmaps.Length));
                hall.Configure(8); // A baked room can never grow beyond its baked capacity.
                Assert.AreEqual(count,hall.ActiveCount);
                hall.Configure(1);
                Assert.AreEqual(count,hall.ActiveCount,"A baked room keeps every static piece at its baked position");
                yield return SceneManager.UnloadSceneAsync(scene);
                Assert.IsFalse(MapLinks.IsReady(name));
            }
        }

        [UnityTest]
        public IEnumerator DynoScene_LoadConfigureUnloadAndReloadPreservesAuthoredAssets()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return SceneManager.LoadSceneAsync("Map_Dyno", LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName("Map_Dyno");
            var hall = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DynoHallView>(true)).Single();
            Assert.IsTrue(MapLinks.IsReady("Map_Dyno"));
            var mode = Object.FindFirstObjectByType<DynoMode>();
            StringAssert.StartsWith("Map_Dyno", mode.MapScene);
            Assert.AreEqual(hall, new SerializedObject(mode).FindProperty("hall").objectReferenceValue);
            Assert.AreEqual(8, hall.Capacity);
            Assert.AreEqual(new Vector3(1f, 1f, 1f), hall.transform.lossyScale);
            var authoredIds = hall.GetComponentsInChildren<Transform>(true).Select(t => t.GetInstanceID()).ToArray();
            foreach (int count in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 3, 1, 4 })
            {
                hall.Configure(count);
                Assert.AreEqual(count, hall.Bays.Count(b => b.gameObject.activeSelf));
                Assert.AreEqual(0, hall.Dividers.Length,"Each workshop bay has its own telemetry screen");
                Assert.IsTrue(hall.IsModular);
                Assert.AreEqual(count,hall.StructureSlices.Count(s=>s.gameObject.activeSelf));
                Assert.AreEqual(count+1,hall.RearColumns.Count(s=>s.gameObject.activeSelf));
                Assert.AreEqual(2,hall.FrontColumns.Count(s=>s.gameObject.activeSelf));
                Assert.That(hall.BuildingWidth,Is.EqualTo(count*4.6f+8).Within(.001f));
                Assert.That(hall.OfficeEnd.localPosition.x,Is.EqualTo(-(count*4.6f+4)*.5f).Within(.001f));
                Assert.That(hall.StorageEnd.localPosition.x,Is.EqualTo((count*4.6f+4)*.5f).Within(.001f));
                for (int i = 0; i < count; i++)
                {
                    var bay = hall.Bays[i];
                    Assert.That(bay.transform.localPosition.x,
                        Is.EqualTo((i - (count - 1) * 0.5f) * hall.BayWidth).Within(0.001f));
                    Assert.IsNotNull(bay.RearRoller.GetComponentInChildren<Collider>());
                    Assert.IsNotNull(bay.FrontRoller.GetComponentInChildren<Collider>());
                    Assert.IsTrue(bay.FanRotor.IsChildOf(bay.transform));
                    Assert.IsTrue(bay.BarFill.IsChildOf(bay.transform));
                    Assert.IsNotNull(bay.NameLabel);
                    Assert.IsNotNull(bay.HpLabel);
                    Assert.That(hall.StructureSlices[i].localPosition.x,Is.EqualTo(bay.transform.localPosition.x).Within(.001f));
                    Assert.IsTrue(hall.StructureSlices[i].GetComponentsInChildren<MeshRenderer>(true)
                        .Any(r=>r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly),
                        "Each slice has a camera-invisible roof and facade that occlude daylight");
                }
                CollectionAssert.AreEqual(authoredIds,
                    hall.GetComponentsInChildren<Transform>(true).Select(t => t.GetInstanceID()).ToArray(),
                    "Changing the player count must not rebuild or replace scene objects.");
            }
            foreach (var renderer in hall.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                Assert.IsNotNull(material, renderer.name);
                Assert.IsTrue(AssetDatabase.Contains(material), $"{renderer.name}: material survives scene serialization");
                if(material.shader.name=="CarParty/Workshop Lit")
                {
                    Assert.IsTrue(material.shader.isSupported);
                    Assert.AreEqual(Vector3.one,renderer.transform.lossyScale,"Textured modules must keep metre scale");
                    Assert.Greater(renderer.GetComponent<MeshFilter>().sharedMesh.uv2.Length,0,"Static meshes retain lightmap UVs");
                    if(material.GetFloat("_UseTexture")>.5f) Assert.IsNotNull(material.GetTexture("_BaseMap"));
                }
            }
            yield return SceneManager.UnloadSceneAsync(scene);
            Assert.IsFalse(MapLinks.IsReady("Map_Dyno"));
            Assert.IsNull(new SerializedObject(mode).FindProperty("hall").objectReferenceValue);
            yield return SceneManager.LoadSceneAsync("Map_Dyno", LoadSceneMode.Additive);
            Assert.IsTrue(MapLinks.IsReady("Map_Dyno"));
            Assert.IsNotNull(new SerializedObject(mode).FindProperty("hall").objectReferenceValue);
            yield return SceneManager.UnloadSceneAsync("Map_Dyno");
        }
    }
}
#endif
