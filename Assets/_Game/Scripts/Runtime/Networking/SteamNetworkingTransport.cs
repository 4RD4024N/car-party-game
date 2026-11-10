using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Netcode for GameObjects transport over Steam Networking Sockets (P2P through Valve's relay,
    /// so no port forwarding is needed). The client connects to the host's SteamID.
    /// </summary>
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
        // Reliable messages Steam's full send buffer refused, oldest first. Netcode never resends a message once the
        // transport has it: one lost here (a car coming back into the world, say) would stay lost.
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
            FlushBacklogs(); // every frame, so what waits leaves even when nothing new is sent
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
                if (backlog.Count > 0) // still no room: behind the ones waiting, to keep the order
                {
                    backlog.Enqueue(payload.AsSpan().ToArray());
                    return;
                }
            }

            int flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle : Constants.k_nSteamNetworkingSend_UnreliableNoNagle;
            var result = SendNow(connection, payload, flags);
            if (result == EResult.k_EResultLimitExceeded)
            {
                if (!reliable) return; // the next update replaces it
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

        // Oldest first, until Steam's buffer is full again.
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
