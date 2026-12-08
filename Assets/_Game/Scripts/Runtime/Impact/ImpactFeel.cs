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

        public static void Play(in ImpactEvent e, Viewer viewer)
        {
            if (viewer == Viewer.None) return;
            var tier = e.Tier;
            if (tier == ImpactTier.Touch)
            {
                // a touch shakes nothing, hands feel a faint tick
                if (viewer == Viewer.Driver) Rumble.Add(0.05f, 0.18f, 0.05f);
                return;
            }
            float scale = viewer == Viewer.Spectator ? 0.5f : 1f;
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
                case ImpactTier.Hit: Rumble.Add(0.25f + 0.3f * w, 0.25f, 0.09f); break;
                case ImpactTier.Smash: Rumble.Add(0.55f + 0.3f * w, 0.4f, 0.16f); break;
                default:
                    Rumble.Add(1f, 0.6f, 0.28f);
                    // crash over the engine: local cars dip for a quarter second (CS-05)
                    Audio.CarAudio.Duck(0.35f, 0.25f);
                    break;
            }
        }

        /// <summary>Trauma e adds to camera shake: 0 for a touch, then by equivalent speed.</summary>
        public static float Shake(in ImpactEvent e) =>
            e.Tier == ImpactTier.Touch ? 0f : Mathf.Clamp01(e.equivalent / 25f);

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
