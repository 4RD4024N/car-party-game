using System.Collections.Generic;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The quiz show running round the number floor, on every machine from the mode's networked phase: the screens' seven
    /// segment number and countdown, confetti as cells go, the ALKIŞ signs and the crowd, the lights. Looks only, it touches
    /// no game state. It goes with the arena's root, with what it made.
    /// </summary>
    public class NumberStudioShow : MonoBehaviour
    {
        // The same colours the digits on the cells have.
        static readonly Color[] NumberColours =
        {
            Color.white,
            new(1f, 0.32f, 0.3f),
            new(0.3f, 0.62f, 1f),
            new(1f, 0.85f, 0.2f),
            new(0.35f, 0.9f, 0.42f),
        };
        static readonly Color[] BeamColours =
        {
            new(0.13f, 0.9f, 1f), new(1f, 0.15f, 0.55f), new(1f, 0.85f, 0.3f), new(0.85f, 0.9f, 1f),
        };

        // Segments, a to g: top, upper right, lower right, bottom, lower left, upper left, middle.
        static readonly int[] DigitMasks = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        const int QuestionMark = 83;

        GameMode mode;
        Vector3 center;
        int cellCount;

        readonly List<Material> materials = new();
        readonly List<GameObject[]> bigDigits = new(), smallDigits = new();
        readonly List<Transform> bars = new();
        readonly List<Transform> lamps = new();
        readonly List<(Transform camera, float yaw)> cameras = new();
        readonly List<ParticleSystem> cannons = new();
        readonly List<(Transform t, Vector3 home)> crowdHomes = new();
        Transform hostBody;
        float hostYaw;
        Transform mainFace;
        Material digitMaterial, countMaterial, barMaterial, bulbsA, bulbsB, applauseMaterial, stripMaterial;
        Material[] beamMaterials;

        int lastPhase = -1;
        int bigMask = -1, smallMask = -1;
        float phaseLength = 1f;
        float applauseUntil;

        // ---------------- Made by NumberStudio.Build ----------------

        internal void Begin(GameMode ownerMode, Vector3 arenaCenter, int cells)
        {
            mode = ownerMode;
            center = arenaCenter;
            cellCount = cells;
            digitMaterial = Glow(Color.white, 2.2f);
            countMaterial = Glow(Color.white, 1.8f);
            barMaterial = Glow(new Color(1f, 0.8f, 0.2f), 2f);
            bulbsA = Glow(new Color(1f, 0.9f, 0.6f), 2f);
            bulbsB = Glow(new Color(1f, 0.9f, 0.6f), 0.4f);
            applauseMaterial = Glow(new Color(0.3f, 0.05f, 0.1f), 1f);
            stripMaterial = Glow(new Color(0.2f, 0.5f, 1f), 1.6f);
            beamMaterials = new Material[BeamColours.Length];
            for (int i = 0; i < beamMaterials.Length; i++)
            {
                var colour = BeamColours[i];
                colour.a = 0.07f;
                beamMaterials[i] = Glow(colour, 1.2f);
            }
            Strips();
        }

        Material Glow(Color colour, float brightness)
        {
            var material = ArenaKit.Glow(colour, brightness);
            materials.Add(material);
            return material;
        }

        void OnDestroy()
        {
            foreach (var m in materials) if (m) Destroy(m);
            materials.Clear();
        }

        // A plain glowing piece on the set.
        GameObject Lit(Transform parent, string name, Vector3 at, Vector3 size, Quaternion rotation, Material material)
        {
            var go = ArenaKit.Box(parent, name, at, size, Color.white, rotation, collider: false);
            var look = go.GetComponent<Renderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.receiveShadows = false;
            return go;
        }

        // A number on a screen, in the screen's own numbers (at scale 1): seven segments, just in front of the display.
        GameObject[] Digit(Transform face, float x, float y, float height, float width, float thick, Material material)
        {
            float halfW = width * 0.5f, halfH = height * 0.5f, inner = width - thick * 2f - 0.08f, side = halfH - 0.06f;
            var parts = new[]
            {
                (x, y + halfH - thick * 0.5f, inner, thick),            // a
                (x + halfW - thick * 0.5f, y + halfH * 0.5f, thick, side), // b
                (x + halfW - thick * 0.5f, y - halfH * 0.5f, thick, side), // c
                (x, y - halfH + thick * 0.5f, inner, thick),            // d
                (x - halfW + thick * 0.5f, y - halfH * 0.5f, thick, side), // e
                (x - halfW + thick * 0.5f, y + halfH * 0.5f, thick, side), // f
                (x, y, inner, thick),                                    // g
            };
            var segments = new GameObject[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var (px, py, w, h) = parts[i];
                segments[i] = Lit(face, "Segment", face.TransformPoint(new Vector3(px, py, FaceZ)), new Vector3(w, h, 0.06f), face.rotation, material);
            }
            return segments;
        }

        // In front of the display (local -0.35), behind the frame's front (-0.5).
        const float FaceZ = -0.42f;

        internal void Screen(Transform face)
        {
            mainFace = mainFace ? mainFace : face;
            bigDigits.Add(Digit(face, -1.6f, 0.55f, 5.6f, 3.4f, 0.72f, digitMaterial));
            smallDigits.Add(Digit(face, 4.2f, 0.9f, 3.4f, 2f, 0.42f, countMaterial));
            bars.Add(Lit(face, "CountdownBar", face.TransformPoint(new Vector3(0f, -3.35f, FaceZ)), new Vector3(13.6f, 0.42f, 0.06f), face.rotation, barMaterial).transform);
        }

        // A chase of bulbs on the main screen's frame (in the band between the display and the frame's edge).
        internal void Bulbs()
        {
            if (!mainFace) return;
            const float bx = 7.7f, by = 4.2f, step = 0.9f, z = -0.54f;
            bool even = true;
            for (float x = -bx; x <= bx + 0.01f; x += step)
                foreach (float sign in new[] { 1f, -1f })
                    Bulb(new Vector3(x, sign * by, z), ref even);
            for (float y = -by + step; y <= by - step + 0.01f; y += step)
                foreach (float sign in new[] { 1f, -1f })
                    Bulb(new Vector3(sign * bx, y, z), ref even);
        }

        void Bulb(Vector3 local, ref bool even)
        {
            Lit(mainFace, "Bulb", mainFace.TransformPoint(local), new Vector3(0.28f, 0.28f, 0.06f), mainFace.rotation, even ? bulbsA : bulbsB);
            even = !even;
        }

        // Light strips on the set, flashing with the applause.
        void Strips()
        {
            Transform parent = transform;
            const float top = 15.5f, front = 0.15f;
            foreach (float s in new[] { 1f, -1f })
            {
                Lit(parent, "Strip", center + new Vector3(s * 60f, top, 0f), new Vector3(0.3f, 0.3f, 106f), Quaternion.identity, stripMaterial);
                Lit(parent, "Strip", center + new Vector3(s * 46.85f, front, 0f), new Vector3(0.2f, 0.3f, 106f), Quaternion.identity, stripMaterial);
                Lit(parent, "Strip", center + new Vector3(s * 61.8f, 30f, 0f), new Vector3(0.3f, 0.4f, 123f), Quaternion.identity, stripMaterial);
                Lit(parent, "Strip", center + new Vector3(0f, 30f, s * 61.8f), new Vector3(123f, 0.4f, 0.3f), Quaternion.identity, stripMaterial);
            }
            Lit(parent, "Strip", center + new Vector3(0f, top, -60f), new Vector3(90f, 0.3f, 0.3f), Quaternion.identity, stripMaterial);
            Lit(parent, "Strip", center + new Vector3(0f, front, -46.85f), new Vector3(90f, 0.3f, 0.2f), Quaternion.identity, stripMaterial);
            Lit(parent, "Strip", center + new Vector3(0f, -0.4f, 31.9f), new Vector3(30f, 0.3f, 0.2f), Quaternion.identity, stripMaterial);
        }

        internal void Host(Transform body)
        {
            hostBody = body;
            hostYaw = body.eulerAngles.y;
        }

        internal void Crowd(Transform block)
        {
            crowdHomes.Add((block, block.position));
        }

        internal void ApplauseWord(Renderer word) => word.sharedMaterial = applauseMaterial;

        internal void TvCamera(Transform camera, float yaw) => cameras.Add((camera, yaw));

        internal void Lamp(Transform pivot, int index)
        {
            lamps.Add(pivot);
            var body = NumberStudio.Prop(pivot, "LampBody", pivot.position, new Vector3(1.4f, 1.8f, 1.3f), 0f, "NumberStudioLamp", new Color(0.12f, 0.12f, 0.14f));
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localPosition = new Vector3(0f, 0f, 0.9f);
            // The beam, 50 m long, its narrow end at the lens. It stays inside the hall: a head on the truss aims at the floor.
            var beam = NumberStudio.Prop(pivot, "LampBeam", pivot.position, new Vector3(10f, 50f, 9.5f), 0f, "NumberStudioBeam", Color.white);
            beam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            beam.transform.localPosition = new Vector3(0f, 0f, 1.7f + 25f);
            ArenaKit.Look(beam).sharedMaterial = beamMaterials[index % beamMaterials.Length];
            if (index % 2 != 0) return;
            var spot = new GameObject("Spot").AddComponent<Light>();
            spot.transform.SetParent(pivot, false);
            spot.type = LightType.Spot;
            spot.spotAngle = 24f;
            spot.innerSpotAngle = 10f;
            spot.range = 90f;
            spot.intensity = 2600f;
            spot.color = BeamColours[index % BeamColours.Length];
            spot.shadows = LightShadows.None;
        }

        internal void Cannon(Vector3 mouth, Vector3 direction, float slowest, float fastest, float spread, float radius, float shortest, float longest)
        {
            if (!FxLibrary.Instance) return;
            var go = new GameObject("Confetti");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(mouth, Quaternion.LookRotation(direction, Vector3.forward));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, FxKind.Blob))
            {
                Destroy(go);
                return;
            }
            go.GetComponent<ParticleSystemRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 10f;
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
            main.startSpeed = new ParticleSystem.MinMaxCurve(slowest, fastest);
            main.gravityModifier = 0.2f;
            // Flakes of paper, each its own colour.
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.05f, 0.07f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var paper = new Gradient { mode = GradientMode.Fixed };
            paper.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.2f, 0.25f), 0.2f), new GradientColorKey(new Color(1f, 0.82f, 0.2f), 0.4f),
                new GradientColorKey(new Color(0.2f, 0.75f, 1f), 0.6f), new GradientColorKey(new Color(1f, 0.25f, 0.75f), 0.8f),
                new GradientColorKey(Color.white, 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(paper) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spread;
            shape.radius = radius;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
            spin.y = new ParticleSystem.MinMaxCurve(-3f, 3f);
            spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            // Paper stops in the air and flutters down.
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 3.5f;
            drag.dampen = 0.05f;
            ps.Play();
            cannons.Add(ps);
        }

        // ---------------- The show ----------------

        void LateUpdate()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == mode && gm.State != GameState.Lobby && net.CellCount == cellCount;
            int phase = mine ? net.Phase : NumberFloorMode.Idle;
            float remaining = mine ? net.PhaseRemaining : 0f;
            int pick = mine ? Mathf.Clamp(net.Pick, 1, 4) : 1;

            if (phase != lastPhase)
            {
                phaseLength = Mathf.Max(0.01f, remaining);
                // A first pop as the cells start to go, the whole lot when they are gone.
                if (phase == NumberFloorMode.Vanish) Burst(14);
                if (lastPhase == NumberFloorMode.Vanish && phase == NumberFloorMode.Shuffle)
                {
                    Burst(46);
                    applauseUntil = Time.time + 2.8f;
                }
                lastPhase = phase;
            }

            float t = Time.time;
            bool applause = t < applauseUntil;
            Numbers(phase, pick, remaining, t);
            Chase(phase, pick, applause, t);
            People(applause, t);
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                if (!lamp) continue;
                float a = t * (0.32f + 0.05f * i) + i * 1.9f, b = t * (0.41f - 0.03f * i) + i * 0.7f;
                Vector3 aim = center + new Vector3(Mathf.Sin(a) * 21f, 0f, Mathf.Cos(b) * 21f);
                lamp.rotation = Quaternion.LookRotation(aim - lamp.position);
            }
        }

        void Numbers(int phase, int pick, float remaining, float t)
        {
            int number;
            bool lit = true;
            switch (phase)
            {
                case NumberFloorMode.Shuffle: number = 1 + Mathf.FloorToInt(t * 8.3f) % 4; break;
                case NumberFloorMode.Reveal: number = pick; break;
                case NumberFloorMode.Vanish: number = pick; lit = Mathf.Repeat(t * 6f, 1f) < 0.6f; break;
                default: number = 0; break;
            }
            int big = !lit ? 0 : number > 0 ? DigitMasks[number] : QuestionMark;
            if (big != bigMask)
            {
                bigMask = big;
                foreach (var segments in bigDigits) ShowMask(segments, big);
            }
            ArenaKit.SetGlow(digitMaterial, NumberColours[Mathf.Clamp(number, 0, 4)], 2.2f);

            int seconds = phase == NumberFloorMode.Idle ? -1 : Mathf.Clamp(Mathf.CeilToInt(remaining), 0, 9);
            int small = seconds < 0 ? 0 : DigitMasks[seconds];
            if (small != smallMask)
            {
                smallMask = small;
                foreach (var segments in smallDigits) ShowMask(segments, small);
            }
            float left = phase == NumberFloorMode.Idle ? 1f : Mathf.Clamp01(remaining / phaseLength);
            foreach (var bar in bars)
            {
                if (!bar) continue;
                // Shrinking to the left, its left end staying put.
                var scale = bar.localScale;
                scale.x = 13.6f * Mathf.Max(0.001f, left);
                bar.localScale = scale;
                var local = bar.localPosition;
                local.x = -6.8f * (1f - left);
                bar.localPosition = local;
            }
            ArenaKit.SetGlow(barMaterial, phase == NumberFloorMode.Vanish ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.8f, 0.2f), 2f);
        }

        static void ShowMask(GameObject[] segments, int mask)
        {
            for (int i = 0; i < segments.Length; i++)
            {
                bool on = (mask & (1 << i)) != 0;
                if (segments[i] && segments[i].activeSelf != on) segments[i].SetActive(on);
            }
        }

        void Chase(int phase, int pick, bool applause, float t)
        {
            // Bulbs chase; quicker as the moment comes, and in the applause.
            float rate = applause || phase == NumberFloorMode.Vanish ? 9f : phase == NumberFloorMode.Reveal ? 4f : 1.6f;
            bool odd = Mathf.Repeat(t * rate, 1f) < 0.5f;
            var bulb = new Color(1f, 0.9f, 0.6f);
            ArenaKit.SetGlow(bulbsA, bulb, odd ? 2.4f : 0.35f);
            ArenaKit.SetGlow(bulbsB, bulb, odd ? 0.35f : 2.4f);

            // The word: dark, then flashing hot as the crowd goes wild.
            float flash = applause ? (Mathf.Repeat(t * 5f, 1f) < 0.55f ? 3f : 0.5f) : 0.35f;
            ArenaKit.SetGlow(applauseMaterial, new Color(1f, 0.17f, 0.6f), flash);

            // The strips take the colour of the number showing; they flash with the applause.
            Color strip = phase is NumberFloorMode.Reveal or NumberFloorMode.Vanish ? NumberColours[pick] : new Color(0.2f, 0.5f, 1f);
            float level = applause ? 1.2f + 1.6f * Mathf.Abs(Mathf.Sin(t * 11f)) : 1.5f + 0.25f * Mathf.Sin(t * 1.3f);
            ArenaKit.SetGlow(stripMaterial, strip, level);
        }

        void People(bool applause, float t)
        {
            // The studio audience: in applause all on their feet, each hopping at their own time; otherwise mostly
            // sitting still, a few shifting now and then.
            for (int i = 0; i < crowdHomes.Count; i++)
            {
                var (block, home) = crowdHomes[i];
                if (!block) continue;
                float seed = CarParty.Fx.IdleMotion.Seed(i);
                float lift = applause ? 0.42f * CarParty.Fx.IdleMotion.Hops(t, seed, 4.5f, 0.9f)
                    : CarParty.Fx.IdleMotion.Moves(seed, 0.4f) ? 0.09f * CarParty.Fx.IdleMotion.Hops(t, seed, 1.2f, 0.35f) : 0f;
                block.position = home + Vector3.up * lift;
            }
            if (hostBody) hostBody.rotation = Quaternion.Euler(0f, hostYaw + 18f * Mathf.Sin(t * 0.8f), 0f);
            foreach (var (camera, yaw) in cameras)
                if (camera) camera.rotation = Quaternion.Euler(0f, yaw + 14f * Mathf.Sin(t * 0.23f + yaw), 0f);
        }

        void Burst(int perCannon)
        {
            foreach (var ps in cannons)
                if (ps) ps.Emit(perCannon);
        }
    }
}
