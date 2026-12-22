using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Abysses.Core;
using Abysses.Network;

namespace Abysses.Level
{
    public enum GamePhase : byte
    {
        /// <summary>Dans les cabines, avant la plongée.</summary>
        Lobby,
        /// <summary>Étage en cours, énigmes à résoudre.</summary>
        Playing,
        /// <summary>Étage résolu : retour dans les cabines pour descendre.</summary>
        FloorSolved,
        /// <summary>Descente en ascenseur, chargement de l'étage suivant.</summary>
        Descending,
        /// <summary>Remontée d'urgence lancée : fin de partie.</summary>
        Finished,
    }

    /// <summary>
    /// Machine d'états de la partie, autorité serveur. Les clients réagissent aux NetworkVariables (aucun polling).
    /// Gère la descente : déchargement de l'étage courant, chargement additif du suivant, synchronisé par NetworkSceneManager.
    /// </summary>
    public class GameStateManager : NetworkBehaviour
    {
        [Tooltip("Scènes des étages, dans l'ordre de la descente. Elles doivent être dans les Build Settings.")]
        [SerializeField] string[] floorScenes = { "Etage1_Habitat", "Etage2_Labo", "Etage3_Ballasts", "Etage4_Coeur" };
        [Tooltip("Profondeur affichée pour chaque palier (surface puis étages), en mètres.")]
        [SerializeField] int[] floorDepths = { 0, 200, 1500, 2800, 4000 };
        [Tooltip("Durée minimale d'une descente en ascenseur (s).")]
        [SerializeField, Min(2f)] float descentDuration = 8f;
        [Tooltip("Première plongée (surface → étage 1) : plus longue, on voit la mer monter devant les hublots.")]
        [SerializeField, Min(2f)] float firstDescentDuration = 22f;
        [Tooltip("Pendant la première plongée, l'étage 1 n'est chargé qu'une fois la surface masquée par le puits d'eau (SurfaceWorld).")]
        [SerializeField, Min(0f)] float surfaceHideTime = 9.5f;
        [Tooltip("Délai laissé à un joueur déconnecté pour revenir avant que son module ne soit résolu automatiquement (s).")]
        [SerializeField, Min(0f)] float reconnectGrace = 30f;

        public static GameStateManager Instance { get; private set; }

        /// <summary>Changement de phase, sur tous les clients.</summary>
        public static event Action<GamePhase> PhaseChanged;

        /// <summary>Changement des joueurs présents dans leur cabine, sur tous les clients.</summary>
        public static event Action<int> ReadyChanged;
        /// <summary>
        /// Les modules actifs ont changé en cours d'étage (joueur parti, après le délai de grâce) : les affichages croisés
        /// recalculent chez qui montrer chaque info.
        /// </summary>
        public static event Action ModulesChanged;

        // ⚠️ Netcode applique les variables chez les clients dans leur ordre de déclaration, et déclenche l'événement de
        // chacune au passage. Tout ce que lisent les abonnés de PhaseChanged (horaires, étage, modules actifs, cabines,
        // mode facile) est donc déclaré AVANT la phase : à l'arrivée sur un étage, un casque client voit déjà le bon étage
        // et les bons modules (sinon les affichages croisés et les fragments du verrou partaient d'un masque vide).
        public readonly NetworkVariable<double> StartTime = new NetworkVariable<double>(0);
        public readonly NetworkVariable<double> EndTime = new NetworkVariable<double>(0);
        /// <summary>0 = surface, puis 1..N.</summary>
        public readonly NetworkVariable<int> Floor = new NetworkVariable<int>(0);
        /// <summary>Quadrants occupés au début de l'étage (bit n = Qn).</summary>
        public readonly NetworkVariable<int> ActiveMask = new NetworkVariable<int>(0);
        /// <summary>Quadrants dont le joueur est dans sa cabine.</summary>
        public readonly NetworkVariable<int> ReadyMask = new NetworkVariable<int>(0);
        /// <summary>Mode facile (enfants, débutants) : indices plus fréquents, leviers plus tolérants. Choisi à la surface.</summary>
        public readonly NetworkVariable<bool> EasyMode = new NetworkVariable<bool>(false);

        public readonly NetworkVariable<GamePhase> Phase = new NetworkVariable<GamePhase>(GamePhase.Lobby);
        /// <summary>Meilleurs temps de l'hôte, format brut <see cref="Leaderboard"/> (affiché dans la langue de chacun).</summary>
        public readonly NetworkVariable<FixedString512Bytes> Leaderboard = new NetworkVariable<FixedString512Bytes>();

        /// <summary>Changement du mode facile ou du classement, sur tous les clients.</summary>
        public static event Action SettingsChanged;

        public int FloorCount => floorScenes.Length;
        public float DescentDuration => descentDuration;

        /// <summary>Durée de la descente vers <paramref name="toFloor"/> (la première, depuis la surface, est plus longue).</summary>
        public float DescentDurationFor(int toFloor) => toFloor == 1 ? firstDescentDuration : descentDuration;

        Scene loadedFloor;
        bool sceneEventDone;
        bool returning;

        public int DepthOf(int floor) => floorDepths[Mathf.Clamp(floor, 0, floorDepths.Length - 1)];

        /// <summary>Vrai si chaque joueur connecté est dans sa cabine (condition de départ d'une descente).</summary>
        public bool EveryoneReady
        {
            get
            {
                int occupied = NetworkPlayer.OccupiedQuadrantMask();
                return occupied != 0 && (ReadyMask.Value & occupied) == occupied;
            }
        }

        /// <summary>
        /// Le jeu est coopératif : il faut au moins 2 plongeurs pour plonger. Le solo n'existe plus que dans l'éditeur
        /// (tests automatiques, mise au point).
        /// </summary>
        public const int MinDivers = 2;

        public static bool EnoughDivers => Application.isEditor || NetworkPlayer.All.Count >= MinDivers;

        /// <summary>Condition de départ de la plongée : assez de plongeurs, et tous dans leur cabine.</summary>
        public bool CanStartDive => EnoughDivers && EveryoneReady;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            Phase.OnValueChanged += OnPhaseChanged;
            ActiveMask.OnValueChanged += OnActiveChanged;
            ReadyMask.OnValueChanged += OnReadyChanged;
            EasyMode.OnValueChanged += OnEasyChanged;
            Leaderboard.OnValueChanged += OnLeaderboardChanged;

            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += OnSceneEventCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted += OnSceneEventCompleted;
                PuzzleObjective.ServerSolved += OnObjectiveSolved;
                NetworkPlayer.Despawned += OnPlayerLeft;
                Leaderboard.Value = new FixedString512Bytes(Core.Leaderboard.LoadRaw());
            }

            PhaseChanged?.Invoke(Phase.Value);
            ReadyChanged?.Invoke(ReadyMask.Value);
        }

        public override void OnNetworkDespawn()
        {
            Phase.OnValueChanged -= OnPhaseChanged;
            ActiveMask.OnValueChanged -= OnActiveChanged;
            ReadyMask.OnValueChanged -= OnReadyChanged;
            EasyMode.OnValueChanged -= OnEasyChanged;
            Leaderboard.OnValueChanged -= OnLeaderboardChanged;
            if (IsServer)
            {
                if (NetworkManager != null && NetworkManager.SceneManager != null)
                {
                    NetworkManager.SceneManager.OnLoadEventCompleted -= OnSceneEventCompleted;
                    NetworkManager.SceneManager.OnUnloadEventCompleted -= OnSceneEventCompleted;
                }
                PuzzleObjective.ServerSolved -= OnObjectiveSolved;
                NetworkPlayer.Despawned -= OnPlayerLeft;
            }
            if (Instance == this) Instance = null;
        }

        void OnPhaseChanged(GamePhase previous, GamePhase current) => PhaseChanged?.Invoke(current);
        void OnActiveChanged(int previous, int current) => ModulesChanged?.Invoke();
        void OnReadyChanged(int previous, int current) => ReadyChanged?.Invoke(current);
        void OnEasyChanged(bool previous, bool current) => SettingsChanged?.Invoke();
        void OnLeaderboardChanged(FixedString512Bytes previous, FixedString512Bytes current) => SettingsChanged?.Invoke();

        // ---------- Requêtes des clients ----------

        /// <summary>
        /// Lance la plongée depuis la surface (bouton du menu, n'importe quel joueur).
        /// Refusé tant qu'un joueur n'est pas dans sa cabine : tout le monde doit être calibré et à l'abri.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void RequestStartRpc()
        {
            if (Phase.Value != GamePhase.Lobby || !CanStartDive) return;
            StartTime.Value = NetworkManager.ServerTime.Time;
            StartCoroutine(DescendTo(1));
        }

        /// <summary>
        /// Retour à la surface pour une nouvelle partie, sans relancer la session : après la remontée (n'importe quel joueur),
        /// ou en cours de partie depuis le menu de l'hôte (partie bloquée, test). Jamais pendant une descente (chargement en cours).
        /// </summary>
        [Rpc(SendTo.Server)]
        public void RequestRestartRpc(RpcParams rpcParams = default)
        {
            bool finished = Phase.Value == GamePhase.Finished;
            bool abandon = (Phase.Value == GamePhase.Playing || Phase.Value == GamePhase.FloorSolved)
                           && rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId;
            if (returning || (!finished && !abandon)) return;
            StartCoroutine(ReturnToSurface());
        }

        /// <summary>Mode facile, réglable à la surface par n'importe quel joueur (ou le maître du jeu).</summary>
        [Rpc(SendTo.Server)]
        public void SetEasyModeRpc(bool easy)
        {
            if (Phase.Value == GamePhase.Lobby) EasyMode.Value = easy;
        }

        // ---------- Pupitre du maître du jeu (hôte ou client « spectateur ») ----------

        bool FromGameMaster(RpcParams rpcParams) => ConnectionManager.IsGameMaster(rpcParams.Receive.SenderClientId);

        /// <summary>Résout un objectif à la place de l'équipe (énigme bloquante, joueur malade…).</summary>
        [Rpc(SendTo.Server)]
        public void GmSolveRpc(NetworkBehaviourReference objectiveReference, RpcParams rpcParams = default)
        {
            if (!FromGameMaster(rpcParams) || Phase.Value != GamePhase.Playing) return;
            if (objectiveReference.TryGet(out PuzzleObjective objective)) objective.ServerSolve();
        }

        /// <summary>Résout tout l'étage courant : l'équipe retourne aux cabines.</summary>
        [Rpc(SendTo.Server)]
        public void GmSkipFloorRpc(RpcParams rpcParams = default)
        {
            if (!FromGameMaster(rpcParams) || Phase.Value != GamePhase.Playing) return;
            IReadOnlyList<PuzzleObjective> all = PuzzleObjective.Registered;
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i].Floor == Floor.Value) all[i].ServerSolve();
        }

        /// <summary>Retour à la surface depuis n'importe quel moment (hors descente en cours).</summary>
        [Rpc(SendTo.Server)]
        public void GmRestartRpc(RpcParams rpcParams = default)
        {
            if (returning || !FromGameMaster(rpcParams) || Phase.Value == GamePhase.Descending || Phase.Value == GamePhase.Lobby) return;
            StopAllCoroutines();
            StartCoroutine(ReturnToSurface());
        }

        /// <summary>Le joueur local signale s'il est dans sa cabine.</summary>
        [Rpc(SendTo.Server)]
        public void SetReadyRpc(int quadrant, bool ready)
        {
            if (!PlayArea.IsValid(quadrant)) return;
            int bit = 1 << quadrant;
            ReadyMask.Value = ready ? ReadyMask.Value | bit : ReadyMask.Value & ~bit;
            TryStartDescent();
        }

        // ---------- Logique serveur ----------

        void OnObjectiveSolved(PuzzleObjective objective)
        {
            if (returning || Phase.Value != GamePhase.Playing || !PuzzleObjective.AllSolved(Floor.Value)) return;

            if (Floor.Value >= FloorCount)
            {
                EndTime.Value = NetworkManager.ServerTime.Time;
                Leaderboard.Value = new FixedString512Bytes(Core.Leaderboard.Record(
                    Mathf.RoundToInt((float)(EndTime.Value - StartTime.Value)), CountBits(ActiveMask.Value), EasyMode.Value));
                Phase.Value = GamePhase.Finished;
            }
            else
            {
                Phase.Value = GamePhase.FloorSolved;
                TryStartDescent();
            }
        }

        void TryStartDescent()
        {
            if (returning || Phase.Value != GamePhase.FloorSolved) return;
            int occupied = NetworkPlayer.OccupiedQuadrantMask();
            if (occupied == 0 || (ReadyMask.Value & occupied) != occupied) return;
            StartCoroutine(DescendTo(Floor.Value + 1));
        }

        void OnPlayerLeft(NetworkPlayer player)
        {
            // En pleine énigme, on laisse au casque le temps de se reconnecter (Wi-Fi qui décroche) avant de compenser.
            if (Phase.Value == GamePhase.Playing && reconnectGrace > 0f) StartCoroutine(CompensateAfterGrace());
            else CompensateMissingPlayers();
        }

        IEnumerator CompensateAfterGrace()
        {
            yield return new WaitForSecondsRealtime(reconnectGrace);
            CompensateMissingPlayers();
        }

        void CompensateMissingPlayers()
        {
            // Un joueur part en cours de partie : son module ne doit pas bloquer l'équipe.
            int occupied = NetworkPlayer.OccupiedQuadrantMask();
            ActiveMask.Value = occupied;
            ReadyMask.Value &= occupied;
            if (Phase.Value == GamePhase.Playing)
            {
                PuzzleObjective.ServerAutoSolveInactive(Floor.Value, occupied);
                OnObjectiveSolved(null);
            }
            TryStartDescent();
        }

        IEnumerator ReturnToSurface()
        {
            // Pendant le déchargement, la phase reste celle de la partie : on bloque toute descente ou fin d'étage.
            returning = true;
            if (loadedFloor.IsValid() && loadedFloor.isLoaded)
            {
                sceneEventDone = false;
                if (NetworkManager.SceneManager.UnloadScene(loadedFloor) == SceneEventProgressStatus.Started)
                    yield return new WaitUntil(() => sceneEventDone);
            }
            Floor.Value = 0;
            ActiveMask.Value = 0;
            ReadyMask.Value = 0;
            StartTime.Value = 0;
            EndTime.Value = 0;
            Phase.Value = GamePhase.Lobby;
            returning = false;
        }

        IEnumerator DescendTo(int floor)
        {
            Phase.Value = GamePhase.Descending;
            ReadyMask.Value = 0;
            float started = Time.unscaledTime;
            float earliestArrival = started + DescentDurationFor(floor);

            if (loadedFloor.IsValid() && loadedFloor.isLoaded)
            {
                sceneEventDone = false;
                if (NetworkManager.SceneManager.UnloadScene(loadedFloor) == SceneEventProgressStatus.Started)
                    yield return new WaitUntil(() => sceneEventDone);
            }

            // Depuis la surface : on attend que les cabines soient sous l'eau (surface masquée) avant de charger l'étage.
            if (floor == 1)
                while (Time.unscaledTime < started + surfaceHideTime) yield return null;

            string sceneName = floorScenes[floor - 1];
            sceneEventDone = false;
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[Abysses] Chargement de {sceneName} impossible : {status}. Scène absente des Build Settings ? Retour à la surface.");
                // Sans étage, la partie restait figée en descente (le maître du jeu ne peut pas relancer pendant une
                // descente) : seule issue, redémarrer l'appli sur chaque casque. On remonte plutôt l'équipe en surface.
                yield return ReturnToSurface();
                yield break;
            }
            yield return new WaitUntil(() => sceneEventDone);
            loadedFloor = SceneManager.GetSceneByName(sceneName);

            while (Time.unscaledTime < earliestArrival) yield return null;

            Floor.Value = floor;
            ActiveMask.Value = NetworkPlayer.OccupiedQuadrantMask();
            PuzzleObjective.ServerAutoSolveInactive(floor, ActiveMask.Value);
            Phase.Value = GamePhase.Playing;
            OnObjectiveSolved(null);
        }

        static int CountBits(int value)
        {
            int count = 0;
            for (; value != 0; value &= value - 1) count++;
            return count;
        }

        void OnSceneEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            sceneEventDone = true;
        }
    }
}
