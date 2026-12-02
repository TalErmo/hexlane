using System.Text;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using DefendOrAttack.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>
    /// Role selection. Clicking a role locks it in; when every participant has locked a role the host
    /// loads the Game scene automatically. Purely event-driven (no polling).
    /// </summary>
    public class LobbyView : MonoBehaviour
    {
        [SerializeField] Text joinCodeText;
        [SerializeField] Text rosterText;
        [SerializeField] Text statusText;
        [SerializeField] Button sniperButton;
        [SerializeField] Button mageButton;
        [SerializeField] Button assassinButton;
        [SerializeField] Button leaveButton;

        MatchSession session;

        void Start()
        {
            sniperButton.onClick.AddListener(() => Select(CharacterRole.Sniper));
            mageButton.onClick.AddListener(() => Select(CharacterRole.Mage));
            assassinButton.onClick.AddListener(() => Select(CharacterRole.Assassin));
            leaveButton.onClick.AddListener(() => GameFlowManager.Instance.LeaveToMainMenu());

            LabelRoleButton(sniperButton, CharacterRole.Sniper);
            LabelRoleButton(mageButton, CharacterRole.Mage);
            LabelRoleButton(assassinButton, CharacterRole.Assassin);

            MatchSession.Spawned += Bind;
            if (MatchSession.Instance != null) Bind(MatchSession.Instance);
            else Refresh();
        }

        void OnDestroy()
        {
            MatchSession.Spawned -= Bind;
            Unbind();
        }

        void Bind(MatchSession target)
        {
            Unbind();
            session = target;
            session.RosterChanged += Refresh;
            session.PhaseChanged += Refresh;
            InvokeRepeating(nameof(RefreshJoinCode), 0f, 0.5f); // Join code arrives a moment after hosting.
            Refresh();
        }

        void Unbind()
        {
            CancelInvoke(nameof(RefreshJoinCode));
            if (session == null) return;
            session.RosterChanged -= Refresh;
            session.PhaseChanged -= Refresh;
            session = null;
        }

        void Select(CharacterRole role)
        {
            if (session == null) return;
            session.RequestRole(role);
            SetRoleButtonsInteractable(false);
            statusText.text = $"Locked in: {role}. Waiting for opponent...";
        }

        void RefreshJoinCode()
        {
            if (session == null) return;
            string code = session.JoinCode;
            joinCodeText.text = session.Mode == GameMode.VersusAI
                ? "Mode: Versus AI"
                : string.IsNullOrEmpty(code) ? "Join code: (creating...)" : $"Join code: <b>{code}</b>";
            if (!string.IsNullOrEmpty(code) || session.Mode == GameMode.VersusAI) CancelInvoke(nameof(RefreshJoinCode));
        }

        void Refresh()
        {
            if (session == null || !session.IsSpawned)
            {
                rosterText.text = string.Empty;
                statusText.text = "Connecting...";
                SetRoleButtonsInteractable(false);
                return;
            }

            RefreshJoinCode();

            var builder = new StringBuilder();
            bool everyoneLocked = session.PlayerCount >= 2;
            for (int i = 0; i < session.PlayerCount; i++)
            {
                PlayerSlot slot = session.GetSlotAt(i);
                bool isLocal = !slot.IsBot && slot.ClientId == session.NetworkManager.LocalClientId;
                string role = slot.HasRole ? slot.Role.ToString() : "choosing...";
                builder.AppendLine($"{TeamLabel(slot.Team)}   {slot.Nickname}{(isLocal ? " (You)" : string.Empty)}   —   {role}");
                everyoneLocked &= slot.HasRole;
            }
            if (session.PlayerCount < 2) builder.AppendLine("Waiting for an opponent to join...");
            rosterText.text = builder.ToString();

            bool localLocked = session.TryGetLocalSlot(out PlayerSlot local) && local.HasRole;
            SetRoleButtonsInteractable(!localLocked && session.Phase == MatchPhase.Lobby);

            statusText.text = session.Phase != MatchPhase.Lobby || everyoneLocked
                ? "Starting match..."
                : localLocked ? $"Locked in: {local.Role}. Waiting for opponent..." : "Choose your role.";
        }

        void SetRoleButtonsInteractable(bool interactable)
        {
            sniperButton.interactable = interactable;
            mageButton.interactable = interactable;
            assassinButton.interactable = interactable;
        }

        static void LabelRoleButton(Button button, CharacterRole role)
        {
            var label = button.GetComponentInChildren<Text>();
            CharacterDefinition definition = GameDatabase.Instance != null ? GameDatabase.Instance.GetCharacter(role) : null;
            if (label == null || definition == null) return;
            label.text = $"<b>{definition.displayName.ToUpperInvariant()}</b>\nHP {definition.maxHealth:0}  ·  Speed {definition.moveSpeed:0.#}\n<size=18>{definition.description}</size>";
        }

        static string TeamLabel(Team team) => team == Team.TeamA ? "[Team A]" : team == Team.TeamB ? "[Team B]" : "[ - ]";
    }
}
