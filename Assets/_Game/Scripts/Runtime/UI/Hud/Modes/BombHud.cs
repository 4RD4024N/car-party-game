using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The bomb's own HUD piece (task M-04; UI_HUD_PLAN 7, row 5): a red vignette round the screen while this machine's
    /// car holds a bomb - a bright flash the moment it lands, then a glow that beats faster as the fuse burns down.
    /// Everything else the bomb shows (the fuse bar, the throw slot, the tower's bombs) comes through the shared
    /// zones. From <see cref="BombMode.HudCarrying"/>, replicated; nothing for any other mode.
    /// </summary>
    public sealed class BombHud
    {
        // The beat quickens over the fuse's last this many seconds.
        const float UrgentSeconds = 10f;

        float flash;
        bool wasCarrying;

        /// <summary>The vignette: goes low in the HUD, under everything else.</summary>
        public VisualElement Vignette { get; }

        public BombHud()
        {
            Vignette = Make(new VisualElement(), "cp-layer", "bomb-vignette");
            Vignette.pickingMode = PickingMode.Ignore;
            Vignette.style.opacity = 0f;
        }

        /// <summary>Every frame.</summary>
        /// <param name="mode">The mode being played (null outside a round).</param>
        public void Refresh(GameMode mode, NetworkPlayer local)
        {
            float seconds = 0f;
            bool carrying = mode is BombMode bomb && bomb.HudCarrying(local, out seconds);
            if (carrying && !wasCarrying) flash = 1f;
            wasCarrying = carrying;
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 1.4f);
            float glow = 0f;
            if (carrying)
            {
                float urgency = 1f - Mathf.Clamp01(seconds / UrgentSeconds);
                float rate = Mathf.Lerp(3f, 14f, urgency * urgency);
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * rate);
                glow = Mathf.Lerp(0.25f, 0.45f, urgency) + beat * Mathf.Lerp(0.08f, 0.35f, urgency);
            }
            float opacity = Mathf.Max(flash, glow);
            Show(Vignette, opacity > 0.01f);
            Vignette.style.opacity = opacity;
        }
    }
}
