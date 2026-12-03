using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The kit a car carries while it holds a power-up (Art/Resources/Weapons/Mount_*.fbx), and how it moves: it pops
    /// up and unfolds when picked, idles while held (a dish scanning, a spring squeezed, a ghost bobbing in its
    /// lantern), plays its part when the power-up is used (<see cref="Use"/>: a pod kicking back, barrels spinning, a
    /// gate swinging open, claws snapping apart) and folds away after. All of it is drawn from time alone - how long it
    /// has been held, how long since it was used - so every machine shows the same from the events it was sent
    /// (<see cref="CombatRaceNet"/>).
    /// The moving pieces are the model's named parts (ArtSource/Weapons/_build/build_mounts_v2.py: "with mb.part");
    /// a kit without them (a stand-in built from shapes) only pops, kicks and goes.
    /// A part's own axes in Unity: +Z the way it points (the car's nose for a part that is not tilted), +Y up, +X the
    /// car's right; a turn of +X dips its nose.
    /// </summary>
    public sealed class CombatKit
    {
        const float DeployTime = 0.38f, StowTime = 0.24f;
        /// <summary>A kit whose power-up left the car's hand waits this long for the event that says it was used
        /// (the badge and the event cross the network apart) before it folds away unused.</summary>
        const float Grace = 0.15f;

        /// <summary>
        /// Parts that ride another (the barrels the gun, the missile its rail). In the file both hang on the kit; here
        /// one is hung on the other, as the build script names them (parent=).
        /// </summary>
        static readonly (string part, string on)[] Riders =
        {
            ("Barrels", "Gun"), ("Shell", "Pod"), ("MissileL", "RailL"), ("MissileR", "RailR"), ("Spike", "Emitter"), ("Missile", "Ramp"),
        };

        static readonly string[] Claws = { "Claw0", "Claw1", "Claw2" };
        static readonly string[] Stacks = { "Stack0", "Stack1", "Stack2" };
        static readonly string[] Bottles = { "BottleL", "BottleR" };

        /// <summary>A moving piece of the model: it remembers how it sat when the kit was made and is posed from there.</summary>
        public sealed class Part
        {
            public readonly Transform T;
            readonly Transform home;
            readonly Vector3 position, scale;
            readonly Quaternion rotation;
            bool away;

            public Part(Transform t)
            {
                T = t;
                if (!t) return;
                home = t.parent;
                position = t.localPosition;
                rotation = t.localRotation;
                scale = t.localScale;
            }

            public bool Away => away;

            /// <summary>From its rest: slid along its own axes (m), turned about them (degrees), scaled.</summary>
            public void Pose(Vector3 slide = default, Vector3 turn = default, float size = 1f) => Pose(slide, turn, new Vector3(size, size, size));

            public void Pose(Vector3 slide, Vector3 turn, Vector3 size)
            {
                if (!T || away) return;
                T.SetLocalPositionAndRotation(position + rotation * slide, rotation * Quaternion.Euler(turn));
                T.localScale = Vector3.Scale(scale, size);
            }

            public void Show(bool shown)
            {
                if (T && !away && T.gameObject.activeSelf != shown) T.gameObject.SetActive(shown);
            }

            /// <summary>A point given in its own space, in the world (the kit's middle without the part).</summary>
            public bool Point(Vector3 local, out Vector3 world)
            {
                world = T ? T.TransformPoint(local) : default;
                return T;
            }

            /// <summary>Off the kit, into the world (the hook's grapnel in flight): moved by whoever took it.</summary>
            public Transform Take(Transform into)
            {
                if (!T || away) return null;
                away = true;
                T.gameObject.SetActive(true);
                T.SetParent(into, true);
                return T;
            }

            /// <summary>Back where it sat.</summary>
            public void Seat()
            {
                if (!T || !away) return;
                away = false;
                if (!home) { Object.Destroy(T.gameObject); return; }
                T.SetParent(home, false);
                T.SetLocalPositionAndRotation(position, rotation);
                T.localScale = scale;
            }
        }

        public readonly WeaponType Type;
        public readonly bool OnRoof;
        readonly Transform holder, model;
        readonly Dictionary<string, Part> parts = new();
        readonly Part none = new(null);
        readonly Color colour;

        float wait, shown, use = -1f, before = -1f, useLength, stow = -1f, grace = Grace;
        bool fresh, hit = true, retired, appeared;
        float yaw, useYaw, spin, spin2, shotKick, joltBack, joltPitch;

        /// <summary>The hook's cable drum: how fast it turns (degrees a second; out, then back in), set by whoever flies the grapnel.</summary>
        public float DrumRate;

        /// <summary>
        /// <paramref name="holder"/> sits on the car's body where the kit goes (roof or tail) and <paramref name="model"/>
        /// under it is the kit itself, turned as a whole to aim.
        /// </summary>
        public CombatKit(WeaponType type, Transform holder, Transform model, bool onRoof)
        {
            Type = type;
            OnRoof = onRoof;
            this.holder = holder;
            this.model = model;
            colour = Weapons.Color(type);

            // The model's parts: "<Type>_<Part>" under it (Gun_Barrels). Riders first, so each remembers its rest on what it rides.
            var found = new Dictionary<string, Transform>();
            string key = type + "_";
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t != model && t.name.Length > key.Length && t.name.StartsWith(key, System.StringComparison.Ordinal))
                    found[t.name.Substring(key.Length)] = t;
            foreach (var (part, on) in Riders)
                if (found.TryGetValue(part, out var rider) && found.TryGetValue(on, out var carrier)) rider.SetParent(carrier, true);
            foreach (var pair in found) parts[pair.Key] = new Part(pair.Value);
            holder.localScale = Vector3.one * 0.001f;
        }

        Part P(string name) => parts.TryGetValue(name, out var part) ? part : none;

        // ================= Its life =================

        /// <summary>Used: its part is being played (or was).</summary>
        public bool Used => use >= 0f;
        /// <summary>Folded away: to be destroyed.</summary>
        public bool Gone { get; private set; }
        /// <summary>Not yet shown: the kit before it on this spot is still playing out.</summary>
        public bool Waiting => wait > 0f;

        /// <summary>How long (s) until it is out of the way of the next kit on its spot.</summary>
        public float Busy => Gone || wait > 0f ? 0f : stow >= 0f ? StowTime - stow : use >= 0f ? Mathf.Max(0f, useLength - use) + StowTime
            : retired ? Mathf.Max(0f, grace) + StowTime : 0f;

        /// <summary>Shown only after <paramref name="seconds"/>: the spot is still taken.</summary>
        public void Wait(float seconds) => wait = Mathf.Max(0f, seconds);

        /// <summary>
        /// The power-up left the car's hand. Used: the kit plays to the end, then folds away. Not used (swapped for the
        /// spare, the round over): it folds away after a moment's grace, in which a late <see cref="Use"/> still takes it.
        /// </summary>
        public void Retire() => retired = true;

        /// <summary>Out of the way now (the next kit on its spot is needed at once).</summary>
        public void Hurry()
        {
            if (stow < 0f) stow = 0f;
        }

        /// <summary>
        /// The power-up is used: the kit plays its part. <paramref name="face"/>: where a kit that aims is to look
        /// (degrees off the car's nose; 180 fired backwards). <paramref name="hit"/>: it found what it was used on (a
        /// teleport with nobody to swap with, a thief coming up empty play a fizzle). <paramref name="length"/>: how long
        /// its part lasts, where the caller knows better (the hook's cable).
        /// </summary>
        public void Use(float? face = null, bool hit = true, float length = -1f)
        {
            if (use >= 0f || Gone) return;
            wait = 0f;
            Appear();
            // Unfolded and full size at once, whatever it was doing: what it fires leaves it this very frame (Muzzle).
            shown = Mathf.Max(shown, 1f);
            holder.localScale = Vector3.one;
            use = 0f;
            fresh = true;
            stow = -1f;
            this.hit = hit;
            useLength = length > 0f ? length : Length(Type, hit);
            if (face.HasValue && Turns(Type)) yaw = useYaw = face.Value;
            ApplyTurn();
        }

        /// <summary>The gun: one round fired (the receiver kicks).</summary>
        public void Shot() => shotKick = 1f;

        static float Length(WeaponType type, bool hit) => type switch
        {
            WeaponType.Gun => Weapons.GunTime + 0.55f,
            WeaponType.Nitro => 1.45f,
            WeaponType.Jump or WeaponType.Shockwave => 0.9f,
            WeaponType.Shield or WeaponType.Oil => 0.85f,
            WeaponType.Teleport or WeaponType.Leader or WeaponType.Ghost or WeaponType.Mirror => 0.8f,
            WeaponType.BoostThief => hit ? 0.9f : 0.55f,
            WeaponType.Smoke => 0.75f,
            WeaponType.Rocket or WeaponType.FakeBox => 0.6f,
            _ => 0.7f,
        };

        /// <summary>Kits on a turntable: the whole model turns toward what it would hit.</summary>
        public static bool Turns(WeaponType type) => type is WeaponType.Gun or WeaponType.Rocket or WeaponType.Homing or WeaponType.Emp
            or WeaponType.Hook or WeaponType.BoostThief;

        void Appear()
        {
            if (appeared) return;
            appeared = true;
            SoundBank.PlayAt(SoundBank.PowerUp, holder.position, 0.5f);
        }

        public void Destroy()
        {
            Gone = true;
            foreach (var part in parts.Values)
                if (part.Away && part.T) Object.Destroy(part.T.gameObject);
            if (holder) Object.Destroy(holder.gameObject);
        }

        /// <summary>The car it sat on is gone (and the kit with it).</summary>
        public bool Lost => !holder;

        // ================= Where things leave it =================

        /// <summary>
        /// Where what it fires or drops leaves it, in the world: a tube's mouth, the barrels' tip, the spike, the tap,
        /// the mine at the gate, the cage. <paramref name="index"/>: the nitro's second bell, the smoke's other stacks.
        /// </summary>
        public Vector3 Muzzle(int index = 0)
        {
            Vector3 point;
            bool found = Type switch
            {
                WeaponType.Rocket => P("Pod").Point(new Vector3(0.125f, 0.11f, 0.42f), out point),
                WeaponType.Homing => P("MissileR").Point(new Vector3(0f, 0f, 0.4f), out point),
                WeaponType.Leader => P("Missile").Point(new Vector3(0f, 0f, 0.45f), out point),
                WeaponType.Gun => P("Barrels").Point(new Vector3(0f, 0f, 0.62f), out point),
                WeaponType.Emp => P("Spike").Point(new Vector3(0f, 0f, 0.31f), out point),
                WeaponType.BoostThief => P("Magnet").Point(new Vector3(0f, 0f, 0.46f), out point),
                WeaponType.Mine => P("Mine0").Point(Vector3.zero, out point),
                WeaponType.FakeBox => P("Cage").Point(Vector3.zero, out point),
                WeaponType.Smoke => P(Stacks[Mathf.Clamp(index, 0, 2)]).Point(new Vector3(0.1f - 0.1f * Mathf.Clamp(index, 0, 2), 0.16f, -0.29f), out point),
                WeaponType.Nitro => P(Bottles[Mathf.Clamp(index, 0, 1)]).Point(new Vector3(0f, 0f, -0.74f), out point),
                WeaponType.Shield => P("Core").Point(Vector3.zero, out point),
                WeaponType.Shockwave => P("Toroid").Point(Vector3.zero, out point),
                WeaponType.Teleport => P("Crystal").Point(Vector3.zero, out point),
                WeaponType.Ghost => P("Ghost").Point(new Vector3(0f, 0.2f, 0f), out point),
                WeaponType.Mirror => P("Glass").Point(Vector3.zero, out point),
                WeaponType.Jump => P("Cap").Point(Vector3.zero, out point),
                _ => P(string.Empty).Point(Vector3.zero, out point),
            };
            if (found) return point;
            return Type switch
            {
                WeaponType.Hook => model.TransformPoint(new Vector3(0f, 0.255f, 0.37f)),
                WeaponType.Oil => model.TransformPoint(new Vector3(-0.43f, 0.06f, -0.455f)),
                WeaponType.Nitro => model.TransformPoint(new Vector3(index == 0 ? -0.2f : 0.2f, 0.175f, -0.74f)),
                _ => model.TransformPoint(OnRoof ? new Vector3(0f, 0.35f, 0.45f) : new Vector3(0f, 0.25f, -0.45f)),
            };
        }

        /// <summary>The way the kit points (the way it was turned to aim).</summary>
        public Vector3 Aim => model.forward;

        /// <summary>The hook's grapnel, let go into <paramref name="world"/> to be flown there (null: the model has none).</summary>
        public Transform TakeGrapnel(Transform world) => P("Grapnel").Take(world);

        /// <summary>The grapnel back in its barrel.</summary>
        public void SeatGrapnel() => P("Grapnel").Seat();

        // ================= Every frame =================

        /// <summary>
        /// A frame of its life. <paramref name="aimYaw"/>: where a kit that aims is to look now (degrees off the car's
        /// nose) - a target in its sights; null: nothing there (it looks ahead, or stays as it was used).
        /// </summary>
        public void Tick(float dt, float? aimYaw)
        {
            if (Gone || !holder) return;
            if (wait > 0f)
            {
                // Out of the hand before it was ever shown: nothing to fold away (a late Use still takes it meanwhile).
                if (retired)
                {
                    if ((grace -= dt) <= 0f) Leave();
                    return;
                }
                wait -= dt;
                if (wait > 0f) return;
            }
            Appear();
            shown += dt;
            if (use >= 0f)
            {
                before = fresh ? -1f : use;
                fresh = false;
                use += dt;
            }
            if (stow >= 0f) stow += dt;
            else if (use >= 0f ? use >= useLength : retired && (grace -= dt) <= 0f) stow = 0f;
            if (stow >= StowTime)
            {
                Leave();
                return;
            }

            // Pops up with an overshoot; goes with a last swell.
            float pop = OutBack(Mathf.Clamp01(shown / DeployTime));
            if (stow >= 0f)
            {
                float k = stow / StowTime;
                pop *= (1f + 0.2f * Mathf.Sin(k * Mathf.PI)) * (1f - k * k * k);
            }
            // A kit with no parts to move (a stand-in) at least jumps when it is used.
            if (use >= 0f && parts.Count == 0) pop *= 1f + 0.3f * Punch(use, 0.2f, 8f);
            holder.localScale = Vector3.one * Mathf.Max(0.001f, pop);

            if (Turns(Type))
            {
                float want = aimYaw ?? (use >= 0f ? useYaw : 0f);
                yaw = Mathf.LerpAngle(yaw, want, 1f - Mathf.Exp(-dt * (use >= 0f ? 16f : 8f)));
            }
            shotKick *= Mathf.Exp(-dt * 26f);
            joltBack = joltPitch = 0f;
            Pose(dt, aimYaw.HasValue);
            ApplyTurn();
        }

        void Leave()
        {
            Gone = true;
            holder.gameObject.SetActive(false);
        }

        void ApplyTurn()
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            model.SetLocalPositionAndRotation(turn * new Vector3(0f, 0f, -joltBack), turn * Quaternion.Euler(joltPitch, 0f, 0f));
        }

        /// <summary>The whole kit knocked back (m) and tipped (degrees, + nose down) this frame: recoil.</summary>
        void Jolt(float back, float pitch)
        {
            joltBack = back;
            joltPitch = pitch;
        }

        /// <summary>This frame crossed <paramref name="t"/> seconds after the kit was used: the moment for a one-off.</summary>
        bool At(float t) => use >= t && before < t;

        void Pose(float dt, bool locked)
        {
            float h = shown, u = use;
            // Unfolding: a little behind the pop, with its own overshoot.
            float d = OutBack(Mathf.Clamp01((shown - 0.08f) / (DeployTime * 1.2f)));
            switch (Type)
            {
                case WeaponType.Rocket:
                {
                    // The pod lifts its nose as it comes up. Fired: the rocket is gone from its tube, the pod slams back and
                    // tips up, shakes itself still, then hangs its nose.
                    var pod = P("Pod");
                    float kick = u >= 0f ? Punch(u, 0.26f, 9f) : 0f;
                    float droop = u > 0.4f ? 16f * InOut((u - 0.4f) / 0.2f) : 0f;
                    pod.Pose(new Vector3(0f, 0f, -0.11f * kick), new Vector3(20f * (1f - d) - 13f * kick + droop, 0f, 0f));
                    P("Shell").Show(u < 0f);
                    Jolt(0.05f * kick, -3f * kick);
                    if (At(0f))
                    {
                        FxBursts.Muzzle(Muzzle(), Aim, 0.8f);
                        if (pod.Point(new Vector3(0f, 0f, -0.42f), out var tail)) FxBursts.Dust(tail, 1.3f, new Color(0.8f, 0.78f, 0.75f, 0.55f));
                    }
                    break;
                }
                case WeaponType.Homing:
                {
                    // The dish sweeps for a target and shivers on one; the rails rise. Fired: the right-hand missile runs
                    // off its rail, the rail whips, the dish nods after it.
                    var fired = P("MissileR");
                    float go = u >= 0f ? Mathf.Clamp01(u / 0.13f) : 0f;
                    fired.Pose(new Vector3(0f, 0f, 1.1f * go * go));
                    fired.Show(u < 0.13f);
                    float kick = u >= 0f ? Punch(u, 0.24f, 8f) : 0f;
                    P("RailR").Pose(default, new Vector3(10f * (1f - d) - 9f * kick, 0f, 0f));
                    P("RailL").Pose(default, new Vector3(10f * (1f - d) - 3f * kick, 0f, 0f));
                    float scan = u >= 0f ? 0f : locked ? 5f * Mathf.Sin(h * 15f) : 55f * Mathf.Sin(h * 2.1f);
                    P("Dish").Pose(default, new Vector3(-14f * kick, scan, 0f), d);
                    Jolt(0.03f * kick, -2f * kick);
                    if (At(0f) && fired.Point(Vector3.zero, out var tail)) FxBursts.Muzzle(tail, -Aim, 0.6f);
                    break;
                }
                case WeaponType.Gun:
                {
                    // The barrels turn over idly; firing they spin up in a quarter second, every round kicks the gun back,
                    // and after the burst they wind down.
                    float rate = 70f;
                    if (u >= 0f)
                    {
                        float wind = Mathf.Clamp01(u / 0.25f) * (1f - Mathf.Clamp01((u - Weapons.GunTime) / 0.5f));
                        rate = Mathf.Lerp(70f, 1900f, wind);
                    }
                    spin = Mathf.Repeat(spin + rate * dt, 360f);
                    P("Gun").Pose(new Vector3(0f, 0f, -0.035f * shotKick), new Vector3(24f * (1f - d) - 1.8f * shotKick, 0f, 0f));
                    P("Barrels").Pose(default, new Vector3(0f, 0f, spin));
                    Jolt(0.012f * shotKick, -0.6f * shotKick);
                    break;
                }
                case WeaponType.Mine:
                {
                    // The gate flips open, the mine at it is away (the one on the road takes over from there), the next one
                    // rolls down against the gate as it claps shut.
                    float open = u < 0f ? 0f : u < 0.34f ? OutBack(Mathf.Clamp01(u / 0.12f)) : 1f - InOut((u - 0.34f) / 0.14f);
                    P("Gate").Pose(default, new Vector3(105f * open, 0f, 0f));
                    P("Mine0").Show(u < 0f);
                    float roll = u < 0.1f ? 0f : OutBack(Mathf.Clamp01((u - 0.1f) / 0.32f));
                    P("Mine1").Pose(new Vector3(0f, 0f, -0.335f * roll), new Vector3(0f, 150f * roll, 0f));
                    if (u >= 0f) Jolt(0f, -5f * Punch(u, 0.2f, 9f));
                    break;
                }
                case WeaponType.Oil:
                {
                    // The tap's lever is thrown, the drum heaves and sloshes as it empties, the lever goes back.
                    float open = u < 0f ? 0f : u < 0.58f ? OutBack(Mathf.Clamp01(u / 0.1f)) : 1f - InOut((u - 0.58f) / 0.12f);
                    P("Lever").Pose(default, new Vector3(0f, 90f * open, 0f)); // out, away from the drum's lid
                    float slosh = u >= 0f ? Punch(u, 0.3f, 5f) : 0f;
                    P("Drum").Pose(new Vector3(0f, 0.014f * slosh, 0f), new Vector3(9f * slosh, 0f, 0f));
                    Jolt(0f, -4f * slosh);
                    if (At(0.02f) || At(0.14f) || At(0.26f)) FxBursts.Dust(Muzzle(), 0.9f, new Color(0.12f, 0.1f, 0.16f, 0.8f));
                    break;
                }
                case WeaponType.Shockwave:
                {
                    // The rotor turns steadily. Set off: it whirls, the arms fling out, the toroid leaps off the column and
                    // rings down on it, arcs jumping.
                    float burst = u >= 0f ? Mathf.Exp(-u * 4f) : 0f;
                    spin = Mathf.Repeat(spin + (200f + 2600f * burst) * dt, 360f);
                    P("Rotor").Pose(default, new Vector3(0f, spin, 0f), 1f + (u >= 0f ? 0.3f * Mathf.Exp(-u * 7f) : 0f));
                    float hop = u >= 0f ? 0.2f * Mathf.Exp(-u * 5f) * Mathf.Sin(u * Mathf.PI * 2f / 0.32f) : 0.012f * Mathf.Sin(h * 3f);
                    P("Toroid").Pose(new Vector3(0f, hop, 0f), default, 1f + (u >= 0f ? 0.6f * Mathf.Exp(-u * 8f) : 0f));
                    if (At(0f)) FxBursts.Electric(Muzzle(), 2.6f, colour);
                    if (At(0.2f)) FxBursts.Electric(Muzzle(), 1.4f, colour);
                    break;
                }
                case WeaponType.Nitro:
                {
                    // Lit: both bottles ram forward on their cradles and hammer there, one against the other, while they burn.
                    float burn = u >= 0f ? Mathf.Clamp01(1f - u / 1.4f) : 0f;
                    float slam = u >= 0f ? Mathf.Exp(-u * 7f) : 0f;
                    for (int i = 0; i < 2; i++)
                    {
                        float shake = u >= 0f ? burn * 0.022f * Mathf.Sin(u * 75f + i * Mathf.PI) : 0f;
                        P(Bottles[i]).Pose(new Vector3(0f, 0f, 0.07f * slam + shake), default, new Vector3(1f, 1f, 1f + 0.1f * slam));
                    }
                    Jolt(-0.03f * slam, 0f);
                    break;
                }
                case WeaponType.Shield:
                {
                    // Held: the claws grip the ring, the core breathes. Raised: the claws spring apart, the ring spins up
                    // and lifts, the core swells and is gone - it is the bubble now.
                    float open = u < 0f ? -0.15f * d : OutBack(Mathf.Clamp01(u / 0.16f));
                    foreach (string claw in Claws) P(claw).Pose(default, new Vector3(0f, 0f, 40f * open));
                    spin = Mathf.Repeat(spin + (u < 0f ? 50f : 50f + 1700f * Mathf.Exp(-u * 3.5f)) * dt, 360f);
                    float rise = u < 0f ? 0f : OutBack(Mathf.Clamp01(u / 0.22f));
                    P("Ring").Pose(new Vector3(0f, 0.14f * rise, 0f), new Vector3(0f, spin, 0f), 1f + 0.45f * rise);
                    float core = u < 0f ? 1f + 0.06f * Mathf.Sin(h * 6f) : u < 0.12f ? 1f + 1.4f * (u / 0.12f) : 2.4f * (1f - Mathf.Clamp01((u - 0.12f) / 0.2f));
                    P("Core").Pose(new Vector3(0f, u < 0f ? 0f : 0.5f * OutCubic(Mathf.Clamp01(u / 0.3f)), 0f), default, Mathf.Max(0.001f, core));
                    // No burst of its own: the bubble swelling out round the car is the moment (CombatRaceNet.Guard).
                    break;
                }
                case WeaponType.Emp:
                {
                    // The dish lifts to aim, its spike humming. Fired: the dish is thrown back on its trunnions and the
                    // spike lunges out, its rings flaring.
                    float kick = u >= 0f ? Punch(u, 0.22f, 10f) : 0f;
                    P("Emitter").Pose(new Vector3(0f, 0f, -0.08f * kick), new Vector3(24f * (1f - d) - 10f * kick, 0f, 0f));
                    float lunge = u >= 0f ? Mathf.Exp(-u * 9f) : 0f;
                    float hum = u < 0f ? 0.04f * Mathf.Sin(h * 9f) : 0f;
                    P("Spike").Pose(default, default, new Vector3(1f + 0.5f * lunge + hum, 1f + 0.5f * lunge + hum, 1f + 0.7f * lunge));
                    Jolt(0.03f * kick, -2f * kick);
                    if (At(0f)) FxBursts.Electric(Muzzle(), 1.6f, CombatRaceNet.ElectricColour);
                    break;
                }
                case WeaponType.Teleport:
                {
                    // The gate turns slowly round its crystal. Used: the ring whirls and swells, the crystal flares - or,
                    // with nobody to swap with, the ring only judders and the crystal dims.
                    float burst = u >= 0f ? Mathf.Exp(-u * 3.2f) : 0f;
                    spin = Mathf.Repeat(spin + (50f + (hit ? 2400f : 500f) * burst) * dt, 360f);
                    spin2 = Mathf.Repeat(spin2 + (140f + 1500f * burst) * dt, 360f);
                    float judder = u >= 0f && !hit ? 14f * Mathf.Exp(-u * 5f) * Mathf.Sin(u * 40f) : 0f;
                    P("Ring").Pose(default, new Vector3(judder, 0f, spin), 1f + (u >= 0f && hit ? 0.35f * Mathf.Exp(-u * 6f) : 0f));
                    float crystal = u < 0f ? 1f : hit ? 1f + 1.3f * Mathf.Exp(-u * 8f) : 1f - 0.4f * Mathf.Exp(-u * 4f);
                    P("Crystal").Pose(new Vector3(0f, 0.015f * Mathf.Sin(h * 2.5f), 0f), new Vector3(0f, spin2, 0f), crystal);
                    break;
                }
                case WeaponType.Leader:
                {
                    // The ramp swings up off the roof. Fired: the missile runs up the rails and away, and the ramp is
                    // hammered down and springs back.
                    var missile = P("Missile");
                    float go = u >= 0f ? Mathf.Clamp01(u / 0.15f) : 0f;
                    missile.Pose(new Vector3(0f, 0f, 1.4f * go * go));
                    missile.Show(u < 0.15f);
                    float kick = u >= 0f ? Punch(u, 0.3f, 7f) : 0f;
                    P("Ramp").Pose(default, new Vector3(22f * (1f - d) + 7f * kick, 0f, 0f));
                    Jolt(0.04f * kick, 2.5f * kick);
                    if (At(0f) && missile.Point(Vector3.zero, out var tail))
                    {
                        FxBursts.Muzzle(tail, -missile.T.forward, 1.1f);
                        FxBursts.Flame(tail, 1.4f);
                    }
                    break;
                }
                case WeaponType.Hook:
                {
                    // The launcher bucks as the grapnel goes (CombatRaceNet flies it); the drum pays the cable out and
                    // winds it back.
                    spin = Mathf.Repeat(spin + DrumRate * dt, 360f);
                    P("Drum").Pose(default, new Vector3(spin, 0f, 0f));
                    float kick = u >= 0f ? Punch(u, 0.22f, 10f) : 0f;
                    Jolt(0.05f * kick, -5f * kick);
                    if (At(0f)) FxBursts.Dust(Muzzle(), 0.9f, new Color(0.9f, 0.9f, 0.92f, 0.5f));
                    break;
                }
                case WeaponType.Ghost:
                {
                    // The ghost bobs in its lantern and rattles the lid now and then. Let out: the lid flies open, it
                    // shoots up long and thin, swells and is gone into the car.
                    float lid = u < 0f ? 4f * Mathf.Max(0f, Mathf.Sin(h * 3.7f)) * Mathf.Max(0f, Mathf.Sin(h * 0.9f)) : 115f * OutBack(Mathf.Clamp01(u / 0.16f));
                    P("Lid").Pose(default, new Vector3(-lid, 0f, 0f));
                    var ghost = P("Ghost");
                    if (u < 0f)
                    {
                        float breathe = 0.04f * Mathf.Sin(h * 3f + 1.5f);
                        ghost.Pose(new Vector3(0f, 0.02f * Mathf.Sin(h * 3f), 0f), new Vector3(0f, 12f * Mathf.Sin(h * 1.3f), 5f * Mathf.Sin(h * 2.1f)),
                            new Vector3(1f + breathe, 1f - breathe, 1f + breathe) * Mathf.Max(0.001f, d));
                    }
                    else
                    {
                        float up = OutCubic(Mathf.Clamp01(u / 0.4f));
                        float stretch = Bump(u, 0.25f);
                        float swell = 1f + 1.6f * Mathf.Clamp01((u - 0.2f) / 0.2f);
                        float left = Mathf.Max(0.001f, 1f - Mathf.Clamp01((u - 0.36f) / 0.14f));
                        ghost.Pose(new Vector3(0f, 0.95f * up, 0f), new Vector3(0f, 540f * up, 0f),
                            new Vector3(swell * (1f - 0.3f * stretch), swell * (1f + 0.7f * stretch), swell * (1f - 0.3f * stretch)) * left);
                    }
                    // A breath of cold mist off the lantern as it goes.
                    if (At(0.04f)) FxBursts.Dust(Muzzle(), 0.9f, new Color(0.82f, 0.88f, 0.95f, 0.3f));
                    break;
                }
                case WeaponType.Smoke:
                {
                    // The three stacks cough one after another, each flaring and kicking down as its puff goes.
                    float kicks = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        float at = 0.04f + 0.1f * i;
                        float puff = u >= at ? Mathf.Exp(-(u - at) * 9f) : 0f;
                        kicks += puff;
                        P(Stacks[i]).Pose(new Vector3(0f, -0.035f * puff, 0f), default, new Vector3(1f + 0.3f * puff, 1f - 0.12f * puff, 1f + 0.3f * puff));
                        if (At(at)) FxBursts.Dust(Muzzle(i), 1.8f, new Color(0.6f, 0.61f, 0.64f, 0.7f));
                    }
                    Jolt(0f, -2.5f * kicks);
                    break;
                }
                case WeaponType.FakeBox:
                {
                    // The charge ticks in its cage. Dropped: the clamp flies up, the cage is off the fork (the box on the
                    // road takes over from there) and the fork springs.
                    float lift = u < 0f ? 0f : OutBack(Mathf.Clamp01(u / 0.14f));
                    P("Clamp").Pose(default, new Vector3(75f * lift, 0f, 0f));
                    var cage = P("Cage");
                    cage.Show(u < 0f);
                    if (u < 0f) cage.Pose(new Vector3(0f, 0.012f * Bump(Mathf.Repeat(h, 0.9f), 0.18f), 0f), new Vector3(0f, 0f, 3f * Mathf.Sin(h * 7f)));
                    else Jolt(0f, 5f * Punch(u, 0.2f, 9f));
                    break;
                }
                case WeaponType.Jump:
                {
                    // Held: the spring is wound down under its cap, quivering. Used: it lets go - shoots past its length
                    // and rings out.
                    float s;
                    if (u < 0f) s = Mathf.Lerp(1f, 0.68f, OutBack(Mathf.Clamp01((h - 0.15f) / 0.35f))) + 0.01f * Mathf.Sin(h * 45f) * Mathf.Clamp01(h - 0.5f);
                    else s = Mathf.Lerp(0.68f, 1f + 0.42f * Mathf.Exp(-u * 4.5f) * Mathf.Cos(u * Mathf.PI * 2f / 0.2f), Mathf.Clamp01(u / 0.04f));
                    P("Spring").Pose(default, default, new Vector3(1f, s, 1f));
                    P("Cap").Pose(new Vector3(0f, 0.27f * (s - 1f), 0f));
                    break;
                }
                case WeaponType.BoostThief:
                {
                    // The magnet reaches out and buzzes while it draws, the tank swelling as it fills; coming up empty it
                    // only twitches and sags.
                    var magnet = P("Magnet");
                    var tank = P("Tank");
                    if (u < 0f)
                    {
                        magnet.Pose();
                        tank.Pose();
                    }
                    else if (hit)
                    {
                        float reach = u < 0.7f ? OutBack(Mathf.Clamp01(u / 0.1f)) : 1f - InOut((u - 0.7f) / 0.15f);
                        float buzz = u > 0.1f && u < 0.7f ? 0.006f * Mathf.Sin(u * 380f) : 0f;
                        magnet.Pose(new Vector3(buzz, 0f, 0.08f * reach));
                        float fill = Mathf.Clamp01((u - 0.15f) / 0.5f) * (1f - Mathf.Clamp01((u - 0.72f) / 0.18f));
                        tank.Pose(default, default, 1f + 0.3f * fill * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(u * 20f))));
                    }
                    else
                    {
                        magnet.Pose(new Vector3(0.01f * Mathf.Sin(u * 90f) * Mathf.Exp(-u * 5f), 0f, 0.05f * Bump(u, 0.3f)),
                            new Vector3(8f * Mathf.Clamp01(u / 0.4f), 0f, 0f));
                        tank.Pose();
                    }
                    break;
                }
                case WeaponType.Mirror:
                {
                    // The kit turns slowly, the glass catching the light. Raised: the glass spins twice over in its fork,
                    // swelling, with a flash, and the whole kit whirls.
                    yaw = Mathf.Repeat(yaw + (80f + (u >= 0f ? 700f * Mathf.Exp(-u * 3f) : 0f)) * dt, 360f);
                    float flip = u < 0f ? 8f * Mathf.Sin(h * 1.7f) : 720f * OutCubic(Mathf.Clamp01(u / 0.55f));
                    P("Glass").Pose(default, new Vector3(flip, 0f, 0f), u < 0f ? 1f : 1f + 0.45f * Bump(u, 0.4f));
                    if (At(0.05f)) FxBursts.Glint(Muzzle(), 2f);
                    break;
                }
            }
        }

        // ================= Easing =================

        /// <summary>0..1 past the end and back to it.</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float k = t - 1f;
            return 1f + c3 * k * k * k + c1 * k * k;
        }

        public static float OutCubic(float t)
        {
            float k = 1f - Mathf.Clamp01(t);
            return 1f - k * k * k;
        }

        public static float InOut(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>A blow and its ringing out: 1 at once, swinging about 0 every <paramref name="period"/> s as it dies away.</summary>
        public static float Punch(float t, float period, float decay) => t < 0f ? 0f : Mathf.Exp(-decay * t) * Mathf.Cos(t * Mathf.PI * 2f / period);

        /// <summary>Up to 1 and back to 0 over <paramref name="length"/> s.</summary>
        public static float Bump(float t, float length) => t <= 0f || t >= length ? 0f : Mathf.Sin(t / length * Mathf.PI);
    }
}
