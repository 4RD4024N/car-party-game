using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Editor and dev builds: wraps a non-Steam transport (direct IP, Multiplayer Play Mode) and holds what it sends and
    /// receives for half of <see cref="NetSim.LagMs"/> each way, so two instances on one PC play as over a real link.
    /// Unreliable packets this machine sends are dropped at <see cref="NetSim.LossPercent"/> (an incoming packet's delivery
    /// is unknown here); reliable ones never, as nothing here resends.
    /// With no lag set it passes straight through.
    /// </summary>
    public sealed class LagTransport : NetworkTransport
    {
        struct Outgoing
        {
            public double At;
            public ulong ClientId;
            public byte[] Data;
            public NetworkDelivery Delivery;
        }

        struct Incoming
        {
            public double At;
            public NetworkEvent Type;
            public ulong ClientId;
            public byte[] Data;
        }

        NetworkTransport inner;
        // first in, first out: a lag lowered mid-game waits for older packets instead of overtaking them (reliable order)
        readonly Queue<Outgoing> outgoing = new();
        readonly Queue<Incoming> incoming = new();
        readonly System.Random random = new();

        public NetworkTransport Inner => inner;

        /// <summary>The wrapper around <paramref name="transport"/> (added beside it once).</summary>
        public static LagTransport Around(NetworkTransport transport)
        {
            if (!transport.TryGetComponent(out LagTransport lag)) lag = transport.gameObject.AddComponent<LagTransport>();
            lag.inner = transport;
            return lag;
        }

        static double Now => Time.realtimeSinceStartupAsDouble;
        static double HalfLag => NetSim.LagMs * 0.0005;
        static bool Lose(NetworkDelivery delivery, System.Random random) =>
            NetSim.LossPercent > 0f && delivery is NetworkDelivery.Unreliable or NetworkDelivery.UnreliableSequenced
                                    && random.NextDouble() * 100.0 < NetSim.LossPercent;

        public override ulong ServerClientId => inner.ServerClientId;
        public override bool IsSupported => inner && inner.IsSupported;

        public override void Initialize(NetworkManager networkManager = null)
        {
            outgoing.Clear();
            incoming.Clear();
            // UnityTransport hands its events out as they come instead of being polled
            inner.OnTransportEvent -= Hold;
            inner.OnTransportEvent += Hold;
            inner.Initialize(networkManager);
        }

        void Hold(NetworkEvent type, ulong clientId, ArraySegment<byte> payload, float receiveTime) => incoming.Enqueue(new Incoming
        {
            At = Now + HalfLag,
            Type = type,
            ClientId = clientId,
            Data = type == NetworkEvent.Data ? payload.AsSpan().ToArray() : null,
        });

        public override bool StartServer() => inner.StartServer();
        public override bool StartClient() => inner.StartClient();

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            if (NetSim.LagMs <= 0 && outgoing.Count == 0)
            {
                if (!Lose(networkDelivery, random)) inner.Send(clientId, payload, networkDelivery);
                return;
            }
            if (Lose(networkDelivery, random)) return;
            outgoing.Enqueue(new Outgoing { At = Now + HalfLag, ClientId = clientId, Data = payload.AsSpan().ToArray(), Delivery = networkDelivery });
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            // everything the real transport has now joins the back of the line
            while (true)
            {
                var type = inner.PollEvent(out ulong id, out ArraySegment<byte> data, out float time);
                if (type == NetworkEvent.Nothing) break;
                Hold(type, id, data, time);
            }

            receiveTime = Time.realtimeSinceStartup;
            if (incoming.Count > 0 && incoming.Peek().At <= Now)
            {
                var next = incoming.Dequeue();
                clientId = next.ClientId;
                payload = next.Data != null ? new ArraySegment<byte>(next.Data) : default;
                return next.Type;
            }
            clientId = 0;
            payload = default;
            return NetworkEvent.Nothing;
        }

        protected override void OnEarlyUpdate() => inner.EarlyUpdate();

        protected override void OnPostLateUpdate()
        {
            double now = Now;
            while (outgoing.Count > 0 && outgoing.Peek().At <= now)
            {
                var next = outgoing.Dequeue();
                inner.Send(next.ClientId, new ArraySegment<byte>(next.Data), next.Delivery);
            }
            // the real transport flushes what it was handed this frame
            inner.PostLateUpdate();
        }

        public override ulong GetCurrentRtt(ulong clientId) => inner.GetCurrentRtt(clientId) + (ulong)Mathf.Max(0, NetSim.LagMs);

        public override void DisconnectRemoteClient(ulong clientId) => inner.DisconnectRemoteClient(clientId);

        public override void DisconnectLocalClient() => inner.DisconnectLocalClient();

        public override void Shutdown()
        {
            outgoing.Clear();
            inner.Shutdown();
            inner.OnTransportEvent -= Hold;
            incoming.Clear();
        }
    }
}
