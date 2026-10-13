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
    }

    /// <summary>Names, colours and tuning shared by the mode (host) and the presentation (every machine).</summary>
    public static class Weapons
    {
        public const int Count = 9;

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
            _ => "",
        };

        /// <summary>How to use it, for the HUD.</summary>
        public static string Hint(WeaponType type) => type switch
        {
            WeaponType.Rocket => "F ileri · G geri at",
            WeaponType.Homing => "F: öndekine kilitlen · G: arkadakine",
            WeaponType.Gun => "F: öndekini tara · G: arkadakini",
            WeaponType.Mine => "F/G: arkaya bırak",
            WeaponType.Oil => "F/G: arkaya dök",
            WeaponType.Shockwave => "F/G: etrafındakileri savur",
            WeaponType.Nitro => "F/G: ateşle",
            WeaponType.Shield => "F/G: kalkanı aç",
            WeaponType.Emp => "F: öndekinin kontrollerini ters çevir · G: arkadakinin",
            _ => "",
        };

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

        /// <summary>The power-up a badge (<see cref="Name"/>) stands for, or None.</summary>
        public static WeaponType FromName(string badge)
        {
            for (int i = 1; i <= Count; i++)
                if (Name((WeaponType)i) == badge) return (WeaponType)i;
            return WeaponType.None;
        }

        /// <summary>
        /// Catch-up: what a box gives a car at <paramref name="rank"/> (0 the leader .. 1 the last). The further back,
        /// the likelier the box turns into one of the strong ones (homing, shockwave, shield, nitro); the leader gets
        /// what the box shows. <paramref name="roll"/> and <paramref name="pick"/> are random 0..1.
        /// </summary>
        public static WeaponType CatchUp(WeaponType shown, float rank, float roll, float pick)
        {
            if (roll >= CatchUpChance * Mathf.Clamp01(rank)) return shown;
            return pick < 0.4f ? WeaponType.Homing : pick < 0.65f ? WeaponType.Shockwave : pick < 0.85f ? WeaponType.Shield : WeaponType.Nitro;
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
        /// <summary>Share of boxes that hide what they hold ("?"): you learn it when you take it.</summary>
        public const float MysteryChance = 0.3f;
        public const float EmpTime = 4f, EmpRange = 80f, EmpCone = 40f;
    }
}
