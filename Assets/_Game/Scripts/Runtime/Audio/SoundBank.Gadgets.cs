using System;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Combat power-up sounds (Resources/Sfx/name_1, _2...); with no takes they fall back to the old shared sound, or null (PlayAt/Play2D skip it)</summary>
    public static partial class SoundBank
    {
        static AudioClip TakeOr(string name, float pitchMin, float pitchMax, Func<AudioClip> fallback)
        {
            var set = Set(name, pitchMin, pitchMax, 0, null);
            return set.clips.Length > 0 ? Pick(set) : fallback?.Invoke();
        }

        public static AudioClip PickupBox => TakeOr("PickupBox", 0.97f, 1.04f, () => PowerUp);

        public static AudioClip RocketBlast => TakeOr("RocketBlast", 0.92f, 1.06f, () => Explosion);
        public static AudioClip HomingLaunch => TakeOr("HomingLaunch", 0.96f, 1.04f, () => Launch);
        public static AudioClip HomingLock => TakeOr("HomingLock", 0.99f, 1.01f, () => LockBeep);
        public static AudioClip LeaderLaunch => TakeOr("LeaderLaunch", 0.98f, 1.02f, () => Launch);
        public static AudioClip LeaderBlast => TakeOr("LeaderBlast", 0.95f, 1.03f, () => Explosion);

        public static AudioClip GunSpinUp => TakeOr("GunSpinUp", 0.97f, 1.03f, null);
        public static AudioClip EmpFire => TakeOr("EmpFire", 0.95f, 1.05f, () => Zap);
        public static AudioClip EmpHit => Zap;
        public static AudioClip Shockwave => TakeOr("Shockwave", 0.95f, 1.05f, () => Explosion);
        public static AudioClip HookThrow => TakeOr("HookThrow", 0.95f, 1.05f, () => Launch);
        public static AudioClip HookCatch => TakeOr("HookCatch", 0.95f, 1.05f, () => Clank);
        public static AudioClip HookMiss => TakeOr("HookMiss", 0.95f, 1.05f, () => Tap);
        public static AudioClip BoostSteal => TakeOr("BoostSteal", 0.96f, 1.04f, () => PowerUp);
        public static AudioClip BoostStealFail => TakeOr("BoostStealFail", 0.96f, 1.04f, () => Tap);
        public static AudioClip Teleport => TakeOr("Teleport", 0.96f, 1.04f, () => ShieldUp);
        public static AudioClip TeleportFail => TakeOr("TeleportFail", 0.96f, 1.04f, () => Zap);

        public static AudioClip MineArm => TakeOr("MineArm", 0.97f, 1.03f, null);
        public static AudioClip MineBlast => TakeOr("MineBlast", 0.94f, 1.05f, () => Explosion);
        public static AudioClip OilDrop => TakeOr("OilDrop", 0.94f, 1.06f, () => Tap);
        public static AudioClip OilSpin => TakeOr("OilSpin", 0.94f, 1.06f, null);
        public static AudioClip SmokeDrop => TakeOr("SmokeDrop", 0.95f, 1.05f, () => Backfire);
        public static AudioClip FakeBoxDrop => TakeOr("FakeBoxDrop", 0.95f, 1.05f, () => MineDrop);
        public static AudioClip FakeBoxBlast => TakeOr("FakeBoxBlast", 0.96f, 1.04f, () => Explosion);

        public static AudioClip ShieldBlock => TakeOr("ShieldBlock", 0.94f, 1.06f, null);
        public static AudioClip ShieldOff => TakeOr("ShieldOff", 0.97f, 1.03f, null);
        public static AudioClip GhostOn => TakeOr("GhostOn", 0.97f, 1.03f, () => ShieldUp);
        public static AudioClip GhostOff => TakeOr("GhostOff", 0.97f, 1.03f, null);
        public static AudioClip MirrorOn => TakeOr("MirrorOn", 0.97f, 1.03f, () => ShieldUp);
        public static AudioClip MirrorDeflect => TakeOr("MirrorDeflect", 0.95f, 1.05f, () => Clank);
        public static AudioClip MirrorOff => TakeOr("MirrorOff", 0.97f, 1.03f, null);
        public static AudioClip Nitro => TakeOr("Nitro", 0.97f, 1.03f, () => Launch);
        public static AudioClip Jump => TakeOr("Jump", 0.95f, 1.05f, () => Launch);
        public static AudioClip Repair => TakeOr("Repair", 0.98f, 1.03f, () => Ratchet);
        /// <summary>A rocket's motor in flight (loops)</summary>
        public static AudioClip RocketFly => TakeOr("RocketFly", 1f, 1f, null);
        public static AudioClip LeaderFly => TakeOr("LeaderFly", 1f, 1f, () => RocketFly);
        /// <summary>The guides' beep from the parking bay: bright and broken, so a blind driver hears which way it is</summary>
        public static AudioClip GuideBeep => TakeOr("GuideBeep", 1f, 1f, () => Beep);
        public static AudioClip GatePass => TakeOr("GatePass", 0.99f, 1.01f, () => Ding);
        public static AudioClip BoostPad => TakeOr("BoostPad", 0.96f, 1.05f, () => Launch);
        public static AudioClip JumpLand => TakeOr("JumpLand", 0.94f, 1.06f, () => Bump);
    }
}
