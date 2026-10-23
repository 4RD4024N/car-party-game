using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// One live hazard in an arena, picked by the host and replicated (<see cref="PartyModeNet.Hazard"/>): what it is,
    /// when it strikes on the server's clock (a warning before that), how long it lasts, where. Every machine plays it
    /// from these alone, in step on the server clock (<see cref="ArenaHazardView"/>).
    /// <list type="bullet">
    /// <item><see cref="Gust"/>: wind over the arena round <see cref="A"/> (<see cref="Size"/> its reach), pushing every
    /// car along <see cref="B"/> (the push, m/s²).</item>
    /// <item><see cref="Boulder"/>: a ball <see cref="Size"/> across drops in at <see cref="A"/> and rolls to
    /// <see cref="B"/>, shoving whatever is in its way.</item>
    /// <item><see cref="Drop"/>: a container (turned <see cref="Yaw"/>) falls on <see cref="B"/> from high up, a ring
    /// <see cref="Size"/> wide marked where; landed, it stays as an obstacle until the next one.</item>
    /// </list>
    /// </summary>
    public struct ArenaHazard : IEquatable<ArenaHazard>, INetworkSerializeByMemcpy
    {
        public const byte None = 0, Gust = 1, Boulder = 2, Drop = 3;

        public byte Kind;
        public ushort Id;
        public double StartsAt;
        public float Warn, Duration;
        public Vector3 A, B;
        public float Size, Yaw;

        public bool Equals(ArenaHazard o) => Kind == o.Kind && Id == o.Id && StartsAt.Equals(o.StartsAt) && Warn.Equals(o.Warn)
                                             && Duration.Equals(o.Duration) && A == o.A && B == o.B && Size.Equals(o.Size) && Yaw.Equals(o.Yaw);
        public override bool Equals(object obj) => obj is ArenaHazard other && Equals(other);
        public override int GetHashCode() => (Kind << 16) ^ Id;
    }

    /// <summary>
    /// Every machine: plays the arena's live hazard (<see cref="ArenaHazard"/>) - its warning, then the thing itself -
    /// from the server clock, so all see it at once; and pushes the cars simulated here (each machine its own: the
    /// owner simulates a car), so the wind and the boulder are felt where they count. The landing of a dropped container
    /// is dealt by the host (the mode) as a blast. Sits next to <see cref="PartyModeNet"/>, which adds it.
    /// </summary>
    public class ArenaHazardView : MonoBehaviour
    {
        static readonly Color WarnRed = new(1f, 0.15f, 0.08f);
        static readonly Color Rock = new(0.4f, 0.36f, 0.32f);
        static readonly Color ContainerRed = new(0.62f, 0.18f, 0.14f);
        const float DropHeight = 26f;

        PartyModeNet net;
        ushort shownId;
        byte shownKind;
        bool warned, struck;

        // What is on show now.
        GameObject marker, thing, landed;
        Rigidbody thingBody;
        Material markerMaterial;
        ParticleSystem wind;
        float windOwed;

        void Awake() => net = GetComponent<PartyModeNet>();

        // ================= Showing it (every machine) =================

        void Update()
        {
            var hazard = Current(out double now);
            if (hazard.Kind == ArenaHazard.None)
            {
                Clear(alsoLanded: true);
                return;
            }
            if (hazard.Id != shownId || hazard.Kind != shownKind) Begin(hazard);
            float t = (float)(now - hazard.StartsAt);
            switch (hazard.Kind)
            {
                case ArenaHazard.Gust: ShowGust(hazard, t); break;
                case ArenaHazard.Boulder: ShowBoulder(hazard, t); break;
                case ArenaHazard.Drop: ShowDrop(hazard, t); break;
            }
        }

        // The hazard now, if a round is being played (a hazard left over from the last round is not).
        ArenaHazard Current(out double now)
        {
            now = net ? net.ServerNow : 0;
            var gm = GameManager.Instance;
            bool round = net && net.IsSpawned && gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            return round ? net.Hazard : default;
        }

        void Begin(ArenaHazard hazard)
        {
            // A new drop takes the old container away (the crane has picked it up again); anything else leaves it.
            Clear(alsoLanded: hazard.Kind == ArenaHazard.Drop);
            shownId = hazard.Id;
            shownKind = hazard.Kind;
            warned = struck = false;
            switch (hazard.Kind)
            {
                case ArenaHazard.Gust:
                    wind = WindSystem();
                    break;
                case ArenaHazard.Boulder:
                    marker = PathMarker(hazard.A, hazard.B, hazard.Size * 0.8f);
                    thing = Body(PrimitiveType.Sphere, "Boulder", Vector3.one * hazard.Size, Rock, out thingBody);
                    ArenaKit.Dress(thing, "HazardBoulder");
                    thing.transform.position = hazard.A + Vector3.up * (hazard.Size * 0.5f + DropHeight);
                    break;
                case ArenaHazard.Drop:
                    marker = RingMarker(hazard.B, hazard.Size);
                    thing = Body(PrimitiveType.Cube, "DroppedContainer", new Vector3(2.45f, 2.6f, 12.2f), ContainerRed, out thingBody);
                    ArenaKit.Dress(thing, BombMode.ContainerKeys[0]);
                    thing.transform.SetPositionAndRotation(hazard.B + Vector3.up * (1.3f + DropHeight), Quaternion.Euler(0f, hazard.Yaw, 0f));
                    break;
            }
        }

        // ---------- Wind ----------

        void ShowGust(ArenaHazard hazard, float t)
        {
            Vector3 push = hazard.B;
            Vector3 dir = new Vector3(push.x, 0f, push.z).normalized;
            if (!warned && t >= -hazard.Warn)
            {
                warned = true;
                SoundBank.PlayAt(SoundBank.Gust, hazard.A, 0.9f);
            }
            if (t > hazard.Duration)
            {
                if (wind) wind.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            // Thin at first (it is coming), thick while it blows.
            float rate = t < 0f ? 25f : 140f;
            windOwed += rate * Time.deltaTime;
            var emit = new ParticleSystem.EmitParams();
            while (wind && windOwed >= 1f)
            {
                windOwed -= 1f;
                Vector2 spot = UnityEngine.Random.insideUnitCircle * hazard.Size;
                // From the upwind side across.
                emit.position = hazard.A - dir * hazard.Size * 0.9f + new Vector3(spot.x, 0f, spot.y) * 0.8f
                                + Vector3.up * UnityEngine.Random.Range(0.3f, 3.5f);
                emit.velocity = dir * UnityEngine.Random.Range(22f, 32f);
                emit.startLifetime = hazard.Size * 1.8f / 27f;
                emit.startSize = UnityEngine.Random.Range(0.08f, 0.16f);
                emit.startColor = new Color(1f, 1f, 1f, t < 0f ? 0.18f : 0.32f);
                wind.Emit(emit, 1);
            }
        }

        // ---------- The boulder ----------

        void ShowBoulder(ArenaHazard hazard, float t)
        {
            if (!thing) return;
            float radius = hazard.Size * 0.5f;
            if (!warned && t >= -hazard.Warn)
            {
                warned = true;
                SoundBank.PlayAt(SoundBank.Alarm, hazard.A, 0.8f);
            }
            Pulse(t);
            // The last moment of the warning: it drops in at its start.
            if (t < 0f)
            {
                float fall = Mathf.Clamp01(1f + t / 0.7f);
                Move(hazard.A + Vector3.up * (radius + DropHeight * (1f - fall * fall)), Quaternion.identity);
                return;
            }
            if (!struck)
            {
                struck = true;
                SoundBank.PlayAt(SoundBank.Bump, hazard.A, 1f);
                if (marker) Destroy(marker);
            }
            Vector3 path = hazard.B - hazard.A;
            float along = Mathf.Clamp01(t / Mathf.Max(0.1f, hazard.Duration));
            // Rolled: turned by the distance over its radius, about the axis across its path.
            Vector3 axis = Vector3.Cross(Vector3.up, path.normalized);
            var roll = Quaternion.AngleAxis(path.magnitude * along / radius * Mathf.Rad2Deg, axis);
            // Off the far edge at the end: it drops away.
            float over = Mathf.Max(0f, t - hazard.Duration);
            Move(Vector3.Lerp(hazard.A, hazard.B, along) + Vector3.up * (radius - 4.9f * over * over), roll);
            if (over > 1.5f)
            {
                Destroy(thing);
                thing = null;
            }
        }

        // ---------- The dropped container ----------

        void ShowDrop(ArenaHazard hazard, float t)
        {
            if (!warned && t >= -hazard.Warn)
            {
                warned = true;
                SoundBank.PlayAt(SoundBank.Alarm, hazard.B, 0.9f);
            }
            if (!thing) return;
            var turn = Quaternion.Euler(0f, hazard.Yaw, 0f);
            if (t < 0f)
            {
                Pulse(t);
                // Hanging high over the ring, swaying a little on its cable.
                float sway = Mathf.Sin(Time.time * 1.7f) * 0.4f;
                Move(hazard.B + Vector3.up * (1.3f + DropHeight) + turn * Vector3.right * sway, turn);
                return;
            }
            // Falling, gathering speed, down on the ground at the end of it.
            float fall = Mathf.Clamp01(t / Mathf.Max(0.1f, hazard.Duration));
            Move(hazard.B + Vector3.up * (1.3f + DropHeight * (1f - fall * fall)), turn);
            if (fall >= 1f && !struck)
            {
                struck = true;
                PartyFx.Explosion(hazard.B + Vector3.up * 0.5f, 4f);
                SoundBank.PlayAt(SoundBank.Crunch, hazard.B, 1f);
                SoundBank.PlayAt(SoundBank.Bump, hazard.B, 1f);
                if (marker) Destroy(marker);
                // It stays where it landed: an obstacle, fixed now.
                landed = thing;
                if (thingBody) Destroy(thingBody);
                thing = null;
                thingBody = null;
            }
        }

        // ================= Felt (cars simulated here) =================

        void FixedUpdate()
        {
            if (thingBody && hasGoal)
            {
                thingBody.MovePosition(goalPosition);
                thingBody.MoveRotation(goalRotation);
            }
            var hazard = Current(out double now);
            if (hazard.Kind != ArenaHazard.Gust) return;
            float t = (float)(now - hazard.StartsAt);
            if (t < 0f || t > hazard.Duration) return;
            // Rises and falls off at the ends of the gust instead of switching on and off.
            float strength = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((hazard.Duration - t) / 0.6f);
            Vector3 push = new Vector3(hazard.B.x, 0f, hazard.B.z) * strength;
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                Vector3 off = car.transform.position - hazard.A;
                off.y = 0f;
                if (off.sqrMagnitude > hazard.Size * hazard.Size) continue;
                car.Body.AddForce(push, ForceMode.Acceleration);
            }
        }

        // ================= Pieces =================

        // Where the moving thing is to be: a body is moved there in the physics step (so it shoves what it meets).
        Vector3 goalPosition;
        Quaternion goalRotation = Quaternion.identity;
        bool hasGoal;

        void Move(Vector3 position, Quaternion rotation)
        {
            if (!thing) return;
            goalPosition = position;
            goalRotation = rotation;
            hasGoal = true;
            if (!thingBody) thing.transform.SetPositionAndRotation(position, rotation);
        }

        // The warning marker breathes, quicker as the moment comes.
        void Pulse(float t)
        {
            if (!markerMaterial) return;
            float rate = Mathf.Lerp(1.5f, 6f, Mathf.Clamp01(1f + t / 3f));
            float a = 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * rate * Mathf.PI * 2f));
            ArenaKit.SetColor(markerMaterial, new Color(WarnRed.r, WarnRed.g, WarnRed.b, a));
        }

        // A solid moved by hand (kinematic: it shoves cars, nothing shoves it).
        GameObject Body(PrimitiveType type, string name, Vector3 size, Color color, out Rigidbody body)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(color);
            body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return go;
        }

        // A red ring on the ground where something will land.
        GameObject RingMarker(Vector3 at, float radius)
        {
            var root = new GameObject("HazardRing");
            markerMaterial = ArenaKit.Fade(WarnRed);
            var disc = ArenaKit.Cylinder(root.transform, "Disc", at + Vector3.up * 0.04f, radius * 2f, 0.02f, WarnRed);
            disc.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            for (int k = 0; k < 20; k++)
            {
                float a = k * 18f;
                var turn = Quaternion.Euler(0f, a, 0f);
                var dash = ArenaKit.Box(root.transform, "RingDash", at + turn * Vector3.forward * radius + Vector3.up * 0.06f,
                    new Vector3(1.6f, 0.03f, 0.35f), WarnRed, turn, collider: false);
                dash.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            }
            return root;
        }

        // A red band along the ground where something will roll.
        GameObject PathMarker(Vector3 from, Vector3 to, float width)
        {
            markerMaterial = ArenaKit.Fade(WarnRed);
            Vector3 path = to - from;
            var band = ArenaKit.Box(null, "HazardPath", (from + to) * 0.5f + Vector3.up * 0.05f, new Vector3(width, 0.02f, path.magnitude),
                WarnRed, Quaternion.LookRotation(new Vector3(path.x, 0f, path.z)), collider: false);
            band.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            return band;
        }

        static ParticleSystem WindSystem()
        {
            var go = new GameObject("GustStreaks");
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = 600;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 2f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = ArenaKit.Fade(Color.white);
            system.Play();
            return system;
        }

        void Clear(bool alsoLanded)
        {
            if (marker) Destroy(marker);
            if (thing) Destroy(thing);
            if (wind) Destroy(wind.gameObject, 2f);
            if (alsoLanded && landed) Destroy(landed);
            marker = thing = null;
            thingBody = null;
            hasGoal = false;
            wind = null;
            markerMaterial = null;
            if (alsoLanded) landed = null;
            shownId = 0;
            shownKind = ArenaHazard.None;
        }

        void OnDestroy() => Clear(alsoLanded: true);
    }

    /// <summary>
    /// Host: a mode's timetable of hazards - the next one some seconds after the last is over - and the helpers to
    /// start one on <see cref="PartyModeNet"/>. Each mode keeps its own and says what to send.
    /// </summary>
    public sealed class HazardClock
    {
        readonly Vector2 gap;
        double nextAt = double.MaxValue; // none until a round starts it (Reset)
        ushort id;

        /// <param name="gap">Seconds from the end of one to the next (random in this range).</param>
        public HazardClock(Vector2 gap) => this.gap = gap;

        /// <summary>Host, at the start of a round: nothing on, the first one <paramref name="first"/> seconds on.</summary>
        public void Reset(float first)
        {
            var net = PartyModeNet.Instance;
            nextAt = (net ? net.ServerNow : 0) + first;
            if (net) net.SetHazard(default);
        }

        /// <summary>Host: time for the next one (then call <see cref="Start"/>).</summary>
        public bool Due
        {
            get
            {
                var net = PartyModeNet.Instance;
                return net && net.IsSpawned && net.ServerNow >= nextAt;
            }
        }

        /// <summary>Host: start this hazard (its warning now, then itself) and book the next one after it.</summary>
        public ArenaHazard Start(ArenaHazard hazard)
        {
            var net = PartyModeNet.Instance;
            if (!net) return hazard;
            hazard.Id = ++id == 0 ? ++id : id;
            hazard.StartsAt = net.ServerNow + hazard.Warn;
            net.SetHazard(hazard);
            nextAt = hazard.StartsAt + hazard.Duration + UnityEngine.Random.Range(gap.x, gap.y);
            return hazard;
        }

        /// <summary>Host, at the end of a round: none on any more.</summary>
        public static void Stop()
        {
            var net = PartyModeNet.Instance;
            if (net) net.SetHazard(default);
        }
    }
}
