using Unity.Netcode;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>A client's link to the host as the player should hear of it: slow, losing packets, or through a relay. A short spike is not shown and a warning does not flicker</summary>
    public sealed class LinkHealth
    {
        public const int BadPing = 150;      // ms
        const int FinePing = 125;            // ms: a warning stays until it is back under this
        const float BadLoss = 0.03f, FineLoss = 0.015f;
        const float ShowAfter = 2f, HideAfter = 3f; // s
        // links start on the relay and often find a direct route a moment later
        const float RelaySettle = 10f, RelayNoticeSeconds = 6f;
        const float ReadEvery = 0.5f;        // s

        // on after ShowAfter of bad, off after HideAfter of fine; in between it stays as it is
        struct Latch
        {
            public bool On;
            float since;

            public void Step(bool bad, bool fine, float dt)
            {
                since = (On ? fine : bad) ? since + dt : 0f;
                if (since < (On ? HideAfter : ShowAfter)) return;
                On = !On;
                since = 0f;
            }
        }

        Latch slow, lossy;
        float relayedFor, noticeLeft = RelayNoticeSeconds, lastRead;

        public int Ping { get; private set; }
        public int LossPercent { get; private set; }
        public bool Relayed { get; private set; }
        public bool HighPing => slow.On;
        public bool Losing => lossy.On;
        /// <summary>Once per link: it settled on the relay.</summary>
        public bool RelayNotice => Relayed && relayedFor >= RelaySettle && noticeLeft > 0f;

        public void Reset()
        {
            slow = lossy = default;
            relayedFor = 0f;
            noticeLeft = RelayNoticeSeconds;
            Ping = LossPercent = 0;
            Relayed = false;
        }

        /// <summary>Reads the link twice a second; true when it did. <paramref name="visible"/>: the player can see the notice now.</summary>
        public bool Refresh(NetworkManager network, bool visible)
        {
            if (!network || !network.IsConnectedClient || network.IsServer || network.NetworkConfig?.NetworkTransport == null)
            {
                Reset();
                lastRead = Time.unscaledTime;
                return false;
            }
            float dt = Time.unscaledTime - lastRead;
            if (dt < ReadEvery) return false;
            lastRead = Time.unscaledTime;

            var transport = network.NetworkConfig.NetworkTransport;
            int ping = (int)transport.GetCurrentRtt(NetworkManager.ServerClientId);
            float delivered = -1f;
            bool relayed = false;
            var inner = transport is LagTransport lag ? lag.Inner : transport;
            // over plain UDP only the trip time is known
            if (!(inner is HybridTransport { ClientIsDirect: true })
                && HybridTransport.SteamOf(inner) is SteamNetworkingTransport steam
                && steam.TryGetLinkStats(NetworkManager.ServerClientId, out var stats))
            {
                delivered = Worse(stats.QualityLocal, stats.QualityRemote);
                relayed = stats.Relayed;
            }
            // a frozen frame is not a second of bad link
            Step(Mathf.Min(dt, 2f * ReadEvery), ping, delivered, relayed, visible);
            return true;
        }

        /// <summary><paramref name="delivered"/>: 0..1 of packets that arrive, negative when unknown.</summary>
        public void Step(float dt, int ping, float delivered, bool relayed, bool visible)
        {
            float loss = delivered < 0f ? 0f : 1f - Mathf.Clamp01(delivered);
            Ping = ping;
            LossPercent = Mathf.RoundToInt(loss * 100f);
            slow.Step(ping > BadPing, ping < FinePing, dt);
            lossy.Step(loss > BadLoss, loss < FineLoss, dt);
            if (RelayNotice && visible) noticeLeft -= dt;
            Relayed = relayed;
            relayedFor = relayed ? relayedFor + dt : 0f;
        }

        static float Worse(float a, float b) => a < 0f ? b : b < 0f ? a : Mathf.Min(a, b);
    }
}
