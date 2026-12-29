using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cameras;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.UI
{
    // the stage, its lights, the trophy and the camera shots
    public partial class PodiumStage
    {
        const float FloorTop = 0.3f;
        static readonly Color LampWhite = new(1f, 0.94f, 0.82f);
        static readonly Vector3 HaloAt = new(0f, 8.4f, 8.9f); // podium.py's HALO

        Material winnerPaint, lampGlow;

        readonly List<(float at, float blend, Func<float, (Vector3 eye, Vector3 look, float fov)> pose)> shots = new();
        readonly Light[] sweeps = new Light[2];
        bool confettiRunning;

        void BuildSet()
        {
            var set = Modelled("Set", stage);
            if (!set) Debug.LogError("[Podium] Resources/PodiumLook is missing: Car Party/Maps/Build Podium Kit makes it.");
            Ground(new Vector3(0f, -0.5f, 0f), new Vector3(86f, 1f, 86f));
            Ground(new Vector3(0f, FloorTop * 0.5f, 0f), new Vector3(20f, FloorTop, 20f));

            // behind the champion, on a pivot of its own: it jumps as they land
            halo = new GameObject("HaloPivot").transform;
            halo.SetParent(stage, false);
            halo.localPosition = HaloAt;
            Modelled("Halo", halo);

            foreach (float x in new[] { -8f, 8f })
            {
                var spot = Lamp("Spot", StageAt + new Vector3(x, 12f, -7f), StageAt + Vector3.up * 2f, 55f, 32f, new Color(1f, 0.93f, 0.82f));
                spot.intensity = 3.5f;
            }
            for (int s = 0; s < 2; s++)
            {
                sweeps[s] = Lamp("Sweep", StageAt + new Vector3(s == 0 ? -16.2f : 16.2f, 13f, 2.2f), StageAt, 22f, 46f, winner);
                sweeps[s].intensity = 0f;
            }
        }

        // a part of the model with the winner's colour and the lights in it; its front, +z as imported, turned to the camera
        Transform Modelled(string part, Transform parent)
        {
            var look = PodiumLook.Instance;
            var source = look && look.model ? look.model.transform.Find(part) : null;
            if (!source) return null;
            var go = Instantiate(source.gameObject, parent, false);
            go.name = part;
            go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            var renderer = go.GetComponent<Renderer>();
            var paints = renderer.sharedMaterials;
            for (int i = 0; i < paints.Length; i++)
            {
                if (!paints[i]) continue;
                if (paints[i].name.EndsWith("_WinnerGlow")) paints[i] = haloGlow = haloGlow ? haloGlow : Glow(winner, 0.6f);
                else if (paints[i].name.EndsWith("_Glow")) paints[i] = lampGlow = lampGlow ? lampGlow : Glow(LampWhite, 1.6f);
                else if (paints[i].name.EndsWith("_Winner"))
                {
                    if (!winnerPaint)
                    {
                        winnerPaint = new Material(paints[i]);
                        winnerPaint.SetColor("_BaseColor", winner);
                        made.Add(winnerPaint);
                    }
                    paints[i] = winnerPaint;
                }
            }
            renderer.sharedMaterials = paints;
            return go.transform;
        }

        void Ground(Vector3 at, Vector3 size)
        {
            var go = new GameObject("Ground");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
        }

        Light Lamp(string name, Vector3 at, Vector3 target, float angle, float range, Color color)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(stage, false);
            lamp.transform.position = at;
            lamp.transform.LookAt(target);
            lamp.type = LightType.Spot;
            lamp.spotAngle = angle;
            lamp.range = range;
            lamp.color = color;
            lamp.shadows = LightShadows.None;
            return lamp;
        }

        Light StepSpot(Vector3 top, Color color)
        {
            var spot = Lamp("StepSpot", top + new Vector3(0f, 8f, -3.5f), top, 34f, 18f, color);
            spot.intensity = 0f;
            return spot;
        }

        void AnimateSet(float t)
        {
            if (champion == null) return;
            float since = t - ChampionAt;
            // the empty top step flickers in the dark while the drums roll
            if (champion.spot && since < 0f)
                champion.spot.intensity = t < DrumAt ? 0f : Mathf.PerlinNoise(t * 9f, 0.3f) > 0.5f ? 3f + 6f * (t - DrumAt) : 0.3f;
            if (haloGlow)
            {
                float glow = since < 0f
                    ? 0.6f + (t > DrumAt ? 0.5f * Mathf.Abs(Mathf.Sin(t * 14f)) : 0f)
                    : 1.5f + 2.5f * Mathf.Exp(-since * 2f) + 0.2f * Mathf.Sin(t * 2.4f);
                ArenaKit.SetGlow(haloGlow, winner, glow);
            }
            if (halo && since >= 0f)
            {
                float pop = Mathf.Clamp01(since / 0.4f);
                float s = 1f + 0.25f * Mathf.Sin(pop * Mathf.PI);
                halo.localScale = Vector3.one * s;
            }
            if (since >= 0f && !confettiRunning && confetti)
            {
                confettiRunning = true;
                var emission = confetti.emission;
                emission.rateOverTime = 60f;
            }
            for (int s = 0; s < 2; s++)
            {
                if (!sweeps[s]) continue;
                sweeps[s].intensity = since < 0f ? 0f : 8f;
                float swing = Mathf.Sin(t * 0.9f + s * Mathf.PI) * 10f;
                sweeps[s].transform.LookAt(StageAt + new Vector3(swing, 4f + Mathf.Sin(t * 1.3f + s) * 3f, 10f));
            }
        }

        // bright enough past 1 for the bloom
        Material Glow(Color color, float brightness)
        {
            var material = ArenaKit.Glow(color, brightness);
            made.Add(material);
            return material;
        }

        Transform Trophy(Transform parent)
        {
            var root = new GameObject("Trophy").transform;
            root.SetParent(parent, false);
            Modelled("Trophy", root);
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
            main.maxParticles = 1800;
            var colors = new Gradient();
            colors.mode = GradientMode.Fixed;
            colors.SetKeys(new[]
            {
                new GradientColorKey(winner, 0.5f), new GradientColorKey(Brand, 0.78f), new GradientColorKey(Paper, 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = system.emission;
            // nothing falls until the champion is up
            emission.rateOverTime = 0f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 1f, 14f);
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
            var library = Fx.FxLibrary.Instance;
            if (library && library.ConfettiMesh && library.Get(Fx.FxKind.Blob))
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = library.ConfettiMesh;
                renderer.sharedMaterial = library.Get(Fx.FxKind.Blob);
                renderer.alignment = ParticleSystemRenderSpace.World;
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            system.Play();
            return system;
        }

        // a jolt of the camera as a car lands
        static float Kick(float t, float at, float amount) =>
            t > at ? amount * Mathf.Sin((t - at) * 55f) * Mathf.Exp(-(t - at) * 7f) : 0f;

        void BuildShots()
        {
            shots.Clear();
            Vector3 centre = StageAt + Vector3.up * 2.8f;
            // swoops in from far out
            shots.Add((0f, 0f, t =>
            {
                var turn = Quaternion.Euler(0f, -24f + t * 8f, 0f);
                return (centre + turn * new Vector3(0f, 0f, -34f + t * 4f) + Vector3.up * (15f - t * 3f), centre, 50f);
            }));
            foreach (var seat in seats.Where(s => s.place > 1).OrderByDescending(s => s.place))
            {
                var s = seat;
                float at = s.landAt - 0.55f, side = s.place == 3 ? 1f : -1f;
                shots.Add((at, 0.8f, t =>
                {
                    float k = t - at;
                    var look = s.rest + Vector3.up * 1.1f;
                    var turn = Quaternion.Euler(0f, side * (30f - k * 5f), 0f);
                    return (look + turn * new Vector3(0f, 0f, -8.6f + k * 0.5f) + Vector3.up * (1.9f + Kick(t, s.landAt, 0.12f)), look, 40f);
                }));
            }
            if (champion != null)
            {
                var c = champion;
                // low and slow on the empty top step while the drums roll
                float drum = DrumAt - 0.25f;
                shots.Add((drum, 0.9f, t =>
                {
                    float k = Mathf.Clamp01((t - drum) / 2f);
                    var look = c.rest + Vector3.up;
                    return (look + new Vector3(0f, -0.6f, -Mathf.Lerp(13f, 9f, k)), look, Mathf.Lerp(40f, 34f, k));
                }));
                float reveal = ChampionAt - 0.05f;
                shots.Add((reveal, 0.3f, t =>
                {
                    float k = t - reveal;
                    // car, trophy and name in one frame
                    var look = c.rest + Vector3.up * 2.4f;
                    var turn = Quaternion.Euler(0f, -30f + k * 20f, 0f);
                    return (look + turn * new Vector3(0f, 0f, -11f) + Vector3.up * (1.2f + Kick(t, ChampionAt, 0.3f)), look, 44f);
                }));
            }
            // the wide shot leaves the right third to the results panel
            shots.Add((HeroAt, 1.5f, t =>
            {
                var turn = Quaternion.Euler(0f, Mathf.Sin((t - HeroAt) * 0.3f) * 8f, 0f);
                return (centre + turn * new Vector3(0f, 0f, -20f) + Vector3.up * 5f, centre + turn * Vector3.right * 3.8f, 44f);
            }));
        }

        void Film(float t)
        {
            if (shots.Count == 0) return;
            int k = 0;
            for (int i = 1; i < shots.Count; i++)
                if (shots[i].at <= t) k = i;
            var (eye, look, fov) = shots[k].pose(t);
            float blend = shots[k].blend > 0f ? (t - shots[k].at) / shots[k].blend : 1f;
            if (k > 0 && blend < 1f)
            {
                var before = shots[k - 1].pose(t);
                blend = Mathf.SmoothStep(0f, 1f, blend);
                eye = Vector3.Lerp(before.eye, eye, blend);
                look = Vector3.Lerp(before.look, look, blend);
                fov = Mathf.Lerp(before.fov, fov, blend);
            }
            CameraDirector.Set(eye, Quaternion.LookRotation(look - eye), fov);
        }
    }
}
