using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Red vignette while this machine's car holds a bomb, pulsing faster as the fuse burns down.</summary>
    public sealed class BombHud
    {
        // beat quickens over the fuse's last seconds
        const float UrgentSeconds = 10f;

        float flash;
        bool wasCarrying;

        public VisualElement Vignette { get; }

        public BombHud()
        {
            Vignette = Make(new VisualElement(), "cp-layer", "bomb-vignette");
            Vignette.pickingMode = PickingMode.Ignore;
            Vignette.style.opacity = 0f;
        }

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
