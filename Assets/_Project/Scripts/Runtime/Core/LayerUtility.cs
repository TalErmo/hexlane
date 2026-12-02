using UnityEngine;

namespace DefendOrAttack.Core
{
    public static class LayerUtility
    {
        /// <summary>Sets the layer on the whole hierarchy, skipping UI-layer children (world-space nameplates etc.).</summary>
        public static void SetLayerRecursively(GameObject root, int layer)
        {
            const int uiLayer = 5;
            if (root.layer != uiLayer) root.layer = layer;
            foreach (Transform child in root.transform) SetLayerRecursively(child.gameObject, layer);
        }
    }
}
