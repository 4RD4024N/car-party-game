using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The arrest gauge over the bottom middle: a robber's own while cops hold it, for a cop that of the robber being held nearby, or the bag a robber is loading (<see cref="GameMode.HudBust"/>).</summary>
    public sealed class BustGauge : VisualElement
    {
        static readonly Color Plate = new(0.047f, 0.067f, 0.11f, 0.86f), Red = new(0.9f, 0.22f, 0.27f), Hot = new(1f, 0.45f, 0.4f), Blue = new(0.24f, 0.55f, 1f), Gold = new(1f, 0.74f, 0.2f);

        readonly Label caption;
        readonly VisualElement fill;
        float shown;
        HudGaugeLook last;

        public BustGauge()
        {
            AddToClassList("bust-gauge");
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.Center;
            style.marginBottom = 14f;
            caption = HudFormat.NewLabel("hud-text", "personal-main");
            caption.style.fontSize = 40f;
            var bar = HudFormat.Make(new VisualElement());
            bar.style.width = 440f;
            bar.style.height = 24f;
            bar.style.backgroundColor = Plate;
            bar.style.paddingLeft = bar.style.paddingRight = bar.style.paddingTop = bar.style.paddingBottom = 4f;
            fill = HudFormat.Make(new VisualElement());
            fill.style.height = Length.Percent(100f);
            bar.Add(fill);
            Add(caption);
            Add(bar);
            style.display = DisplayStyle.None;
        }

        /// <summary>Per frame; hidden while nobody is held.</summary>
        public void Refresh(GameMode mode, NetworkPlayer local)
        {
            float gauge = 0f;
            HudText text = default;
            var look = HudGaugeLook.Theirs;
            bool held = mode && local && mode.HudBust(local, out gauge, out text, out look);
            if (look != last) shown = 0f;
            last = look;
            // the host tells in steps: run between them
            shown = held ? shown <= 0f ? gauge : Mathf.MoveTowards(shown, gauge, Time.deltaTime * 0.7f) : 0f;
            HudFormat.Show(this, held);
            if (held) Set(shown, text.Render(), look, Time.time);
        }

        public void Set(float share, string text, HudGaugeLook look, float time)
        {
            HudFormat.Set(caption, text);
            fill.style.width = Length.Percent(Mathf.Clamp01(share) * 100f);
            // the robber's own beats faster the fuller it is
            float beat = look == HudGaugeLook.Danger ? 0.5f + 0.5f * Mathf.Sin(time * Mathf.Lerp(6f, 16f, share)) : 0f;
            fill.style.backgroundColor = look switch { HudGaugeLook.Danger => Color.Lerp(Red, Hot, beat), HudGaugeLook.Work => Gold, _ => Blue };
        }
    }
}
