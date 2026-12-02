using System;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using DefendOrAttack.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DefendOrAttack.Gameplay
{
    /// <summary>
    /// Networked player avatar (human or bot). Holds identity (team, role, nickname) and applies the
    /// primitive placeholder look for its role. Movement / combat components are added in later steps.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerCharacter : NetworkBehaviour
    {
        /// <summary>Raised on the owning client when its own (non-bot) avatar spawns.</summary>
        public static event Action<PlayerCharacter> LocalPlayerSpawned;

        [SerializeField] Health health;

        [Header("Placeholder Visuals")]
        [SerializeField] Transform bodyVisual;
        [SerializeField] PrimitiveTint bodyTint;
        [SerializeField] PrimitiveTint teamRing;
        [SerializeField] GameObject sniperAccent;
        [SerializeField] GameObject mageAccent;
        [SerializeField] GameObject assassinAccent;
        [SerializeField] WorldNameplate nameplate;

        readonly NetworkVariable<Team> team = new();
        readonly NetworkVariable<CharacterRole> role = new();
        readonly NetworkVariable<FixedString32Bytes> nickname = new();
        readonly NetworkVariable<bool> isBot = new();

        (Team team, CharacterRole role, string nickname, bool isBot) pending;

        public Health Health => health;
        public Team Team => team.Value;
        public CharacterRole Role => role.Value;
        public string Nickname => nickname.Value.ToString();
        public bool IsBot => isBot.Value;
        public CharacterDefinition Definition => GameDatabase.Instance != null ? GameDatabase.Instance.GetCharacter(role.Value) : null;

        void Reset() => health = GetComponent<Health>();

        /// <summary>Server: call before Spawn().</summary>
        public void ServerConfigure(Team owner, CharacterRole characterRole, string displayName, bool bot)
        {
            pending = (owner, characterRole, displayName, bot);
            CharacterDefinition definition = GameDatabase.Instance.GetCharacter(characterRole);
            if (definition != null) health.ServerSetMaxHealth(definition.maxHealth);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                team.Value = pending.team;
                role.Value = pending.role;
                nickname.Value = FixedStrings.To32(pending.nickname ?? string.Empty);
                isBot.Value = pending.isBot;
            }

            team.OnValueChanged += OnIdentityChanged;
            role.OnValueChanged += OnIdentityChanged;
            nickname.OnValueChanged += OnNicknameChanged;
            ApplyVisuals();

            if (IsOwner && !isBot.Value) LocalPlayerSpawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            team.OnValueChanged -= OnIdentityChanged;
            role.OnValueChanged -= OnIdentityChanged;
            nickname.OnValueChanged -= OnNicknameChanged;
        }

        void OnIdentityChanged<T>(T previous, T next) => ApplyVisuals();
        void OnNicknameChanged(FixedString32Bytes previous, FixedString32Bytes next) => ApplyVisuals();

        void ApplyVisuals()
        {
            LayerUtility.SetLayerRecursively(gameObject, GameLayers.PlayerLayer(team.Value));

            GameDatabase database = GameDatabase.Instance;
            CharacterDefinition definition = Definition;
            if (definition != null)
            {
                if (bodyVisual != null) bodyVisual.localScale = definition.bodyScale;
                if (bodyTint != null) bodyTint.Color = definition.bodyColor;
            }

            if (sniperAccent != null) sniperAccent.SetActive(role.Value == CharacterRole.Sniper);
            if (mageAccent != null) mageAccent.SetActive(role.Value == CharacterRole.Mage);
            if (assassinAccent != null) assassinAccent.SetActive(role.Value == CharacterRole.Assassin);

            Color teamColor = database != null ? database.TeamColor(team.Value) : Color.white;
            if (teamRing != null) teamRing.Color = teamColor;

            if (nameplate != null)
            {
                string roleName = definition != null ? definition.displayName : role.Value.ToString();
                nameplate.SetText($"{Nickname}\n<size=24>{roleName}</size>", teamColor);
            }
        }
    }
}
