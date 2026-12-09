using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>NGO transport over Steam Networking Sockets (P2P through Valve's relay, no port forwarding). The client connects to the host's SteamID.</summary>
    public class SteamNetworkingTransport : NetworkTransport
    {
        const int ServerId = 0;
        const int MaxMessagesPerPoll = 64;

        readonly struct PendingEvent
        {
            public readonly NetworkEvent Type;
            public readonly ulong ClientId;

            public PendingEvent(NetworkEvent type, ulong clientId)
            {
                Type = type;
                ClientId = clientId;
            }
        }

        /// <summary>Host to connect to; set before <see cref="NetworkManager.StartClient"/>.</summary>
        public ulong TargetSteamId { get; set; }

        public override ulong ServerClientId => ServerId;
        public override bool IsSupported => SteamBootstrap.IsReady;

        readonly Queue<PendingEvent> pendingEvents = new();
        readonly Dictionary<ulong, HSteamNetConnection> clientToConnection = new();
        readonly Dictionary<HSteamNetConnection, ulong> connectionToClient = new();
        readonly IntPtr[] messagePointers = new IntPtr[MaxMessagesPerPoll];
        readonly Queue<(ulong clientId, byte[] data)> receivedMessages = new();
        // reliable messages Steam's full send buffer refused, oldest first; NGO never resends once the transport has one, so a lost car re-entering the world would stay lost
        readonly Dictionary<HSteamNetConnection, Queue<byte[]>> backlogs = new();

        Callback<SteamNetConnectionStatusChangedCallback_t> statusChangedCallback;
        HSteamListenSocket listenSocket = HSteamListenSocket.Invalid;
        HSteamNetPollGroup pollGroup = HSteamNetPollGroup.Invalid;
        HSteamNetConnection serverConnection = HSteamNetConnection.Invalid;
        bool isServer;
        ulong nextClientId = 1;

        IntPtr sendBuffer = IntPtr.Zero;
        int sendBufferSize;

        public override void Initialize(NetworkManager networkManager = null)
        {
            statusChangedCallback ??= Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnConnectionStatusChanged);
        }

        public override bool StartServer()
        {
            if (!SteamBootstrap.IsReady) return false;
            isServer = true;
            listenSocket = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            pollGroup = SteamNetworkingSockets.CreatePollGroup();
            return listenSocket != HSteamListenSocket.Invalid;
        }

        public override bool StartClient()
        {
            if (!SteamBootstrap.IsReady || TargetSteamId == 0) return false;
            isServer = false;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(new CSteamID(TargetSteamId));
            serverConnection = SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, null);
            return serverConnection != HSteamNetConnection.Invalid;
        }

        void OnConnectionStatusChanged(SteamNetConnectionStatusChangedCallback_t data)
        {
            var connection = data.m_hConn;
            switch (data.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (isServer && data.m_info.m_hListenSocket == listenSocket)
                    {
                        if (SteamNetworkingSockets.AcceptConnection(connection) != EResult.k_EResultOK)
                            SteamNetworkingSockets.CloseConnection(connection, 0, "Accept failed", false);
                        else
                            SteamNetworkingSockets.SetConnectionPollGroup(connection, pollGroup);
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (isServer)
                    {
                        ulong clientId = nextClientId++;
                        clientToConnection[clientId] = connection;
                        connectionToClient[connection] = clientId;
                        pendingEvents.Enqueue(new PendingEvent(NetworkEvent.Connect, clientId));
                    }
                    else if (connection == serverConnection)
                    {
                        pendingEvents.Enqueue(new PendingEvent(NetworkEvent.Connect, ServerClientId));
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    if (isServer)
                    {
                        if (connectionToClient.TryGetValue(connection, out ulong clientId))
                        {
                            RemoveClient(clientId);
                            pendingEvents.Enqueue(new PendingEvent(NetworkEvent.Disconnect, clientId));
                        }
                    }
                    else if (connection == serverConnection)
                    {
                        serverConnection = HSteamNetConnection.Invalid;
                        pendingEvents.Enqueue(new PendingEvent(NetworkEvent.Disconnect, ServerClientId));
                    }
                    backlogs.Remove(connection);
                    SteamNetworkingSockets.CloseConnection(connection, 0, null, false);
                    break;
            }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            receiveTime = Time.realtimeSinceStartup;
            payload = default;
            clientId = 0;

            if (pendingEvents.Count > 0)
            {
                var pending = pendingEvents.Dequeue();
                clientId = pending.ClientId;
                return pending.Type;
            }

            if (receivedMessages.Count == 0) ReceiveBatch();
            if (receivedMessages.Count > 0)
            {
                var message = receivedMessages.Dequeue();
                clientId = message.clientId;
                payload = new ArraySegment<byte>(message.data);
                return NetworkEvent.Data;
            }

            return NetworkEvent.Nothing;
        }

        void ReceiveBatch()
        {
            // every frame, so what waits leaves even when nothing new is sent
            FlushBacklogs();
            int count;
            if (isServer)
            {
                if (pollGroup == HSteamNetPollGroup.Invalid) return;
                count = SteamNetworkingSockets.ReceiveMessagesOnPollGroup(pollGroup, messagePointers, MaxMessagesPerPoll);
            }
            else
            {
                if (serverConnection == HSteamNetConnection.Invalid) return;
                count = SteamNetworkingSockets.ReceiveMessagesOnConnection(serverConnection, messagePointers, MaxMessagesPerPoll);
            }

            for (int i = 0; i < count; i++)
            {
                var message = SteamNetworkingMessage_t.FromIntPtr(messagePointers[i]);
                ulong sender = ServerClientId;
                if (!isServer || connectionToClient.TryGetValue(message.m_conn, out sender))
                {
                    var data = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, data, 0, message.m_cbSize);
                    receivedMessages.Enqueue((sender, data));
                }
                SteamNetworkingMessage_t.Release(messagePointers[i]);
            }
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            var connection = isServer
                ? clientToConnection.GetValueOrDefault(clientId, HSteamNetConnection.Invalid)
                : serverConnection;
            if (connection == HSteamNetConnection.Invalid || payload.Count == 0) return;

            bool reliable = networkDelivery is not (NetworkDelivery.Unreliable or NetworkDelivery.UnreliableSequenced);
            if (reliable && backlogs.TryGetValue(connection, out var backlog) && backlog.Count > 0)
            {
                FlushBacklog(connection, backlog);
                // still no room: behind the ones waiting, to keep the order
                if (backlog.Count > 0)
                {
                    backlog.Enqueue(payload.AsSpan().ToArray());
                    return;
                }
            }

            int flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle : Constants.k_nSteamNetworkingSend_UnreliableNoNagle;
            var result = SendNow(connection, payload, flags);
            if (result == EResult.k_EResultLimitExceeded)
            {
                // unreliable: the next update replaces it
                if (!reliable) return;
                if (!backlogs.TryGetValue(connection, out backlog)) backlogs[connection] = backlog = new Queue<byte[]>();
                backlog.Enqueue(payload.AsSpan().ToArray());
            }
            else if (result != EResult.k_EResultOK && result != EResult.k_EResultIgnored)
                Debug.LogWarning($"[SteamTransport] Send to {clientId} failed: {result}");
        }

        EResult SendNow(HSteamNetConnection connection, ArraySegment<byte> payload, int flags)
        {
            EnsureSendBuffer(payload.Count);
            Marshal.Copy(payload.Array, payload.Offset, sendBuffer, payload.Count);
            return SteamNetworkingSockets.SendMessageToConnection(connection, sendBuffer, (uint)payload.Count, flags, out _);
        }

        void FlushBacklogs()
        {
            foreach (var (connection, backlog) in backlogs)
                if (backlog.Count > 0) FlushBacklog(connection, backlog);
        }

        // oldest first until Steam's buffer is full again
        void FlushBacklog(HSteamNetConnection connection, Queue<byte[]> backlog)
        {
            while (backlog.Count > 0)
            {
                var result = SendNow(connection, new ArraySegment<byte>(backlog.Peek()), Constants.k_nSteamNetworkingSend_ReliableNoNagle);
                if (result == EResult.k_EResultLimitExceeded) return;
                if (result != EResult.k_EResultOK && result != EResult.k_EResultIgnored)
                    Debug.LogWarning($"[SteamTransport] Queued send failed: {result}");
                backlog.Dequeue();
            }
        }

        void EnsureSendBuffer(int size)
        {
            if (sendBufferSize >= size) return;
            if (sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(sendBuffer);
            sendBufferSize = Mathf.NextPowerOfTwo(size);
            sendBuffer = Marshal.AllocHGlobal(sendBufferSize);
        }

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (!clientToConnection.TryGetValue(clientId, out var connection)) return;
            RemoveClient(clientId);
            backlogs.Remove(connection);
            SteamNetworkingSockets.CloseConnection(connection, 0, "Disconnected by host", true);
        }

        public override void DisconnectLocalClient()
        {
            if (serverConnection == HSteamNetConnection.Invalid) return;
            backlogs.Remove(serverConnection);
            SteamNetworkingSockets.CloseConnection(serverConnection, 0, "Client left", true);
            serverConnection = HSteamNetConnection.Invalid;
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            var connection = isServer
                ? clientToConnection.GetValueOrDefault(clientId, HSteamNetConnection.Invalid)
                : serverConnection;
            if (connection == HSteamNetConnection.Invalid) return 0;

            var status = new SteamNetConnectionRealTimeStatus_t();
            var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            SteamNetworkingSockets.GetConnectionRealTimeStatus(connection, ref status, 0, ref lanes);
            return (ulong)Mathf.Max(0, status.m_nPing);
        }

        /// <summary>A link's numbers for the dev overlay.</summary>
        public struct LinkStats
        {
            public int Ping;                    // ms
            public float QualityLocal, QualityRemote; // 0..1 of packets delivered, -1 unknown
            public float OutBytesPerSec, InBytesPerSec, OutPacketsPerSec, InPacketsPerSec;
            public int PendingReliable, UnackedReliable, Backlog;
            public float QueueMs;
            public bool Relayed, Fast;
            public string RelayPop;             // Valve relay the traffic goes through, empty when direct
        }

        /// <summary>The clients' ids on the host, the host's on a client.</summary>
        public IEnumerable<ulong> LinkIds
        {
            get
            {
                if (isServer)
                    foreach (var id in clientToConnection.Keys) yield return id;
                else if (serverConnection != HSteamNetConnection.Invalid) yield return ServerClientId;
            }
        }

        public bool TryGetLinkStats(ulong clientId, out LinkStats stats)
        {
            stats = default;
            var connection = isServer
                ? clientToConnection.GetValueOrDefault(clientId, HSteamNetConnection.Invalid)
                : serverConnection;
            if (connection == HSteamNetConnection.Invalid || !SteamBootstrap.IsReady) return false;

            var status = new SteamNetConnectionRealTimeStatus_t();
            var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            if (SteamNetworkingSockets.GetConnectionRealTimeStatus(connection, ref status, 0, ref lanes) != EResult.k_EResultOK) return false;
            stats.Ping = status.m_nPing;
            stats.QualityLocal = status.m_flConnectionQualityLocal;
            stats.QualityRemote = status.m_flConnectionQualityRemote;
            stats.OutBytesPerSec = status.m_flOutBytesPerSec;
            stats.InBytesPerSec = status.m_flInBytesPerSec;
            stats.OutPacketsPerSec = status.m_flOutPacketsPerSec;
            stats.InPacketsPerSec = status.m_flInPacketsPerSec;
            stats.PendingReliable = status.m_cbPendingReliable;
            stats.UnackedReliable = status.m_cbSentUnackedReliable;
            stats.QueueMs = status.m_usecQueueTime.m_SteamNetworkingMicroseconds / 1000f;
            stats.Backlog = backlogs.TryGetValue(connection, out var backlog) ? backlog.Count : 0;

            if (SteamNetworkingSockets.GetConnectionInfo(connection, out var info))
            {
                stats.Relayed = (info.m_nFlags & Constants.k_nSteamNetworkConnectionInfoFlags_Relayed) != 0;
                stats.Fast = (info.m_nFlags & Constants.k_nSteamNetworkConnectionInfoFlags_Fast) != 0;
                stats.RelayPop = stats.Relayed ? PopName(info.m_idPOPRelay.m_SteamNetworkingPOPID) : "";
            }
            return true;
        }

        /// <summary>Steam's own report on a link: route, ICE candidates and why a direct route was or wasn't used.</summary>
        public string DetailedStatus(ulong clientId)
        {
            var connection = isServer
                ? clientToConnection.GetValueOrDefault(clientId, HSteamNetConnection.Invalid)
                : serverConnection;
            if (connection == HSteamNetConnection.Invalid || !SteamBootstrap.IsReady) return null;
            SteamNetworkingSockets.GetDetailedConnectionStatus(connection, out string report, 16 * 1024);
            return $"ICE setting on this link: {ConfigInt(connection, ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable)}"
                   + " (-1 user default, 0 off, 2 private, 4 public, 6 both)\n" + report;
        }

        static string ConfigInt(HSteamNetConnection connection, ESteamNetworkingConfigValue key)
        {
            IntPtr value = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                ulong size = sizeof(int);
                var result = SteamNetworkingUtils.GetConfigValue(key, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Connection,
                    (IntPtr)(long)connection.m_HSteamNetConnection, out _, value, ref size);
                return result >= ESteamNetworkingGetConfigValueResult.k_ESteamNetworkingGetConfigValue_OK
                    ? Marshal.ReadInt32(value).ToString() : result.ToString();
            }
            finally { Marshal.FreeHGlobal(value); }
        }

        // a POP id is its 3-4 letter code packed into an int, e.g. "fra"
        static string PopName(uint id)
        {
            if (id == 0) return "?";
            Span<char> chars = stackalloc char[4];
            int n = 0;
            for (int shift = 24; shift >= 0; shift -= 8)
            {
                char c = (char)((id >> shift) & 0xff);
                if (c != 0) chars[n++] = c;
            }
            return new string(chars.Slice(0, n));
        }

        /// <summary>Every open connection (for per-connection config such as the dev network simulator).</summary>
        internal IEnumerable<HSteamNetConnection> Connections
        {
            get
            {
                if (isServer)
                    foreach (var connection in clientToConnection.Values) yield return connection;
                else if (serverConnection != HSteamNetConnection.Invalid) yield return serverConnection;
            }
        }

        public override void Shutdown()
        {
            if (SteamBootstrap.IsReady)
            {
                foreach (var connection in clientToConnection.Values)
                    SteamNetworkingSockets.CloseConnection(connection, 0, "Host shutting down", false);
                if (serverConnection != HSteamNetConnection.Invalid)
                    SteamNetworkingSockets.CloseConnection(serverConnection, 0, "Client shutting down", false);
                if (listenSocket != HSteamListenSocket.Invalid)
                    SteamNetworkingSockets.CloseListenSocket(listenSocket);
                if (pollGroup != HSteamNetPollGroup.Invalid)
                    SteamNetworkingSockets.DestroyPollGroup(pollGroup);
            }

            clientToConnection.Clear();
            connectionToClient.Clear();
            pendingEvents.Clear();
            receivedMessages.Clear();
            backlogs.Clear();
            listenSocket = HSteamListenSocket.Invalid;
            pollGroup = HSteamNetPollGroup.Invalid;
            serverConnection = HSteamNetConnection.Invalid;
            nextClientId = 1;
            isServer = false;
        }

        void RemoveClient(ulong clientId)
        {
            if (!clientToConnection.Remove(clientId, out var connection)) return;
            connectionToClient.Remove(connection);
        }

        void OnDestroy()
        {
            statusChangedCallback?.Dispose();
            statusChangedCallback = null;
            if (sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(sendBuffer);
            sendBuffer = IntPtr.Zero;
        }
    }
}
