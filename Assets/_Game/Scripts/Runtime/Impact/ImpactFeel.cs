using CarParty.Cameras;
using CarParty.Controls;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>How a hit feels to the player in it (docs/IMPACT_PLAN.md section 8): camera shake by energy, lens widening on a crash, gamepad rumble. Local player only; spectating gets half and no rumble.</summary>
    public static class ImpactFeel
    {
        public enum Viewer
        {
            /// <summary>Not this machine's car nor the one it watches: nothing.</summary>
            None,
            /// <summary>This machine's car took the hit (or gave it).</summary>
            Driver,
            /// <summary>The car this machine's camera watches (spectating).</summary>
            Spectator,
        }

        /// <param name="gave">The viewer's car is the one that hit <paramref name="e"/>'s: the blow came from the other side.</param>
        public static void Play(in ImpactEvent e, Viewer viewer, bool gave = false)
        {
            if (viewer == Viewer.None) return;
            var tier = e.Tier;
            float scale = viewer == Viewer.Spectator ? 0.5f : 1f;
            // the car is knocked one way, the view lags the other: where the blow came from
            float nudge = Nudge(e);
            if (nudge > 0f) CameraShake.Push(gave ? e.normal : -e.normal, nudge * scale);
            if (tier == ImpactTier.Touch)
            {
                // a touch shakes nothing, hands feel a tick
                if (viewer == Viewer.Driver && e.other != ImpactOther.Weapon) Rumble.Add(0.1f, 0.3f, 0.07f);
                return;
            }
            CameraShake.Add(Shake(e) * scale);
            // a smash or worse sends a ring through the picture; the shake setting tames it with the rest
            if (tier >= ImpactTier.Smash)
                Fx.ScreenFeel.Shock(e.point, Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(ImpactEvent.SmashFrom, 28f, e.equivalent)) * scale
                                             * GraphicsOptions.Shake.Value);
            if (tier == ImpactTier.Wreck && GraphicsOptions.Shake.Value > 0f)
                DrivingCameraMotion.Pulse(Mathf.Lerp(3f, 6f, Mathf.InverseLerp(ImpactEvent.WreckFrom, 28f, e.equivalent)) * scale
                                          * GraphicsOptions.Shake.Value, 0.11f);
            if (viewer != Viewer.Driver) return;
            float w = e.Weight;
            switch (tier)
            {
                case ImpactTier.Hit: Rumble.Add(0.35f + 0.5f * w, 0.35f, 0.11f); break;
                case ImpactTier.Smash: Rumble.Add(0.55f + 0.3f * w, 0.4f, 0.16f); break;
                default:
                    Rumble.Add(1f, 0.6f, 0.28f);
                    // crash over the engine: local cars dip for a quarter second (CS-05)
                    Audio.CarAudio.Duck(0.35f, 0.25f);
                    break;
            }
        }

        /// <summary>Trauma e adds to camera shake: 0 for a touch, then by equivalent speed. The shake shows its square (CameraShake), so in proportion to the speed a light hit was lost: the power makes what shows rise about evenly.</summary>
        public static float Shake(in ImpactEvent e) =>
            e.Tier == ImpactTier.Touch ? 0f : Mathf.Pow(Mathf.Clamp01(e.equivalent / 25f), 0.6f);

        /// <summary>Shove (0..1) e gives the view along the blow: a touch a little one, a wreck a whole one; none for weapon knocks and light props.</summary>
        public static float Nudge(in ImpactEvent e) =>
            e.other == ImpactOther.Weapon || !(e.equivalent >= 0.7f) ? 0f : Mathf.Lerp(0.12f, 1f, Mathf.InverseLerp(0.7f, 20f, e.equivalent));

        /// <summary>This machine looks at that car: its own, or the one it spectates.</summary>
        public static bool Watches(Players.NetworkPlayer car)
        {
            var local = Players.NetworkPlayer.Local;
            if (local && car == local) return true;
            var cam = Camera.main ? Camera.main.GetComponent<ChaseCamera>() : null;
            return cam && cam.SpectatedPlayer == car;
        }

        /// <summary>Who on this machine feels a hit on hitCar given by otherCar.</summary>
        public static Viewer ViewerOf(Players.NetworkPlayer hitCar, Players.NetworkPlayer otherCar)
        {
            var local = Players.NetworkPlayer.Local;
            if (local && (hitCar == local || otherCar == local)) return Viewer.Driver;
            var cam = Camera.main ? Camera.main.GetComponent<ChaseCamera>() : null;
            var watched = cam ? cam.SpectatedPlayer : null;
            if (watched && (hitCar == watched || otherCar == watched)) return Viewer.Spectator;
            return Viewer.None;
        }
    }
}
