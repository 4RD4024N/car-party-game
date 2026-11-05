#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using CarParty.Fx;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CarParty.Tests
{
    /// <summary>
    /// The effects by eye: in the Playground beside this machine's car, an explosion, a crash's sparks and a car
    /// blowing up, each caught in a few stills over its life (Recordings/FxShots, or FX_OUT). Explicit: not part of a
    /// test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class FxShots
    {
        const int Width = 1280, Height = 720;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("FX_OUT") is { Length: > 0 } o ? o : "Recordings/FxShots");

        Camera cam;
        RenderTexture target;
        Texture2D pixels;

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator ShootEffects()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Assert.IsNotNull(FxLibrary.Instance, "No FxLibrary in Resources");
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(0);
            float wait = 0f;
            while (!NetworkPlayer.Local && wait < 20f) { wait += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(NetworkPlayer.Local, "No local player");
            for (int i = 0; i < 90; i++) yield return null; // settle on the ground

            var car = NetworkPlayer.Local.transform;
            var main = Camera.main;
            var go = Object.Instantiate(main.gameObject);
            // The game's camera scripts off (dependants first: keep going until none is left).
            for (int pass = 0; pass < 4; pass++)
                foreach (var b in go.GetComponents<MonoBehaviour>())
                    if (b && !b.GetType().Name.Contains("AdditionalCameraData")) Object.DestroyImmediate(b);
            foreach (var l in go.GetComponents<AudioListener>()) Object.DestroyImmediate(l);
            cam = go.GetComponent<Camera>();
            cam.enabled = false;
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            Time.captureFramerate = 60;
            try
            {
                Vector3 right = car.right, fwd = car.forward;
                var spot = car.position + right * 7f;
                string parts = Environment.GetEnvironmentVariable("FX_PARTS") ?? "";
                if (parts.Contains("smoke"))
                {
                    yield return DriftSmoke(car);
                    yield break;
                }
                if (parts.Contains("combat"))
                {
                    yield return Combat(car, spot);
                    yield break;
                }
                Aim(spot + fwd * -11f + right * 4f + Vector3.up * 3.5f, spot + Vector3.up * 1.5f);
                FxBursts.Explosion(spot + Vector3.up * 1f, 5f);
                yield return Shots("explosion", 0.03f, 0.12f, 0.3f, 0.6f, 1.1f, 2f, 3.2f);

                yield return Seconds(2f);
                var hit = car.position + right * 1.2f + Vector3.up * 0.7f;
                Aim(car.position + right * 5f + fwd * -4f + Vector3.up * 1.8f, hit);
                FxBursts.Impact(hit, 0.4f);
                yield return Shots("impact_soft", 0.03f, 0.12f, 0.3f);
                FxBursts.Impact(hit, 1f);
                yield return Shots("impact_hard", 0.03f, 0.1f, 0.25f, 0.5f, 0.9f);

                yield return Seconds(2f);
                Aim(spot + fwd * -10f + right * 3f + Vector3.up * 4f, spot + Vector3.up * 1f);
                FxBursts.Paint(spot + Vector3.up * 0.3f, 5f, new Color(0.2f, 0.6f, 1f));
                yield return Shots("paint", 0.05f, 0.2f, 0.45f, 0.9f);
                yield return Seconds(1.5f);
                FxBursts.Zap(spot, 2f, new Color(0.7f, 0.85f, 1f));
                yield return Shots("zap", 0.03f, 0.1f, 0.25f);

                yield return Seconds(2f);
                Aim(car.position + fwd * -12f + right * 6f + Vector3.up * 4f, car.position + Vector3.up * 1f);
                if (car.TryGetComponent(out CarFx fx)) fx.PlayExplosion();
                yield return Shots("car_explosion", 0.05f, 0.2f, 0.5f, 1f, 2f);
            }
            finally
            {
                Time.captureFramerate = 0;
                target.Release();
            }
        }

        // The combat race's and the podium's effects: shield, rocket exhaust, nitro, EMP, tracers, a burst, fireworks
        // and confetti.
        IEnumerator Combat(Transform car, Vector3 spot)
        {
            Vector3 right = car.right, fwd = car.forward;
            Aim(car.position + right * 6f + fwd * -6f + Vector3.up * 2.5f, car.position + Vector3.up * 0.8f);
            var bubble = FxShieldBubble.Create(car, Vector3.up * 0.7f, new Vector3(4.6f, 3f, 6f), new Color(0.3f, 0.8f, 1f));
            yield return Shots("shield", 0.1f, 0.6f);
            if (bubble) bubble.Drop();
            yield return Seconds(0.6f);

            var crackle = FxEmitters.Crackle(car, new Bounds(Vector3.up * 0.7f, new Vector3(2f, 1.3f, 4.4f)), new Color(0.45f, 0.75f, 1f), 1.5f);
            yield return Seconds(0.2f);
            yield return Shots("emp", 0.15f, 0.5f);
            yield return Seconds(1.2f);

            Aim(car.position + right * 4f + fwd * -9f + Vector3.up * 2f, car.position + fwd * -2f + Vector3.up * 0.6f);
            var jet = FxEmitters.Jet(car, new Vector3(0.4f, 0.45f, -2.3f), new Color(0.4f, 0.7f, 1f));
            yield return Shots("nitro", 0.15f, 0.5f);
            FxEmitters.Release(jet, 0.5f);

            var rocket = new GameObject("TestRocket").transform;
            var start = spot + Vector3.up * 2f - right * 12f;
            rocket.SetPositionAndRotation(start, Quaternion.LookRotation(right));
            FxEmitters.RocketExhaust(rocket, Vector3.back * 0.55f, new Color(1f, 0.5f, 0.2f));
            Aim(spot + fwd * -14f + Vector3.up * 3f, spot + Vector3.up * 2f);
            float t = 0f;
            foreach (float at in new[] { 0.5f, 0.9f })
            {
                while (t < at) { t += Time.deltaTime; rocket.position = start + right * 24f * t; yield return null; }
                yield return Shots($"rocket_{at:0.0}", 0f);
            }
            Object.Destroy(rocket.gameObject);

            for (int i = 0; i < 6; i++)
            {
                FxBursts.Tracer(spot + Vector3.up * 1.5f - right * 3f, car.position + Vector3.up * 0.8f + Random.insideUnitSphere * 0.5f,
                    new Color(1f, 0.85f, 0.3f), 170f, true);
                yield return Seconds(0.08f);
            }
            yield return Shots("tracers", 0f, 0.05f);
            FxBursts.Burst(spot + Vector3.up * 1.5f, 3f, new Color(0.7f, 0.4f, 1f), 40);
            yield return Shots("burst", 0.05f, 0.25f);

            Aim(spot + fwd * -9f + Vector3.up * 2f, spot + Vector3.up * 2.5f);
            FxBursts.Firework(spot, 3f, new Color(1f, 0.3f, 0.3f));
            FxBursts.Tracer(spot + Vector3.up * 1.5f - right * 6f, spot + Vector3.up * 1.5f + right * 6f, new Color(1f, 0.85f, 0.3f), 20f, true);
            yield return Shots("fwclose", 0.3f, 1.3f);
            yield return Seconds(1.5f);
            Aim(spot + fwd * -12f + Vector3.up * 2f, spot + Vector3.up * 7f);
            for (int i = 0; i < 4; i++) FxBursts.Firework(spot + right * (i * 4f - 6f) + fwd * 6f, 8f + i, Color.HSVToRGB(i / 4f, 0.7f, 1f));
            for (int i = 0; i < 120; i++)
                FxBursts.Confetti(spot + Vector3.up * 1f, new Vector3(Random.Range(-3f, 3f), Random.Range(10f, 15f), Random.Range(-2f, 2f)), 0.4f,
                    Color.HSVToRGB(Random.value, 0.75f, 1f));
            yield return Seconds(1.3f);
            yield return Shots("fireworks", 0.1f, 0.6f, 1.6f);
        }

        // A drift's tyre smoke: the car's own smoke laid along an arc for two seconds (as its rear tyres would), then
        // watched as it hangs and thins.
        IEnumerator DriftSmoke(Transform car)
        {
            var fx = car.GetComponent<CarFx>();
            var emitSmoke = typeof(CarFx).GetMethod("EmitSmoke", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Vector3 right = car.right, fwd = car.forward, centre = car.position + right * 8f;
            Aim(centre - fwd * 10f - right * 7f + Vector3.up * 2.4f, centre + Vector3.up * 0.8f);
            float t = 0f;
            int shot = 0;
            float[] shots = { 1f, 2f, 3.5f, 5f, 7f };
            while (shot < shots.Length)
            {
                t += Time.deltaTime;
                if (t < 2f)
                {
                    float a = t / 2f * Mathf.PI * 1.2f;
                    var at = centre + (right * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * 6f;
                    emitSmoke.Invoke(fx, new object[] { at, 12f });
                    emitSmoke.Invoke(fx, new object[] { at + fwd * 1.5f, 12f });
                }
                if (t >= shots[shot]) yield return Shots($"smoke_{shots[shot++]:0.0}", 0f);
                else yield return null;
            }
        }

        void Aim(Vector3 from, Vector3 at) => cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));

        static IEnumerator Seconds(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.deltaTime; yield return null; }
        }

        IEnumerator Shots(string name, params float[] times)
        {
            float t = 0f;
            foreach (float at in times)
            {
                while (t < at) { t += Time.deltaTime; yield return null; }
                yield return null;
                cam.targetTexture = target;
                cam.Render();
                cam.targetTexture = null;
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(Folder, $"{name}_{at:0.00}.jpg"), pixels.EncodeToJPG(90));
            }
        }
    }
}
#endif
