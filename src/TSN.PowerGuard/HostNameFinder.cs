using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Asks the devices on the local network, the router and Windows for the names of the devices.
    /// </summary>
    /// <remarks>
    /// The list that a router shows on its own pages can be read only with the password of the router, so a device
    /// that does not announce its name stays without one. The questions stay on the local network: Windows is asked
    /// only if every DNS server it uses is there, and an announcement is followed only if it comes from one of the
    /// devices that were found.
    /// </remarks>
    internal static class HostNameFinder
    {
        private const int _timeoutMilliseconds = 2500;
        private const int _descriptionTimeoutMilliseconds = 2000;
        private const int _maximumDescriptionBytes = 262144;
        private const int _maximumNameLength = 60;
        private const int _dnsPort = 53;
        private const int _multicastDnsPort = 5353;
        private const int _discoveryPort = 1900;
        private const string _discoveryAddress = "239.255.255.250";
        private const string _discoveryRequest = "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 1\r\nST: upnp:rootdevice\r\n\r\n";
        private const string _friendlyName = "friendlyName";

        private static readonly Regex _location = new Regex(@"^location:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);



        private static string Clean(string name)
        {
            var text = new string((name ?? string.Empty).Where(x => !char.IsControl(x)).ToArray()).Trim();
            if (text.Length <= _maximumNameLength)
                return text;
            return text.Substring(0, char.IsHighSurrogate(text[_maximumNameLength - 1]) ? _maximumNameLength - 1 : _maximumNameLength);
        }
        private static string ToHostName(string name, string address)
        {
            var text = Clean(name);
            return IPAddress.TryParse(text, out _) || string.Equals(text, address, StringComparison.OrdinalIgnoreCase) ? string.Empty : text.Split('.')[0];
        }
        private static async Task<T> LimitAsync<T>(Task<T> work, T fallback)
        {
            if (await Task.WhenAny(work, Task.Delay(_timeoutMilliseconds)).ConfigureAwait(false) == work)
                return await work.ConfigureAwait(false);
            _ = work.ContinueWith(x => x.Exception, TaskScheduler.Default);
            return fallback;
        }
        private static bool IsLocal(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork)
                return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || (address.GetAddressBytes()[0] & 0xFE) == 0xFC;
            var parts = address.GetAddressBytes();
            return parts[0] == 10 || (parts[0] == 172 && (parts[1] & 0xF0) == 16) || (parts[0] == 192 && parts[1] == 168) || (parts[0] == 169 && parts[1] == 254);
        }
        private static bool UsesOnlyLocalServers()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback).SelectMany(x => x.GetIPProperties().DnsAddresses).All(IsLocal);
            }
            catch (NetworkInformationException)
            {
                return false;
            }
        }
        private static async Task<string> AskWindowsAsync(string address)
        {
            try
            {
                return ToHostName((await LimitAsync(Dns.GetHostEntryAsync(address), null).ConfigureAwait(false))?.HostName, address);
            }
            catch (SocketException)
            {
                return string.Empty;
            }
        }
        private static async Task<string> AskServerAsync(string address, string server, int port)
        {
            using (var client = new UdpClient(AddressFamily.InterNetwork))
                try
                {
                    client.Connect(server, port);
                    var question = PointerQuery.Create(IPAddress.Parse(address), Environment.TickCount & 0xFFFF);
                    await client.SendAsync(question, question.Length).ConfigureAwait(false);
                    var answer = await LimitAsync(client.ReceiveAsync(), default).ConfigureAwait(false);
                    return PointerQuery.TryReadAnswer(answer.Buffer, out var name) ? ToHostName(name, address) : string.Empty;
                }
                catch (SocketException)
                {
                    return string.Empty;
                }
        }
        private static async Task<string> FindNameAsync(string address, string gateway, bool asksWindows)
        {
            var names = await Task.WhenAll(asksWindows ? AskWindowsAsync(address) : Task.FromResult(string.Empty), gateway.Length > 0 ? AskServerAsync(address, gateway, _dnsPort) : Task.FromResult(string.Empty), AskServerAsync(address, address, _multicastDnsPort)).ConfigureAwait(false);
            return names.FirstOrDefault(x => x.Length > 0) ?? string.Empty;
        }
        private static IPAddress FindLocalAddress(string adapterId)
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => string.Equals(x.Id, adapterId, StringComparison.OrdinalIgnoreCase))?.GetIPProperties().UnicastAddresses.Select(x => x.Address).FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork);
            }
            catch (NetworkInformationException)
            {
                return null;
            }
        }
        private static async Task<Dictionary<string, Uri>> FindDescriptionsAsync(string adapterId, HashSet<string> addresses)
        {
            var found = new Dictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);
            var local = FindLocalAddress(adapterId);
            if (local == null)
                return found;
            try
            {
                using (var client = new UdpClient(new IPEndPoint(local, 0)))
                {
                    var request = Encoding.ASCII.GetBytes(_discoveryRequest);
                    await client.SendAsync(request, request.Length, new IPEndPoint(IPAddress.Parse(_discoveryAddress), _discoveryPort)).ConfigureAwait(false);
                    var end = Task.Delay(_timeoutMilliseconds);
                    while (true)
                    {
                        var receive = client.ReceiveAsync();
                        if (await Task.WhenAny(receive, end).ConfigureAwait(false) == end)
                        {
                            _ = receive.ContinueWith(x => x.Exception, TaskScheduler.Default);
                            return found;
                        }
                        var answer = await receive.ConfigureAwait(false);
                        var sender = answer.RemoteEndPoint.Address.ToString();
                        var match = _location.Match(Encoding.ASCII.GetString(answer.Buffer));
                        if (addresses.Contains(sender) && !found.ContainsKey(sender) && match.Success && Uri.TryCreate(match.Groups[1].Value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && string.Equals(uri.Host, sender, StringComparison.Ordinal))
                            found.Add(sender, uri);
                    }
                }
            }
            catch (SocketException)
            {
                return found;
            }
        }
        private static string ReadFriendlyName(byte[] description)
        {
            using (var stream = new MemoryStream(description))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                while (reader.Read())
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == _friendlyName)
                        return Clean(reader.ReadElementContentAsString());
            return string.Empty;
        }
        private static async Task<string> ReadDescriptionAsync(HttpClient client, Uri uri)
        {
            try
            {
                return ReadFriendlyName(await client.GetByteArrayAsync(uri).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException || ex is XmlException)
            {
                return string.Empty;
            }
        }
        private static async Task<Dictionary<string, string>> FindAnnouncedNamesAsync(string adapterId, HashSet<string> addresses)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, CheckCertificateRevocationList = true })
            using (var client = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(_descriptionTimeoutMilliseconds), MaxResponseContentBufferSize = _maximumDescriptionBytes })
                foreach (var name in await Task.WhenAll((await FindDescriptionsAsync(adapterId, addresses).ConfigureAwait(false)).Select(async x => new KeyValuePair<string, string>(x.Key, await ReadDescriptionAsync(client, x.Value).ConfigureAwait(false)))).ConfigureAwait(false))
                    names[name.Key] = name.Value;
            return names;
        }

        /// <summary>Finds the names of devices.</summary>
        /// <param name="adapterId">The adapter through which the devices are reached.</param>
        /// <param name="gateway">The address of the router, or an empty string.</param>
        /// <param name="addresses">The addresses of the devices.</param>
        /// <returns>The names by address. A device without a name is left out.</returns>
        public static async Task<IReadOnlyDictionary<string, string>> FindAsync(string adapterId, string gateway, IEnumerable<string> addresses)
        {
            var known = new HashSet<string>(addresses.Where(x => IPAddress.TryParse(x, out var address) && address.AddressFamily == AddressFamily.InterNetwork), StringComparer.OrdinalIgnoreCase);
            var announced = FindAnnouncedNamesAsync(adapterId, known);
            var asksWindows = UsesOnlyLocalServers();
            var asked = await Task.WhenAll(known.Select(async x => new KeyValuePair<string, string>(x, await FindNameAsync(x, gateway, asksWindows).ConfigureAwait(false)))).ConfigureAwait(false);
            var names = asked.Where(x => x.Value.Length > 0).ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);
            foreach (var name in (await announced.ConfigureAwait(false)).Where(x => x.Value.Length > 0))
                names[name.Key] = name.Value;
            return names;
        }
    }
}