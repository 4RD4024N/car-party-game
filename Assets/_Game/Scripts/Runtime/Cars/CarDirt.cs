using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Road grime on the paint (_Dirt): slow on tarmac, fast on loose ground and when sliding; kept for the match, visual only</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(CarView.AfterCameras)]
    public class CarDirt : MonoBehaviour
    {
        // per metre, 1 = as dirty as it gets: ~22 km of clean road, 1.8 km of dirt track
        const float CleanPerMetre = 1f / 22000f;
        const float LoosePerMetre = 1f / 1800f;
        // even the dirtiest car keeps most of its colour
        const float MostShown = 0.75f;
        // a sliding tyre throws up more (times the rate at full slide)
        const float SlideBoost = 2.5f;
        // a bigger jump in one frame is a respawn or teleport, not driving
        const float TeleportDistance = 6f;

        static readonly int DirtId = Shader.PropertyToID("_Dirt"), DirtColorId = Shader.PropertyToID("_DirtColor"),
            DirtFrameId = Shader.PropertyToID("_DirtFrame"), ScrubId = Shader.PropertyToID("_Scrub");
        static readonly int BrakeDustId = Shader.PropertyToID("_BrakeDust"), HeatId = Shader.PropertyToID("_Heat");
        // a sliding tyre's tread is rubbed clean within a third of a second and dulls again over a few
        const float ScrubRise = 3f, ScrubFade = 0.35f;
        // slowing harder than this (m/s2) is the brakes, less is drag and lifting off
        const float CoastDecel = 2.5f, HardestDecel = 12f;
        // heat per (m/s2 over coasting) times m/s: one stop from 140 km/h brings a front disc to a glow; the rears do less of the work
        const float HeatPerBraking = 1f / 600f, RearShare = 0.6f;
        // cools on its own, faster in the wind of driving
        const float CoolPerSecond = 0.07f, CoolPerSpeed = 0.004f;
        // a rim is dark after some forty-five hard stops
        const float DustPerHeat = 1f / 45f;
        static readonly Color RoadGrime = new(0.34f, 0.28f, 0.21f);

        CarController car;
        CarVisuals visuals;
        Material bound;
        int boundBody = -1;
        readonly float[] scrub = new float[4], heat = new float[4], brakeDust = new float[4];
        readonly List<Renderer>[] wheelRenderers = { new(), new(), new(), new() };
        static readonly List<Material> Scratch = new();
        float lastSpeed;
        Vector3 lastPosition;
        float ground;
        float amount;
        Color mud = RoadGrime;
        CarView view;
        // driven since the grime was last worked out, and whether a jump lay between
        float path;
        bool jumped;
        GameManager subscribed;

        public float Amount => amount;

        Matrix4x4 Frame => Matrix4x4.Translate(new Vector3(0f, -ground, 0f)) * car.UnleanedBodyFrame();

        /// <summary>A piece coming off keeps the grime and crash marks it wears now: it shares the car's materials, whose
        /// frame drives on with the car.</summary>
        public void LeaveOn(GameObject piece)
        {
            if (!car || !visuals || !bound) return;
            var frame = Frame;
            foreach (var renderer in piece.GetComponentsInChildren<Renderer>(true))
            {
                renderer.GetSharedMaterials(Scratch);
                if (Scratch.Exists(m => m && (m == visuals.PaintMaterial || visuals.GrimedMaterials.Contains(m))))
                    renderer.gameObject.AddComponent<LeftGrime>().Hold(renderer, frame);
            }
            Scratch.Clear();
        }

        public void Clean()
        {
            amount = 0f;
            System.Array.Clear(brakeDust, 0, brakeDust.Length);
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
        }

        void OnEnable() => lastPosition = transform.position;

        void OnDisable()
        {
            if (subscribed) subscribed.StateChanged -= OnStateChanged;
            subscribed = null;
        }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Lobby) Clean();
        }

        void LateUpdate()
        {
            if (subscribed != GameManager.Instance)
            {
                if (subscribed) subscribed.StateChanged -= OnStateChanged;
                subscribed = GameManager.Instance;
                if (subscribed) subscribed.StateChanged += OnStateChanged;
            }
            var paint = visuals ? visuals.PaintMaterial : null;
            Vector3 position = transform.position;
            float moved = Vector3.Distance(position, lastPosition);
            lastPosition = position;
            if (moved < TeleportDistance) path += moved;
            else jumped = true;
            if (!paint || !car) return;
            bool fresh = false;
            if (paint != bound || visuals.BodyVersion != boundBody)
            {
                bound = paint;
                boundBody = visuals.BodyVersion;
                ground = MeasureGround();
                fresh = true;
                System.Array.Clear(scrub, 0, scrub.Length);
                System.Array.Clear(heat, 0, heat.Length);
                for (int i = 0; i < wheelRenderers.Length; i++)
                {
                    wheelRenderers[i].Clear();
                    if (i < car.Wheels.Count && car.Wheels[i].visual) car.Wheels[i].visual.GetComponentsInChildren(true, wheelRenderers[i]);
                }
            }

            // where the grime and the crash marks lie on the body: every frame it is seen, or they would slide about on a moving car
            // (the marks are drawn in this frame too, so it is set on a clean car as well)
            if (CarView.Seen(car))
            {
                var frame = Frame;
                paint.SetMatrix(DirtFrameId, frame);
                foreach (var grimed in visuals.GrimedMaterials)
                    if (grimed) grimed.SetMatrix(DirtFrameId, frame);
            }

            if (!view.Due(car, out float dt) && !fresh) return;
            moved = path;
            bool steady = !jumped;
            path = 0f;
            jumped = false;

            if (car.IsInWorld && moved > 0.0005f)
            {
                float loose = 0f, slide = 0f;
                Color under = Color.black;
                int touching = 0;
                foreach (var wheel in car.Wheels)
                {
                    if (!wheel.grounded || !wheel.surface) continue;
                    var surface = wheel.surface;
                    loose += Mathf.Clamp01(surface.drivingDust * 0.5f + surface.debrisAmount * 0.4f);
                    slide += Mathf.Clamp01(wheel.slide);
                    under += surface.debrisColorA;
                    touching++;
                }
                if (touching > 0)
                {
                    loose /= touching;
                    slide /= touching;
                    float rate = Mathf.Lerp(CleanPerMetre, LoosePerMetre, loose) * (1f + slide * SlideBoost);
                    amount = Mathf.Min(1f, amount + moved * rate);
                    // takes the colour of the loose ground, a little at a time
                    var target = Color.Lerp(RoadGrime, under / touching, loose);
                    mud = Color.Lerp(mud, target, Mathf.Clamp01(moved * rate * 4f));
                }
            }

            paint.SetFloat(DirtId, amount * MostShown);
            if (amount > 0f) paint.SetColor(DirtColorId, mud);
            foreach (var grimed in visuals.GrimedMaterials)
            {
                if (!grimed) continue;
                grimed.SetFloat(DirtId, amount * MostShown);
                grimed.SetColor(DirtColorId, mud);
            }

            // braking read off the car's own slowing, so every machine sees the same discs without knowing anyone's pedal
            float speed = car.IsInWorld ? car.Velocity.magnitude : 0f;
            float slowing = dt > 1e-5f && steady ? Mathf.Clamp((lastSpeed - speed) / dt, 0f, HardestDecel) : 0f;
            lastSpeed = speed;
            float braking = Mathf.Max(0f, slowing - CoastDecel) * speed * HeatPerBraking;

            var wheels = car.Wheels;
            for (int i = 0; i < scrub.Length && i < wheels.Count; i++)
            {
                bool down = car.IsInWorld && wheels[i].grounded;
                float sliding = down ? Mathf.Clamp01(wheels[i].slide) : 0f;
                scrub[i] = Mathf.MoveTowards(scrub[i], sliding, (sliding > scrub[i] ? ScrubRise : ScrubFade) * dt);
                float put = down ? braking * (wheels[i].steers ? 1f : RearShare) * dt : 0f;
                heat[i] = Mathf.Clamp01(heat[i] + put - (CoolPerSecond + CoolPerSpeed * speed) * heat[i] * dt);
                brakeDust[i] = Mathf.Min(1f, brakeDust[i] + put * DustPerHeat);

                // whatever sits on the wheel now: a repainted rim is a fresh copy
                foreach (var renderer in wheelRenderers[i])
                {
                    if (!renderer) continue;
                    renderer.GetSharedMaterials(Scratch);
                    foreach (var part in Scratch)
                    {
                        if (!CarVisuals.IsWheelPart(part)) continue;
                        part.SetFloat(DirtId, amount * MostShown);
                        part.SetColor(DirtColorId, mud);
                        part.SetFloat(ScrubId, scrub[i]);
                        part.SetFloat(HeatId, heat[i]);
                        part.SetFloat(BrakeDustId, brakeDust[i] * MostShown);
                    }
                }
            }
            Scratch.Clear();
        }

        // bottom of the tyres in car space, car standing: where the grime is measured up from
        float MeasureGround()
        {
            float lowest = float.PositiveInfinity;
            foreach (var wheel in car.Wheels)
            {
                if (!wheel.visual) continue;
                float radius = wheel.visualRadius > 0.05f ? wheel.visualRadius : 0.33f;
                lowest = Mathf.Min(lowest, wheel.visualRestPosition.y - radius);
            }
            return float.IsFinite(lowest) ? lowest : 0f;
        }
    }

    /// <summary>Holds a fallen piece's grime where it was on the car, however the piece tumbles.</summary>
    public sealed class LeftGrime : MonoBehaviour
    {
        static readonly int DirtFrameId = Shader.PropertyToID("_DirtFrame");
        static MaterialPropertyBlock block;

        Renderer shown;
        Matrix4x4 pieceToCar, last;

        public void Hold(Renderer renderer, Matrix4x4 worldToCar)
        {
            shown = renderer;
            pieceToCar = worldToCar * transform.localToWorldMatrix;
            Write();
        }

        void LateUpdate()
        {
            if (shown && transform.worldToLocalMatrix != last) Write();
        }

        void Write()
        {
            last = transform.worldToLocalMatrix;
            block ??= new MaterialPropertyBlock();
            shown.GetPropertyBlock(block); // a tint may be set there already
            block.SetMatrix(DirtFrameId, pieceToCar * last);
            shown.SetPropertyBlock(block);
        }
    }
}
