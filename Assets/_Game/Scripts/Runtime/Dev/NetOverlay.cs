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

        bool visible, commandLineApplied, steamApplied;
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
            if (!commandLineApplied)
            {
                commandLineApplied = true;
                NetSim.ApplyCommandLine();
            }
            // Steam can come up after the command line was read
            if (!steamApplied && SteamBootstrap.IsReady)
            {
                steamApplied = true;
                if (NetSim.Active) NetSim.ApplyToSteam();
            }

            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f3Key.wasPressedThisFrame) visible = !visible;
            if (!visible) return;
            if (keyboard.f4Key.wasPressedThisFrame) NetSim.Set(Next(LagSteps, NetSim.LagMs), NetSim.LossPercent);
            if (keyboard.f5Key.wasPressedThisFrame) NetSim.Set(NetSim.LagMs, Next(LossSteps, NetSim.LossPercent));
            if (keyboard.f6Key.wasPressedThisFrame) CopyLinkReport();
            if (keyboard.f7Key.wasPressedThisFrame) CrashStats.Reset();
            if (keyboard.f8Key.wasPressedThisFrame)
            {
                if (keyboard.shiftKey.isPressed) ProxyLead.OwnerTripEnabled = !ProxyLead.OwnerTripEnabled;
                else NextLeadMode();
            }
            if (keyboard.f10Key.wasPressedThisFrame)
            {
                CarController.LooseProxies = !CarController.LooseProxies;
                CrashStats.Reset();
            }
            if (Time.unscaledTime >= nextRefresh || keyboard.f4Key.wasPressedThisFrame || keyboard.f5Key.wasPressedThisFrame
                || keyboard.f7Key.wasPressedThisFrame || keyboard.f8Key.wasPressedThisFrame || keyboard.f10Key.wasPressedThisFrame)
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
            bool lagged = transport is LagTransport;
            if (transport is LagTransport wrapper) transport = wrapper.Inner;
            var hybrid = transport as HybridTransport;
            bool steam = HybridTransport.SteamOf(transport) != null;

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
            text.Append(NetSim.Active ? $"+{NetSim.LagMs} ms RTT, {NetSim.LossPercent:0.#}% loss" : "off");
            if (NetSim.Active && network && network.IsListening && (!steam && !lagged || hybrid && hybrid.ClientIsDirect)) text.Append(" (not on this link)");
            text.Append("   [F4 lag  F5 loss  F6 copy link report  F7 clear crashes]\n");

            if (!network || !network.IsListening)
            {
                return;
            }

            // direct UDP beside Steam: on the host whether its router forwards the port, on a client which way it went
            if (hybrid)
            {
                if (network.IsServer) text.Append("direct ").Append(SessionManager.Instance ? SessionManager.Instance.DirectStatus ?? "-" : "-").Append('\n');
                else text.Append("route  ").Append(hybrid.ClientRouteName).Append('\n');
            }

            // links: on the host one per client, on a client the one to the host
            text.Append("\nLINKS\n");
            if (hybrid && network.IsServer)
            {
                foreach (var client in network.ConnectedClientsIds)
                {
                    if (client == network.LocalClientId || !hybrid.IsDirect(client)) continue;
                    text.Append(Pad(LinkName(network, client), 12)).Append($"rtt {hybrid.GetCurrentRtt(client),4}  direct UDP\n");
                }
            }
            if (hybrid && hybrid.ClientIsDirect)
                text.Append(Pad("host", 12)).Append($"rtt {hybrid.GetCurrentRtt(NetworkManager.ServerClientId),4}  direct UDP\n");
            else if (HybridTransport.SteamOf(transport) is SteamNetworkingTransport steamTransport)
            {
                bool any = false;
                foreach (ulong id in steamTransport.LinkIds)
                {
                    if (!steamTransport.TryGetLinkStats(id, out var s)) continue;
                    any = true;
                    ulong shownId = id;
                    if (hybrid && network.IsServer && hybrid.TryOuterOfSteam(id, out ulong outerId)) shownId = outerId;
                    text.Append(Pad(LinkName(network, shownId), 12));
                    text.Append($"ping {s.Ping,4}  ");
                    text.Append($"q {Quality(s.QualityLocal)}/{Quality(s.QualityRemote)}  ");
                    text.Append(s.Relayed ? $"relay {s.RelayPop}" : s.Fast ? "direct LAN" : "direct");
                    text.Append($"\n            out {s.OutBytesPerSec / 1024f,5:0.0} kB/s {s.OutPacketsPerSec,4:0} p/s  ");
                    text.Append($"in {s.InBytesPerSec / 1024f,5:0.0} kB/s {s.InPacketsPerSec,4:0} p/s");
                    text.Append($"\n            queue {s.QueueMs,4:0} ms  reliable {s.PendingReliable} B pending, {s.UnackedReliable} B unacked");
                    if (s.Backlog > 0) text.Append($", backlog {s.Backlog}");
                    text.Append('\n');
                }
                if (!any && !(hybrid && network.IsServer && network.ConnectedClientsIds.Count > 1)) text.Append("  none\n");
            }
            else if (transport)
            {
                foreach (var client in network.ConnectedClientsIds)
                {
                    if (client == network.LocalClientId) continue;
                    text.Append(Pad(LinkName(network, client), 12)).Append($"rtt {network.NetworkConfig.NetworkTransport.GetCurrentRtt(client),4}\n");
                }
                if (!network.IsServer) text.Append(Pad("host", 12)).Append($"rtt {network.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId),4}\n");
            }

            // other cars as shown here: how far their newest state is behind (view) and how long a shove sent from here takes to show (reply)
            text.Append("\nCARS (shown here)   trip: ").Append(ProxyLead.OwnerTripEnabled ? "both links" : "own link twice (old)").Append("   [Shift+F8 switch]\n");
            bool anyCar = false;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || p.IsOwner) continue;
                var nt = p.GetComponent<CarNetworkTransform>();
                if (!nt || !nt.IsSpawned) continue;
                anyCar = true;
                text.Append(Pad(p.IsBot ? p.DisplayName + " (bot)" : p.DisplayName, 16));
                text.Append($"ping {p.Ping,4}  trip {nt.OneWay * 1000f,4:0} ms  view {nt.ViewLag * 1000f,4:0} ms  reply {nt.ReplyLag * 1000f,4:0} ms\n");
            }
            if (!anyCar) text.Append("  none\n");

            var local = NetworkPlayer.Local;
            var car = local ? local.GetComponent<CarController>() : null;
            if (car) text.Append($"\nhit echo window {car.HitEchoWindow * 1000f:0} ms\n");

            // car-on-car crashes as this machine saw them (F7 clears)
            text.Append("\nCRASHES\n");
            int looseNow = 0;
            foreach (var c in CarController.All)
                if (c && c.Loose) looseNow++;
            text.Append("other cars: ").Append(CarController.LooseProxies ? "physical around a touch" : "kinematic (old)")
                .Append($"   [F10 switch]   now {looseNow}, times {CrashStats.Loosened}\n");
            text.Append($"seen here {CrashStats.SeenHere}   seen there first {CrashStats.SeenThereFirst}\n");
            text.Append($"their report: dropped {CrashStats.ReportDropped}, topped up {CrashStats.ReportToppedUp}");
            if (CrashStats.ReportDropped + CrashStats.ReportToppedUp > 0) text.Append($" (after {CrashStats.BothGapMs:0} ms)");
            text.Append('\n');
            text.Append($"only there {CrashStats.ReportOnly}");
            if (CrashStats.ReportOnly > 0) text.Append($" (felt ~{CrashStats.ReportOnlyLateMs:0} ms late)");
            text.Append('\n');
            text.Append($"gap here, ignored: crashes {CrashStats.ReportAcrossGap}, pushes {CrashStats.PushAcrossGap} (pushes felt {CrashStats.PushFelt})\n");
            text.Append($"snaps {CrashStats.Snaps} ({CrashStats.SnapsAfterCrash} after a crash)");
            if (CrashStats.PeakCount > 0) text.Append($"   off after crash avg {CrashStats.PeakErrorMetres:0.00} m");
            text.Append('\n');

            // where other cars were shown against where their owners had them (F8 switches the prediction and clears)
            text.Append("\nPREDICTION  ").Append(LeadModeName).Append("   [F8 switch]\n");
            text.Append(CrashStats.LeadCount > 0
                ? $"off by avg {CrashStats.LeadErrorCm:0} cm, worst {CrashStats.LeadErrorMaxCm:0} cm ({CrashStats.LeadCount} states)\n"
                : "no moving cars checked yet\n");
        }

        static string LeadModeName => !ProxyLead.CurveEnabled ? "straight (old)" : ProxyLead.DriveEnabled ? "arc + controls" : "arc only";

        // arc + controls -> arc only -> straight -> ..., counts cleared so each is measured on its own
        static void NextLeadMode()
        {
            if (ProxyLead.CurveEnabled && ProxyLead.DriveEnabled) ProxyLead.DriveEnabled = false;
            else if (ProxyLead.CurveEnabled) ProxyLead.CurveEnabled = false;
            else ProxyLead.CurveEnabled = ProxyLead.DriveEnabled = true;
            CrashStats.Reset();
        }

        // F6: Steam's detailed report of every link (route, ICE candidates, why not direct) to the clipboard and the log
        static void CopyLinkReport()
        {
            var network = NetworkManager.Singleton;
            if (!network || !network.IsListening || HybridTransport.SteamOf(network.NetworkConfig?.NetworkTransport) is not SteamNetworkingTransport steam) return;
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
