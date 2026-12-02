using System;
using System.Threading.Tasks;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DefendOrAttack.Networking
{
    /// <summary>
    /// Process-wide application flow (lives in the Bootstrap scene, never destroyed):
    /// Main Menu → (Play vs AI | Host | Join) → Lobby (role selection) → Game → back to Main Menu.
    /// Owns transport selection, the UGS session, connection approval and disconnect handling.
    /// The in-match state machine itself is <see cref="MatchSession"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameFlowManager : MonoBehaviour
    {
        public static GameFlowManager Instance { get; private set; }

        [SerializeField] NetworkManager networkManager;
        [SerializeField] UnityTransport relayTransport;
        [SerializeField] SinglePlayerTransport offlineTransport;

        /// <summary>Non-null while a blocking operation runs (shown by the system overlay).</summary>
        public event Action<string> BusyChanged;

        /// <summary>(title, body) — a modal message for the player.</summary>
        public event Action<string, string> MessageRaised;

        readonly SessionService sessions = new();
        GameMode pendingMode;
        bool isLeaving;
        MatchPhase lastObservedPhase = MatchPhase.Lobby;

        public bool IsBusy { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            networkManager.ConnectionApprovalCallback = ApproveConnection;
            networkManager.OnServerStarted += OnServerStarted;
            networkManager.OnClientStopped += OnClientStopped;
        }

        void Start()
        {
            if (SceneManager.GetActiveScene().name == SceneNames.Bootstrap)
                SceneManager.LoadScene(SceneNames.MainMenu);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (networkManager == null) return;
            networkManager.ConnectionApprovalCallback = null;
            networkManager.OnServerStarted -= OnServerStarted;
            networkManager.OnClientStopped -= OnClientStopped;
        }

        void Update()
        {
            MatchSession session = MatchSession.Instance;
            if (session == null || !session.IsSpawned) return;

            lastObservedPhase = session.Phase;
            if (session.Phase == MatchPhase.MatchEnd && session.SecondsRemaining <= 0d && !isLeaving)
                LeaveToMainMenu();
        }

        // ------------------------------------------------------------------ Menu entry points

        public void PlayVersusAI()
        {
            if (IsBusy || networkManager.IsListening) return;

            pendingMode = GameMode.VersusAI;
            networkManager.NetworkConfig.NetworkTransport = offlineTransport;
            if (!networkManager.StartHost())
                ShowMessage("Could not start", "Failed to start the local game.");
        }

        public async void HostMultiplayer()
        {
            if (IsBusy || networkManager.IsListening) return;

            pendingMode = GameMode.Multiplayer;
            networkManager.NetworkConfig.NetworkTransport = relayTransport;
            await RunBusy("Creating online match...", async () =>
            {
                string code = await sessions.HostAsync();
                // The session (and its code) is only known after the host has already started.
                if (MatchSession.Instance != null) MatchSession.Instance.ServerSetJoinCode(code);
            });
        }

        public async void JoinMultiplayer(string joinCode)
        {
            if (IsBusy || networkManager.IsListening) return;

            if (string.IsNullOrWhiteSpace(joinCode))
            {
                ShowMessage("Join code required", "Enter the code shown on your opponent's screen.");
                return;
            }

            pendingMode = GameMode.Multiplayer;
            networkManager.NetworkConfig.NetworkTransport = relayTransport;
            await RunBusy("Joining match...", async () => await sessions.JoinAsync(joinCode));
        }

        /// <summary>Intentional exit (pause menu, lobby "Leave", or automatic after match end).</summary>
        public async void LeaveToMainMenu()
        {
            if (isLeaving) return;
            isLeaving = true;
            try
            {
                await ShutdownNetworkAsync();
                LoadMainMenu();
            }
            finally
            {
                isLeaving = false;
            }
        }

        // ------------------------------------------------------------------ Network callbacks

        void OnServerStarted()
        {
            GameDatabase database = GameDatabase.Instance;
            GameObject sessionObject = Instantiate(database.matchSessionPrefab);
            DontDestroyOnLoad(sessionObject);
            sessionObject.GetComponent<MatchSession>().ServerConfigure(pendingMode);
            sessionObject.GetComponent<NetworkObject>().Spawn(false);

            networkManager.SceneManager.LoadScene(SceneNames.Lobby, LoadSceneMode.Single);
        }

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Pending = false;

            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                return;
            }

            MatchSession session = MatchSession.Instance;
            bool inLobby = session == null || session.Phase == MatchPhase.Lobby;
            int maxHumans = pendingMode == GameMode.VersusAI ? 1 : 2;
            bool hasRoom = networkManager.ConnectedClientsIds.Count < maxHumans;

            response.Approved = inLobby && hasRoom;
            if (!response.Approved) response.Reason = inLobby ? "The match is full." : "The match has already started.";
        }

        void OnClientStopped(bool wasHost)
        {
            if (isLeaving) return;

            // Unexpected stop (host left, connection lost, rejected).
            bool matchWasOver = lastObservedPhase == MatchPhase.MatchEnd;
            string reason = networkManager.DisconnectReason;
            _ = HandleUnexpectedDisconnect(wasHost, matchWasOver, reason);
        }

        async Task HandleUnexpectedDisconnect(bool wasHost, bool matchWasOver, string reason)
        {
            isLeaving = true;
            try
            {
                await sessions.LeaveAsync();
                LoadMainMenu();

                if (!wasHost && !matchWasOver)
                {
                    string body = string.IsNullOrEmpty(reason) ? "Host Disconnected - Match Terminated" : reason;
                    ShowMessage("Disconnected", body);
                }
            }
            finally
            {
                isLeaving = false;
            }
        }

        // ------------------------------------------------------------------ Helpers

        async Task ShutdownNetworkAsync()
        {
            SetBusy("Leaving...");
            try
            {
                await sessions.LeaveAsync();
                if (networkManager.IsListening || networkManager.ShutdownInProgress)
                {
                    networkManager.Shutdown();
                    while (networkManager.ShutdownInProgress) await Task.Yield();
                }
            }
            finally
            {
                SetBusy(null);
            }
        }

        void LoadMainMenu()
        {
            Time.timeScale = 1f;
            lastObservedPhase = MatchPhase.Lobby;
            CombatRules.DamageEnabled = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (SceneManager.GetActiveScene().name != SceneNames.MainMenu)
                SceneManager.LoadScene(SceneNames.MainMenu);
        }

        async Task RunBusy(string label, Func<Task> operation)
        {
            SetBusy(label);
            try
            {
                await operation();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                isLeaving = true;
                try
                {
                    await ShutdownNetworkAsync();
                    LoadMainMenu();
                }
                finally
                {
                    isLeaving = false;
                }
                ShowMessage("Connection failed", exception.Message);
            }
            finally
            {
                SetBusy(null);
            }
        }

        void SetBusy(string label)
        {
            IsBusy = label != null;
            BusyChanged?.Invoke(label);
        }

        public void ShowMessage(string title, string body) => MessageRaised?.Invoke(title, body);
    }
}
