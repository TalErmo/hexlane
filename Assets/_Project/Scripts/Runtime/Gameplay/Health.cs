using System;
using DefendOrAttack.Core;
using Unity.Netcode;
using UnityEngine;

namespace DefendOrAttack.Gameplay
{
    /// <summary>
    /// Server-authoritative hit points. Clients only observe; UI subscribes to <see cref="HealthChanged"/>
    /// (Observer pattern, GDD Part 3 §5.1) instead of polling.
    /// </summary>
    public class Health : NetworkBehaviour
    {
        [SerializeField, Min(1)] float defaultMaxHealth = 1000f;

        readonly NetworkVariable<float> current = new();
        readonly NetworkVariable<float> maximum = new();

        float? pendingMax;

        /// <summary>(current, max) — raised on every peer whenever the replicated value changes.</summary>
        public event Action<float, float> HealthChanged;

        /// <summary>Server only.</summary>
        public event Action<Health> Died;

        public float Current => current.Value;
        public float Max => maximum.Value;
        public float Normalized => maximum.Value > 0f ? current.Value / maximum.Value : 0f;
        public bool IsAlive => current.Value > 0f;

        /// <summary>Call on the server before Spawn() (or at any time after) to set max and refill.</summary>
        public void ServerSetMaxHealth(float max)
        {
            if (IsSpawned)
            {
                if (!IsServer) return;
                maximum.Value = max;
                current.Value = max;
            }
            else
            {
                pendingMax = max;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                float max = pendingMax ?? defaultMaxHealth;
                pendingMax = null;
                maximum.Value = max;
                current.Value = max;
            }

            current.OnValueChanged += OnValueChanged;
            maximum.OnValueChanged += OnValueChanged;
            HealthChanged?.Invoke(current.Value, maximum.Value);
        }

        public override void OnNetworkDespawn()
        {
            current.OnValueChanged -= OnValueChanged;
            maximum.OnValueChanged -= OnValueChanged;
        }

        void OnValueChanged(float previous, float next) => HealthChanged?.Invoke(current.Value, maximum.Value);

        /// <returns>Damage actually applied.</returns>
        public float ServerApplyDamage(float amount)
        {
            if (!IsServer || !IsAlive || amount <= 0f || !CombatRules.DamageEnabled) return 0f;

            float applied = Mathf.Min(amount, current.Value);
            current.Value -= applied;
            if (current.Value <= 0f) Died?.Invoke(this);
            return applied;
        }

        public void ServerHeal(float amount)
        {
            if (!IsServer || !IsAlive || amount <= 0f) return;
            current.Value = Mathf.Min(maximum.Value, current.Value + amount);
        }
    }
}
