using DefendOrAttack.Core;
using DefendOrAttack.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>Esc menu. The game never pauses (1v1 online) — this is an overlay with Resume / Leave Match.</summary>
    public class PauseMenuView : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Button resumeButton;
        [SerializeField] Button leaveButton;

        public static bool IsOpen { get; private set; }

        void Start()
        {
            resumeButton.onClick.AddListener(() => SetOpen(false));
            leaveButton.onClick.AddListener(OnLeave);
            SetOpen(false);
        }

        void OnEnable() => GameInput.Controls.Interface.Pause.performed += OnPausePressed;

        void OnDisable()
        {
            GameInput.Controls.Interface.Pause.performed -= OnPausePressed;
            IsOpen = false;
        }

        void OnPausePressed(InputAction.CallbackContext _) => SetOpen(!panel.activeSelf);

        void SetOpen(bool open)
        {
            panel.SetActive(open);
            IsOpen = open;
        }

        void OnLeave()
        {
            SetOpen(false);
            GameFlowManager.Instance.LeaveToMainMenu();
        }
    }
}
