using UnityEngine;

namespace DefendOrAttack.Gameplay
{
    /// <summary>
    /// Colors a primitive through a MaterialPropertyBlock so every placeholder shares one material asset.
    /// Also exposes a temporary override color (used for hit flashes).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class PrimitiveTint : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Color color = Color.white;
        [Tooltip("Emission multiplier. Only visible on renderers using the emissive placeholder material.")]
        [SerializeField, Min(0)] float emission;

        Renderer cachedRenderer;
        MaterialPropertyBlock block;
        Color? overrideColor;

        public Color Color
        {
            get => color;
            set { color = value; Apply(); }
        }

        public void SetOverride(Color? value)
        {
            overrideColor = value;
            Apply();
        }

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            if (cachedRenderer == null) cachedRenderer = GetComponent<Renderer>();
            if (cachedRenderer == null) return;
            block ??= new MaterialPropertyBlock();

            Color shown = overrideColor ?? color;
            cachedRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, shown);
            if (emission > 0f) block.SetColor(EmissionColorId, shown * emission);
            cachedRenderer.SetPropertyBlock(block);
        }
    }
}
