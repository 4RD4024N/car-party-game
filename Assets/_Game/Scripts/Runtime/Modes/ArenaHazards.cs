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
    /// <item><see cref="Riser"/>: a round patch of the floor <see cref="Size"/> across at <see cref="A"/> heaves up
    /// <see cref="B"/>.y metres over the warning (a ring marks it), stands, and sinks back by the end of
    /// <see cref="Duration"/>; cars on it are lifted and slide off its slope.</item>
    /// <item><see cref="Bar"/>: a beam <see cref="Size"/> long, <see cref="B"/>.y tall, comes up out of the floor at
    /// <see cref="A"/> along <see cref="Yaw"/> over the warning, turns about its middle for <see cref="Duration"/>
    /// (shoving what it meets) and sinks away at the end of it.</item>
    /// </list>
    /// </summary>
    public struct ArenaHazard : IEquatable<ArenaHazard>, INetworkSerializeByMemcpy
    {
        public const byte None = 0, Gust = 1, Boulder = 2, Drop = 3, Riser = 4, Bar = 5;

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
        static readonly Color Concrete = new(0.55f, 0.52f, 0.48f);
        static readonly Color BarYellow = new(0.85f, 0.62f, 0.1f);
        const float DropHeight = 26f;

        /// <summary>Seconds the bar takes for one full turn about its middle.</summary>
        public const float BarTurnSeconds = 9f;
        /// <summary>Seconds at the end of a bar's duration over which it sinks back into the floor.</summary>
        public const float BarSink = 1f;
        /// <summary>Seconds at the end of a riser's duration over which it sinks back into the floor.</summary>
        public const float RiserSink = 1.5f;
        const float BarThickness = 0.8f;  // m across the beam
        const float Buried = 0.05f;       // m below the floor the top of a sunk riser or bar sits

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
                case ArenaHazard.Riser: ShowRiser(hazard, t); break;
                case ArenaHazard.Bar: ShowBar(hazard, t); break;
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
                case ArenaHazard.Riser:
                    // A flattened ball, its upper half the dome that comes up through the floor: a real slope to slide off.
                    marker = RingMarker(hazard.A, hazard.Size * 0.5f);
                    thing = Body(PrimitiveType.Sphere, "Riser", new Vector3(hazard.Size, hazard.B.y * 2f, hazard.Size), Concrete, out thingBody);
                    ConvexCollider(thing);
                    ArenaKit.Dress(thing, "HazardRiser");
                    thing.transform.position = hazard.A + Vector3.down * (hazard.B.y + Buried);
                    break;
                case ArenaHazard.Bar:
                {
                    var turn = Quaternion.Euler(0f, hazard.Yaw, 0f);
                    Vector3 arm = turn * Vector3.forward * (hazard.Size * 0.5f);
                    marker = PathMarker(hazard.A - arm, hazard.A + arm, BarThickness + 0.8f);
                    thing = Body(PrimitiveType.Cube, "Bar", new Vector3(BarThickness, hazard.B.y, hazard.Size), BarYellow, out thingBody);
                    ArenaKit.Dress(thing, "HazardBar");
                    thing.transform.SetPositionAndRotation(hazard.A + Vector3.down * (hazard.B.y * 0.5f + Buried), turn);
                    break;
                }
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
                // Put down exactly: with its body the last move waits for the next physics step, which never comes
                // once the body is gone - it would stay where the step before left it, a little in the air.
                thing.transform.SetPositionAndRotation(hazard.B + Vector3.up * 1.3f, turn);
                hasGoal = false;
                if (thingBody) Destroy(thingBody);
                thing = null;
                thingBody = null;
            }
        }

        // ---------- The riser ----------

        void ShowRiser(ArenaHazard hazard, float t)
        {
            if (!thing) return;
            if (!warned && t >= -hazard.Warn)
            {
                warned = true;
                SoundBank.PlayAt(SoundBank.Alarm, hazard.A, 0.8f);
            }
            if (t < 0f) Pulse(t);
            else if (!struck)
            {
                // Up: a thud as it comes to rest.
                struck = true;
                SoundBank.PlayAt(SoundBank.Bump, hazard.A, 0.7f);
                if (marker) Destroy(marker);
            }
            // The ball's middle at the floor when fully up (its top B.y above it), buried out of sight when down.
            float up = Raised(hazard, t, RiserSink);
            Move(hazard.A + Vector3.up * Mathf.Lerp(-(hazard.B.y + Buried), 0f, up), Quaternion.identity);
            if (t > hazard.Duration + 0.5f)
            {
                Destroy(thing);
                thing = null;
            }
        }

        // ---------- The bar ----------

        void ShowBar(ArenaHazard hazard, float t)
        {
            if (!thing) return;
            if (!warned && t >= -hazard.Warn)
            {
                warned = true;
                SoundBank.PlayAt(SoundBank.Alarm, hazard.A, 0.8f);
            }
            if (t < 0f) Pulse(t);
            else if (!struck)
            {
                struck = true;
                SoundBank.PlayAt(SoundBank.Clank, hazard.A, 0.9f);
                if (marker) Destroy(marker);
            }
            // Its middle half its height over the floor when up, its top just under the floor when down; turning
            // from the moment it is up.
            float up = Raised(hazard, t, BarSink);
            float y = Mathf.Lerp(-(hazard.B.y * 0.5f + Buried), hazard.B.y * 0.5f, up);
            Move(hazard.A + Vector3.up * y, Quaternion.Euler(0f, BarYaw(hazard, t), 0f));
            if (t > hazard.Duration + 0.5f)
            {
                Destroy(thing);
                thing = null;
            }
        }

        /// <summary>
        /// The bar's heading <paramref name="t"/> seconds after it struck (its <see cref="ArenaHazard.Yaw"/> until then):
        /// a full turn clockwise from above every <see cref="BarTurnSeconds"/>, until it sinks. The bots read it too.
        /// </summary>
        public static float BarYaw(ArenaHazard hazard, float t) =>
            hazard.Yaw + 360f * Mathf.Clamp(t, 0f, hazard.Duration) / BarTurnSeconds;

        // How far up a thing that rises over its warning and sinks over the last seconds of its duration is: 0 buried
        // .. 1 all the way up, eased at both ends.
        static float Raised(ArenaHazard hazard, float t, float sink)
        {
            float x = t < 0f ? 1f + t / Mathf.Max(0.1f, hazard.Warn) : (hazard.Duration - t) / Mathf.Max(0.1f, sink);
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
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

        // The primitive's own collider swapped for its mesh's convex hull, so a flattened ball collides as the dome it
        // looks (a sphere collider would stay round whatever the scale).
        static void ConvexCollider(GameObject go)
        {
            var own = go.GetComponent<Collider>();
            if (own) Destroy(own);
            var filter = go.GetComponent<MeshFilter>();
            var hull = go.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = filter ? filter.sharedMesh : null;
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
            renderer.sharedMaterial = CarParty.Cameras.SlipstreamStreaks.StreakMaterial(); // soft-sided lines, not hard white strips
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
