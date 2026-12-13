using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Asks the home router (UPnP IGD) to forward a UDP port here, so players behind any NAT can reach this host directly.
    /// Nothing to set up for the player; when the router has UPnP off, or this PC is behind a second NAT or the ISP's
    /// (CGNAT, where the router's own outside address is private), it reports why and the game stays on Steam's relay.
    /// </summary>
    public static class Upnp
    {
        public sealed class Mapping
        {
            public string ExternalIp;
            public ushort ExternalPort;
            internal string ControlUrl, ServiceType;
            internal ushort InternalPort;
        }

        const int SearchMs = 2000;
        const int LeaseSeconds = 7200;
        const string Description = "Car game";
        static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(3) };

        static readonly string[] SearchTargets =
        {
            "urn:schemas-upnp-org:device:InternetGatewayDevice:1",
            "urn:schemas-upnp-org:device:InternetGatewayDevice:2",
            "urn:schemas-upnp-org:service:WANIPConnection:1",
            "urn:schemas-upnp-org:service:WANIPConnection:2",
            "urn:schemas-upnp-org:service:WANPPPConnection:1",
        };

        /// <summary>Why the last <see cref="Map"/> gave nothing, in words for the dev overlay (null when it worked).</summary>
        public static string LastProblem { get; private set; }

        /// <summary>Forwards outside UDP <paramref name="port"/> (or one of the next few if taken) to this PC's <paramref name="port"/>; null if it can't.</summary>
        public static async Task<Mapping> Map(ushort port)
        {
            LastProblem = null;
            try
            {
                var locations = await Search();
                if (locations.Count == 0) return Fail("no UPnP router answered (UPnP off, or not supported)");

                foreach (var location in locations)
                {
                    var (controlUrl, serviceType) = await FindWanService(location);
                    if (controlUrl == null) continue;

                    string ip = await ExternalIp(controlUrl, serviceType);
                    if (ip == null || !IPAddress.TryParse(ip, out var external)) return Fail("router gave no outside address");
                    if (!IsPublic(external)) return Fail($"router's outside address is private ({Describe(external)}): a second NAT or the ISP's (CGNAT)");

                    string localIp = LocalAddressTowards(new Uri(controlUrl).Host);
                    if (localIp == null) return Fail("no local address towards the router");

                    for (ushort outside = port; outside < port + 5; outside++)
                    {
                        if (await AddMapping(controlUrl, serviceType, outside, port, localIp))
                        {
                            Debug.Log($"[UPnP] UDP {outside} forwarded to this PC's {port}");
                            return new Mapping { ExternalIp = ip, ExternalPort = outside, ControlUrl = controlUrl, ServiceType = serviceType, InternalPort = port };
                        }
                    }
                    return Fail("router refused the port forward");
                }
                return Fail("no router with a WAN connection service");
            }
            catch (Exception e)
            {
                return Fail(e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Takes the forward away again (on leaving the room); errors are ignored, the lease ends it anyway.</summary>
        public static async Task Unmap(Mapping mapping)
        {
            if (mapping == null) return;
            try
            {
                await Soap(mapping.ControlUrl, mapping.ServiceType, "DeletePortMapping",
                    $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{mapping.ExternalPort}</NewExternalPort><NewProtocol>UDP</NewProtocol>");
            }
            catch (Exception) { }
        }

        static Mapping Fail(string why)
        {
            LastProblem = why;
            Debug.Log("[UPnP] " + why);
            return null;
        }

        // asks on every adapter (Ethernet and Wi-Fi can lead to different routers; the default one may not be the router's)
        static async Task<List<string>> Search()
        {
            var found = new List<string>();
            var searches = new List<Task>();
            foreach (var local in LocalAddresses())
                searches.Add(SearchFrom(local, found));
            await Task.WhenAll(searches);
            return found;
        }

        static async Task SearchFrom(IPAddress local, List<string> found)
        {
            UdpClient udp;
            try { udp = new UdpClient(new IPEndPoint(local, 0)); }
            catch (SocketException) { return; }
            using (udp)
            {
                var group = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
                try
                {
                    foreach (string target in SearchTargets)
                    {
                        byte[] request = Encoding.ASCII.GetBytes(
                            "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: " + target + "\r\n\r\n");
                        await udp.SendAsync(request, request.Length, group);
                    }
                }
                catch (SocketException) { return; }

                var until = DateTime.UtcNow.AddMilliseconds(SearchMs);
                while (true)
                {
                    var left = until - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) break;
                    var receive = udp.ReceiveAsync();
                    if (await Task.WhenAny(receive, Task.Delay(left)) != receive) break;
                    UdpReceiveResult result;
                    try { result = receive.Result; }
                    catch (Exception) { break; }
                    string reply = Encoding.ASCII.GetString(result.Buffer);
                    foreach (string line in reply.Split('\n'))
                    {
                        if (!line.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase)) continue;
                        string location = line.Substring(9).Trim();
                        if (!Uri.TryCreate(location, UriKind.Absolute, out var uri) || uri.Scheme != "http" || !IsLan(uri.Host)) continue;
                        lock (found)
                            if (!found.Contains(location)) found.Add(location);
                    }
                }
            }
        }

        static IEnumerable<IPAddress> LocalAddresses()
        {
            var addresses = new List<IPAddress>();
            try
            {
                foreach (var adapter in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (adapter.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var unicast in adapter.GetIPProperties().UnicastAddresses)
                        if (unicast.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(unicast.Address))
                            addresses.Add(unicast.Address);
                }
            }
            catch (Exception) { }
            if (addresses.Count == 0) addresses.Add(IPAddress.Any);
            return addresses;
        }

        // the router's description: the first WANIPConnection / WANPPPConnection service's control address
        static async Task<(string controlUrl, string serviceType)> FindWanService(string location)
        {
            string xml;
            try
            {
                using var response = await http.GetAsync(location);
                if (!response.IsSuccessStatusCode) return (null, null);
                xml = await ReadText(response.Content);
            }
            catch (Exception) { return (null, null); }

            var doc = new XmlDocument { XmlResolver = null };
            doc.LoadXml(xml);
            var baseUri = new Uri(location);
            var urlBase = doc.GetElementsByTagName("URLBase");
            if (urlBase.Count > 0 && Uri.TryCreate(urlBase[0].InnerText.Trim(), UriKind.Absolute, out var declared)) baseUri = declared;

            foreach (XmlNode service in doc.GetElementsByTagName("service"))
            {
                string type = null, control = null;
                foreach (XmlNode child in service.ChildNodes)
                {
                    if (child.LocalName == "serviceType") type = child.InnerText.Trim();
                    else if (child.LocalName == "controlURL") control = child.InnerText.Trim();
                }
                if (type == null || control == null) continue;
                if (!type.Contains(":WANIPConnection:") && !type.Contains(":WANPPPConnection:")) continue;
                var url = new Uri(baseUri, control);
                // only ever talk to the LAN
                if (!IsLan(url.Host)) continue;
                return (url.ToString(), type);
            }
            return (null, null);
        }

        static async Task<string> ExternalIp(string controlUrl, string serviceType)
        {
            var (ok, body) = await Soap(controlUrl, serviceType, "GetExternalIPAddress", "");
            return ok ? Element(body, "NewExternalIPAddress") : null;
        }

        static async Task<bool> AddMapping(string controlUrl, string serviceType, ushort outside, ushort inside, string localIp)
        {
            foreach (int lease in new[] { LeaseSeconds, 0 })
            {
                var (ok, body) = await Soap(controlUrl, serviceType, "AddPortMapping",
                    "<NewRemoteHost></NewRemoteHost>" +
                    $"<NewExternalPort>{outside}</NewExternalPort><NewProtocol>UDP</NewProtocol>" +
                    $"<NewInternalPort>{inside}</NewInternalPort><NewInternalClient>{localIp}</NewInternalClient>" +
                    $"<NewEnabled>1</NewEnabled><NewPortMappingDescription>{Description}</NewPortMappingDescription>" +
                    $"<NewLeaseDuration>{lease}</NewLeaseDuration>");
                if (ok) return true;
                string code = Element(body, "errorCode");
                // 725: only permanent leases, try again with 0; 718: taken (maybe by this PC's last run)
                if (code == "725") continue;
                if (code == "718") return await MappedHere(controlUrl, serviceType, outside, inside, localIp);
                return false;
            }
            return false;
        }

        static async Task<bool> MappedHere(string controlUrl, string serviceType, ushort outside, ushort inside, string localIp)
        {
            var (ok, body) = await Soap(controlUrl, serviceType, "GetSpecificPortMappingEntry",
                $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{outside}</NewExternalPort><NewProtocol>UDP</NewProtocol>");
            return ok && Element(body, "NewInternalClient") == localIp && Element(body, "NewInternalPort") == inside.ToString();
        }

        static async Task<(bool ok, string body)> Soap(string controlUrl, string serviceType, string action, string arguments)
        {
            string envelope =
                "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                $"<s:Body><u:{action} xmlns:u=\"{serviceType}\">{arguments}</u:{action}></s:Body></s:Envelope>";
            using var request = new HttpRequestMessage(HttpMethod.Post, controlUrl)
            {
                Content = new StringContent(envelope, Encoding.UTF8, "text/xml"),
            };
            request.Headers.TryAddWithoutValidation("SOAPAction", $"\"{serviceType}#{action}\"");
            using var response = await http.SendAsync(request);
            return (response.IsSuccessStatusCode, await ReadText(response.Content));
        }

        // not ReadAsStringAsync: it throws on the quoted charset="utf-8" that TP-Link and other routers send
        static async Task<string> ReadText(HttpContent content)
            => Encoding.UTF8.GetString(await content.ReadAsByteArrayAsync()).TrimStart('\uFEFF');

        static string Element(string xml, string name)
        {
            if (string.IsNullOrEmpty(xml)) return null;
            try
            {
                var doc = new XmlDocument { XmlResolver = null };
                doc.LoadXml(xml);
                foreach (XmlNode node in doc.GetElementsByTagName("*"))
                    if (node.LocalName == name) return node.InnerText.Trim();
            }
            catch (XmlException) { }
            return null;
        }

        // the address this PC uses to talk to the router (the right one with several adapters)
        static string LocalAddressTowards(string host)
        {
            if (!IPAddress.TryParse(host, out var router)) return null;
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(router, 1900);
            return (socket.LocalEndPoint as IPEndPoint)?.Address.ToString();
        }

        static bool IsLan(string host) => IPAddress.TryParse(host, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && !IsPublic(ip);

        /// <summary>A routable internet IPv4 address (not private, CGNAT, loopback, link-local or multicast).</summary>
        public static bool IsPublic(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = ip.GetAddressBytes();
            if (b[0] == 10 || b[0] == 127 || b[0] == 0 || b[0] >= 224) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return false;
            return true;
        }

        // for the overlay: the kind of address, without the address
        static string Describe(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return b[0] == 100 && b[1] >= 64 && b[1] <= 127 ? "100.64/10, CGNAT" : $"{b[0]}.x.x.x";
        }
    }
}
