using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The kit a car carries while holding a power-up (Mount_*.fbx): pops up, idles, plays its part on use, folds away; drawn from time alone</summary>
    // part axes in Unity: +Z where it points, +Y up, +X car's right; a turn of +X dips the nose
    public sealed class CombatKit
    {
        const float DeployTime = 0.38f, StowTime = 0.24f;
        /// <summary>How long a kit whose power-up left the hand waits for the use event (they cross the network apart) before folding</summary>
        const float Grace = 0.15f;

        // parts that ride another (barrels on the gun): hung on it here, as the build script's parent= names
        static readonly (string part, string on)[] Riders =
        {
            ("Barrels", "Gun"), ("Shell", "Pod"), ("MissileL", "RailL"), ("MissileR", "RailR"), ("Spike", "Emitter"), ("Missile", "Ramp"),
        };

        static readonly string[] Claws = { "Claw0", "Claw1", "Claw2" };
        static readonly string[] Stacks = { "Stack0", "Stack1", "Stack2" };
        static readonly string[] Bottles = { "BottleL", "BottleR" };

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

            public bool Point(Vector3 local, out Vector3 world)
            {
                world = T ? T.TransformPoint(local) : default;
                return T;
            }

            public Transform Take(Transform into)
            {
                if (!T || away) return null;
                away = true;
                T.gameObject.SetActive(true);
                T.SetParent(into, true);
                return T;
            }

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

        /// <summary>Hook cable drum spin (degrees a second), set by whoever flies the grapnel.</summary>
        public float DrumRate;

        public CombatKit(WeaponType type, Transform holder, Transform model, bool onRoof)
        {
            Type = type;
            OnRoof = onRoof;
            this.holder = holder;
            this.model = model;
            colour = Weapons.Color(type);

            // model parts "<Type>_<Part>" (Gun_Barrels); riders first so each remembers its rest on what it rides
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

        public bool Used => use >= 0f;
        public bool Gone { get; private set; }
        public bool Waiting => wait > 0f;

        /// <summary>Seconds until it is out of the next kit's way on its spot.</summary>
        public float Busy => Gone || wait > 0f ? 0f : stow >= 0f ? StowTime - stow : use >= 0f ? Mathf.Max(0f, useLength - use) + StowTime
            : retired ? Mathf.Max(0f, grace) + StowTime : 0f;

        public void Wait(float seconds) => wait = Mathf.Max(0f, seconds);

        /// <summary>The power-up left the hand: a used kit plays out then folds; an unused one folds after a short grace for a late Use</summary>
        public void Retire() => retired = true;

        public void Hurry()
        {
            if (stow < 0f) stow = 0f;
        }

        /// <summary>The power-up is used. face: degrees off the nose (180 = backwards); hit: false plays a fizzle; length overrides the part's duration</summary>
        public void Use(float? face = null, bool hit = true, float length = -1f)
        {
            if (use >= 0f || Gone) return;
            wait = 0f;
            Appear();
            // unfolded and full size at once: what it fires leaves it this very frame (Muzzle)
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

        public void Shot() => shotKick = 1f;

        static float Length(WeaponType type, bool hit) => type switch
        {
            WeaponType.Gun => Weapons.GunTime + 0.55f,
            WeaponType.Nitro => 1.45f,
            WeaponType.Jump or WeaponType.Shockwave => 0.9f,
            WeaponType.Shield or WeaponType.Oil => 0.85f,
            WeaponType.Repair => 1.05f,
            WeaponType.Teleport or WeaponType.Leader or WeaponType.Ghost or WeaponType.Mirror => 0.8f,
            WeaponType.BoostThief => hit ? 0.9f : 0.55f,
            WeaponType.Smoke => 0.75f,
            WeaponType.Rocket or WeaponType.FakeBox => 0.6f,
            _ => 0.7f,
        };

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

        public bool Lost => !holder;

        /// <summary>Where what it fires or drops leaves it, in the world; index picks the second bell, the other stacks.</summary>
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
                WeaponType.Repair => P("Spanner").Point(new Vector3(0f, 0.2f, 0f), out point),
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

        public Vector3 Aim => model.forward;

        /// <summary>Lets the hook's grapnel go into world to be flown there; null if the model has none.</summary>
        public Transform TakeGrapnel(Transform world) => P("Grapnel").Take(world);

        public void SeatGrapnel() => P("Grapnel").Seat();

        /// <summary>One frame of its life; aimYaw is degrees off the nose for aiming kits, null to look ahead or stay as used.</summary>
        public void Tick(float dt, float? aimYaw)
        {
            if (Gone || !holder) return;
            if (wait > 0f)
            {
                // out of the hand before ever shown: nothing to fold (a late Use still takes it)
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

            float pop = OutBack(Mathf.Clamp01(shown / DeployTime));
            if (stow >= 0f)
            {
                float k = stow / StowTime;
                pop *= (1f + 0.2f * Mathf.Sin(k * Mathf.PI)) * (1f - k * k * k);
            }
            // a kit with no parts (a stand-in) at least jumps on use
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
            // unfolding lags the pop, with its own overshoot
            float d = OutBack(Mathf.Clamp01((shown - 0.08f) / (DeployTime * 1.2f)));
            switch (Type)
            {
                case WeaponType.Rocket:
                {
                    // fired: pod slams back, tips up, shakes itself still, then hangs its nose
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
                    // dish sweeps and shivers on a target, rails rise; fired: missile runs off its rail, rail whips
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
                    // barrels idle-turn; firing spins them up in a quarter second, each round kicks the gun, then wind down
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
                    // gate flips open, the mine is away, the next rolls down as it claps shut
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
                    // tap lever thrown, drum heaves and sloshes as it empties
                    float open = u < 0f ? 0f : u < 0.58f ? OutBack(Mathf.Clamp01(u / 0.1f)) : 1f - InOut((u - 0.58f) / 0.12f);
                    P("Lever").Pose(default, new Vector3(0f, 90f * open, 0f));
                    float slosh = u >= 0f ? Punch(u, 0.3f, 5f) : 0f;
                    P("Drum").Pose(new Vector3(0f, 0.014f * slosh, 0f), new Vector3(9f * slosh, 0f, 0f));
                    Jolt(0f, -4f * slosh);
                    if (At(0.02f) || At(0.14f) || At(0.26f)) FxBursts.Dust(Muzzle(), 0.9f, new Color(0.12f, 0.1f, 0.16f, 0.8f));
                    break;
                }
                case WeaponType.Shockwave:
                {
                    // rotor turns steadily; set off: arms fling out, toroid leaps off the column and rings down on it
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
                    // lit: both bottles ram forward on their cradles and hammer together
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
                    // held: claws grip the ring; raised: claws spring apart, ring spins up and lifts, core swells and is gone
                    float open = u < 0f ? -0.15f * d : OutBack(Mathf.Clamp01(u / 0.16f));
                    foreach (string claw in Claws) P(claw).Pose(default, new Vector3(0f, 0f, 40f * open));
                    spin = Mathf.Repeat(spin + (u < 0f ? 50f : 50f + 1700f * Mathf.Exp(-u * 3.5f)) * dt, 360f);
                    float rise = u < 0f ? 0f : OutBack(Mathf.Clamp01(u / 0.22f));
                    P("Ring").Pose(new Vector3(0f, 0.14f * rise, 0f), new Vector3(0f, spin, 0f), 1f + 0.45f * rise);
                    float core = u < 0f ? 1f + 0.06f * Mathf.Sin(h * 6f) : u < 0.12f ? 1f + 1.4f * (u / 0.12f) : 2.4f * (1f - Mathf.Clamp01((u - 0.12f) / 0.2f));
                    P("Core").Pose(new Vector3(0f, u < 0f ? 0f : 0.5f * OutCubic(Mathf.Clamp01(u / 0.3f)), 0f), default, Mathf.Max(0.001f, core));
                    // no burst of its own: the bubble swelling round the car is the moment (CombatRaceNet.Guard)
                    break;
                }
                case WeaponType.Emp:
                {
                    // dish lifts to aim; fired: thrown back on its trunnions, spike lunges out, rings flare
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
                    // gate turns round its crystal; used: ring whirls and swells; with nobody to swap with it only judders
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
                    // ramp swings up off the roof; fired: missile runs up the rails, ramp hammers down and springs back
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
                    // launcher bucks as the grapnel goes (CombatRaceNet flies it); drum pays the cable out and winds it back
                    spin = Mathf.Repeat(spin + DrumRate * dt, 360f);
                    P("Drum").Pose(default, new Vector3(spin, 0f, 0f));
                    float kick = u >= 0f ? Punch(u, 0.22f, 10f) : 0f;
                    Jolt(0.05f * kick, -5f * kick);
                    if (At(0f)) FxBursts.Dust(Muzzle(), 0.9f, new Color(0.9f, 0.9f, 0.92f, 0.5f));
                    break;
                }
                case WeaponType.Ghost:
                {
                    // ghost bobs and rattles the lid; let out: lid flies open, it shoots up long and thin, swells, gone into the car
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
                    if (At(0.04f)) FxBursts.Dust(Muzzle(), 0.9f, new Color(0.82f, 0.88f, 0.95f, 0.3f));
                    break;
                }
                case WeaponType.Smoke:
                {
                    // three stacks cough one after another, each flaring and kicking down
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
                    // charge ticks in its cage; dropped: clamp flies up, cage leaves the fork (the road box takes over), fork springs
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
                    // held: spring wound down under its cap; used: shoots past its length and rings out
                    float s;
                    if (u < 0f) s = Mathf.Lerp(1f, 0.68f, OutBack(Mathf.Clamp01((h - 0.15f) / 0.35f))) + 0.01f * Mathf.Sin(h * 45f) * Mathf.Clamp01(h - 0.5f);
                    else s = Mathf.Lerp(0.68f, 1f + 0.42f * Mathf.Exp(-u * 4.5f) * Mathf.Cos(u * Mathf.PI * 2f / 0.2f), Mathf.Clamp01(u / 0.04f));
                    P("Spring").Pose(default, default, new Vector3(1f, s, 1f));
                    P("Cap").Pose(new Vector3(0f, 0.27f * (s - 1f), 0f));
                    break;
                }
                case WeaponType.BoostThief:
                {
                    // magnet reaches out and buzzes, tank swelling as it fills; empty: only twitches and sags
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
                    // kit turns slowly; raised: glass spins twice in its fork, swells with a flash, whole kit whirls
                    yaw = Mathf.Repeat(yaw + (80f + (u >= 0f ? 700f * Mathf.Exp(-u * 3f) : 0f)) * dt, 360f);
                    float flip = u < 0f ? 8f * Mathf.Sin(h * 1.7f) : 720f * OutCubic(Mathf.Clamp01(u / 0.55f));
                    P("Glass").Pose(default, new Vector3(flip, 0f, 0f), u < 0f ? 1f : 1f + 0.45f * Bump(u, 0.4f));
                    if (At(0.05f)) FxBursts.Glint(Muzzle(), 2f);
                    break;
                }
                case WeaponType.Repair:
                {
                    // held: lid thrown open, the big spanner rocks in the box; used: it jumps out, works three nuts in jerks (the
                    // sound's ratchet), drops back in and the lid claps shut
                    float shut = u < 0.8f ? 1f - d : InOut((u - 0.8f) / 0.1f);
                    float clap = u > 0.9f ? Punch(u - 0.9f, 0.12f, 14f) : 0f;
                    P("Lid").Pose(default, new Vector3(112f * shut - 6f * clap, 0f, 0f));
                    var spanner = P("Spanner");
                    if (u < 0f) spanner.Pose(new Vector3(0f, 0.01f * Mathf.Sin(h * 3f), 0f), new Vector3(0f, 0f, 9f * Mathf.Sin(h * 2.2f)), Mathf.Max(0.001f, d));
                    else
                    {
                        float up = OutBack(Mathf.Clamp01(u / 0.14f)) * (1f - InOut((u - 0.66f) / 0.14f));
                        float turn = 0f;
                        for (int i = 0; i < 3; i++) turn += 120f * OutCubic(Mathf.Clamp01((u - 0.12f - 0.18f * i) / 0.13f));
                        float left = 1f - 0.999f * InOut((u - 0.7f) / 0.12f);
                        spanner.Pose(new Vector3(0f, 0.3f * up, 0f), new Vector3(0f, turn, 0f), left * (1f + 0.25f * Mathf.Clamp01(up)));
                        for (int i = 0; i < 3; i++)
                            if (At(0.14f + 0.18f * i)) FxBursts.Glint(Muzzle(), 1.1f);
                    }
                    Jolt(0f, 3f * clap);
                    break;
                }
            }
        }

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
