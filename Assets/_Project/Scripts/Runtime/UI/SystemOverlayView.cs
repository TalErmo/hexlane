using DefendOrAttack.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>Persistent top-most overlay: "busy" blocker and modal messages (disconnects, errors).</summary>
    public class SystemOverlayView : MonoBehaviour
    {
        [SerializeField] GameObject busyPanel;
        [SerializeField] Text busyText;
        [SerializeField] GameObject messagePanel;
        [SerializeField] Text messageTitle;
        [SerializeField] Text messageBody;
        [SerializeField] Button messageOkButton;

        GameFlowManager flow;

        void Start()
        {
            busyPanel.SetActive(false);
            messagePanel.SetActive(false);
            messageOkButton.onClick.AddListener(() => messagePanel.SetActive(false));

            flow = GameFlowManager.Instance;
            if (flow == null) return;
            flow.BusyChanged += OnBusyChanged;
            flow.MessageRaised += OnMessage;
        }

        void OnDestroy()
        {
            if (flow == null) return;
            flow.BusyChanged -= OnBusyChanged;
            flow.MessageRaised -= OnMessage;
        }

        void OnBusyChanged(string label)
        {
            busyPanel.SetActive(label != null);
            busyText.text = label ?? string.Empty;
        }

        void OnMessage(string title, string body)
        {
            messageTitle.text = title;
            messageBody.text = body;
            messagePanel.SetActive(true);
        }
    }
}
