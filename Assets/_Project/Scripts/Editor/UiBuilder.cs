using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DefendOrAttack.EditorTools
{
    /// <summary>Editor helpers that assemble placeholder uGUI hierarchies from code.</summary>
    public static class UiBuilder
    {
        public static readonly Color PanelColor = new(0.06f, 0.07f, 0.10f, 0.92f);
        public static readonly Color DimColor = new(0f, 0f, 0f, 0.75f);
        public static readonly Color ButtonColor = new(0.20f, 0.25f, 0.34f, 1f);
        public static readonly Color InputColor = new(0.12f, 0.14f, 0.19f, 1f);
        public static readonly Color TextColor = new(0.92f, 0.93f, 0.95f, 1f);
        public static readonly Color MutedTextColor = new(0.65f, 0.68f, 0.74f, 1f);

        static Font font;
        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static GameObject UiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static Canvas Canvas(string name, int sortingOrder, Transform parent = null)
        {
            GameObject go = UiObject(name, parent);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static Image FullscreenPanel(Transform parent, string name, Color color)
        {
            GameObject go = UiObject(name, parent);
            Stretch((RectTransform)go.transform);
            var image = go.AddComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>A vertical stack (optionally with a background) anchored at <paramref name="anchor"/>.</summary>
        public static RectTransform Column(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            float spacing = 14f, Color? background = null, int padding = 24)
        {
            GameObject go = UiObject(name, parent);
            var rect = (RectTransform)go.transform;
            Place(rect, anchor, position, size);
            if (background.HasValue) go.AddComponent<Image>().color = background.Value;

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        public static RectTransform Row(Transform parent, string name, float height, float spacing = 16f)
        {
            GameObject go = UiObject(name, parent);
            go.AddComponent<LayoutElement>().preferredHeight = height;
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            return (RectTransform)go.transform;
        }

        public static Text Label(Transform parent, string name, string content, int fontSize, float height,
            TextAnchor alignment = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, Color? color = null)
        {
            GameObject go = UiObject(name, parent);
            if (height > 0f) go.AddComponent<LayoutElement>().preferredHeight = height;
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, fontSize, alignment, style, color ?? TextColor);
            return text;
        }

        /// <summary>Free-floating label (no layout), placed by anchor.</summary>
        public static Text FloatingLabel(Transform parent, string name, string content, int fontSize, Vector2 anchor,
            Vector2 position, Vector2 size, TextAnchor alignment, FontStyle style = FontStyle.Normal)
        {
            GameObject go = UiObject(name, parent);
            Place((RectTransform)go.transform, anchor, position, size);
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, fontSize, alignment, style, TextColor);
            go.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }

        public static Button Button(Transform parent, string name, string label, float height, int fontSize = 28)
        {
            GameObject go = UiObject(name, parent);
            if (height > 0f) go.AddComponent<LayoutElement>().preferredHeight = height;
            var image = go.AddComponent<Image>();
            image.color = ButtonColor;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            button.colors = colors;

            GameObject textObject = UiObject("Label", go.transform);
            Stretch((RectTransform)textObject.transform, 8f);
            ConfigureText(textObject.AddComponent<Text>(), label, fontSize, TextAnchor.MiddleCenter, FontStyle.Bold, TextColor);
            return button;
        }

        public static InputField Input(Transform parent, string name, string placeholder, float height, int fontSize = 28)
        {
            GameObject go = UiObject(name, parent);
            go.AddComponent<LayoutElement>().preferredHeight = height;
            var image = go.AddComponent<Image>();
            image.color = InputColor;
            var input = go.AddComponent<InputField>();
            input.targetGraphic = image;

            GameObject textObject = UiObject("Text", go.transform);
            Stretch((RectTransform)textObject.transform, 12f);
            var text = textObject.AddComponent<Text>();
            ConfigureText(text, string.Empty, fontSize, TextAnchor.MiddleLeft, FontStyle.Normal, TextColor);
            text.supportRichText = false;

            GameObject placeholderObject = UiObject("Placeholder", go.transform);
            Stretch((RectTransform)placeholderObject.transform, 12f);
            var placeholderText = placeholderObject.AddComponent<Text>();
            ConfigureText(placeholderText, placeholder, fontSize, TextAnchor.MiddleLeft, FontStyle.Italic, MutedTextColor);

            input.textComponent = text;
            input.placeholder = placeholderText;
            return input;
        }

        static void ConfigureText(Text text, string content, int fontSize, TextAnchor alignment, FontStyle style, Color color)
        {
            text.font = Font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.fontStyle = style;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
        }

        // ------------------------------------------------------------------ Serialized reference wiring

        public static void Wire(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
                throw new System.ArgumentException($"Field '{field}' not found on {target.GetType().Name}.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WireArray(Object target, string field, params Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || !property.isArray)
                throw new System.ArgumentException($"Array field '{field}' not found on {target.GetType().Name}.");
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(Object target, string field, float value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
