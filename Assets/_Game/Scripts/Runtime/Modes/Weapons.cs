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
        /// Catch-up, for "?" boxes only (a box showing its power-up gives just that): what one gives a car getting
        /// <paramref name="help"/> (0 the leader .. 1 far behind, <see cref="CombatCatchUp.ItemHelp"/>). The more help, the
        /// likelier it holds one of the strong ones (<see cref="Strong"/>); the leader gets what was drawn. A car with
        /// nobody behind it (<paramref name="alone"/>) and any help never gets what only strikes behind (a mine, oil,
        /// smoke, a fake box): that box turns strong instead. <paramref name="roll"/> and <paramref name="pick"/> are
        /// random 0..1.
        /// </summary>
        public static WeaponType CatchUp(WeaponType shown, float help, bool alone, float roll, float pick)
        {
            help = Mathf.Clamp01(help);
            if (help <= 0f) return shown;
            bool wasted = alone && StrikesBehindOnly(shown);
            if (!wasted && roll >= CatchUpChance * help) return shown;
            return Strong(help, pick);
        }

        /// <summary>
        /// A strong power-up for a car getting <paramref name="help"/>: close behind, a mix of what wins a fight in the
        /// pack (the leader missile, homing, shockwave, teleport, hook, shield, nitro); far behind
        /// (<see cref="CombatCatchUp.FarHelp"/> or more), what closes a gap with nobody near - nitro, the leader missile,
        /// homing, the teleport.
        /// </summary>
        public static WeaponType Strong(float help, float pick)
        {
            if (help >= CombatCatchUp.FarHelp)
                return pick < 0.35f ? WeaponType.Nitro : pick < 0.6f ? WeaponType.Leader : pick < 0.8f ? WeaponType.Homing : WeaponType.Teleport;
            return pick < 0.2f ? WeaponType.Leader : pick < 0.38f ? WeaponType.Homing : pick < 0.5f ? WeaponType.Shockwave
                : pick < 0.64f ? WeaponType.Teleport : pick < 0.76f ? WeaponType.Hook : pick < 0.88f ? WeaponType.Shield : WeaponType.Nitro;
        }

        /// <summary>Only ever strikes a car behind (dropped on the road): nothing to a car with nobody behind it.</summary>
        public static bool StrikesBehindOnly(WeaponType type) =>
            type is WeaponType.Mine or WeaponType.Oil or WeaponType.Smoke or WeaponType.FakeBox;

        /// <summary>A "?" box's chance of turning strong for a car at full help (the leader's is 0).</summary>
        public const float CatchUpChance = 0.75f;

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

    /// <summary>
    /// The combat race's catch-up within a race (host): how much help a car gets by how far (m along the road) it is
    /// behind the first car still racing - none for that one, nothing within <see cref="GapStart"/>, full from
    /// <see cref="GapFull"/> - and what the help does: better "?" boxes (<see cref="Weapons.CatchUp"/>), more of them,
    /// boxes back sooner and easier to take, hits that throw it less, and a stronger boost that fills sooner
    /// (<see cref="Players.NetworkPlayer.ModeHelp"/>). The values are the effect at full help, scaled down with it.
    /// </summary>
    public static class CombatCatchUp
    {
        /// <summary>Metres behind the lead where help starts, and where it is full.</summary>
        public const float GapStart = 30f, GapFull = 260f;
        /// <summary>From this much help on, a car is "far behind": the strong power-ups it gets are the ones that close a gap alone.</summary>
        public const float FarHelp = 0.6f;
        /// <summary>The last car of a bunched field still gets this share of help for its "?" boxes per place behind (rank 0..1), as before.</summary>
        public const float RankHelp = 2f / 3f;
        /// <summary>A box taken comes back this share sooner while a car getting full help is near (<see cref="ApproachRange"/>).</summary>
        public const float RespawnCut = 0.65f;
        /// <summary>How near (m) a car must be to a taken box for its help to bring the box back sooner and decide what it shows.</summary>
        public const float ApproachRange = 150f;
        /// <summary>A box brought back for a car getting full help hides what it holds ("?") this much more often.</summary>
        public const float MysteryBonus = 0.5f;
        /// <summary>Extra reach (m) to take a box.</summary>
        public const float ReachBonus = 0.8f;
        /// <summary>The share taken off a hit: its push, lift and spin, the speed it takes, an EMP's seconds.</summary>
        public const float HitCut = 0.35f;
        /// <summary>Nobody this close (m) behind: the car is alone at the back (a mine dropped would strike nobody).</summary>
        public const float AloneBehind = 60f;

        /// <summary>The help, 0 .. 1, for a car <paramref name="gapMetres"/> behind the lead (eased in).</summary>
        public static float Help(float gapMetres) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GapStart, GapFull, gapMetres));

        /// <summary>The help a "?" box gives with: the gap's, or for the back of a bunched field its place (<paramref name="rank"/> 0 .. 1).</summary>
        public static float ItemHelp(float help, float rank) => Mathf.Max(Mathf.Clamp01(help), RankHelp * Mathf.Clamp01(rank));

        /// <summary>A hit's push, lift, spin (and an EMP's seconds) times this.</summary>
        public static float HitScale(float help) => 1f - HitCut * Mathf.Clamp01(help);

        /// <summary>The speed a hit leaves (<paramref name="keepSpeed"/>), with the help: a share of what it takes given back.</summary>
        public static float Keep(float keepSpeed, float help) => Mathf.Lerp(keepSpeed, 1f, HitCut * Mathf.Clamp01(help));

        /// <summary>Seconds until a taken box comes back, with the help of the cars near it.</summary>
        public static float Respawn(float help) => Weapons.PickupRespawn * (1f - RespawnCut * Mathf.Clamp01(help));

        /// <summary>The chance a box brought back for a car with this help is a "?" box.</summary>
        public static float Mystery(float help) => Mathf.Min(1f, Weapons.MysteryChance + MysteryBonus * Mathf.Clamp01(help));
    }
}
