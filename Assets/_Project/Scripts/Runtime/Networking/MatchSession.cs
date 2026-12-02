using System;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using DefendOrAttack.Gameplay;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace DefendOrAttack.Networking
{
    /// <summary>
    /// The authoritative match: roster, role selection, phase state machine, entity spawning and win/forfeit rules.
    /// Spawned once by the host when the network starts and kept alive across the Lobby → Game scene change.
    /// Clients only read state and send requests through RPCs.
    /// </summary>
    public class MatchSession : NetworkBehaviour
    {
        public const ulong BotClientId = ulong.MaxValue - 1;

        public static MatchSession Instance { get; private set; }

        /// <summary>Raised on every peer when the session object becomes available.</summary>
        public static event Action<MatchSession> Spawned;

        public event Action PhaseChanged;
        public event Action RosterChanged;

        readonly NetworkVariable<GameMode> mode = new();
        readonly NetworkVariable<MatchPhase> phase = new(MatchPhase.Lobby);
        readonly NetworkVariable<double> phaseEndTime = new();
        readonly NetworkVariable<Team> winner = new();
        readonly NetworkVariable<MatchEndReason> endReason = new();
        readonly NetworkVariable<FixedString32Bytes> joinCode = new();
        NetworkList<PlayerSlot> roster;

        GameMode pendingMode;
        string pendingJoinCode;

        public GameMode Mode => mode.Value;
        public MatchPhase Phase => phase.Value;
        public Team Winner => winner.Value;
        public MatchEndReason EndReason => endReason.Value;
        public string JoinCode => joinCode.Value.ToString();
        public int PlayerCount => roster.Count;
        public PlayerSlot GetSlotAt(int index) => roster[index];

        /// <summary>Seconds until the current timed phase (Countdown / MatchEnd) ends, in server time.</summary>
        public double SecondsRemaining => Math.Max(0d, phaseEndTime.Value - NetworkManager.ServerTime.Time);

        /// <summary>Gameplay input / AI may run only while this is true.</summary>
        public bool ControlsEnabled => phase.Value == MatchPhase.InGame;

        void Awake() => roster = new NetworkList<PlayerSlot>();

        public override void OnDestroy()
        {
            roster?.Dispose();
            base.OnDestroy();
        }

        // ------------------------------------------------------------------ Queries

        public bool TryGetSlot(ulong clientId, out PlayerSlot slot)
        {
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].ClientId != clientId) continue;
                slot = roster[i];
                return true;
            }

            slot = default;
            return false;
        }

        public bool TryGetLocalSlot(out PlayerSlot slot) => TryGetSlot(NetworkManager.LocalClientId, out slot);

        public Team LocalTeam => TryGetLocalSlot(out PlayerSlot slot) ? slot.Team : Team.None;

        int IndexOf(ulong clientId)
        {
            for (int i = 0; i < roster.Count; i++)
                if (roster[i].ClientId == clientId) return i;
            return -1;
        }

        // ------------------------------------------------------------------ Lifecycle

        /// <summary>Server: call before Spawn().</summary>
        public void ServerConfigure(GameMode gameMode) => pendingMode = gameMode;

        /// <summary>Server: publish the online join code so both lobby screens can show it.</summary>
        public void ServerSetJoinCode(string code)
        {
            if (IsSpawned) joinCode.Value = FixedStrings.To32(code ?? string.Empty);
            else pendingJoinCode = code;
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            phase.OnValueChanged += OnPhaseValueChanged;
            roster.OnListChanged += OnRosterListChanged;

            if (IsServer)
            {
                mode.Value = pendingMode;
                joinCode.Value = FixedStrings.To32(pendingJoinCode ?? string.Empty);
                SetPhase(MatchPhase.Lobby, 0d);

                NetworkManager.OnClientConnectedCallback += OnServerClientConnected;
                NetworkManager.OnClientDisconnectCallback += OnServerClientDisconnected;
                NetworkManager.SceneManager.OnLoadEventCompleted += OnServerLoadEventCompleted;
                MainBase.ServerDestroyed += OnServerBaseDestroyed;

                foreach (ulong clientId in NetworkManager.ConnectedClientsIds) ServerAddHumanSlot(clientId);
                if (pendingMode == GameMode.VersusAI) ServerAddBotSlot();
            }

            if (IsClient) SubmitNicknameRpc(FixedStrings.To32(LocalProfile.Nickname));

            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= OnPhaseValueChanged;
            roster.OnListChanged -= OnRosterListChanged;

            if (IsServer)
            {
                if (NetworkManager != null)
                {
                    NetworkManager.OnClientConnectedCallback -= OnServerClientConnected;
                    NetworkManager.OnClientDisconnectCallback -= OnServerClientDisconnected;
                    if (NetworkManager.SceneManager != null)
                        NetworkManager.SceneManager.OnLoadEventCompleted -= OnServerLoadEventCompleted;
                }

                MainBase.ServerDestroyed -= OnServerBaseDestroyed;
                CombatRules.DamageEnabled = true;
            }

            if (Instance == this) Instance = null;
        }

        void OnPhaseValueChanged(MatchPhase previous, MatchPhase next) => PhaseChanged?.Invoke();
        void OnRosterListChanged(NetworkListEvent<PlayerSlot> change) => RosterChanged?.Invoke();

        void Update()
        {
            if (!IsServer) return;

            if (phase.Value == MatchPhase.Countdown && SecondsRemaining <= 0d)
                SetPhase(MatchPhase.InGame, 0d);
        }

        // ------------------------------------------------------------------ Server: roster

        void ServerAddHumanSlot(ulong clientId)
        {
            if (IndexOf(clientId) >= 0) return;

            roster.Add(new PlayerSlot
            {
                ClientId = clientId,
                Nickname = FixedStrings.To32("Player"),
                Team = ServerFreeTeam(),
            });
        }

        void ServerAddBotSlot()
        {
            var role = (CharacterRole)Random.Range(0, 3);
            roster.Add(new PlayerSlot
            {
                ClientId = BotClientId,
                Nickname = FixedStrings.To32("Bot"),
                Team = ServerFreeTeam(),
                Role = role,
                HasRole = true,
                IsBot = true,
            });
        }

        Team ServerFreeTeam()
        {
            bool teamATaken = false;
            for (int i = 0; i < roster.Count; i++)
                if (roster[i].Team == Team.TeamA) teamATaken = true;
            return teamATaken ? Team.TeamB : Team.TeamA;
        }

        void OnServerClientConnected(ulong clientId)
        {
            if (phase.Value != MatchPhase.Lobby)
            {
                NetworkManager.DisconnectClient(clientId, "The match has already started.");
                return;
            }

            ServerAddHumanSlot(clientId);
        }

        void OnServerClientDisconnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId) return;

            int index = IndexOf(clientId);
            if (index < 0) return;

            if (phase.Value == MatchPhase.Lobby)
            {
                roster.RemoveAt(index);
                return;
            }

            if (phase.Value != MatchPhase.MatchEnd)
            {
                Team leaverTeam = roster[index].Team;
                ServerEndMatch(leaverTeam.Opponent(), MatchEndReason.Forfeit);
            }
        }

        // ------------------------------------------------------------------ RPCs

        [Rpc(SendTo.Server)]
        void SubmitNicknameRpc(FixedString32Bytes requested, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            int index = IndexOf(sender);
            if (index < 0 && phase.Value == MatchPhase.Lobby)
            {
                // The RPC can arrive before the connection callback; register the slot now.
                ServerAddHumanSlot(sender);
                index = IndexOf(sender);
            }
            if (index < 0) return;

            PlayerSlot slot = roster[index];
            slot.Nickname = FixedStrings.To32(LocalProfile.Sanitize(requested.ToString()));
            roster[index] = slot;
        }

        /// <summary>Client request to lock in a role during the Lobby phase.</summary>
        public void RequestRole(CharacterRole role) => SelectRoleRpc(role);

        [Rpc(SendTo.Server)]
        void SelectRoleRpc(CharacterRole role, RpcParams rpcParams = default)
        {
            if (phase.Value != MatchPhase.Lobby) return;
            if (!Enum.IsDefined(typeof(CharacterRole), role)) return;

            int index = IndexOf(rpcParams.Receive.SenderClientId);
            if (index < 0) return;

            PlayerSlot slot = roster[index];
            if (slot.HasRole) return;
            slot.Role = role;
            slot.HasRole = true;
            roster[index] = slot;

            ServerTryStartMatch();
        }

        /// <summary>Development helper (editor / development builds only): damage a team's main base.</summary>
        public void RequestDevDamageBase(Team team, float amount) => DevDamageBaseRpc(team, amount);

        [Rpc(SendTo.Server)]
        void DevDamageBaseRpc(Team team, float amount)
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            MainBase target = MainBase.ForTeam(team);
            if (target != null) target.Health.ServerApplyDamage(amount);
        }

        // ------------------------------------------------------------------ Server: phases

        void SetPhase(MatchPhase next, double durationSeconds)
        {
            phaseEndTime.Value = NetworkManager.ServerTime.Time + durationSeconds;
            phase.Value = next;
            CombatRules.DamageEnabled = next == MatchPhase.InGame;
        }

        void ServerTryStartMatch()
        {
            int required = 2;
            if (roster.Count < required) return;
            for (int i = 0; i < roster.Count; i++)
                if (!roster[i].HasRole) return;

            SetPhase(MatchPhase.Loading, 0d);
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(SceneNames.Game, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[MatchSession] Failed to load '{SceneNames.Game}': {status}");
                SetPhase(MatchPhase.Lobby, 0d);
            }
        }

        void OnServerLoadEventCompleted(string sceneName, LoadSceneMode loadMode, System.Collections.Generic.List<ulong> completed,
            System.Collections.Generic.List<ulong> timedOut)
        {
            if (sceneName != SceneNames.Game || phase.Value != MatchPhase.Loading) return;

            if (timedOut.Count > 0)
            {
                // The opponent never finished loading: treat as a forfeit.
                Team hostTeam = TryGetSlot(NetworkManager.ServerClientId, out PlayerSlot hostSlot) ? hostSlot.Team : Team.TeamA;
                ServerEndMatch(hostTeam, MatchEndReason.Forfeit);
                return;
            }

            ServerSpawnMatchEntities();
            SetPhase(MatchPhase.Countdown, GameDatabase.Instance.countdownSeconds);
        }

        void ServerSpawnMatchEntities()
        {
            GameDatabase database = GameDatabase.Instance;

            foreach (Team team in new[] { Team.TeamA, Team.TeamB })
            {
                TeamAnchor baseAnchor = TeamAnchor.Find(team, AnchorKind.MainBase);
                if (baseAnchor == null)
                {
                    Debug.LogError($"[MatchSession] No MainBase anchor for {team} in the Game scene.");
                    continue;
                }

                GameObject baseObject = Instantiate(database.mainBasePrefab, baseAnchor.transform.position, baseAnchor.transform.rotation);
                baseObject.GetComponent<MainBase>().ServerConfigure(team, database.mainBaseMaxHealth);
                baseObject.GetComponent<NetworkObject>().Spawn(true);
            }

            for (int i = 0; i < roster.Count; i++)
            {
                PlayerSlot slot = roster[i];
                TeamAnchor spawn = TeamAnchor.Find(slot.Team, AnchorKind.PlayerSpawn);
                Vector3 position = spawn != null ? spawn.transform.position : Vector3.zero;
                Quaternion rotation = spawn != null ? spawn.transform.rotation : Quaternion.identity;

                GameObject avatar = Instantiate(database.playerCharacterPrefab, position, rotation);
                string displayName = slot.IsBot ? $"Bot ({slot.Role})" : slot.Nickname.ToString();
                avatar.GetComponent<PlayerCharacter>().ServerConfigure(slot.Team, slot.Role, displayName, slot.IsBot);

                var networkObject = avatar.GetComponent<NetworkObject>();
                if (slot.IsBot) networkObject.Spawn(true);
                else networkObject.SpawnWithOwnership(slot.ClientId, true);
            }
        }

        void OnServerBaseDestroyed(MainBase destroyed)
        {
            if (phase.Value != MatchPhase.InGame) return;
            ServerEndMatch(destroyed.Team.Opponent(), MatchEndReason.BaseDestroyed);
        }

        void ServerEndMatch(Team winningTeam, MatchEndReason reason)
        {
            if (phase.Value == MatchPhase.MatchEnd) return;
            winner.Value = winningTeam;
            endReason.Value = reason;
            SetPhase(MatchPhase.MatchEnd, GameDatabase.Instance.matchEndSeconds);
        }
    }
}
