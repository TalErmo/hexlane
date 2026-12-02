using DefendOrAttack.Core;
using DefendOrAttack.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>
    /// F10 developer panel (editor and development builds only). Grows into the full "God Menu" with the AI step.
    /// </summary>
    public class DevPanelView : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Button damageEnemyBaseButton;
        [SerializeField] Button damageOwnBaseButton;
        [SerializeField, Min(1)] float baseDamageAmount = 1000f;

        static bool Allowed => Application.isEditor || Debug.isDebugBuild;

        void Start()
        {
            panel.SetActive(false);
            damageEnemyBaseButton.onClick.AddListener(() => DamageBase(enemy: true));
            damageOwnBaseButton.onClick.AddListener(() => DamageBase(enemy: false));
        }

        void OnEnable() => GameInput.Controls.Interface.ToggleDevMenu.performed += OnToggle;
        void OnDisable() => GameInput.Controls.Interface.ToggleDevMenu.performed -= OnToggle;

        void OnToggle(InputAction.CallbackContext _)
        {
            if (Allowed) panel.SetActive(!panel.activeSelf);
        }

        void DamageBase(bool enemy)
        {
            MatchSession session = MatchSession.Instance;
            if (session == null) return;
            Team target = enemy ? session.LocalTeam.Opponent() : session.LocalTeam;
            session.RequestDevDamageBase(target, baseDamageAmount);
        }
    }
}
