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
        static readonly Color Navy = new(0.086f, 0.118f, 0.18f), Cobalt = new(0.17f, 0.33f, 0.68f), Cream = new(0.95f, 0.92f, 0.84f);
        static readonly Color Red = new(0.9f, 0.22f, 0.27f), KerbWhite = new(0.92f, 0.92f, 0.9f);

        readonly List<(float at, float blend, Func<float, (Vector3 eye, Vector3 look, float fov)> pose)> shots = new();
        readonly Light[] sweeps = new Light[2];
        bool confettiRunning;

        void BuildSet()
        {
            ArenaKit.Cylinder(stage, "Apron", StageAt + Vector3.down * 0.5f, 90f, 1f, Cobalt);
            ArenaKit.Cylinder(stage, "StageFloor", StageAt + Vector3.up * (FloorTop * 0.5f), 28f, FloorTop, Cream);
            // the winner's colour as a ring on the floor and a carpet up to the steps
            ArenaKit.Cylinder(stage, "StageBand", StageAt + Vector3.up * (FloorTop + 0.01f), 18f, 0.04f, winner);
            ArenaKit.Cylinder(stage, "StageInner", StageAt + Vector3.up * (FloorTop + 0.03f), 16f, 0.04f, Cream);
            ArenaKit.Box(stage, "Carpet", StageAt + new Vector3(0f, FloorTop + 0.03f, -8.1f), new Vector3(3.2f, 0.06f, 11.8f), winner, collider: false);

            // red and white kerb round the edge
            const int kerbs = 40;
            for (int k = 0; k < kerbs; k++)
            {
                var turn = Quaternion.Euler(0f, k * 360f / kerbs, 0f);
                ArenaKit.Box(stage, "Kerb", StageAt + turn * new Vector3(0f, FloorTop, 14.1f), new Vector3(2.25f, 0.36f, 0.8f),
                    k % 2 == 0 ? Red : KerbWhite, turn, collider: false);
            }

            for (int i = 0; i < Steps.Length; i++)
            {
                var (x, height, color) = Steps[i];
                Vector3 foot = StageAt + new Vector3(x, FloorTop, 0f);
                ArenaKit.Box(stage, $"StepBase{i + 1}", foot + Vector3.up * 0.12f, new Vector3(4.9f, 0.24f, 4.7f), Navy, collider: false);
                ArenaKit.Box(stage, $"Step{i + 1}", foot + Vector3.up * height * 0.5f, new Vector3(4.4f, height, 4.2f), color, collider: false);
                ArenaKit.Box(stage, $"StepLip{i + 1}", foot + Vector3.up * (height - 0.09f), new Vector3(4.7f, 0.18f, 4.5f), KerbWhite, collider: false);
                ArenaKit.Label(stage, $"StepNumber{i + 1}", foot + new Vector3(0f, height * 0.45f, -2.12f), Quaternion.identity,
                    (i + 1).ToString(), 0.34f, Navy);
            }

            // a curved wall of thick panels behind, tallest in the middle
            float[] tall = { 6.5f, 8f, 9.5f, 11f, 9.5f, 8f, 6.5f };
            for (int k = 0; k < tall.Length; k++)
            {
                float a = (k - 3) * 15f, h = tall[k];
                var turn = Quaternion.Euler(0f, a, 0f);
                Vector3 at = StageAt + turn * new Vector3(0f, FloorTop, 12f);
                ArenaKit.Box(stage, "Backdrop", at + Vector3.up * h * 0.5f, new Vector3(3.4f, h, 0.9f), Brand, turn, collider: false);
                ArenaKit.Box(stage, "BackdropCap", at + Vector3.up * (h + 0.35f), new Vector3(3.6f, 0.7f, 1.1f), Red, turn, collider: false);
                var strip = ArenaKit.Box(stage, "BackdropLight", at + Vector3.up * (h * 0.5f) - turn * Vector3.forward * 0.47f,
                    new Vector3(0.5f, h - 1.4f, 0.06f), Color.white, turn, collider: false);
                int off = Mathf.Abs(k - 3);
                strip.GetComponent<Renderer>().sharedMaterial = Glow(off == 2 ? Paper : winner, 1.8f);
            }

            // a big disc in the winner's colour behind the champion
            var ring = ArenaKit.Cylinder(stage, "HaloRing", StageAt + new Vector3(0f, 8.4f, 9.2f), 8.8f, 0.4f, KerbWhite);
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var disc = ArenaKit.Cylinder(stage, "Halo", StageAt + new Vector3(0f, 8.4f, 8.9f), 7.4f, 0.3f, winner);
            disc.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            haloGlow = Glow(winner, 0.6f);
            disc.GetComponent<Renderer>().sharedMaterial = haloGlow;
            halo = disc.transform;

            foreach (float x in new[] { -8f, 8f })
            {
                var spot = Lamp("Spot", StageAt + new Vector3(x, 12f, -7f), StageAt + Vector3.up * 2f, 55f, 32f, new Color(1f, 0.93f, 0.82f));
                spot.intensity = 3.5f;
            }
            for (int s = 0; s < 2; s++)
            {
                sweeps[s] = Lamp("Sweep", StageAt + new Vector3(s == 0 ? -11f : 11f, 13f, -3f), StageAt, 22f, 40f, winner);
                sweeps[s].intensity = 0f;
            }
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
                halo.localScale = new Vector3(7.4f * s, 0.15f, 7.4f * s);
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

        Material Metal(Color color, float metallic, float smooth)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = shader ? new Material(shader) : new Material(ArenaKit.Lit(color));
            material.name = "PodiumMetal";
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smooth);
            made.Add(material);
            return material;
        }

        Transform Trophy(Transform parent)
        {
            var root = new GameObject("Trophy").transform;
            root.SetParent(parent, false);
            var gold = Metal(new Color(1f, 0.76f, 0.2f), 0.9f, 0.78f);
            var deep = Metal(new Color(0.62f, 0.42f, 0.08f), 0.9f, 0.6f);
            var foot = Metal(Navy, 0f, 0.45f);
            var band = Metal(winner, 0f, 0.5f);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(0.62f, 0.2f, 0.62f), foot);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.27f, 0f), new Vector3(0.46f, 0.14f, 0.46f), gold);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.51f, 0f), new Vector3(0.16f, 0.17f, 0.16f), gold);
            Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.66f, 0f), new Vector3(0.26f, 0.22f, 0.26f), gold);
            Part(root, PrimitiveType.Sphere, new Vector3(0f, 1.02f, 0f), new Vector3(0.78f, 0.7f, 0.78f), gold);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.02f, 0f), new Vector3(0.8f, 0.045f, 0.8f), band);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.32f, 0f), new Vector3(0.82f, 0.05f, 0.82f), gold);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.37f, 0f), new Vector3(0.66f, 0.01f, 0.66f), deep);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(root, PrimitiveType.Cube, new Vector3(side * 0.47f, 1.2f, 0f), new Vector3(0.24f, 0.09f, 0.09f), gold);
                Part(root, PrimitiveType.Cube, new Vector3(side * 0.57f, 1.03f, 0f), new Vector3(0.09f, 0.4f, 0.09f), gold);
                Part(root, PrimitiveType.Cube, new Vector3(side * 0.45f, 0.86f, 0f), new Vector3(0.22f, 0.09f, 0.09f), gold);
            }
            return root;
        }

        static void Part(Transform root, PrimitiveType type, Vector3 at, Vector3 size, Material material)
        {
            // drawn a size and a half: it has to read from across the stage
            const float scale = 1.5f;
            var go = GameObject.CreatePrimitive(type);
            ArenaKit.RemoveCollider(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = at * scale;
            go.transform.localScale = size * scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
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
