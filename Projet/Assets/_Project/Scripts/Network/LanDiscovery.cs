using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Abysses.Network
{
    /// <summary>Partie locale vue sur le réseau : tout ce que porte l'annonce de son hôte.</summary>
    public struct LanHost
    {
        public string Address;
        public ushort Port;
        public string Version;
        public int Players, Max;
        /// <summary>La plongée n'est pas partie et il reste une place.</summary>
        public bool Open;
        /// <summary>Priorité quand deux hôtes sont seuls en même temps : le plus petit rang garde la partie.</summary>
        public string Rank;
        public bool SameVersion => Version == NetworkVersion.Value;
        public bool Joinable => SameVersion && Open;
    }

    /// <summary>
    /// Découverte automatique de l'hôte en réseau local, pour jouer sans Internet (Wi-Fi d'EVA, partage de connexion).
    /// Deux canaux, pour passer sur tous les réseaux :
    /// - l'hôte annonce sa partie chaque seconde en broadcast (255.255.255.255 ET l'adresse de broadcast de chaque
    ///   réseau, que certains points d'accès et partages de connexion exigent) ;
    /// - le casque qui cherche envoie lui-même une demande en broadcast ET directement à chaque adresse de son réseau
    ///   (unicast : les partages de connexion des téléphones ne relaient souvent pas le broadcast entre appareils),
    ///   et l'hôte lui répond directement, à l'adresse ET au port d'où vient la demande.
    /// Un hôte encore seul cherche lui aussi (voir <see cref="WatchRivals"/>) : deux casques qui créent chacun leur
    /// partie au même moment se voient, et l'un rejoint l'autre.
    /// Sur Quest (Android), le Wi-Fi jette les broadcasts reçus tant que l'application ne tient pas un « verrou
    /// multicast » : il est pris pendant la recherche et l'annonce (permission ajoutée au manifeste par le build).
    /// Non bloquant : aucune thread, lecture des sockets dans Update uniquement quand des données sont disponibles.
    /// </summary>
    public class LanDiscovery : MonoBehaviour
    {
        // v2 : l'annonce porte aussi l'empreinte de version et l'état de la partie (places, plongée commencée ou non).
        const string Signature = "ABYSSES2";
        const string Probe = "ABYSSES2?";
        const float Interval = 1f;
        /// <summary>Recherche de fond (menu ouvert, hôte seul) : moins fréquente que la recherche demandée par le joueur.</summary>
        const float IdleInterval = 2f;
        /// <summary>Taille maximale du réseau sondé adresse par adresse (/22, 1 022 adresses).</summary>
        const int MaxScannedHosts = 1022;
        /// <summary>
        /// Sondes envoyées par image : les ~1 000 adresses d'un /22 sont réparties sur plusieurs images au lieu d'être
        /// envoyées d'un coup (un millier de sendto dans la même image faisait sauter des images dans le menu, en VR).
        /// </summary>
        const int ScanPerFrame = 96;

        /// <summary>Socket principal : annonces (hôte) ou écoute des annonces (client), sur le port de découverte.</summary>
        UdpClient socket;
        /// <summary>Hôte : écoute des demandes des clients (port de découverte + 1).</summary>
        UdpClient probeSocket;
        /// <summary>Hôte : destinations des annonces (broadcasts, port de découverte).</summary>
        readonly List<IPEndPoint> targets = new List<IPEndPoint>();
        /// <summary>Destinations des demandes : broadcasts, puis chaque adresse du réseau (port de découverte + 1).</summary>
        readonly List<IPEndPoint> probeTargets = new List<IPEndPoint>();
        readonly List<IPEndPoint> scanTargets = new List<IPEndPoint>();
        byte[] announcement;
        byte[] probe;
        ushort gamePort;
        int scanCursor = -1;
        float nextSend;
        float nextProbe;
        float probeInterval = Interval;
        bool broadcasting;
        string rank = string.Empty;
        ushort port;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject multicastLock;
#endif

        public bool IsActive => socket != null;

        /// <summary>Une partie locale a été vue (à chaque annonce reçue, compatible ou non : l'abonné décide).</summary>
        public event Action<LanHost> HostSeen;

        /// <summary>
        /// Hôte : état de la partie glissé dans chaque annonce, « joueurs:max:ouvert » (ouvert = 1 si on peut encore rejoindre).
        /// Fourni par le gestionnaire de connexion, relu à chaque envoi.
        /// </summary>
        public Func<string> SessionInfo;

        /// <summary>Hôte : vrai tant qu'il doit aussi chercher les autres hôtes (partie automatique, encore seul).</summary>
        public Func<bool> WatchRivals;

        /// <summary>Hôte : rang de cette partie, comparé à celui des autres hôtes seuls.</summary>
        public string Rank => rank;

        /// <param name="automatic">Partie créée par « Jouer ensemble » : elle s'efface devant une partie créée à la main.</param>
        public void StartBroadcasting(ushort discoveryPort, ushort gamePort, bool automatic)
        {
            Stop();
            port = discoveryPort;
            rank = (automatic ? "1" : "0") + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                AcquireMulticastLock();
                // Port attribué par le système : les réponses des autres hôtes à nos demandes arrivent dessus.
                socket = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
                probe = Encoding.ASCII.GetBytes(Probe);
                this.gamePort = gamePort;
                RefreshAnnouncement();
                BuildTargets(discoveryPort, targets);
                BuildTargets((ushort)(discoveryPort + 1), probeTargets);
                BuildScanTargets((ushort)(discoveryPort + 1));
                broadcasting = true;
                scanCursor = -1;
                nextSend = 0f;
                nextProbe = 0f;
                probeInterval = IdleInterval;
                probeSocket = new UdpClient();
                probeSocket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                probeSocket.Client.Bind(new IPEndPoint(IPAddress.Any, discoveryPort + 1));
                Debug.Log("[Abysses] Annonce LAN sur " + string.Join(", ", targets) + " · adresses locales : " + string.Join(", ", LocalAddresses()));
            }
            catch (SocketException e)
            {
                Debug.LogWarning("[Abysses] Annonce LAN impossible : " + e.Message);
                if (socket == null) Stop();
            }
        }

        /// <param name="idle">Recherche de fond (menu ouvert) : demandes plus espacées.</param>
        public void StartListening(ushort discoveryPort, bool idle = false)
        {
            Stop();
            port = discoveryPort;
            try
            {
                AcquireMulticastLock();
                socket = new UdpClient();
                socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Client.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
                socket.EnableBroadcast = true;
                probe = Encoding.ASCII.GetBytes(Probe);
                BuildTargets((ushort)(discoveryPort + 1), probeTargets);
                BuildScanTargets((ushort)(discoveryPort + 1));
                scanCursor = -1;
                nextProbe = 0f;
                probeInterval = idle ? IdleInterval : Interval;
                if (!idle) Debug.Log($"[Abysses] Recherche LAN depuis {LocalAddress()} : broadcast + {scanTargets.Count} adresses sondées une à une.");
            }
            catch (SocketException e)
            {
                Debug.LogWarning("[Abysses] Écoute LAN impossible : " + e.Message);
                Stop();
            }
        }

        public void Stop()
        {
            broadcasting = false;
            if (socket != null) socket.Close();
            if (probeSocket != null) probeSocket.Close();
            socket = null;
            probeSocket = null;
            ReleaseMulticastLock();
        }

        /// <summary>
        /// Le réseau a pu changer (casque sorti de veille, Wi-Fi changé dans les réglages) : adresses recalculées.
        /// </summary>
        public void RefreshNetwork()
        {
            if (socket == null) return;
            if (broadcasting) BuildTargets(port, targets);
            BuildTargets((ushort)(port + 1), probeTargets);
            BuildScanTargets((ushort)(port + 1));
            scanCursor = -1;
        }

        void Update()
        {
            if (socket == null) return;
            try
            {
                if (broadcasting)
                {
                    if (Time.unscaledTime >= nextSend)
                    {
                        nextSend = Time.unscaledTime + Interval;
                        RefreshAnnouncement();
                        SendAll(socket, announcement, targets);
                    }
                    // Demandes des casques : réponse directe à l'expéditeur, sur le port d'où vient la demande.
                    while (probeSocket != null && probeSocket.Available > 0)
                    {
                        IPEndPoint sender = null;
                        byte[] data = probeSocket.Receive(ref sender);
                        if (Encoding.ASCII.GetString(data) == Probe) Send(socket, announcement, sender);
                    }
                }
                if (!broadcasting || (WatchRivals != null && WatchRivals())) SendProbes();
                else scanCursor = -1;

                while (socket != null && socket.Available > 0)
                {
                    IPEndPoint sender = null;
                    byte[] data = socket.Receive(ref sender);
                    if (!TryParse(data, sender.Address.ToString(), out LanHost host)) continue;
                    // Notre propre réponse, revenue par le broadcast.
                    if (broadcasting && host.Rank == rank) continue;
                    HostSeen?.Invoke(host);
                }
            }
            catch (SocketException e)
            {
                Debug.LogWarning("[Abysses] Erreur découverte LAN : " + e.Message);
                Stop();
            }
        }

        /// <summary>Demandes « qui héberge ? » : broadcasts, puis adresse par adresse, étalées sur plusieurs images.</summary>
        void SendProbes()
        {
            if (Time.unscaledTime >= nextProbe)
            {
                nextProbe = Time.unscaledTime + probeInterval;
                SendAll(socket, probe, probeTargets);
                scanCursor = 0;
            }
            if (scanCursor < 0) return;
            int end = Math.Min(scanCursor + ScanPerFrame, scanTargets.Count);
            for (; scanCursor < end; scanCursor++) Send(socket, probe, scanTargets[scanCursor]);
            if (scanCursor >= scanTargets.Count) scanCursor = -1;
        }

        static void SendAll(UdpClient client, byte[] message, List<IPEndPoint> to)
        {
            // Une adresse refusée (interface tombée, hôte absent) ne doit pas empêcher les autres.
            for (int i = 0; i < to.Count; i++) Send(client, message, to[i]);
        }

        /// <summary>Envoi d'un datagramme ; un refus du système est ignoré (renvoie false).</summary>
        static bool Send(UdpClient client, byte[] message, IPEndPoint to)
        {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !ENABLE_IL2CPP)
            // Mono sur macOS (éditeur, builds Mac Mono) n'a pas de traduction pour certaines erreurs de sendto, par exemple
            // 45 « Operation not supported » vers un broadcast quand la route par défaut passe par un VPN ou un partage
            // de connexion : il AVORTE alors tout le processus au lieu de lever une exception. On envoie par la libc.
            var address = new byte[16];
            address[0] = 16;                       // sin_len
            address[1] = 2;                        // sin_family = AF_INET
            address[2] = (byte)(to.Port >> 8);     // sin_port, ordre réseau
            address[3] = (byte)to.Port;
            Array.Copy(to.Address.GetAddressBytes(), 0, address, 4, 4);
            return sendto(client.Client.Handle.ToInt32(), message, (UIntPtr)message.Length, 0, address, 16).ToInt64() >= 0;
#else
            try
            {
                client.Send(message, message.Length, to);
                return true;
            }
            catch (SocketException) { return false; }
#endif
        }

#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !ENABLE_IL2CPP)
        [DllImport("libc")]
        static extern IntPtr sendto(int socket, byte[] buffer, UIntPtr length, int flags, byte[] address, uint addressLength);
#endif

        /// <summary>Chaque adresse du réseau local (limité à un /22 autour du casque sur les grands réseaux).</summary>
        void BuildScanTargets(ushort targetPort)
        {
            scanTargets.Clear();
            foreach ((IPAddress address, IPAddress mask) in Interfaces())
            {
                uint ip = ToUInt(address.GetAddressBytes());
                uint m = ToUInt(mask.GetAddressBytes());
                if (~m - 1 > MaxScannedHosts) m = 0xFFFFFC00;
                uint network = ip & m, count = ~m - 1;
                for (uint i = 1; i <= count; i++)
                {
                    uint candidate = network + i;
                    if (candidate != ip) scanTargets.Add(new IPEndPoint(FromUInt(candidate), targetPort));
                }
            }
        }

        static uint ToUInt(byte[] b) => (uint)b[0] << 24 | (uint)b[1] << 16 | (uint)b[2] << 8 | b[3];
        static IPAddress FromUInt(uint v) => new IPAddress(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });

        /// <summary>Broadcast général + broadcast dirigé de chaque réseau IPv4 actif (ex. 192.168.43.255, 172.20.10.15).</summary>
        static void BuildTargets(ushort targetPort, List<IPEndPoint> list)
        {
            list.Clear();
            list.Add(new IPEndPoint(IPAddress.Broadcast, targetPort));
            foreach ((IPAddress address, IPAddress mask) in Interfaces())
            {
                byte[] a = address.GetAddressBytes(), m = mask.GetAddressBytes();
                var b = new byte[4];
                for (int i = 0; i < 4; i++) b[i] = (byte)(a[i] | ~m[i]);
                var endPoint = new IPEndPoint(new IPAddress(b), targetPort);
                if (!list.Exists(t => t.Equals(endPoint))) list.Add(endPoint);
            }
        }

        /// <summary>Adresses IPv4 de ce casque / PC (affichées par l'hôte : on peut aussi rejoindre par l'IP).</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            foreach ((IPAddress address, IPAddress _) in Interfaces()) list.Add(address.ToString());
            return list;
        }

        /// <summary>Première adresse IPv4 locale (vide si aucune).</summary>
        public static string LocalAddress()
        {
            List<string> all = LocalAddresses();
            return all.Count > 0 ? all[0] : string.Empty;
        }

        /// <summary>
        /// Code court de la partie, à dicter à voix haute : la fin de l'adresse de l'hôte (« 57 » pour 192.168.43.57,
        /// « 12.57 » sur un réseau plus grand qu'un /24). Les casques du même réseau partagent le début. Vide sans réseau.
        /// </summary>
        public static string LocalCode()
        {
            foreach ((IPAddress address, IPAddress mask) in Interfaces())
            {
                byte[] a = address.GetAddressBytes();
                return mask.GetAddressBytes()[2] == 255 ? a[3].ToString() : a[2] + "." + a[3];
            }
            return string.Empty;
        }

        /// <summary>Adresse complète d'un code court, complétée par le début de notre adresse ; null si le code est incomplet ou faux.</summary>
        public static string ExpandCode(string code) => ExpandCode(code, LocalAddress());

        public static string ExpandCode(string code, string own)
        {
            if (string.IsNullOrEmpty(code)) return null;
            string[] typed = code.Split('.');
            if (typed.Length > 4) return null;
            foreach (string part in typed)
                if (!byte.TryParse(part, out _)) return null;
            if (typed.Length == 4) return code;
            string[] prefix = own.Split('.');
            if (prefix.Length != 4) return null;
            return string.Join(".", prefix, 0, 4 - typed.Length) + "." + code;
        }

        static IEnumerable<(IPAddress address, IPAddress mask)> Interfaces()
        {
            var found = new List<(IPAddress, IPAddress)>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation info in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (info.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(info.Address)) continue;
                        // 169.254.x.x : adresse que l'appareil s'est donnée faute de réseau, injoignable par les autres.
                        byte[] bytes = info.Address.GetAddressBytes();
                        if (bytes[0] == 169 && bytes[1] == 254) continue;
                        IPAddress mask = info.IPv4Mask;
                        if (mask == null || mask.Equals(IPAddress.Any)) mask = IPAddress.Parse("255.255.255.0");
                        found.Add((info.Address, mask));
                    }
                }
            }
            catch (Exception e)
            {
                // Certaines plateformes refusent l'énumération : le broadcast général reste disponible.
                Debug.LogWarning("[Abysses] Interfaces réseau illisibles : " + e.Message);
            }
            return found;
        }

        void AcquireMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (multicastLock != null) return;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaObject wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi");
                multicastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "abysses-lan");
                multicastLock.Call("setReferenceCounted", false);
                multicastLock.Call("acquire");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Abysses] Verrou multicast impossible : " + e.Message);
                multicastLock = null;
            }
#endif
        }

        void ReleaseMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (multicastLock == null) return;
            try { multicastLock.Call("release"); }
            catch (Exception) { }
            multicastLock.Dispose();
            multicastLock = null;
#endif
        }

        /// <summary>Annonce : « ABYSSES2:port:version:joueurs:max:ouvert:rang ».</summary>
        void RefreshAnnouncement()
        {
            string info = SessionInfo != null ? SessionInfo() : "0:4:1";
            announcement = Encoding.ASCII.GetBytes(Signature + ":" + gamePort + ":" + NetworkVersion.Value + ":" + info + ":" + rank);
        }

        static bool TryParse(byte[] data, string address, out LanHost host)
        {
            host = new LanHost { Address = address, Version = string.Empty, Max = 4, Open = true, Rank = string.Empty };
            string[] parts = Encoding.ASCII.GetString(data).Split(':');
            if (parts.Length < 3 || parts[0] != Signature || !ushort.TryParse(parts[1], out host.Port)) return false;
            host.Version = parts[2];
            if (parts.Length >= 6)
            {
                int.TryParse(parts[3], out host.Players);
                int.TryParse(parts[4], out host.Max);
                host.Open = parts[5] == "1";
            }
            if (parts.Length >= 7) host.Rank = parts[6];
            return true;
        }

        void OnDestroy() => Stop();
    }
}
