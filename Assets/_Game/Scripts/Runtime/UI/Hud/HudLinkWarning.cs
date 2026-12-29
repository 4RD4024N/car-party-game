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
            Set(text, Words(bad, link.HighPing, link.Losing, link.Ping, link.LossPercent));
        }

#if UNITY_EDITOR
        /// <summary>The UI gallery: a slow link that also loses packets.</summary>
        internal void Preview(int ping, int loss)
        {
            Show(this, true);
            AddToClassList("link-warning--bad");
            Set(text, Words(true, ping > 0, loss > 0, ping, loss));
        }
#endif

        // what it means first, then the number
        static string Words(bool bad, bool slow, bool losing, int ping, int loss)
        {
            if (!bad) return Loc.T("net.link.relay", ("a", ping));
            string words = Loc.T("net.link.bad");
            if (slow) words += " · " + Loc.T("net.link.ping", ("a", ping));
            if (losing) words += " · " + Loc.T("net.link.loss", ("a", loss));
            return words;
        }
    }
}
