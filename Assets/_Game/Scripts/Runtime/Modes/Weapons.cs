using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The power-ups of the combat race (<see cref="CombatRaceMode"/>), in the order the models are listed.</summary>
    public enum WeaponType : byte
    {
        None,
        Rocket,
        Homing,
        Gun,        // auto-aimed fire at the car ahead for a few seconds
        Mine,       // dropped behind, arms after a moment
        Oil,
        Shockwave,
        Nitro,
        Shield,
        Emp,        // controls turn backwards for a few seconds
        Teleport,   // swaps places with the car ahead or behind
        Leader,     // flies for the race leader (the second car, for the leader)
        Hook,       // pulls the user up to the car ahead
        Ghost,      // a few seconds through cars
        Smoke,
        FakeBox,    // looks like a "?" box, goes off like a mine
        Jump,
        BoostThief, // drains the boost tank of the car ahead
        Mirror,     // sends rockets back, an EMP and a theft too
        Repair,     // the car as new, an EMP over, half a boost tank
    }

    /// <summary>Names, colours and tuning shared by the mode (host) and the presentation (every machine).</summary>
    public static class Weapons
    {
        public const int Count = 19;

        /// <summary>The power-up's id on the wire (a car's badge carries it), same on every machine whatever the language. Not for the screen: see <see cref="NameKey"/>.</summary>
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
            WeaponType.Repair => "TAMİR",
            _ => "",
        };

        /// <summary>The power-up's name in the language tables ("item.rocket"); null for None.</summary>
        public static string NameKey(WeaponType type) => type == WeaponType.None ? null : "item." + type.ToString().ToLowerInvariant();

        /// <summary>Language table key of the usage hint; its text names actions as {Fire} / {FireBack}.</summary>
        public static string HintKey(WeaponType type) => type == WeaponType.None ? null : "item." + type.ToString().ToLowerInvariant() + ".hint";

        [System.Obsolete("Use HintKey: the text belongs to the HUD, which draws the actions as the device in use has them.")]
        public static string Hint(WeaponType type) => type == WeaponType.None ? string.Empty : Loc.T(HintKey(type));

        /// <summary>The HUD icon (UI/Resources/Icons); None where no picture fits yet, and the slot shows the name.</summary>
        public static HudIcon Icon(WeaponType type) => type switch
        {
            WeaponType.Rocket => HudIcon.Rocket,
            WeaponType.Homing => HudIcon.Homing,
            WeaponType.Gun => HudIcon.Gun,
            WeaponType.Mine => HudIcon.Mine,
            WeaponType.Oil => HudIcon.Oil,
            WeaponType.Shockwave => HudIcon.Shockwave,
            WeaponType.Nitro => HudIcon.Nitro,
            WeaponType.Shield => HudIcon.Shield,
            WeaponType.Emp => HudIcon.Emp,
            WeaponType.Teleport => HudIcon.Teleport,
            WeaponType.Leader => HudIcon.Crown,
            WeaponType.Hook => HudIcon.Hook,
            WeaponType.Ghost => HudIcon.Ghost,
            WeaponType.Smoke => HudIcon.Smoke,
            WeaponType.FakeBox => HudIcon.FakeBox,
            WeaponType.Jump => HudIcon.Jump,
            WeaponType.BoostThief => HudIcon.BoostThief,
            WeaponType.Mirror => HudIcon.Mirror,
            WeaponType.Repair => HudIcon.Repair,
            _ => HudIcon.None,
        };

        /// <summary>The item's colour as the HUD's card wears it: bright enough to read on the dark plate (oil and smoke are near black).</summary>
        public static Color HudTint(WeaponType type)
        {
            var c = Color(type);
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak < 0.85f) c = UnityEngine.Color.Lerp(c * (0.85f / Mathf.Max(peak, 0.05f)), UnityEngine.Color.white, 0.25f);
            c.a = 1f;
            return c;
        }

        /// <summary>Aimed at a car: forward ({Fire}) and back ({FireBack}) differ, so two HUD slots. The rest do the same either way.</summary>
        public static bool AimsBothWays(WeaponType type) => type is WeaponType.Rocket or WeaponType.Homing or WeaponType.Gun
            or WeaponType.Emp or WeaponType.Teleport or WeaponType.Hook or WeaponType.BoostThief;

        /// <summary>Aimed at the nearest car in a cone; the HUD lights the slot while one is in it.</summary>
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
            WeaponType.Repair => new Color(0.1f, 0.82f, 0.42f),
            _ => UnityEngine.Color.white,
        };

        /// <summary>Pickup odds, attacks a little higher.</summary>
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
            WeaponType.Leader => 0.3f, // rare: mostly goes to the back of the field
            WeaponType.Hook => 0.9f,
            WeaponType.Ghost => 0.7f,
            WeaponType.Smoke => 0.8f,
            WeaponType.FakeBox => 0.8f,
            WeaponType.Jump => 0.8f,
            WeaponType.BoostThief => 0.8f,
            WeaponType.Mirror => 0.6f,
            WeaponType.Repair => 0.8f,
            _ => 0f,
        };

        /// <summary>Weighted pick; roll is 0..1.</summary>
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

        /// <summary>Separates the power-up in hand from the spare in a car's badge ("ROKET|MAYIN").</summary>
        public const char SpareMark = '|';

        /// <summary>Badge text for the active power-up (F / G) and the spare (Q swaps them).</summary>
        public static string Badge(WeaponType active, WeaponType spare) =>
            active == WeaponType.None ? string.Empty : spare == WeaponType.None ? Name(active) : Name(active) + SpareMark + Name(spare);

        public static WeaponType FromName(string badge)
        {
            if (string.IsNullOrEmpty(badge)) return WeaponType.None;
            int mark = badge.IndexOf(SpareMark);
            return Parse(mark < 0 ? badge : badge.Substring(0, mark));
        }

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

        /// <summary>Gun burst hits needed to shoot down a rocket in flight.</summary>
        public const int ShotHitPoints = 2;

        /// <summary>Rockets in flight this close (m) blow each other up.</summary>
        public const float ShotCollideReach = 2.2f;

        /// <summary>Catch-up for "?" boxes only: more help (0 leader .. 1 far behind) makes a strong power-up likelier</summary>
        public static WeaponType CatchUp(WeaponType shown, float help, bool alone, float roll, float pick)
        {
            help = Mathf.Clamp01(help);
            if (help <= 0f) return shown;
            bool wasted = alone && StrikesBehindOnly(shown);
            if (!wasted && roll >= CatchUpChance * help) return shown;
            return Strong(help, pick);
        }

        /// <summary>Strong power-up for a helped car; gap-closers from <see cref="CombatCatchUp.FarHelp"/> up.</summary>
        public static WeaponType Strong(float help, float pick)
        {
            if (help >= CombatCatchUp.FarHelp)
                return pick < 0.35f ? WeaponType.Nitro : pick < 0.6f ? WeaponType.Leader : pick < 0.8f ? WeaponType.Homing : WeaponType.Teleport;
            return pick < 0.2f ? WeaponType.Leader : pick < 0.38f ? WeaponType.Homing : pick < 0.5f ? WeaponType.Shockwave
                : pick < 0.64f ? WeaponType.Teleport : pick < 0.76f ? WeaponType.Hook : pick < 0.88f ? WeaponType.Shield : WeaponType.Nitro;
        }

        /// <summary>Only strikes a car behind it (dropped on the road).</summary>
        public static bool StrikesBehindOnly(WeaponType type) =>
            type is WeaponType.Mine or WeaponType.Oil or WeaponType.Smoke or WeaponType.FakeBox;

        /// <summary>Chance a "?" box turns strong at full help (the leader's is 0).</summary>
        public const float CatchUpChance = 0.75f;

        // metres, seconds, m/s

        public const float RocketSpeed = 52f, RocketLife = 3.5f;
        public const float HomingSpeed = 44f, HomingLife = 6f, HomingTurn = 240f, HomingRange = 160f, HomingCone = 75f;
        public const float ProjectileHitRadius = 2.6f, SplashRadius = 5f, FlyHeight = 1.0f;
        public const float GunTime = 2.5f, GunRange = 70f, GunCone = 35f, GunTick = 0.12f;
        public const float MineArm = 0.6f, MineLife = 40f, MineRadius = 3.2f;
        public const float OilLife = 25f, OilRadius = 4.5f;
        public const float ShockRadius = 16f;
        public const float ShieldTime = 6f;
        public const float PickupRadius = 2.8f, PickupRespawn = 8f;
        /// <summary>Reach (m) past a car's body (<see cref="Blasts.BodyDistance"/>) rather than its middle, so a van is met at its roof and a long car at its nose.</summary>
        public const float PickupReach = 0.9f, ProjectileReach = 1.0f, MineReach = 1.2f, OilReach = OilRadius - 1.2f,
            SmokeReach = SmokeRadius - 1.5f, SplashReach = 4f, ShockReach = ShockRadius - 2f;
        /// <summary>Share of boxes that hide what they hold ("?").</summary>
        public const float MysteryChance = 0.3f;
        public const float EmpTime = 4f, EmpRange = 80f, EmpCone = 40f;
        /// <summary>Teleport: range (m) and cone (degrees off the nose or tail).</summary>
        public const float TeleportRange = 90f, TeleportCone = 35f;
        /// <summary>Leader missile: speed off the car, cruising and closing in (m/s), flight time (s). Even the slowest beats a boosting car.</summary>
        public const float LeaderSpeed = 80f, LeaderCruise = 130f, LeaderClose = 95f, LeaderLife = 16f;

        /// <summary>The leader missile's speed (m/s) at <paramref name="age"/> s of flight and <paramref name="distance"/> m from its car: slower at the end, so it can turn into it. Same on the host and in the show.</summary>
        public static float LeaderPace(float age, float distance) =>
            Mathf.Min(Mathf.Lerp(LeaderSpeed, LeaderCruise, age / 0.7f), Mathf.Lerp(LeaderClose, LeaderCruise, (distance - 30f) / 60f));

        /// <summary>Repair: share of the boost tank it gives.</summary>
        public const float RepairBoost = 0.5f;
        /// <summary>Hook: range (m), cone, max pull on the user (m/s) and the share of speed the hooked car keeps.</summary>
        public const float HookRange = 70f, HookCone = 30f, HookPull = 16f, HookDrag = 0.72f;
        public const float GhostTime = 3.5f;
        /// <summary>Smoke: radius (m), life (s) and how long a car that drove in is blinded (s).</summary>
        public const float SmokeRadius = 7f, SmokeLife = 10f, SmokeBlind = 2.5f;
        public const float FakeBoxLife = 40f;
        /// <summary>Jump upward speed (m/s).</summary>
        public const float JumpUp = 9f;
        public const float ThiefRange = 70f, ThiefCone = 40f;
        public const float MirrorTime = 4.5f;
    }

    /// <summary>Combat race catch-up (host): help grows with the gap behind the first car still racing; the constants are the effect at full help.</summary>
    public static class CombatCatchUp
    {
        /// <summary>Metres behind the lead where help starts and where it is full.</summary>
        public const float GapStart = 30f, GapFull = 260f;
        /// <summary>From this help on a car is "far behind" and gets gap-closing power-ups.</summary>
        public const float FarHelp = 0.6f;
        /// <summary>Help share per place behind for the back of a bunched field's "?" boxes (rank 0..1).</summary>
        public const float RankHelp = 2f / 3f;
        /// <summary>A taken box returns this share sooner near a car getting full help.</summary>
        public const float RespawnCut = 0.65f;
        /// <summary>Distance (m) within which a car's help affects a taken box.</summary>
        public const float ApproachRange = 150f;
        /// <summary>Extra chance a box brought back for a helped car hides what it holds.</summary>
        public const float MysteryBonus = 0.5f;
        /// <summary>Extra reach (m) to take a box.</summary>
        public const float ReachBonus = 0.8f;
        /// <summary>Share taken off a hit: push, lift, spin, speed taken, EMP seconds.</summary>
        public const float HitCut = 0.35f;
        /// <summary>Nobody this close (m) behind: the car is alone at the back.</summary>
        public const float AloneBehind = 60f;

        /// <summary>0..1 help for a car gapMetres behind the lead, eased in.</summary>
        public static float Help(float gapMetres) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GapStart, GapFull, gapMetres));

        /// <summary>The gap's help, or for the back of a bunched field its rank-based help.</summary>
        public static float ItemHelp(float help, float rank) => Mathf.Max(Mathf.Clamp01(help), RankHelp * Mathf.Clamp01(rank));

        public static float HitScale(float help) => 1f - HitCut * Mathf.Clamp01(help);

        /// <summary>Speed a hit leaves: a share of what it takes is given back.</summary>
        public static float Keep(float keepSpeed, float help) => Mathf.Lerp(keepSpeed, 1f, HitCut * Mathf.Clamp01(help));

        public static float Respawn(float help) => Weapons.PickupRespawn * (1f - RespawnCut * Mathf.Clamp01(help));

        public static float Mystery(float help) => Mathf.Min(1f, Weapons.MysteryChance + MysteryBonus * Mathf.Clamp01(help));
    }
}
