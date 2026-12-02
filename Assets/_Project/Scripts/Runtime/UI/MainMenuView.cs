using DefendOrAttack.Core;
using DefendOrAttack.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>Main menu: nickname → Play vs AI | Play Multiplayer → (Host | Join with code).</summary>
    public class MainMenuView : MonoBehaviour
    {
        [Header("Home")]
        [SerializeField] GameObject homePanel;
        [SerializeField] InputField nicknameInput;
        [SerializeField] Button playVersusAiButton;
        [SerializeField] Button playMultiplayerButton;
        [SerializeField] Button quitButton;

        [Header("Multiplayer")]
        [SerializeField] GameObject multiplayerPanel;
        [SerializeField] Button hostButton;
        [SerializeField] InputField joinCodeInput;
        [SerializeField] Button joinButton;
        [SerializeField] Button backButton;

        void Start()
        {
            nicknameInput.characterLimit = LocalProfile.MaxNicknameLength;
            nicknameInput.text = LocalProfile.Nickname;
            joinCodeInput.characterValidation = InputField.CharacterValidation.Alphanumeric;
            joinCodeInput.characterLimit = 12;

            playVersusAiButton.onClick.AddListener(OnPlayVersusAi);
            playMultiplayerButton.onClick.AddListener(() => ShowPanel(multiplayer: true));
            quitButton.onClick.AddListener(Quit);
            hostButton.onClick.AddListener(OnHost);
            joinButton.onClick.AddListener(OnJoin);
            backButton.onClick.AddListener(() => ShowPanel(multiplayer: false));

            ShowPanel(multiplayer: false);
        }

        void ShowPanel(bool multiplayer)
        {
            CommitNickname();
            homePanel.SetActive(!multiplayer);
            multiplayerPanel.SetActive(multiplayer);
        }

        void CommitNickname()
        {
            LocalProfile.Nickname = nicknameInput.text;
            nicknameInput.text = LocalProfile.Nickname;
        }

        void OnPlayVersusAi()
        {
            CommitNickname();
            GameFlowManager.Instance.PlayVersusAI();
        }

        void OnHost()
        {
            CommitNickname();
            GameFlowManager.Instance.HostMultiplayer();
        }

        void OnJoin()
        {
            CommitNickname();
            GameFlowManager.Instance.JoinMultiplayer(joinCodeInput.text);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
