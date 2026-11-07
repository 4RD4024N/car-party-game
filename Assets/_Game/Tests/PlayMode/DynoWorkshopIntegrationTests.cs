#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace CarParty.Tests
{
    public class DynoWorkshopIntegrationTests
    {
        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            if(NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitFor(()=>!NetworkManager.Singleton || !NetworkManager.Singleton.IsListening,8,"shutdown");
            }
            SessionManager.LastError=null;
        }

        [UnityTest] public IEnumerator Dyno_ThreePlayersFitCompactWorkshop() => Run(3);
        [UnityTest] public IEnumerator Dyno_EightPlayersAndDepartureKeepStationAssignments() => Run(8);

        static IEnumerator WaitFor(Func<bool> predicate,float timeout,string what)
        {
            float end=Time.realtimeSinceStartup+timeout;
            while(!predicate())
            {
                if(Time.realtimeSinceStartup>end) Assert.Fail("Timed out: "+what);
                yield return null;
            }
        }

        static IEnumerator Run(int count)
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return WaitFor(()=>NetworkPlayer.Local && GameManager.Instance.IsSpawned,8,"host spawn");
            for(int i=NetworkPlayer.All.Count;i<count;i++) SessionManager.Instance.AddBot();
            yield return WaitFor(()=>NetworkPlayer.All.Count==count,8,"bot spawn");
            var gm=GameManager.Instance;
            var mode=gm.Modes.OfType<DynoMode>().Single();
            // The baked workshop only: the mode's other three maps are built in code, with no scene to assert on.
            typeof(DynoMode).GetField("onlyMap",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(mode,0);
            gm.SelectMode(gm.Modes.ToList().IndexOf(mode));
            NetworkPlayer.Local.ToggleReady();
            yield return WaitFor(()=>NetworkPlayer.Local.IsReady,3,"ready");
            gm.RequestStartMatch();
            yield return WaitFor(()=>gm.State==GameState.Playing,25,"dyno playing");
            yield return new WaitForSeconds(.6f);
            var hall=Object.FindFirstObjectByType<DynoHallView>();
            Assert.IsNotNull(hall);
            Assert.AreEqual($"Map_Dyno_{count:00}",hall.gameObject.scene.name,"The host selects lighting baked for the actual player count");
            Assert.AreEqual(count,hall.BakedPlayerCount);
            Assert.Greater(LightmapSettings.lightmaps.Length,0);
            DynoSceneTests.AssertProbesLight(hall.gameObject.scene,hall);
            Assert.AreEqual(count,hall.ActiveCount);
            Assert.AreEqual(count,hall.StructureSlices.Count(s=>s.gameObject.activeSelf));
            Assert.IsTrue(string.IsNullOrEmpty(mode.CenterText(NetworkPlayer.Local).main),"Center HUD text is hidden while using the in-world overhead display");
            for(int i=0;i<count;i++)
            {
                var p=NetworkPlayer.All[i];
                Assert.IsFalse(p.InputEnabled);
                Assert.That(p.transform.position.x,Is.EqualTo(hall.Bays[i].transform.position.x).Within(.15f));
                Assert.That(p.transform.position.y,Is.InRange(hall.transform.position.y+.4f,hall.transform.position.y+2.2f));
            }
            Assert.IsTrue(mode.CameraPose(null,out var position,out var rotation,out var fov));
            var go=new GameObject("DynoTestCamera");
            var camera=go.AddComponent<Camera>();camera.transform.SetPositionAndRotation(position,rotation);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.1f,.12f,.14f);
            camera.fieldOfView=fov;camera.nearClipPlane=.1f;camera.farClipPlane=150;
            var rt=RenderTexture.GetTemporary(1440,900,24);
            var old=RenderTexture.active;
            var image=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();
                Directory.CreateDirectory("output/workshop-unity");
                File.WriteAllBytes($"output/workshop-unity/gameplay-{count}.png",image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);Object.Destroy(go);
            }
            if(count==8)
            {
                var survivor=NetworkPlayer.All[6];
                float before=survivor.transform.position.x;
                NetworkPlayer.All[2].NetworkObject.Despawn(true);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual(7,NetworkPlayer.All.Count);
                Assert.AreEqual(8,hall.ActiveCount,"A departure must not resize a live round");
                Assert.That(survivor.transform.position.x,Is.EqualTo(before).Within(.15f),"Survivors keep their bays");
            }
            NetworkPlayer.Local.ReportToMode(120,0);
            yield return WaitFor(()=>NetworkPlayer.Local.ModeValue==120,3,"reported power");
        }
    }
}
#endif
