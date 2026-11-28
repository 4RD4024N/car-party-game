using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The power-ups of the combat race (<see cref="CombatRaceMode"/>), in the order the models are listed.</summary>
    public enum WeaponType : byte
    {
        None,
        Rocket,     // straight and fast, bursts on whatever it meets
        Homing,     // locks on the nearest car ahead and chases it
        Gun,        // a few seconds of auto-aimed fire at the car ahead: shakes it and slows it down
        Mine,       // dropped behind, arms in a moment, throws a car in the air
        Oil,        // a slick dropped behind: cars crossing it spin out
        Shockwave,  // shoves every car close by away
        Nitro,      // a kick of speed and a full boost tank
        Shield,     // a few seconds immune to everything above
        Emp,        // zaps the car ahead: its controls turn backwards for a few seconds
        Teleport,   // locks on the car ahead (or behind) in reach and swaps places with it
        Leader,     // a missile that flies for the race's leader wherever it is (the second car, for the leader)
        Hook,       // hooks the car ahead: pulls the user up to it and drags it back a little
        Ghost,      // a few seconds through cars and untouched by everything that strikes
        Smoke,      // a cloud dropped behind: whoever drives into it can hardly see for a moment
        FakeBox,    // dropped behind: looks just like a "?" box, goes off like a mine
        Jump,       // the car leaps: over a mine, a slick, a fake box, a car in the way
        BoostThief, // drains the boost tank of the car ahead (or behind) into the user's own
        Mirror,     // a few seconds sending rockets back where they came from (an EMP, a theft too)
    }

    /// <summary>Names, colours and tuning shared by the mode (host) and the presentation (every machine).</summary>
    public static class Weapons
    {
        public const int Count = 18;

        /// <summary>
        /// The power-up's id on the wire: what a car's badge carries while it holds one (<see cref="FromName"/>), the same
        /// on every machine whatever its language. Not for the screen: <see cref="NameKey"/> is.
        /// </summary>
        public static string Name(WeaponType type) => type switch
        {
            WeaponType.Rocket => "ROKET",
            WeaponType.Homing => "GÜDÜMLÜ",
            WeaponType.Gun => "TARAMALI",
            WeaponType.Mine => "MAYIN",
            WeaponType.Oil => "YAĞ",
            WeaponType.Shockwave => "ŞOK",
            WeaponType.Nitro => "NİTRO",
            WeaponType.Shield => "KALKAN",
            WeaponType.Emp => "EMP",
            WeaponType.Teleport => "TELEPORT",
            WeaponType.Leader => "LİDER FÜZESİ",
            WeaponType.Hook => "KANCA",
            WeaponType.Ghost => "HAYALET",
            WeaponType.Smoke => "SİS",
            WeaponType.FakeBox => "SAHTE KUTU",
            WeaponType.Jump => "ZIPLA",
            WeaponType.BoostThief => "BOOST HIRSIZI",
            WeaponType.Mirror => "AYNA",
            _ => "",
        };

        /// <summary>The power-up's name in the language tables ("item.rocket"); null for None.</summary>
        public static string NameKey(WeaponType type) => type == WeaponType.None ? null : "item." + type.ToString().ToLowerInvariant();

        /// <summary>How to use it, a key of the language tables (its text names the actions, {Fire} / {FireBack}, never a key).</summary>
        public static string HintKey(WeaponType type) => type == WeaponType.None ? null : "item." + type.ToString().ToLowerInvariant() + ".hint";

        /// <summary>How to use it, in this machine's language (the action placeholders as text).</summary>
        [System.Obsolete("Use HintKey: the text belongs to the HUD, which draws the actions as the device in use has them.")]
        public static string Hint(WeaponType type) => type == WeaponType.None ? string.Empty : Loc.T(HintKey(type));

        /// <summary>
        /// The HUD's picture for it (UI/Resources/Icons); None where no picture fits yet - the slot shows its name instead.
        /// </summary>
        public static HudIcon Icon(WeaponType type) => type switch
        {
            WeaponType.Rocket => HudIcon.Rocket,
            WeaponType.Homing => HudIcon.Ring,
            WeaponType.Gun => HudIcon.Star,
            WeaponType.Mine => HudIcon.Mine,
            WeaponType.Oil => HudIcon.Paint,
            WeaponType.Shockwave => HudIcon.Explosion,
            WeaponType.Nitro => HudIcon.Boost,
            WeaponType.Shield => HudIcon.Shield,
            WeaponType.Leader => HudIcon.Crown,
            WeaponType.Ghost => HudIcon.Ghost,
            WeaponType.FakeBox => HudIcon.Bomb,
            WeaponType.BoostThief => HudIcon.Money,
            _ => HudIcon.None,
        };

        /// <summary>
        /// Aimed at a car, so forward ({Fire}) and back ({FireBack}) do different things: two slots on the HUD. The rest
        /// (dropped behind, used on oneself) do the same either way: one slot.
        /// </summary>
        public static bool AimsBothWays(WeaponType type) => type is WeaponType.Rocket or WeaponType.Homing or WeaponType.Gun
            or WeaponType.Emp or WeaponType.Teleport or WeaponType.Hook or WeaponType.BoostThief;

        /// <summary>Aimed at the nearest car in a cone: the HUD lights the slot while one is there to hit.</summary>
        public static bool NeedsTarget(WeaponType type, out float range, out float cone)
        {
            (range, cone) = type switch
            {
                WeaponType.Homing => (HomingRange, HomingCone),
                WeaponType.Gun => (GunRange, GunCone),
                WeaponType.Emp => (EmpRange, EmpCone),
                WeaponType.Teleport => (TeleportRange, TeleportCone),
                WeaponType.Hook => (HookRange, HookCone),
                WeaponType.BoostThief => (ThiefRange, ThiefCone),
                _ => (0f, 0f),
            };
            return range > 0f;
        }

        /// <summary>The power-up's colour (pickup glow, projectile trail, HUD).</summary>
        public static Color Color(WeaponType type) => type switch
        {
            WeaponType.Rocket => new Color(1f, 0.35f, 0.1f),
            WeaponType.Homing => new Color(0.95f, 0.15f, 0.55f),
            WeaponType.Gun => new Color(1f, 0.85f, 0.2f),
            WeaponType.Mine => new Color(0.9f, 0.1f, 0.1f),
            WeaponType.Oil => new Color(0.25f, 0.2f, 0.35f),
            WeaponType.Shockwave => new Color(0.3f, 0.6f, 1f),
            WeaponType.Nitro => new Color(0.2f, 0.95f, 1f),
            WeaponType.Shield => new Color(0.35f, 1f, 0.45f),
            WeaponType.Emp => new Color(0.72f, 0.35f, 1f),
            WeaponType.Teleport => new Color(0.2f, 1f, 0.78f),
            WeaponType.Leader => new Color(1f, 0.78f, 0.15f),
            WeaponType.Hook => new Color(0.75f, 0.78f, 0.85f),
            WeaponType.Ghost => new Color(0.78f, 0.9f, 1f),
            WeaponType.Smoke => new Color(0.55f, 0.55f, 0.58f),
            WeaponType.FakeBox => new Color(1f, 0.45f, 0.7f),
            WeaponType.Jump => new Color(0.55f, 1f, 0.3f),
            WeaponType.BoostThief => new Color(1f, 0.55f, 0.95f),
            WeaponType.Mirror => new Color(0.85f, 0.95f, 1f),
            _ => UnityEngine.Color.white,
        };

        /// <summary>How often each turns up in a pickup (the attacks a little more than the rest).</summary>
        public static float Weight(WeaponType type) => type switch
        {
            WeaponType.Rocket => 1.4f,
            WeaponType.Homing => 1f,
            WeaponType.Gun => 1.1f,
            WeaponType.Mine => 1.1f,
            WeaponType.Oil => 0.9f,
            WeaponType.Shockwave => 0.8f,
            WeaponType.Nitro => 1f,
            WeaponType.Shield => 0.8f,
            WeaponType.Emp => 0.9f,
            WeaponType.Teleport => 0.7f,
            WeaponType.Leader => 0.3f, // rare in a box: it is mostly the back of the field's, through "?" boxes
            WeaponType.Hook => 0.9f,
            WeaponType.Ghost => 0.7f,
            WeaponType.Smoke => 0.8f,
            WeaponType.FakeBox => 0.8f,
            WeaponType.Jump => 0.8f,
            WeaponType.BoostThief => 0.8f,
            WeaponType.Mirror => 0.6f,
            _ => 0f,
        };

        /// <summary>A random power-up by <see cref="Weight"/>, from <paramref name="roll"/> in 0..1.</summary>
        public static WeaponType Pick(float roll)
        {
            float total = 0f;
            for (int i = 1; i <= Count; i++) total += Weight((WeaponType)i);
            float at = roll * total;
            for (int i = 1; i <= Count; i++)
            {
                at -= Weight((WeaponType)i);
                if (at <= 0f) return (WeaponType)i;
            }
            return WeaponType.Rocket;
        }

        /// <summary>Between the power-up in hand and the spare one in a car's badge ("ROKET|MAYIN").</summary>
        public const char SpareMark = '|';

        /// <summary>A car's badge holding <paramref name="active"/> (what F / G use) and <paramref name="spare"/> (Q swaps them).</summary>
        public static string Badge(WeaponType active, WeaponType spare) =>
            active == WeaponType.None ? string.Empty : spare == WeaponType.None ? Name(active) : Name(active) + SpareMark + Name(spare);

        /// <summary>The power-up in hand a badge (<see cref="Badge"/>) stands for, or None.</summary>
        public static WeaponType FromName(string badge)
        {
            if (string.IsNullOrEmpty(badge)) return WeaponType.None;
            int mark = badge.IndexOf(SpareMark);
            return Parse(mark < 0 ? badge : badge.Substring(0, mark));
        }

        /// <summary>The spare power-up a badge carries (the second slot), or None.</summary>
        public static WeaponType SpareFromName(string badge)
        {
            if (string.IsNullOrEmpty(badge)) return WeaponType.None;
            int mark = badge.IndexOf(SpareMark);
            return mark < 0 ? WeaponType.None : Parse(badge.Substring(mark + 1));
        }

        static WeaponType Parse(string name)
        {
            for (int i = 1; i <= Count; i++)
                if (Name((WeaponType)i) == name) return (WeaponType)i;
            return WeaponType.None;
        }

        /// <summary>What a gun burst needs to land on a rocket in flight to shoot it down.</summary>
        public const int ShotHitPoints = 2;

        /// <summary>Two rockets in flight passing this close (m) blow each other up.</summary>
        public const float ShotCollideReach = 2.2f;

        /// <summary>
        /// Catch-up, for "?" boxes only (a box showing its power-up gives just that): what one gives a car at
        /// <paramref name="rank"/> (0 the leader .. 1 the last). The further back, the likelier it holds one of the strong
        /// ones (the leader missile, homing, shockwave, teleport, hook, shield, nitro); the leader gets what was drawn. <paramref name="roll"/> and
        /// <paramref name="pick"/> are random 0..1.
        /// </summary>
        public static WeaponType CatchUp(WeaponType shown, float rank, float roll, float pick)
        {
            if (roll >= CatchUpChance * Mathf.Clamp01(rank)) return shown;
            return pick < 0.2f ? WeaponType.Leader : pick < 0.38f ? WeaponType.Homing : pick < 0.5f ? WeaponType.Shockwave
                : pick < 0.64f ? WeaponType.Teleport : pick < 0.76f ? WeaponType.Hook : pick < 0.88f ? WeaponType.Shield : WeaponType.Nitro;
        }

        /// <summary>The last car's chance of a box turning strong (the leader's is 0).</summary>
        public const float CatchUpChance = 0.5f;

        // ---------- Tuning (metres, seconds, m/s) ----------

        public const float RocketSpeed = 52f, RocketLife = 3.5f;
        public const float HomingSpeed = 44f, HomingLife = 6f, HomingTurn = 140f, HomingRange = 160f, HomingCone = 75f;
        public const float ProjectileHitRadius = 2.6f, SplashRadius = 5f, FlyHeight = 1.5f;
        public const float GunTime = 2.5f, GunRange = 70f, GunCone = 35f, GunTick = 0.12f;
        public const float MineArm = 0.6f, MineLife = 40f, MineRadius = 3.2f;
        public const float OilLife = 25f, OilRadius = 4.5f;
        public const float ShockRadius = 16f;
        public const float ShieldTime = 6f;
        public const float PickupRadius = 2.8f, PickupRespawn = 8f;
        /// <summary>
        /// What strikes a car, measured from its body (its shape, roof and nose: <see cref="Blasts.BodyDistance"/>) rather
        /// than its middle: a box taken, a rocket's hit, a mine, the slick, the smoke, the splash and the shockwave reach
        /// this far (m) past the body. About the old reaches from the middle for an everyday car; a van is met at its
        /// roof and a long car at its nose.
        /// </summary>
        public const float PickupReach = 0.9f, ProjectileReach = 0.5f, MineReach = 1.2f, OilReach = OilRadius - 1.2f,
            SmokeReach = SmokeRadius - 1.5f, SplashReach = 4f, ShockReach = ShockRadius - 2f;
        /// <summary>Share of boxes that hide what they hold ("?"): you learn it when you take it.</summary>
        public const float MysteryChance = 0.3f;
        public const float EmpTime = 4f, EmpRange = 80f, EmpCone = 40f;
        /// <summary>The teleport: how far (m) and how wide (degrees off the nose or the tail) it finds a car to swap with.</summary>
        public const float TeleportRange = 90f, TeleportCone = 35f;
        /// <summary>The leader missile: its speed (m/s) and how long it flies before it gives up.</summary>
        public const float LeaderSpeed = 58f, LeaderLife = 16f;
        /// <summary>The hook: its reach (m) and cone; how hard it pulls the user (m/s, at most) and what of its speed the hooked car keeps.</summary>
        public const float HookRange = 70f, HookCone = 30f, HookPull = 16f, HookDrag = 0.72f;
        public const float GhostTime = 3.5f;
        /// <summary>The smoke: the cloud's size (m), how long it stands (s), how long a car that drove into it is blinded (s).</summary>
        public const float SmokeRadius = 7f, SmokeLife = 10f, SmokeBlind = 2.5f;
        public const float FakeBoxLife = 40f;
        /// <summary>The jump: the leap's upward speed (m/s).</summary>
        public const float JumpUp = 9f;
        public const float ThiefRange = 70f, ThiefCone = 40f;
        public const float MirrorTime = 4.5f;
    }
}
