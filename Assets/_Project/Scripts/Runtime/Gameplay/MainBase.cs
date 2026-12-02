using System;
using System.Collections.Generic;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using Unity.Netcode;
using UnityEngine;

namespace DefendOrAttack.Gameplay
{
    /// <summary>
    /// A team's main base (GDD: 5,000 HP). Destroying it ends the match.
    /// The defensive turret is added in the buildings step.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class MainBase : NetworkBehaviour
    {
        static readonly Dictionary<Team, MainBase> ByTeam = new();

        /// <summary>Raised on every peer when a base finishes spawning.</summary>
        public static event Action<MainBase> Registered;

        /// <summary>Server only: raised when a base reaches 0 HP.</summary>
        public static event Action<MainBase> ServerDestroyed;

        [SerializeField] Health health;
        [SerializeField] PrimitiveTint[] teamColoredParts;

        readonly NetworkVariable<Team> team = new();
        Team pendingTeam;

        public Health Health => health;
        public Team Team => team.Value;

        public static MainBase ForTeam(Team team) => ByTeam.TryGetValue(team, out MainBase found) ? found : null;

        /// <summary>Server: call before Spawn().</summary>
        public void ServerConfigure(Team owner, float maxHealth)
        {
            pendingTeam = owner;
            health.ServerSetMaxHealth(maxHealth);
        }

        void Reset() => health = GetComponent<Health>();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                team.Value = pendingTeam;
                health.Died += OnServerDied;
            }

            ApplyTeamVisuals();
            ByTeam[team.Value] = this;
            Registered?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) health.Died -= OnServerDied;
            if (ByTeam.TryGetValue(team.Value, out MainBase registered) && registered == this) ByTeam.Remove(team.Value);
        }

        void OnServerDied(Health _) => ServerDestroyed?.Invoke(this);

        void ApplyTeamVisuals()
        {
            LayerUtility.SetLayerRecursively(gameObject, GameLayers.BuildingLayer(team.Value));
            GameDatabase database = GameDatabase.Instance;
            if (database == null) return;
            foreach (PrimitiveTint part in teamColoredParts)
                if (part != null) part.Color = database.TeamColor(team.Value);
        }
    }
}
