using System.Text;
using CarParty.Cars;
using CarParty.Networking;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Dev
{
    /// <summary>F3 shows the network overlay in editor and dev builds; F4 and F5 step simulated lag and loss (<see cref="NetSim"/>).</summary>
    public class NetOverlay : MonoBehaviour
    {
        const float RefreshSeconds = 0.5f;
        static readonly int[] LagSteps = { 0, 50, 100, 150, 250 };
        static readonly float[] LossSteps = { 0f, 1f, 3f, 5f };

        bool visible, commandLineApplied;
        float nextRefresh;
        readonly StringBuilder text = new();
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!Debug.isDebugBuild) return;
            var go = new GameObject("NetOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<NetOverlay>();
        }

        void Update()
        {
            if (!commandLineApplied && SteamBootstrap.IsReady)
            {
                commandLineApplied = true;
                NetSim.ApplyCommandLine();
            }

            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f3Key.wasPressedThisFrame) visible = !visible;
            if (!visible) return;
            if (keyboard.f4Key.wasPressedThisFrame) NetSim.Set(Next(LagSteps, NetSim.LagMs), NetSim.LossPercent);
            if (keyboard.f5Key.wasPressedThisFrame) NetSim.Set(NetSim.LagMs, Next(LossSteps, NetSim.LossPercent));
            if (keyboard.f6Key.wasPressedThisFrame) CopyLinkReport();
            if (Time.unscaledTime >= nextRefresh || keyboard.f4Key.wasPressedThisFrame || keyboard.f5Key.wasPressedThisFrame)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                Build();
            }
        }

        static int Next(int[] steps, int current)
        {
            for (int i = 0; i < steps.Length; i++)
                if (steps[i] > current) return steps[i];
            return steps[0];
        }

        static float Next(float[] steps, float current)
        {
            for (int i = 0; i < steps.Length; i++)
                if (steps[i] > current + 0.01f) return steps[i];
            return steps[0];
        }

        void Build()
        {
            text.Clear();
            var network = NetworkManager.Singleton;
            var transport = network ? network.NetworkConfig?.NetworkTransport : null;
            bool steam = transport is SteamNetworkingTransport;

            text.Append("NET  ");
            if (!network || !network.IsListening) text.Append("offline");
            else
            {
                text.Append(network.IsHost ? "host" : network.IsServer ? "server" : "client");
                text.Append(" | ").Append(steam ? "Steam" : transport ? transport.GetType().Name : "?");
                text.Append(" | tick ").Append(network.NetworkConfig.TickRate).Append(" Hz");
            }
            text.Append('\n');

            text.Append("sim  ");
            if (!SteamBootstrap.IsReady) text.Append("needs Steam");
            else if (network && network.IsListening && !steam) text.Append("Steam links only, not this one");
            else text.Append(NetSim.Active ? $"+{NetSim.LagMs} ms RTT, {NetSim.LossPercent:0.#}% loss" : "off");
            text.Append("   [F4 lag  F5 loss  F6 copy link report]\n");

            if (!network || !network.IsListening)
            {
                return;
            }

            // links: on the host one per client, on a client the one to the host
            text.Append("\nLINKS\n");
            if (transport is SteamNetworkingTransport steamTransport)
            {
                bool any = false;
                foreach (ulong id in steamTransport.LinkIds)
                {
                    if (!steamTransport.TryGetLinkStats(id, out var s)) continue;
                    any = true;
                    text.Append(Pad(LinkName(network, id), 12));
                    text.Append($"ping {s.Ping,4}  ");
                    text.Append($"q {Quality(s.QualityLocal)}/{Quality(s.QualityRemote)}  ");
                    text.Append(s.Relayed ? $"relay {s.RelayPop}" : s.Fast ? "direct LAN" : "direct");
                    text.Append($"\n            out {s.OutBytesPerSec / 1024f,5:0.0} kB/s {s.OutPacketsPerSec,4:0} p/s  ");
                    text.Append($"in {s.InBytesPerSec / 1024f,5:0.0} kB/s {s.InPacketsPerSec,4:0} p/s");
                    text.Append($"\n            queue {s.QueueMs,4:0} ms  reliable {s.PendingReliable} B pending, {s.UnackedReliable} B unacked");
                    if (s.Backlog > 0) text.Append($", backlog {s.Backlog}");
                    text.Append('\n');
                }
                if (!any) text.Append("  none\n");
            }
            else if (transport)
            {
                foreach (var client in network.ConnectedClientsIds)
                {
                    if (client == network.LocalClientId) continue;
                    text.Append(Pad(LinkName(network, client), 12)).Append($"rtt {transport.GetCurrentRtt(client),4}\n");
                }
                if (!network.IsServer) text.Append(Pad("host", 12)).Append($"rtt {transport.GetCurrentRtt(NetworkManager.ServerClientId),4}\n");
            }

            // other cars as shown here: how far their newest state is behind (view) and how long a shove sent from here takes to show (reply)
            text.Append("\nCARS (shown here)\n");
            bool anyCar = false;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || p.IsOwner) continue;
                var nt = p.GetComponent<CarNetworkTransform>();
                if (!nt || !nt.IsSpawned) continue;
                anyCar = true;
                text.Append(Pad(p.IsBot ? p.DisplayName + " (bot)" : p.DisplayName, 16));
                text.Append($"view {nt.ViewLag * 1000f,4:0} ms  reply {nt.ReplyLag * 1000f,4:0} ms\n");
            }
            if (!anyCar) text.Append("  none\n");

            var local = NetworkPlayer.Local;
            var car = local ? local.GetComponent<CarController>() : null;
            if (car) text.Append($"\nhit echo window {car.HitEchoWindow * 1000f:0} ms\n");
        }

        // F6: Steam's detailed report of every link (route, ICE candidates, why not direct) to the clipboard and the log
        static void CopyLinkReport()
        {
            var network = NetworkManager.Singleton;
            if (!network || !network.IsListening || network.NetworkConfig?.NetworkTransport is not SteamNetworkingTransport steam) return;
            var report = new StringBuilder();
            foreach (ulong id in steam.LinkIds)
                report.Append("=== ").Append(LinkName(network, id)).Append(" ===\n").Append(steam.DetailedStatus(id) ?? "(no report)").Append('\n');
            if (report.Length == 0) return;
            GUIUtility.systemCopyBuffer = report.ToString();
            Debug.Log("[NetOverlay] Link report (copied to clipboard):\n" + report);
        }

        static string LinkName(NetworkManager network, ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId && !network.IsServer) return "host";
            foreach (var p in NetworkPlayer.All)
                if (p && !p.IsBot && p.OwnerClientId == clientId) return p.DisplayName;
            return "client " + clientId;
        }

        static string Quality(float q) => q < 0f ? "?" : Mathf.RoundToInt(q * 100f) + "%";

        static string Pad(string s, int width)
        {
            if (s.Length > width - 1) s = s.Substring(0, width - 1);
            return s.PadRight(width);
        }

        void OnGUI()
        {
            if (!visible) return;
            style ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                padding = new RectOffset(10, 10, 8, 8),
                font = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Consolas", "Courier New" }, 13),
                normal = { textColor = Color.white },
                richText = false,
            };
            var content = new GUIContent(text.ToString());
            Vector2 size = style.CalcSize(content);
            GUI.Box(new Rect(12, 12, size.x, size.y), content, style);
        }
    }
}
