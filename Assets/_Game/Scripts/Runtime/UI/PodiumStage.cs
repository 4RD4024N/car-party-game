using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Match-end podium stage in the sky with the top three cars, confetti and fireworks; built on every machine from replicated scores.</summary>
    public class PodiumStage : MonoBehaviour
    {
        static readonly Vector3 StageAt = new(0f, 640f, 5200f);
        static readonly Color Gold = new(1f, 0.8f, 0.22f), Silver = new(0.78f, 0.8f, 0.86f), Bronze = new(0.8f, 0.5f, 0.28f);
        static readonly Color StageFloor = new(0.11f, 0.115f, 0.13f), StageEdge = new(0.2f, 0.21f, 0.23f), Backdrop = new(0.085f, 0.09f, 0.1f);
        static readonly Color Brand = new(1f, 0.78f, 0.17f); // #FFC72C
        static readonly Color Paper = new(0.96f, 0.96f, 0.94f);

        static readonly (float x, float height, Color color, int place)[] Steps =
        {
            (0f, 2.4f, Gold, 1), (-4.6f, 1.6f, Silver, 2), (4.6f, 1.0f, Bronze, 3),
        };

        Transform stage;
        float shownAt;
        readonly List<Transform> cars = new();
        readonly List<(TextMesh label, string name, int score, int shown)> totals = new();
        const float TotalsAt = 0.9f, TotalsTime = 1.1f;
        ParticleSystem confetti;
        Color[] palette = { Brand, Paper };

        void Update()
        {
            var gm = GameManager.Instance;
            bool want = gm && gm.IsSpawned && gm.State == GameState.MatchEnd;
            if (want && !stage) Build(gm);
            else if (!want && stage) Clear();
            if (!stage) return;
            Animate();
        }

        void Build(GameManager gm)
        {
            shownAt = Time.time;
            var champion = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ThenBy(p => p.Slot).FirstOrDefault();
            Color winner = champion ? champion.Color : Brand;
            palette = new[] { winner, winner, Brand, Paper };
            stage = new GameObject("PodiumStage").transform;
            stage.position = StageAt;

            ArenaKit.Box(stage, "Ground", StageAt + Vector3.down * 0.5f, new Vector3(80f, 1f, 80f), new Color(0.055f, 0.06f, 0.07f));
            ArenaKit.Cylinder(stage, "StageFloor", StageAt + Vector3.up * 0.15f, 22f, 0.3f, StageFloor);
            var rim = ArenaKit.Cylinder(stage, "StageRim", StageAt + Vector3.up * 0.32f, 22.6f, 0.06f, StageEdge);
            rim.GetComponent<Renderer>().sharedMaterial = Glow(Brand, 1.6f);
            for (int k = 0; k < 7; k++)
            {
                float a = (k - 3) * 16f;
                var turn = Quaternion.Euler(0f, a, 0f);
                Vector3 at = StageAt + turn * new Vector3(0f, 0f, 10f);
                ArenaKit.Box(stage, "Backdrop", at + Vector3.up * 4f, new Vector3(3.2f, 8f, 0.4f), Backdrop, turn, collider: false);
                var strip = ArenaKit.Box(stage, "BackdropLight", at + Vector3.up * 4f - turn * Vector3.forward * 0.22f,
                    new Vector3(0.25f, 7.6f, 0.05f), Color.white, turn, collider: false);
                int off = Mathf.Abs(k - 3);
                strip.GetComponent<Renderer>().sharedMaterial = Glow(off <= 1 ? winner : off == 2 ? Paper : Brand, 1.8f);
            }

            var ranked = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ThenBy(p => p.Slot).Take(3).ToList();
            var library = FindAnyObjectByType<CarVisuals>()?.Library;
            foreach (var (x, height, color, place) in Steps)
            {
                Vector3 foot = StageAt + new Vector3(x, 0.3f, 0f);
                ArenaKit.Box(stage, $"Step{place}", foot + Vector3.up * height * 0.5f, new Vector3(4.2f, height, 4.2f), color);
                ArenaKit.Label(stage, $"StepNumber{place}", foot + new Vector3(0f, height * 0.5f, -2.13f), Quaternion.identity,
                    place.ToString(), 0.32f, new Color(0.1f, 0.1f, 0.12f));
                if (place - 1 >= ranked.Count) continue;
                var player = ranked[place - 1];
                Vector3 top = foot + Vector3.up * height;
                if (library) cars.Add(SpawnCar(library, player, top));
                var name = ArenaKit.Label(stage, $"Name{place}", top + Vector3.up * 3.1f, Quaternion.identity,
                    NameText(player.DisplayName, 0), 0.11f, player.TextColor);
                name.richText = true;
                totals.Add((name, player.DisplayName, player.Score, 0));
            }

            foreach (float x in new[] { -7f, 7f })
            {
                var spot = new GameObject("Spot").AddComponent<Light>();
                spot.transform.SetParent(stage, false);
                spot.transform.position = StageAt + new Vector3(x, 12f, -6f);
                spot.transform.LookAt(StageAt + Vector3.up * 2f);
                spot.type = LightType.Spot;
                spot.spotAngle = 55f;
                spot.range = 30f;
                spot.intensity = 4f;
                spot.color = new Color(1f, 0.92f, 0.8f);
                spot.shadows = LightShadows.None;
            }

            confetti = Confetti(stage, StageAt + Vector3.up * 13f, winner);
            confetti.Emit(260);
            Cannons();
            nextFirework = 0.6f;
            // the crowd is the match audio's, the fanfare the podium's
            SoundBank.Play2D(SoundBank.Fanfare, 0.8f);
        }

        Transform SpawnCar(CarModelLibrary library, NetworkPlayer player, Vector3 top)
        {
            var root = new GameObject($"PodiumCar_{player.DisplayName}").transform;
            root.SetParent(stage, false);
            root.SetPositionAndRotation(top, Quaternion.Euler(0f, 200f, 0f));
            int model = Mathf.Clamp(player.DrivenModel, 0, library.Count - 1);
            CarVisuals.SpawnShowBody(library, model, player.Color, root, out _, out _, player.Finish);
            var bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (any) root.position += Vector3.up * (top.y - bounds.min.y);
            return root;
        }

        static ParticleSystem Confetti(Transform parent, Vector3 at, Color winner)
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.12f;
            main.maxParticles = 1500;
            var colors = new Gradient();
            colors.mode = GradientMode.Fixed;
            colors.SetKeys(new[]
            {
                new GradientColorKey(winner, 0.5f), new GradientColorKey(Brand, 0.78f), new GradientColorKey(Paper, 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = system.emission;
            emission.rateOverTime = 70f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 1f, 12f);
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            spin.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.4f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.sharedMaterial = ArenaKit.Fade(Color.white);
            // lit paper cards from the effects library, not flat squares
            var library = CarParty.Fx.FxLibrary.Instance;
            if (library && library.ConfettiMesh && library.Get(CarParty.Fx.FxKind.Blob))
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = library.ConfettiMesh;
                renderer.sharedMaterial = library.Get(CarParty.Fx.FxKind.Blob);
                renderer.alignment = ParticleSystemRenderSpace.World;
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            system.Play();
            return system;
        }

        // see-through but bright enough (past 1) for the bloom to catch
        static Material Glow(Color color, float brightness)
        {
            var material = ArenaKit.Fade(color);
            ArenaKit.SetColor(material, new Color(color.r * brightness, color.g * brightness, color.b * brightness, 1f));
            return material;
        }

        static string NameText(string name, int points) =>
            $"{name}\n<size=40>{Localization.Loc.Plural("ui.podium.points", points)}</size>";

        void Animate()
        {
            float t = Time.time - shownAt;
            // the totals roll up while the camera comes in
            float rolled = Mathf.Clamp01((t - TotalsAt) / TotalsTime);
            rolled = 1f - (1f - rolled) * (1f - rolled) * (1f - rolled);
            for (int i = 0; i < totals.Count; i++)
            {
                var (label, name, score, shown) = totals[i];
                int now = Mathf.RoundToInt(score * rolled);
                if (now == shown || !label) continue;
                label.text = NameText(name, now);
                totals[i] = (label, name, score, now);
            }
            float arrive = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.4f));
            float sway = Mathf.Sin(t * 0.35f) * 14f * arrive;
            float distance = Mathf.Lerp(34f, 15.5f, arrive);
            float height = Mathf.Lerp(14f, 4.2f, arrive);
            Vector3 look = StageAt + Vector3.up * 2.6f;
            Vector3 eye = look + Quaternion.Euler(0f, 180f + sway, 0f) * Vector3.forward * distance + Vector3.up * height;
            CameraDirector.Set(eye, Quaternion.LookRotation(look - eye), Mathf.Lerp(55f, 42f, arrive));

            if (cars.Count > 0 && cars[0]) cars[0].rotation = Quaternion.Euler(0f, 200f + t * 25f, 0f);
            if (confetti && Mathf.Repeat(t, 4f) < Time.deltaTime)
            {
                confetti.Emit(120);
                Cannons();
            }
            if (t >= nextFirework)
            {
                nextFirework = t + Random.Range(0.45f, 1.1f);
                var colour = palette[Random.Range(0, palette.Length)];
                var from = StageAt + new Vector3(Random.Range(-16f, 16f), 1f, Random.Range(9f, 14f));
                float rise = Random.Range(10f, 16f);
                if (CarParty.Fx.FxBursts.Firework(from, rise, Color.Lerp(colour, Color.white, 0.15f)))
                    CarParty.Fx.FxBursts.After(CarParty.Fx.FxBursts.FireworkClimb,
                        () => SoundBank.PlayBig(SoundBank.Firework, from + Vector3.up * rise, 0.5f, 20f, 120f));
            }
        }

        float nextFirework;

        void Cannons()
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var from = StageAt + new Vector3(side * 8.5f, 0.6f, -1.5f);
                for (int i = 0; i < 70; i++)
                {
                    var colour = palette[Random.Range(0, palette.Length)];
                    var velocity = new Vector3(-side * Random.Range(2f, 6f), Random.Range(11f, 17f), Random.Range(-2.5f, 1.5f));
                    if (!CarParty.Fx.FxBursts.Confetti(from, velocity, 0.4f, colour)) return;
                }
            }
        }

        void Clear()
        {
            if (stage) Destroy(stage.gameObject);
            stage = null;
            cars.Clear();
            totals.Clear();
            confetti = null;
        }

        void OnDestroy() => Clear();
    }
}
