using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using Abysses.Core;
using Abysses.Level;
using Abysses.Player;

namespace Abysses.Network
{
    public enum ConnectionState { Offline, Connecting, Online, Failed }
    public enum ConnectionMode { None, Online, LanHost, LanClient, Solo }

    /// <summary>
    /// Point d'entrée réseau du jeu, appelé par le menu VR :
    /// - En ligne : Relay via Multiplayer Services, une seule action « Rejoindre » (crée ou rejoint la session nommée).
    /// - Réseau local : un seul bouton pour tous, <see cref="PlayLan"/> (« Jouer ensemble »). Le casque cherche une partie,
    ///   la rejoint s'il en trouve une, sinon il la crée. Deux casques qui créent en même temps se retrouvent seuls.
    /// - Solo : repli mono-joueur (même build, quadrant 0).
    /// - Spectateur : le pupitre du maître du jeu (PC) rejoint ou héberge sans avatar ni quadrant, même en cours de partie.
    /// - Reconnexion : un casque qui décroche en pleine partie se reconnecte seul et retrouve son quadrant.
    /// </summary>
    public class ConnectionManager : MonoBehaviour
    {
        [SerializeField] NetworkManager networkManager;
        [SerializeField] UnityTransport transport;
        [SerializeField] LanDiscovery lanDiscovery;

        public static ConnectionManager Instance { get; private set; }

        // 10 essais espacés de 3 s : un partage de connexion qui décroche une vingtaine de secondes ne fait pas perdre la partie
        // (l'hôte garde le quadrant libre pendant 30 s, voir GameStateManager.reconnectGrace).
        const int ReconnectAttempts = 10;
        const float ReconnectDelay = 3f;
        /// <summary>En ligne : nombre d'essais pour obtenir la session, et délai maximal pour que Netcode se connecte au relais.</summary>
        const int OnlineAttempts = 3;
        const float OnlineConnectTimeout = 25f;
        /// <summary>
        /// Connexion directe (réseau local) : 10 essais d'1 s. Netcode en fait 60 par défaut, soit une minute bloqué sur
        /// « Connexion… » sans bouton ni explication quand l'hôte est injoignable.
        /// </summary>
        const int DirectConnectTimeoutMs = 1000;
        const int DirectConnectAttempts = 10;
        /// <summary>Propriétés de session en ligne (indexées pour pouvoir filtrer la recherche).</summary>
        const string VersionProperty = "version";
        const string PhaseProperty = "phase";
        const string PhaseOpen = "ouvert";
        const string PhaseClosed = "ferme";
        const byte NoQuadrant = 255;
        /// <summary>
        /// « Jouer ensemble » : durée de recherche avant de créer la partie, plus une part au hasard (deux casques qui
        /// appuient ensemble ne créent pas leur partie au même instant).
        /// </summary>
        const float AutoSearchTime = 2.5f;
        const float AutoSearchJitter = 1.5f;
        /// <summary>« Jouer ensemble » : nouvelles recherches si la partie trouvée ne répond pas (hôte qui vient de partir).</summary>
        const int AutoRetries = 2;
        /// <summary>Une partie vue sur le réseau disparaît du menu si son hôte se tait plus longtemps que ça.</summary>
        const float NearbyLifetime = 5f;
        /// <summary>Hôte resté seul : au bout de ce délai, le menu explique quoi vérifier.</summary>
        const float AloneHelpDelay = 25f;
        /// <summary>Refus volontaires de l'hôte : seuls motifs pour lesquels un casque ne retente pas sa connexion.</summary>
        const string ReasonFull = "Partie complète / Game full";
        const string ReasonStarted = "Plongée déjà commencée / Dive already started";

        /// <summary>Ce poste est le pupitre du maître du jeu : pas d'avatar, pas de quadrant.</summary>
        public bool Spectator { get; set; }

        // Serveur : clients spectateurs (autorisés à piloter la partie) et quadrant redemandé par un casque qui revient.
        static readonly HashSet<ulong> gameMasters = new HashSet<ulong>();
        static readonly Dictionary<ulong, int> preferredQuadrants = new Dictionary<ulong, int>();

        /// <summary>Serveur : l'hôte et les pupitres peuvent piloter la partie (indices, passer une énigme, relancer).</summary>
        public static bool IsGameMaster(ulong clientId) => clientId == NetworkManager.ServerClientId || gameMasters.Contains(clientId);

        /// <summary>Serveur : quadrant que ce client occupait avant de décrocher (-1 si aucun).</summary>
        public static int PreferredQuadrant(ulong clientId) => preferredQuadrants.TryGetValue(clientId, out int q) ? q : -1;

        public ConnectionState State { get; private set; } = ConnectionState.Offline;
        public ConnectionMode Mode { get; private set; } = ConnectionMode.None;
        public string Status => Loc.T(statusFrench, statusEnglish);
        const string OfflineFrench = "Prêt à plonger";
        const string OfflineEnglish = "Ready to dive";
        string statusFrench = OfflineFrench;
        string statusEnglish = OfflineEnglish;

        /// <summary>Une partie du réseau local attend des plongeurs (vue par la recherche de fond du menu).</summary>
        public bool HasNearbyGame => !IsBusy && nearbyUntil > Time.unscaledTime && nearby.Joinable;
        public LanHost NearbyGame => nearby;
        /// <summary>Hôte local : code à donner aux autres si la recherche automatique ne passe pas (vide sinon).</summary>
        public string JoinCode => State == ConnectionState.Online && Mode == ConnectionMode.LanHost ? joinCode : string.Empty;
        /// <summary>Hôte local sans personne depuis un moment : le réseau bloque peut-être les casques entre eux.</summary>
        public bool AloneTooLong { get; private set; }

        /// <summary>Déclenché à chaque changement d'état (pour l'UI, pas de polling).</summary>
        public event Action StateChanged;

        GameConfig config;
        ISession session;
        float lanJoinDeadline;
        string lastAddress;
        ushort lastPort;
        string lastSessionId;
        ConnectionMode lastMode;
        int lastQuadrant = -1;
        int reconnectsLeft;
        bool reconnecting;
        float onlineDeadline;
        LanHost ignoredHost;
        bool hasIgnoredHost;
        string connectingAddress;
        // Réseau local automatique.
        LanHost nearby;
        float nearbyUntil;
        bool nearbyShown;
        string joinCode = string.Empty;
        bool automatic;
        int autoRetriesLeft;
        bool switching;
        float aloneSince;
        float nextDiscoveryRestart;

        void Awake()
        {
            Instance = this;
            config = GameConfig.Instance;

            networkManager.NetworkConfig.TickRate = (uint)config.NetworkTickRate;
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = ApproveConnection;

            networkManager.OnServerStarted += OnServerStarted;
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientStopped += OnClientStopped;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            lanDiscovery.HostSeen += OnLanHostSeen;
            lanDiscovery.WatchRivals = () => automatic && Alone;
            lanDiscovery.SessionInfo = LanSessionInfo;
            LocalRig.QuadrantAssigned += OnQuadrantAssigned;
            GameStateManager.PhaseChanged += OnPhaseChanged;
            transport.ConnectTimeoutMS = DirectConnectTimeoutMs;
            transport.MaxConnectAttempts = DirectConnectAttempts;
            Debug.Log("[Abysses] Version réseau : " + NetworkVersion.Value);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (networkManager != null)
            {
                networkManager.OnServerStarted -= OnServerStarted;
                networkManager.OnClientConnectedCallback -= OnClientConnected;
                networkManager.OnClientStopped -= OnClientStopped;
                networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            if (lanDiscovery != null) lanDiscovery.HostSeen -= OnLanHostSeen;
            LocalRig.QuadrantAssigned -= OnQuadrantAssigned;
            GameStateManager.PhaseChanged -= OnPhaseChanged;
        }

        /// <summary>Hôte LAN : « joueurs:max:ouvert », glissé dans chaque annonce.</summary>
        string LanSessionInfo()
        {
            GameStateManager state = GameStateManager.Instance;
            int players = NetworkPlayer.All.Count;
            bool open = !switching && players < config.MaxPlayers && (state == null || state.Phase.Value == GamePhase.Lobby);
            return players + ":" + config.MaxPlayers + ":" + (open ? "1" : "0");
        }

        /// <summary>Hôte en ligne : la session n'apparaît plus dans la recherche une fois la plongée partie.</summary>
        async void OnPhaseChanged(GamePhase phase)
        {
            if (session == null || !session.IsHost) return;
            try
            {
                IHostSession host = session.AsHost();
                host.SetProperty(PhaseProperty, new SessionProperty(phase == GamePhase.Lobby ? PhaseOpen : PhaseClosed,
                    VisibilityPropertyOptions.Public, PropertyIndex.String2));
                await host.SavePropertiesAsync();
            }
            catch (Exception e) { Debug.LogWarning("[Abysses] Mise à jour de la session en ligne : " + e.Message); }
        }

        void OnQuadrantAssigned(int quadrant) => lastQuadrant = quadrant;

        /// <summary>Données envoyées à l'hôte à la connexion : spectateur ? quadrant à retrouver ?</summary>
        void PreparePayload()
        {
            byte quadrant = reconnecting && PlayArea.IsValid(lastQuadrant) ? (byte)lastQuadrant : NoQuadrant;
            networkManager.NetworkConfig.ConnectionData = new[] { Spectator ? (byte)1 : (byte)0, quadrant };
        }

        // ---------- Actions du menu ----------

        /// <summary>
        /// Partie en ligne via Relay : le premier casque crée la session, les suivants la rejoignent.
        /// Plusieurs essais (deux casques qui appuient en même temps, réseau mobile lent) ; une session ratée est
        /// toujours quittée, sinon elle garderait un « membre fantôme » qui finit par remplir ou bloquer la session commune.
        /// </summary>
        public async void JoinOnline()
        {
            if (IsBusy) return;
            lanDiscovery.Stop();
            automatic = false;
            Mode = ConnectionMode.Online;
            SetState(ConnectionState.Connecting, "Connexion aux services Unity…", "Connecting to Unity services…");
            Exception last = null;
            for (int attempt = 1; attempt <= OnlineAttempts; attempt++)
            {
                try
                {
                    if (UnityServices.State != ServicesInitializationState.Initialized)
                        await UnityServices.InitializeAsync();
                    if (!AuthenticationService.Instance.IsSignedIn)
                        await AuthenticationService.Instance.SignInAnonymouslyAsync();

                    SetState(ConnectionState.Connecting, attempt == 1 ? "Recherche de l'équipe…" : "Recherche de l'équipe… (essai " + attempt + ")",
                        attempt == 1 ? "Looking for the team…" : "Looking for the team… (attempt " + attempt + ")");
                    PreparePayload();
                    if (reconnecting && !string.IsNullOrEmpty(lastSessionId))
                    {
                        session = await MultiplayerService.Instance.JoinSessionByIdAsync(lastSessionId);
                    }
                    else
                    {
                        // Recherche d'une équipe qui attend en surface, avec la même version du jeu ; sinon ce casque en crée une.
                        // (Avant : un nom de session unique pour tout le monde. Une session restée ouverte par un casque
                        // éteint, ou une autre équipe en pleine partie, bloquait tous les suivants.)
                        // Petit délai aléatoire : deux casques qui appuient en même temps ne créent pas deux sessions.
                        await System.Threading.Tasks.Task.Delay(UnityEngine.Random.Range(0, 1200));
                        if (Mode != ConnectionMode.Online) return;
                        var quickJoin = new QuickJoinOptions
                        {
                            CreateSession = true,
                            Timeout = TimeSpan.FromSeconds(3),
                            Filters = new List<FilterOption>
                            {
                                new FilterOption(FilterField.StringIndex1, NetworkVersion.Value, FilterOperation.Equal),
                                new FilterOption(FilterField.StringIndex2, PhaseOpen, FilterOperation.Equal),
                                new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater),
                            },
                        };
                        // Les pupitres spectateurs ne comptent pas comme plongeurs : une place de plus dans la session.
                        var options = new SessionOptions
                        {
                            Name = config.SessionName + "-" + UnityEngine.Random.Range(1000, 9999),
                            MaxPlayers = config.MaxPlayers + 1,
                            IsPrivate = false,
                            SessionProperties = new Dictionary<string, SessionProperty>
                            {
                                [VersionProperty] = new SessionProperty(NetworkVersion.Value, VisibilityPropertyOptions.Public, PropertyIndex.String1),
                                [PhaseProperty] = new SessionProperty(PhaseOpen, VisibilityPropertyOptions.Public, PropertyIndex.String2),
                            },
                        }.WithRelayNetwork();
                        session = await MultiplayerService.Instance.MatchmakeSessionAsync(quickJoin, options);
                    }
                    if (Mode != ConnectionMode.Online)
                    {
                        // Annulé pendant l'attente (bouton Quitter).
                        LeaveSessionQuietly();
                        return;
                    }
                    lastSessionId = session.Id;
                    // Les services démarrent Netcode pendant l'attente de la session : la connexion au relais est souvent
                    // DÉJÀ établie ici (OnClientConnected est passé, état Online). Il ne faut surtout pas repasser en
                    // « Connexion au relais… » : le délai de 25 s ci-dessous coupait alors la partie de tout le monde.
                    if (State == ConnectionState.Online && networkManager.IsListening) return;
                    // Sinon, l'état passera à Online dans OnClientConnected, une fois Netcode réellement connecté au relais.
                    onlineDeadline = Time.unscaledTime + OnlineConnectTimeout;
                    SetState(ConnectionState.Connecting, "Connexion au relais…", "Connecting to the relay…");
                    return;
                }
                catch (Exception e)
                {
                    last = e;
                    Debug.LogWarning($"[Abysses] En ligne, essai {attempt}/{OnlineAttempts} : {e.GetType().Name} — {e.Message}");
                    LeaveSessionQuietly();
                    if (Mode != ConnectionMode.Online) return;
                    if (attempt < OnlineAttempts) await System.Threading.Tasks.Task.Delay(2000);
                }
            }
            if (last != null) Debug.LogException(last);
            // La cause s'affiche dans le menu : sans câble ni console, c'est le seul diagnostic possible au casque.
            string cause = last != null ? OnlineFailureCause(last) : "?";
            Fail("Connexion en ligne impossible :\n" + cause + "\nEssayez le réseau local.", "Online connection failed:\n" + cause + "\nTry the local network.");
        }

        /// <summary>
        /// Quitte la session des services en ligne sans attendre (ni planter si elle n'existe plus).
        /// L'hôte la supprime : sinon elle resterait visible, sans relais derrière, et les casques suivants la rejoindraient
        /// pour rien (« l'hôte ne répond pas »).
        /// </summary>
        async void LeaveSessionQuietly()
        {
            if (session == null) return;
            ISession leaving = session;
            session = null;
            try
            {
                if (leaving.IsHost) await leaving.AsHost().DeleteAsync();
                else await leaving.LeaveAsync();
            }
            catch (Exception e) { Debug.LogWarning("[Abysses] Sortie de session : " + e.Message); }
        }

        /// <summary>
        /// « Jouer ensemble », le même bouton pour tout le monde : rejoint la partie locale qui attend, sinon la crée.
        /// </summary>
        public void PlayLan()
        {
            if (IsBusy) return;
            StopReconnecting();
            bool found = HasNearbyGame;
            automatic = true;
            autoRetriesLeft = AutoRetries;
            if (found) ConnectTo(nearby.Address, nearby.Port);
            else BeginSearch(AutoSearchTime + UnityEngine.Random.Range(0f, AutoSearchJitter));
        }

        /// <summary>Crée une partie sur le réseau local, sans chercher les autres (une deuxième équipe sur le même Wi-Fi).</summary>
        public void HostLan()
        {
            if (IsBusy) return;
            StopReconnecting();
            automatic = false;
            StartLanHost();
        }

        /// <summary>Test des parties créées en double : héberge comme « Jouer ensemble » quand il n'a trouvé personne.</summary>
        public void HostLanAutomatically()
        {
            if (IsBusy) return;
            automatic = true;
            autoRetriesLeft = AutoRetries;
            StartLanHost();
        }

        /// <summary>Port de jeu de cette machine quand elle héberge (tests à plusieurs instances sur un même Mac).</summary>
        public ushort HostPort { get; set; }

        void StartLanHost()
        {
            lanDiscovery.Stop();
            Mode = ConnectionMode.LanHost;
            SetState(ConnectionState.Connecting, "Création de la partie…", "Creating the game…");
            transport.SetConnectionData("127.0.0.1", HostPort != 0 ? HostPort : config.LanPort, "0.0.0.0");
            PreparePayload();
            if (!networkManager.StartHost()) Fail("Impossible de créer la partie.\nRelancez le jeu sur ce casque.", "Could not create the game.\nRestart the game on this headset.");
        }

        /// <summary>Cherche un hôte sur le réseau local puis s'y connecte automatiquement (sans jamais en créer un).</summary>
        public void JoinLan()
        {
            if (IsBusy) return;
            automatic = false;
            BeginSearch(config.LanJoinTimeout);
        }

        void BeginSearch(float duration)
        {
            Mode = ConnectionMode.LanClient;
            SetState(ConnectionState.Connecting, "Recherche de l'équipe…", "Looking for the team…");
            lanJoinDeadline = Time.unscaledTime + duration;
            hasIgnoredHost = false;
            lanDiscovery.StartListening(config.LanDiscoveryPort);
            // Sans écoute possible, « Jouer ensemble » crée quand même la partie (les autres la rejoignent par son code).
            if (!lanDiscovery.IsActive && !automatic) Fail("Réseau local indisponible.\nLe Wi-Fi du casque est-il activé ?", "Local network unavailable.\nIs the headset's Wi-Fi on?");
        }

        /// <summary>Rejoint directement une adresse connue (code tapé dans le menu, pupitre, tests).</summary>
        public void JoinDirect(string address)
        {
            if (IsBusy) return;
            automatic = false;
            ConnectTo(address, config.LanPort);
        }

        void ConnectTo(string address, ushort port)
        {
            lanDiscovery.Stop();
            Mode = ConnectionMode.LanClient;
            SetState(ConnectionState.Connecting, "Partie trouvée, connexion…", "Game found, connecting…");
            lastAddress = address;
            lastPort = port;
            connectingAddress = address;
            transport.SetConnectionData(address, port);
            PreparePayload();
            if (!networkManager.StartClient()) Fail("Connexion à " + address + " impossible.", "Could not connect to " + address + ".");
        }

        /// <summary>
        /// Deux parties créées en même temps : celle-ci, encore vide, se ferme et rejoint l'autre. Le joueur n'a rien à faire.
        /// </summary>
        IEnumerator SwitchTo(LanHost host)
        {
            switching = true;
            Debug.Log("[Abysses] Deux parties créées en même temps : on rejoint celle de " + host.Address + ":" + host.Port);
            lanDiscovery.Stop();
            SetState(ConnectionState.Connecting, "Équipe trouvée, on la rejoint…", "Team found, joining…");
            networkManager.Shutdown();
            while (networkManager.IsListening || networkManager.ShutdownInProgress) yield return null;
            yield return null;
            switching = false;
            // Annulé entre-temps (bouton « Annuler »).
            if (State != ConnectionState.Connecting || Mode != ConnectionMode.LanHost) yield break;
            ConnectTo(host.Address, host.Port);
        }

        /// <summary>Repli mono-joueur : hôte local sans annonce.</summary>
        public void PlaySolo()
        {
            if (IsBusy) return;
            lanDiscovery.Stop();
            automatic = false;
            Mode = ConnectionMode.Solo;
            SetState(ConnectionState.Connecting, "Lancement en solo…", "Starting solo…");
            transport.SetConnectionData("127.0.0.1", config.LanPort, "127.0.0.1");
            PreparePayload();
            if (!networkManager.StartHost()) Fail("Impossible de lancer la partie solo.", "Could not start the solo game.");
        }

        /// <summary>Quitte la partie, quel que soit le mode.</summary>
        public async void Leave()
        {
            StopReconnecting();
            automatic = false;
            Mode = ConnectionMode.None;
            SetState(ConnectionState.Offline, OfflineFrench, OfflineEnglish);
            lanDiscovery.Stop();

            LeaveSessionQuietly();
            if (networkManager.IsListening) networkManager.Shutdown();
            await System.Threading.Tasks.Task.Yield();
        }

        public bool IsBusy => State == ConnectionState.Connecting || State == ConnectionState.Online;

        // ---------- Netcode ----------

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            // L'hôte passe aussi par ici (avant que l'état de partie n'existe) : toujours accepté.
            bool isHost = request.ClientNetworkId == NetworkManager.ServerClientId;
            byte[] payload = request.Payload;
            bool spectator = payload != null && payload.Length > 0 && payload[0] == 1;
            int wanted = payload != null && payload.Length > 1 && payload[1] != NoQuadrant ? payload[1] : -1;

            // Spectateur (pupitre) : toujours accepté, sans avatar, et autorisé à piloter la partie.
            if (spectator)
            {
                if (!isHost) gameMasters.Add(request.ClientNetworkId);
                response.Approved = true;
                response.CreatePlayerObject = false;
                response.Pending = false;
                return;
            }

            GameStateManager state = GameStateManager.Instance;
            bool hasRoom = NetworkPlayer.All.Count < config.MaxPlayers;
            bool inLobby = state == null || state.Phase.Value == GamePhase.Lobby;
            // Retour d'un casque qui a décroché : son quadrant est libre (même si son module a été résolu entre-temps).
            bool rejoin = !inLobby && PlayArea.IsValid(wanted) && (NetworkPlayer.OccupiedQuadrantMask() & (1 << wanted)) == 0;

            response.Approved = isHost || (hasRoom && (inLobby || rejoin));
            response.CreatePlayerObject = response.Approved;
            response.Reason = response.Approved ? string.Empty : !hasRoom ? ReasonFull : ReasonStarted;
            response.Pending = false;
            if (response.Approved && PlayArea.IsValid(wanted)) preferredQuadrants[request.ClientNetworkId] = wanted;
        }

        void OnServerStarted()
        {
            // Les clients gardent la scène Station déjà chargée et ne chargent que les étages en additif.
            networkManager.SceneManager.SetClientSynchronizationMode(LoadSceneMode.Additive);
            if (Mode == ConnectionMode.LanHost) Announce();
        }

        void Announce() => lanDiscovery.StartBroadcasting(config.LanDiscoveryPort, HostPort != 0 ? HostPort : config.LanPort, automatic);

        void OnClientDisconnected(ulong clientId)
        {
            if (!networkManager.IsServer) return;
            gameMasters.Remove(clientId);
            preferredQuadrants.Remove(clientId);
        }

        void OnClientConnected(ulong clientId)
        {
            if (clientId != networkManager.LocalClientId) return;
            onlineDeadline = 0f;
            connectingAddress = null;
            StopReconnecting();
            lastMode = Mode;
            if (Spectator) SetState(ConnectionState.Online, "Pupitre connecté", "Console connected");
            else if (Mode == ConnectionMode.Solo) SetState(ConnectionState.Online, "Partie solo", "Solo game");
            else if (networkManager.IsHost && Mode == ConnectionMode.LanHost)
            {
                joinCode = LanDiscovery.LocalCode();
                aloneSince = Time.unscaledTime;
                AloneTooLong = false;
                bool diving = automatic && hasIgnoredHost && ignoredHost.SameVersion;
                // Une autre équipe plonge déjà sur ce Wi-Fi : le dire, sinon un retardataire croirait l'avoir rejointe.
                SetState(ConnectionState.Online, diving ? "Nouvelle partie créée\n(une autre équipe plonge déjà)" : "Partie créée, l'équipe peut rejoindre",
                    diving ? "New game created\n(another team is already diving)" : "Game created, the team can join");
            }
            else if (networkManager.IsHost) SetState(ConnectionState.Online, "Partie créée, l'équipe peut rejoindre", "Game created, the team can join");
            else SetState(ConnectionState.Online, "Équipe rejointe", "Team joined");
        }

        void OnClientStopped(bool wasHost)
        {
            lanDiscovery.Stop();
            UnloadFloors();
            if (networkManager.IsServer || wasHost)
            {
                gameMasters.Clear();
                preferredQuadrants.Clear();
            }
            // Bascule vers l'autre partie créée en même temps : SwitchTo enchaîne lui-même sur la connexion.
            if (switching) return;
            // Arrêt volontaire (Leave) : l'état est déjà Offline.
            if (State == ConnectionState.Offline) return;
            bool wasOnline = State == ConnectionState.Online;
            ConnectionMode stoppedMode = Mode;
            string unreachable = connectingAddress;
            connectingAddress = null;
            // On sort proprement de la session en ligne (la reconnexion la rejoindra par son identifiant).
            LeaveSessionQuietly();
            Mode = ConnectionMode.None;
            // Motif envoyé par l'hôte en cas de refus (partie complète, plongée commencée…).
            string reason = networkManager.DisconnectReason;

            // Casque client qui décroche (Wi-Fi, délai dépassé, coupure côté hôte) : on retente seul, il retrouvera son quadrant.
            // Netcode remplit aussi le motif pour une simple coupure : seuls nos refus d'admission arrêtent les essais.
            bool refused = reason == ReasonFull || reason == ReasonStarted;
            bool canRetry = !wasHost && !refused
                && (lastMode == ConnectionMode.LanClient || lastMode == ConnectionMode.Online);
            if (canRetry && (wasOnline || reconnecting))
            {
                if (!reconnecting)
                {
                    reconnecting = true;
                    reconnectsLeft = ReconnectAttempts;
                }
                if (reconnectsLeft-- > 0)
                {
                    SetState(ConnectionState.Failed, "Connexion perdue — reconnexion…", "Connection lost — reconnecting…");
                    StartCoroutine(Reconnect());
                    return;
                }
                StopReconnecting();
            }
            if (!refused && !wasOnline && stoppedMode == ConnectionMode.LanClient && !string.IsNullOrEmpty(unreachable))
            {
                // « Jouer ensemble » : l'hôte trouvé est peut-être parti entre-temps, on recommence la recherche.
                if (automatic && autoRetriesLeft-- > 0)
                {
                    StartCoroutine(SearchAgain());
                    return;
                }
                // Jamais connecté : l'hôte a été vu (ou son code tapé) mais ne répond pas sur le port de jeu.
                SetState(ConnectionState.Failed,
                    "Le casque " + unreachable + " ne répond pas.\nA-t-il créé la partie ? Est-il sur le même Wi-Fi ?",
                    "Headset " + unreachable + " is not answering.\nDid it create the game? Is it on the same Wi-Fi?");
                return;
            }
            bool mismatch = !refused && !string.IsNullOrEmpty(reason) && reason.IndexOf("config", StringComparison.OrdinalIgnoreCase) >= 0;
            if (mismatch)
            {
                SetState(ConnectionState.Failed, "Version du jeu différente de celle de l'hôte.\nInstallez le même APK sur tous les casques.",
                    "Game version differs from the host's.\nInstall the same APK on every headset.");
                return;
            }
            SetState(ConnectionState.Failed, refused ? "Refusé : " + reason : "Connexion perdue.",
                refused ? "Refused: " + reason : "Connection lost.");
        }

        /// <summary>
        /// Netcode ne décharge pas les étages chargés en additif quand la session s'arrête : sans ça, un étage resterait
        /// affiché (brouillard compris) et la partie suivante en chargerait un second par-dessus.
        /// </summary>
        void UnloadFloors()
        {
            Scene station = gameObject.scene;
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != station && scene.isLoaded && scene.name.StartsWith("Etage", StringComparison.Ordinal))
                    SceneManager.UnloadSceneAsync(scene);
            }
        }

        /// <summary>Netcode doit avoir fini de s'arrêter avant une nouvelle connexion (on est dans son rappel d'arrêt).</summary>
        IEnumerator SearchAgain()
        {
            Mode = ConnectionMode.LanClient;
            SetState(ConnectionState.Connecting, "Recherche de l'équipe…", "Looking for the team…");
            lanJoinDeadline = float.MaxValue;
            while (networkManager.IsListening || networkManager.ShutdownInProgress) yield return null;
            yield return null;
            if (State != ConnectionState.Connecting || Mode != ConnectionMode.LanClient) yield break;
            BeginSearch(AutoSearchTime + UnityEngine.Random.Range(0f, AutoSearchJitter));
        }

        IEnumerator Reconnect()
        {
            yield return new WaitForSecondsRealtime(ReconnectDelay);
            if (!reconnecting || State != ConnectionState.Failed) yield break;
            if (lastMode == ConnectionMode.Online) JoinOnline();
            else if (!string.IsNullOrEmpty(lastAddress)) ConnectTo(lastAddress, lastPort);
            else StopReconnecting();
        }

        void StopReconnecting()
        {
            reconnecting = false;
            reconnectsLeft = 0;
        }

        /// <summary>Hôte local en surface, sans aucun autre casque ni pupitre connecté.</summary>
        bool Alone => Mode == ConnectionMode.LanHost && State == ConnectionState.Online && !switching && networkManager.IsServer
            && networkManager.ConnectedClientsIds.Count <= 1
            && (GameStateManager.Instance == null || GameStateManager.Instance.Phase.Value == GamePhase.Lobby);

        void OnLanHostSeen(LanHost host)
        {
            // Hôte automatique encore seul : on s'efface devant une équipe déjà formée ou, à égalité, devant le plus petit rang
            // (les deux casques font la même comparaison : un seul des deux bascule).
            if (Mode == ConnectionMode.LanHost)
            {
                if (automatic && Alone && host.Joinable
                    && (host.Players > 1 || string.CompareOrdinal(host.Rank, lanDiscovery.Rank) < 0))
                    StartCoroutine(SwitchTo(host));
                return;
            }
            // Recherche demandée par le joueur.
            if (Mode == ConnectionMode.LanClient && State == ConnectionState.Connecting && !networkManager.IsClient)
            {
                if (host.Joinable) ConnectTo(host.Address, host.Port);
                else
                {
                    // On continue de chercher ; le motif ne sert que si personne d'autre n'est trouvé.
                    if (!hasIgnoredHost) Debug.Log("[Abysses] Hôte ignoré : " + host.Address + " (version " + host.Version + ", " + host.Players + "/" + host.Max + ")");
                    ignoredHost = host;
                    hasIgnoredHost = true;
                }
                return;
            }
            // Recherche de fond, menu ouvert : la partie qui attend s'affiche sur le bouton.
            if (IsBusy || reconnecting || !host.Joinable) return;
            bool changed = !nearbyShown || nearby.Address != host.Address || nearby.Players != host.Players;
            // Deux parties sur le réseau : on garde celle qui est affichée tant qu'elle répond.
            if (nearbyShown && nearby.Address != host.Address && nearbyUntil > Time.unscaledTime) return;
            nearby = host;
            nearbyUntil = Time.unscaledTime + NearbyLifetime;
            nearbyShown = true;
            if (changed) StateChanged?.Invoke();
        }

        /// <summary>Casque ressorti de veille ou Wi-Fi changé dans les réglages : adresses et code recalculés.</summary>
        void OnApplicationFocus(bool focus)
        {
            if (!focus || lanDiscovery == null) return;
            lanDiscovery.RefreshNetwork();
            if (string.IsNullOrEmpty(JoinCode)) return;
            joinCode = LanDiscovery.LocalCode();
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Découverte toujours en marche quand elle sert : recherche de fond tant qu'on est au menu, annonce tant qu'on héberge
        /// (un socket coupé par la mise en veille du casque rendait la partie introuvable jusqu'à la fin).
        /// </summary>
        void KeepDiscoveryAlive()
        {
            if (nearbyShown && nearbyUntil <= Time.unscaledTime)
            {
                nearbyShown = false;
                StateChanged?.Invoke();
            }
            if (lanDiscovery.IsActive || switching || reconnecting || Time.unscaledTime < nextDiscoveryRestart) return;
            nextDiscoveryRestart = Time.unscaledTime + 3f;
            if (Mode == ConnectionMode.LanHost && State == ConnectionState.Online) Announce();
            else if (!IsBusy) lanDiscovery.StartListening(config.LanDiscoveryPort, true);
        }

        void WatchLoneliness()
        {
            if (Mode != ConnectionMode.LanHost || State != ConnectionState.Online) return;
            if (!Alone) aloneSince = Time.unscaledTime;
            bool tooLong = Time.unscaledTime - aloneSince > AloneHelpDelay;
            if (tooLong == AloneTooLong) return;
            AloneTooLong = tooLong;
            StateChanged?.Invoke();
        }

        void Update()
        {
            KeepDiscoveryAlive();
            WatchLoneliness();
            // En ligne : session obtenue mais le relais ne répond pas (hôte parti sans fermer la session, réseau coupé).
            if (Mode == ConnectionMode.Online && State == ConnectionState.Connecting && onlineDeadline > 0f && Time.unscaledTime > onlineDeadline)
            {
                onlineDeadline = 0f;
                LeaveSessionQuietly();
                if (networkManager.IsListening) networkManager.Shutdown();
                Fail("L'hôte en ligne ne répond pas.\nRéessayez, ou passez en réseau local.", "The online host is not responding.\nTry again, or use the local network.");
                return;
            }
            // Attente d'un hôte LAN.
            if (Mode != ConnectionMode.LanClient || State != ConnectionState.Connecting || networkManager.IsClient) return;
            if (Time.unscaledTime > lanJoinDeadline)
            {
                lanDiscovery.Stop();
                // Version différente : créer une partie à part laisserait les deux casques attendre pour rien.
                if (hasIgnoredHost && !ignoredHost.SameVersion)
                {
                    Fail("Partie trouvée, mais avec une autre version du jeu.\nInstallez le même APK sur tous les casques.",
                        "Game found, but with another version.\nInstall the same APK on every headset.");
                    return;
                }
                if (automatic)
                {
                    StartLanHost();
                    return;
                }
                if (hasIgnoredHost)
                {
                    bool full = ignoredHost.Players >= ignoredHost.Max;
                    Fail(full ? "La partie est complète (" + ignoredHost.Players + "/" + ignoredHost.Max + ")." : "La plongée a déjà commencé.",
                        full ? "The game is full (" + ignoredHost.Players + "/" + ignoredHost.Max + ")." : "The dive has already started.");
                    return;
                }
                Fail("Aucune partie trouvée.\nTous les casques sont-ils sur le même Wi-Fi ?", "No game found.\nAre all headsets on the same Wi-Fi?");
            }
        }

        /// <summary>Message court et compréhensible pour les échecs les plus courants des services en ligne.</summary>
        static string OnlineFailureCause(Exception e)
        {
            string text = e.Message ?? string.Empty;
            for (Exception inner = e.InnerException; inner != null; inner = inner.InnerException)
                text += " | " + inner.Message;
            string lower = text.ToLowerInvariant();
            if (lower.Contains("project") && (lower.Contains("not found") || lower.Contains("link")))
                return "projet Unity Cloud non lié (Project Settings → Services).";
            if (lower.Contains("forbidden") || lower.Contains("not enabled") || lower.Contains("403"))
                return "Relay / Lobby non activés sur cloud.unity.com.";
            if (lower.Contains("timeout") || lower.Contains("timed out") || lower.Contains("network") || lower.Contains("host"))
                return "pas d'accès Internet (ou réseau filtré).";
            return text.Length > 90 ? text.Substring(0, 90) + "…" : text;
        }

        void Fail(string message, string english)
        {
            Mode = ConnectionMode.None;
            if (reconnecting && reconnectsLeft-- > 0)
            {
                SetState(ConnectionState.Failed, "Connexion perdue — reconnexion…", "Connection lost — reconnecting…");
                StartCoroutine(Reconnect());
                return;
            }
            StopReconnecting();
            SetState(ConnectionState.Failed, message, english);
        }

        void SetState(ConnectionState state, string status, string english)
        {
            State = state;
            statusFrench = status;
            statusEnglish = english;
            // Trace dans le journal (logcat sur le Quest) : indispensable pour diagnostiquer une connexion chez EVA.
            Debug.Log($"[Abysses] Connexion : {state} — {status}");
            StateChanged?.Invoke();
        }
    }
}
