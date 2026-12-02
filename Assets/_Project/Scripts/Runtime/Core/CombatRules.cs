using UnityEngine;

namespace DefendOrAttack.Core
{
    /// <summary>
    /// Server-side global combat switches. The match flow turns damage off outside the InGame phase
    /// (countdown freeze, match-end invincibility).
    /// </summary>
    public static class CombatRules
    {
        public static bool DamageEnabled { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => DamageEnabled = true;
    }
}
