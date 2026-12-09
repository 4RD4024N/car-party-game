using System;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Steam rooms: Steam P2P (relayed when it must be) plus a direct UDP link when the host can be reached.
    /// The host listens on both: Steam as always, and UDP on <see cref="DirectPort"/>, which <see cref="Upnp"/> opens on its router.
    /// A client with the host's address (<see cref="SetDirectTarget"/>) tries UDP first for <see cref="DirectTrySeconds"/> and falls
    /// back to Steam without NGO noticing. A UDP link only counts once its first message carries the room's token, so the open port
    /// takes no one who wasn't told it by the Steam lobby.
    /// </summary>
    public sealed class HybridTransport : NetworkTransport
    {
        const float DirectTrySeconds = 3f;
        const float TokenWaitSeconds = 5f;
        const byte Steam = 0, Direct = 1;

        enum ClientRoute { None, TryingDirect, Direct, Steam }

        SteamNetworkingTransport steam;
        UnityTransport direct;
        NetworkManager network;
        bool isServer, directRunning;
        ClientRoute route;
        float directDeadline;
        string directAddress;
        ushort directTargetPort;
        // client: UnityTransport's id for the host (its own ServerClientId is set only after it reports the connect)
        ulong directServerId;

        // ids NGO sees, one space over both transports (1, 2, 3... as NGO numbers its clients)
        readonly Dictionary<ulong, (byte side, ulong inner)> outer = new();
        readonly Dictionary<(byte side, ulong inner), ulong> byInner = new();
        ulong nextId = 1;
        // host: UDP links not yet shown the token, and when they came
        readonly Dictionary<ulong, float> unproven = new();
        readonly List<ulong> expired = new();

        /// <summary>The room's secret for UDP links (the host makes it, a client reads it from the lobby).</summary>
        public string Token { get; set; }
        /// <summary>Host: local UDP port to listen on (0: Steam only).</summary>
        public ushort DirectPort { get; set; }
        /// <summary>Host: the UDP port is open here (whether the router lets anyone in is <see cref="Upnp"/>'s business).</summary>
        public bool DirectListening => isServer && directRunning;
        /// <summary>Client: going over UDP straight to the host, not Steam.</summary>
        public bool ClientIsDirect => route == ClientRoute.Direct;
        public string ClientRouteName => route switch
        {
            ClientRoute.TryingDirect => "trying direct UDP",
            ClientRoute.Direct => "direct UDP",
            ClientRoute.Steam => "Steam",
            _ => "-",
        };
        public SteamNetworkingTransport SteamPart => steam;

        /// <summary>The hybrid over <paramref name="steamTransport"/> (added beside it once, with its own UDP transport).</summary>
        public static HybridTransport Around(SteamNetworkingTransport steamTransport)
        {
            var go = steamTransport.gameObject;
            if (!go.TryGetComponent(out HybridTransport hybrid)) hybrid = go.AddComponent<HybridTransport>();
            hybrid.steam = steamTransport;
            if (!hybrid.direct)
            {
                // a UnityTransport of its own: the local-test one keeps its settings, and this one is never NGO's
                hybrid.direct = go.AddComponent<UnityTransport>();
                hybrid.direct.hideFlags = HideFlags.HideInInspector;
            }
            return hybrid;
        }

        /// <summary>Steam transport inside whatever NGO is using (this, <see cref="LagTransport"/> or Steam itself), else null.</summary>
        public static SteamNetworkingTransport SteamOf(NetworkTransport transport) => transport switch
        {
            SteamNetworkingTransport s => s,
            HybridTransport h => h.steam,
            LagTransport l => SteamOf(l.Inner),
            _ => null,
        };

        /// <summary>Client: the host's UDP address from the lobby, or null for Steam only.</summary>
        public void SetDirectTarget(string address, ushort port)
        {
            directAddress = address;
            directTargetPort = port;
        }

        /// <summary>Whether NGO's client <paramref name="clientId"/> came over UDP (host).</summary>
        public bool IsDirect(ulong clientId) => outer.TryGetValue(clientId, out var link) && link.side == Direct;

        public override ulong ServerClientId => 0;
        public override bool IsSupported => steam && steam.IsSupported;

        public override void Initialize(NetworkManager networkManager = null)
        {
            network = networkManager;
            steam.Initialize(networkManager);
            // no NetworkManager: UnityTransport would map ids through NGO, and NGO's ids here are this transport's
            direct.Initialize(null);
            direct.OnTransportEvent -= OnDirectEvent;
            direct.OnTransportEvent += OnDirectEvent;
            Clear();
        }

        public override bool StartServer()
        {
            isServer = true;
            if (!steam.StartServer()) return false;
            if (DirectPort != 0 && !string.IsNullOrEmpty(Token))
            {
                direct.SetConnectionData("0.0.0.0", DirectPort, "0.0.0.0");
                directRunning = direct.StartServer();
                if (!directRunning)
                {
                    Debug.LogWarning($"[Hybrid] UDP port {DirectPort} not opened; Steam only");
                    direct.Shutdown();
                }
            }
            return true;
        }

        public override bool StartClient()
        {
            isServer = false;
            if (!string.IsNullOrEmpty(directAddress) && directTargetPort != 0 && !string.IsNullOrEmpty(Token))
            {
                direct.SetConnectionData(directAddress, directTargetPort);
                if (direct.StartClient())
                {
                    directRunning = true;
                    route = ClientRoute.TryingDirect;
                    directDeadline = Time.realtimeSinceStartup + DirectTrySeconds;
                    Debug.Log($"[Hybrid] Trying the host directly over UDP (port {directTargetPort})");
                    return true;
                }
                direct.Shutdown();
            }
            return StartSteamClient();
        }

        bool StartSteamClient()
        {
            route = ClientRoute.Steam;
            return steam.StartClient();
        }

        // the UDP attempt failed: Steam instead, NGO none the wiser
        void FallBackToSteam(string why)
        {
            Debug.Log($"[Hybrid] Direct UDP failed ({why}); connecting through Steam");
            route = ClientRoute.Steam;
            StopDirect();
            if (!steam.StartClient())
                InvokeOnTransportEvent(NetworkEvent.Disconnect, ServerClientId, default, Time.realtimeSinceStartup);
        }

        void StopDirect()
        {
            if (!directRunning) return;
            directRunning = false;
            // its shutdown still hands out what it had; route/flags above make those ignored
            direct.Shutdown();
        }

        void OnDirectEvent(NetworkEvent type, ulong innerId, ArraySegment<byte> payload, float receiveTime)
        {
            if (isServer) OnDirectEventAsHost(type, innerId, payload, receiveTime);
            else OnDirectEventAsClient(type, innerId, payload, receiveTime);
        }

        void OnDirectEventAsClient(NetworkEvent type, ulong innerId, ArraySegment<byte> payload, float receiveTime)
        {
            if (route == ClientRoute.TryingDirect)
            {
                if (type == NetworkEvent.Connect)
                {
                    route = ClientRoute.Direct;
                    directServerId = innerId;
                    // the token first, on the same ordered channel as everything NGO sends after it
                    var token = Encoding.UTF8.GetBytes(Token);
                    direct.Send(directServerId, new ArraySegment<byte>(token), NetworkDelivery.ReliableSequenced);
                    Debug.Log("[Hybrid] Connected to the host directly over UDP");
                    InvokeOnTransportEvent(NetworkEvent.Connect, ServerClientId, default, receiveTime);
                }
                else if (type is NetworkEvent.Disconnect or NetworkEvent.TransportFailure)
                    FallBackToSteam("no answer");
                return;
            }
            if (route != ClientRoute.Direct) return;
            if (type == NetworkEvent.Disconnect || type == NetworkEvent.TransportFailure) directRunning = false;
            InvokeOnTransportEvent(type == NetworkEvent.TransportFailure ? NetworkEvent.Disconnect : type, ServerClientId, payload, receiveTime);
        }

        void OnDirectEventAsHost(NetworkEvent type, ulong innerId, ArraySegment<byte> payload, float receiveTime)
        {
            switch (type)
            {
                case NetworkEvent.Connect:
                    unproven[innerId] = Time.realtimeSinceStartup;
                    break;

                case NetworkEvent.Data:
                    if (unproven.ContainsKey(innerId))
                    {
                        unproven.Remove(innerId);
                        if (!IsToken(payload))
                        {
                            Debug.LogWarning("[Hybrid] A UDP link without the room's token was dropped");
                            direct.DisconnectRemoteClient(innerId);
                            return;
                        }
                        InvokeOnTransportEvent(NetworkEvent.Connect, Map(Direct, innerId), default, receiveTime);
                        return;
                    }
                    if (byInner.TryGetValue((Direct, innerId), out ulong id))
                        InvokeOnTransportEvent(NetworkEvent.Data, id, payload, receiveTime);
                    break;

                case NetworkEvent.Disconnect:
                    unproven.Remove(innerId);
                    if (byInner.TryGetValue((Direct, innerId), out ulong gone))
                    {
                        Unmap(gone);
                        InvokeOnTransportEvent(NetworkEvent.Disconnect, gone, default, receiveTime);
                    }
                    break;

                case NetworkEvent.TransportFailure:
                    // the UDP side broke; Steam links carry on, UDP ones are gone
                    Debug.LogWarning("[Hybrid] UDP transport failed; Steam links carry on");
                    var lost = new List<ulong>();
                    foreach (var pair in outer) if (pair.Value.side == Direct) lost.Add(pair.Key);
                    directRunning = false;
                    foreach (ulong id2 in lost)
                    {
                        Unmap(id2);
                        InvokeOnTransportEvent(NetworkEvent.Disconnect, id2, default, receiveTime);
                    }
                    break;
            }
        }

        bool IsToken(ArraySegment<byte> payload)
        {
            if (string.IsNullOrEmpty(Token) || payload.Array == null) return false;
            var expected = Encoding.UTF8.GetBytes(Token);
            if (payload.Count != expected.Length) return false;
            int diff = 0;
            for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ payload.Array[payload.Offset + i];
            return diff == 0;
        }

        ulong Map(byte side, ulong inner)
        {
            if (byInner.TryGetValue((side, inner), out ulong id)) return id;
            id = nextId++;
            outer[id] = (side, inner);
            byInner[(side, inner)] = id;
            return id;
        }

        void Unmap(ulong id)
        {
            if (outer.Remove(id, out var link)) byInner.Remove(link);
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            // Steam is polled; UDP events were handed to NGO as they came (OnDirectEvent)
            clientId = 0;
            payload = default;
            receiveTime = Time.realtimeSinceStartup;
            if (!isServer && route != ClientRoute.Steam) return NetworkEvent.Nothing;
            var type = steam.PollEvent(out ulong innerId, out payload, out receiveTime);
            if (type == NetworkEvent.Nothing) return type;
            if (!isServer)
            {
                clientId = ServerClientId;
                return type;
            }
            switch (type)
            {
                case NetworkEvent.Connect:
                    clientId = Map(Steam, innerId);
                    break;
                case NetworkEvent.Disconnect:
                    if (!byInner.TryGetValue((Steam, innerId), out clientId)) return NetworkEvent.Nothing;
                    Unmap(clientId);
                    break;
                case NetworkEvent.Data:
                    if (!byInner.TryGetValue((Steam, innerId), out clientId)) return NetworkEvent.Nothing;
                    break;
            }
            return type;
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            if (!isServer)
            {
                if (route == ClientRoute.Direct) direct.Send(directServerId, payload, networkDelivery);
                else if (route == ClientRoute.Steam) steam.Send(steam.ServerClientId, payload, networkDelivery);
                return;
            }
            if (!outer.TryGetValue(clientId, out var link)) return;
            if (link.side == Direct) direct.Send(link.inner, payload, networkDelivery);
            else steam.Send(link.inner, payload, networkDelivery);
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            if (!isServer)
                return route switch
                {
                    ClientRoute.Direct => direct.GetCurrentRtt(directServerId),
                    ClientRoute.Steam => steam.GetCurrentRtt(steam.ServerClientId),
                    _ => 0,
                };
            if (!outer.TryGetValue(clientId, out var link)) return 0;
            return link.side == Direct ? direct.GetCurrentRtt(link.inner) : steam.GetCurrentRtt(link.inner);
        }

        /// <summary>Host: NGO's id for Steam's link <paramref name="steamId"/> (for the overlay's link list).</summary>
        public bool TryOuterOfSteam(ulong steamId, out ulong clientId) => byInner.TryGetValue((Steam, steamId), out clientId);

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (!outer.TryGetValue(clientId, out var link)) return;
            Unmap(clientId);
            if (link.side == Direct) direct.DisconnectRemoteClient(link.inner);
            else steam.DisconnectRemoteClient(link.inner);
        }

        public override void DisconnectLocalClient()
        {
            if (route == ClientRoute.Direct || route == ClientRoute.TryingDirect) direct.DisconnectLocalClient();
            else steam.DisconnectLocalClient();
        }

        protected override void OnEarlyUpdate()
        {
            steam.EarlyUpdate();
            if (directRunning) direct.EarlyUpdate();

            if (!isServer && route == ClientRoute.TryingDirect && Time.realtimeSinceStartup > directDeadline)
                FallBackToSteam("timed out");

            if (isServer && unproven.Count > 0)
            {
                float now = Time.realtimeSinceStartup;
                expired.Clear();
                foreach (var pair in unproven)
                    if (now - pair.Value > TokenWaitSeconds) expired.Add(pair.Key);
                foreach (ulong id in expired)
                {
                    unproven.Remove(id);
                    direct.DisconnectRemoteClient(id);
                }
            }
        }

        protected override void OnPostLateUpdate()
        {
            steam.PostLateUpdate();
            if (directRunning) direct.PostLateUpdate();
        }

        public override void Shutdown()
        {
            steam.Shutdown();
            route = ClientRoute.None;
            StopDirect();
            Clear();
            isServer = false;
        }

        void Clear()
        {
            outer.Clear();
            byInner.Clear();
            unproven.Clear();
            nextId = 1;
            route = ClientRoute.None;
        }

        void OnDestroy()
        {
            if (direct) direct.OnTransportEvent -= OnDirectEvent;
        }
    }
}
