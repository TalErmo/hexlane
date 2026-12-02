using UnityEngine;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>World-space label above a unit that always faces the active camera.</summary>
    public class WorldNameplate : MonoBehaviour
    {
        [SerializeField] Text label;

        public void SetText(string text, Color color)
        {
            if (label == null) return;
            label.text = text;
            label.color = color;
        }

        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
        }
    }
}
