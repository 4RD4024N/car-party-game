using CarParty.Localization;
using CarParty.Networking;
using Unity.Netcode;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Signal bars and a few words while this client's link to the host is bad (<see cref="LinkHealth"/>).</summary>
    public sealed class HudLinkWarning : VisualElement
    {
        readonly LinkHealth link = new();
        readonly Label text;

        public HudLinkWarning()
        {
            Make(this, "link-warning");
            var bars = Make(new VisualElement(), "link-bars");
            for (int i = 1; i <= 3; i++) bars.Add(Make(new VisualElement(), "link-bar", "link-bar--" + i));
            Add(bars);
            text = NewLabel("feed-text", "link-text");
            Add(text);
            Show(this, false);
        }

        public void Refresh(bool visible)
        {
            link.Refresh(NetworkManager.Singleton, visible);
            bool bad = link.HighPing || link.Losing;
            bool shown = visible && (bad || link.RelayNotice);
            Show(this, shown);
            if (!shown) return;
            EnableInClassList("link-warning--bad", bad);
            Set(text, Words(bad));
        }

        string Words(bool bad)
        {
            if (!bad) return Loc.T("net.link.relay", ("a", link.Ping));
            string words = link.HighPing ? Loc.T("net.link.ping", ("a", link.Ping)) : string.Empty;
            if (link.Losing) words += (words.Length > 0 ? " · " : string.Empty) + Loc.T("net.link.loss", ("a", link.LossPercent));
            if (link.Relayed) words += " · " + Loc.T("net.link.relayed");
            return words;
        }
    }
}
