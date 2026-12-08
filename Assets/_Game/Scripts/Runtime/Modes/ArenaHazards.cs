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
    /// One live arena hazard, picked by the host and replicated: kind, strike time on the server clock (warning before),
    /// duration, position. Every machine plays it from these alone (<see cref="ArenaHazardView"/>).
    /// <list type="bullet">
    /// <item><see cref="Gust"/>: wind round <see cref="A"/> (<see cref="Size"/> reach) pushing cars along <see cref="B"/> (m/s2).</item>
    /// <item><see cref="Boulder"/>: a ball <see cref="Size"/> across drops in at <see cref="A"/> and rolls to <see cref="B"/>.</item>
    /// <item><see cref="Drop"/>: a container (<see cref="Yaw"/>) falls on <see cref="B"/>, a ring <see cref="Size"/> wide marks where; it stays as an obstacle.</item>
    /// <item><see cref="Riser"/>: a round floor patch <see cref="Size"/> across at <see cref="A"/> heaves up <see cref="B"/>.y m, then sinks.</item>
    /// <item><see cref="Bar"/>: a beam <see cref="Size"/> long, <see cref="B"/>.y tall, rises at <see cref="A"/> along <see cref="Yaw"/>, turns for <see cref="Duration"/>, sinks.</item>
    /// <item><see cref="Shell"/>: a stray firework shell dives onto <see cref="B"/> (from <see cref="Yaw"/>'s side) and bursts there, a ring <see cref="Size"/> wide marks where; nothing stays.</item>
    /// </list>
    /// </summary>
    public struct ArenaHazard : IEquatable<ArenaHazard>, INetworkSerializeByMemcpy
    {
        public const byte None = 0, Gust = 1, Boulder = 2, Drop = 3, Riser = 4, Bar = 5, Shell = 6;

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
    /// Every machine: plays the live hazard's warning and then the thing itself from the server clock, and pushes the cars
    /// simulated here (owners simulate their cars). The host (the mode) deals the dropped container's landing blast.
    /// </summary>
    public class ArenaHazardView : MonoBehaviour
    {
        static readonly Color WarnRed = new(1f, 0.15f, 0.08f);
        static readonly Color Rock = new(0.4f, 0.36f, 0.32f);
        static readonly Color ContainerRed = new(0.62f, 0.18f, 0.14f);
        static readonly Color Concrete = new(0.55f, 0.52f, 0.48f);
        static readonly Color BarYellow = new(0.85f, 0.62f, 0.1f);
        const float DropHeight = 26f;
        const float ShellHeight = 70f, ShellReach = 45f;  // where a shell's dive starts: up, and out to Yaw's side

        public const float BarTurnSeconds = 9f;  // s per full turn of the bar
        public const float BarSink = 1f;  // s at the end over which a bar sinks
        public const float RiserSink = 1.5f;  // s at the end over which a riser sinks
        const float BarThickness = 0.8f;  // m across the beam
        const float Buried = 0.05f;  // m below the floor a sunk riser or bar's top sits

        PartyModeNet net;
        ushort shownId;
        byte shownKind;
        bool warned, struck;

        GameObject marker, thing, landed;
        Rigidbody thingBody;
        Material markerMaterial;
        ParticleSystem wind;
        float windOwed;

        void Awake() => net = GetComponent<PartyModeNet>();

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
                case ArenaHazard.Shell: ShowShell(hazard, t); break;
            }
        }

        ArenaHazard Current(out double now)
        {
            now = net ? net.ServerNow : 0;
            var gm = GameManager.Instance;
            bool round = net && net.IsSpawned && gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            return round ? net.Hazard : default;
        }

        void Begin(ArenaHazard hazard)
        {
            // a new drop takes the old container away; other kinds leave it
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
                case ArenaHazard.Shell:
                {
                    marker = RingMarker(hazard.B, hazard.Size);
                    thing = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    thing.name = "FireworkShell";
                    Destroy(thing.GetComponent<Collider>());
                    thing.transform.localScale = Vector3.one * 0.9f;
                    var look = thing.GetComponent<Renderer>();
                    look.sharedMaterial = ArenaKit.Glow(ShellGlow, 4f);
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var trail = thing.AddComponent<TrailRenderer>();
                    trail.time = 0.6f;
                    trail.startWidth = 0.8f;
                    trail.endWidth = 0f;
                    trail.sharedMaterial = look.sharedMaterial;
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    thing.transform.position = ShellFrom(hazard);
                    break;
                }
                case ArenaHazard.Riser:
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
            float rate = t < 0f ? 25f : 140f;
            windOwed += rate * Time.deltaTime;
            var emit = new ParticleSystem.EmitParams();
            while (wind && windOwed >= 1f)
            {
                windOwed -= 1f;
                Vector2 spot = UnityEngine.Random.insideUnitCircle * hazard.Size;
                emit.position = hazard.A - dir * hazard.Size * 0.9f + new Vector3(spot.x, 0f, spot.y) * 0.8f
                                + Vector3.up * UnityEngine.Random.Range(0.3f, 3.5f);
                emit.velocity = dir * UnityEngine.Random.Range(22f, 32f);
                emit.startLifetime = hazard.Size * 1.8f / 27f;
                emit.startSize = UnityEngine.Random.Range(0.08f, 0.16f);
                emit.startColor = new Color(1f, 1f, 1f, t < 0f ? 0.18f : 0.32f);
                wind.Emit(emit, 1);
            }
        }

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
            Vector3 axis = Vector3.Cross(Vector3.up, path.normalized);
            var roll = Quaternion.AngleAxis(path.magnitude * along / radius * Mathf.Rad2Deg, axis);
            float over = Mathf.Max(0f, t - hazard.Duration);
            Move(Vector3.Lerp(hazard.A, hazard.B, along) + Vector3.up * (radius - 4.9f * over * over), roll);
            if (over > 1.5f)
            {
                Destroy(thing);
                thing = null;
            }
        }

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
                float sway = Mathf.Sin(Time.time * 1.7f) * 0.4f;
                Move(hazard.B + Vector3.up * (1.3f + DropHeight) + turn * Vector3.right * sway, turn);
                return;
            }
            float fall = Mathf.Clamp01(t / Mathf.Max(0.1f, hazard.Duration));
            Move(hazard.B + Vector3.up * (1.3f + DropHeight * (1f - fall * fall)), turn);
            if (fall >= 1f && !struck)
            {
                struck = true;
                PartyFx.Explosion(hazard.B + Vector3.up * 0.5f, 4f);
                SoundBank.PlayAt(SoundBank.Crunch, hazard.B, 1f);
                SoundBank.PlayAt(SoundBank.Bump, hazard.B, 1f);
                if (marker) Destroy(marker);
                landed = thing;
                thing.transform.SetPositionAndRotation(hazard.B + Vector3.up * 1.3f, turn);
                hasGoal = false;
                if (thingBody) Destroy(thingBody);
                thing = null;
                thingBody = null;
            }
        }

        static readonly Color ShellGlow = new(1f, 0.55f, 0.15f);

        static Vector3 ShellFrom(ArenaHazard hazard) =>
            hazard.B + Vector3.up * ShellHeight + Quaternion.Euler(0f, hazard.Yaw, 0f) * Vector3.forward * ShellReach;

        // the shell shows high up when the ring does and dives in over the warning and the fall, quicker and quicker; it bursts on the ring
        void ShowShell(ArenaHazard hazard, float t)
        {
            if (!warned && t >= -hazard.Warn)
            {
                warned = true;
                SoundBank.PlayAt(SoundBank.Alarm, hazard.B, 0.9f);
            }
            if (t < hazard.Duration)
            {
                Pulse(t);
                float u = Mathf.Clamp01((t + hazard.Warn) / Mathf.Max(0.1f, hazard.Warn + hazard.Duration));
                if (thing) thing.transform.position = Vector3.Lerp(ShellFrom(hazard), hazard.B + Vector3.up * 0.6f, u * u * u);
                return;
            }
            if (struck) return;
            struck = true;
            PartyFx.Explosion(hazard.B + Vector3.up * 0.6f, 5f);
            ShellBurst(hazard.B + Vector3.up * 1.5f);
            if (marker) Destroy(marker);
            if (thing) Destroy(thing);
            thing = null;
        }

        static readonly Color[] ShellColours =
        {
            new(1f, 0.3f, 0.25f), new(1f, 0.85f, 0.3f), new(0.35f, 1f, 0.45f), new(0.35f, 0.6f, 1f), new(1f, 0.4f, 0.85f),
        };

        static Material shellSparks;
        static readonly int MarkFillId = Shader.PropertyToID("_Fill");

        // the shell's stars: one colour a burst, thrown out round the blast and fading
        static void ShellBurst(Vector3 at)
        {
            if (!shellSparks)
            {
                // the library's spark (a round glow with a white heart); plain squares of light without it
                var library = CarParty.Fx.FxLibrary.Instance;
                var spark = library ? library.Get(CarParty.Fx.FxKind.Spark) : null;
                if (spark && spark.HasProperty("_Core")) shellSparks = new Material(spark) { name = "ShellStars" };
            }
            if (!shellSparks)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) return;
                shellSparks = new Material(shader);
                shellSparks.SetFloat("_Surface", 1f);
                shellSparks.SetFloat("_Blend", 2f);
                shellSparks.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                shellSparks.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                shellSparks.SetFloat("_ZWrite", 0f);
                shellSparks.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shellSparks.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            var go = new GameObject("ShellBurst");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 17f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.gravityModifier = 0.5f;
            main.startColor = ShellColours[UnityEngine.Random.Range(0, ShellColours.Length)];
            main.maxParticles = 160;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 140) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.6f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = shellSparks;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 2.5f);
        }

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
                struck = true;
                SoundBank.PlayAt(SoundBank.Bump, hazard.A, 0.7f);
                if (marker) Destroy(marker);
            }
            float up = Raised(hazard, t, RiserSink);
            Move(hazard.A + Vector3.up * Mathf.Lerp(-(hazard.B.y + Buried), 0f, up), Quaternion.identity);
            if (t > hazard.Duration + 0.5f)
            {
                Destroy(thing);
                thing = null;
            }
        }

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
            float up = Raised(hazard, t, BarSink);
            float y = Mathf.Lerp(-(hazard.B.y * 0.5f + Buried), hazard.B.y * 0.5f, up);
            Move(hazard.A + Vector3.up * y, Quaternion.Euler(0f, BarYaw(hazard, t), 0f));
            if (t > hazard.Duration + 0.5f)
            {
                Destroy(thing);
                thing = null;
            }
        }

        /// <summary>Bar heading <paramref name="t"/> seconds after it struck: a full clockwise turn every <see cref="BarTurnSeconds"/> until it sinks; bots read it too.</summary>
        public static float BarYaw(ArenaHazard hazard, float t) =>
            hazard.Yaw + 360f * Mathf.Clamp(t, 0f, hazard.Duration) / BarTurnSeconds;

        // 0 buried .. 1 all the way up, eased at both ends, for things that rise over the warning and sink at the end
        static float Raised(ArenaHazard hazard, float t, float sink)
        {
            float x = t < 0f ? 1f + t / Mathf.Max(0.1f, hazard.Warn) : (hazard.Duration - t) / Mathf.Max(0.1f, sink);
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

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

        void Pulse(float t)
        {
            if (!markerMaterial) return;
            float rate = Mathf.Lerp(1.5f, 6f, Mathf.Clamp01(1f + t / 3f));
            float a = 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * rate * Mathf.PI * 2f));
            ArenaKit.SetColor(markerMaterial, new Color(WarnRed.r, WarnRed.g, WarnRed.b, a));
            // the drawn mark fills from its middle as the thing comes, full as it lands
            float due = Mathf.Clamp01(1f + t / 3f);
            if (markerMaterial.HasProperty(MarkFillId)) markerMaterial.SetFloat(MarkFillId, due * due);
        }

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

        // swap the primitive's collider for its mesh's convex hull so a flattened ball collides as the dome it looks
        static void ConvexCollider(GameObject go)
        {
            var own = go.GetComponent<Collider>();
            if (own) Destroy(own);
            var filter = go.GetComponent<MeshFilter>();
            var hull = go.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = filter ? filter.sharedMesh : null;
        }

        GameObject RingMarker(Vector3 at, float radius)
        {
            var root = new GameObject("HazardRing");
            // drawn on the disc (CarParty/Fx Marker): turning dashes round its rim, rings pulsing in, filling as it comes
            var drawn = Shader.Find("CarParty/Fx Marker");
            bool marked = drawn && drawn.isSupported;
            if (marked)
            {
                markerMaterial = new Material(drawn) { name = "HazardMark" };
                markerMaterial.SetFloat("_Dashes", 20f);
                markerMaterial.SetFloat("_Spin", 0.06f);
                markerMaterial.SetFloat("_Pulse", 1.1f);
                ArenaKit.SetColor(markerMaterial, WarnRed);
            }
            else markerMaterial = ArenaKit.Fade(WarnRed);
            var disc = ArenaKit.Cylinder(root.transform, "Disc", at + Vector3.up * 0.04f, radius * 2f, 0.02f, WarnRed);
            disc.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            // without the shader: the dashes as boxes
            for (int k = 0; k < 20 && !marked; k++)
            {
                float a = k * 18f;
                var turn = Quaternion.Euler(0f, a, 0f);
                var dash = ArenaKit.Box(root.transform, "RingDash", at + turn * Vector3.forward * radius + Vector3.up * 0.06f,
                    new Vector3(1.6f, 0.03f, 0.35f), WarnRed, turn, collider: false);
                dash.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            }
            return root;
        }

        GameObject PathMarker(Vector3 from, Vector3 to, float width)
        {
            Vector3 path = to - from;
            // drawn on the band (CarParty/Fx Marker as a lane): side lines, arrowheads running the way it comes, filling as it comes
            var drawn = Shader.Find("CarParty/Fx Marker");
            if (drawn && drawn.isSupported)
            {
                markerMaterial = new Material(drawn) { name = "HazardLane" };
                markerMaterial.SetFloat("_Path", 1f);
                markerMaterial.SetVector("_Size", new Vector4(width, path.magnitude, 0f, 0f));
                markerMaterial.SetFloat("_Spin", 1.1f);
                ArenaKit.SetColor(markerMaterial, WarnRed);
            }
            else markerMaterial = ArenaKit.Fade(WarnRed);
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
            renderer.sharedMaterial = CarParty.Cameras.SlipstreamStreaks.StreakMaterial();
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

    public sealed class HazardClock
    {
        readonly Vector2 gap;
        double nextAt = double.MaxValue;  // none until a round starts it
        ushort id;

        public HazardClock(Vector2 gap) => this.gap = gap;

        public void Reset(float first)
        {
            var net = PartyModeNet.Instance;
            nextAt = (net ? net.ServerNow : 0) + first;
            if (net) net.SetHazard(default);
        }

        public bool Due
        {
            get
            {
                var net = PartyModeNet.Instance;
                return net && net.IsSpawned && net.ServerNow >= nextAt;
            }
        }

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

        public static void Stop()
        {
            var net = PartyModeNet.Instance;
            if (net) net.SetHazard(default);
        }
    }
}
