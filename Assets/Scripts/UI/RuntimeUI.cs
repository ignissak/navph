using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Small uGUI builders for screens constructed from code, so they need no
// hand-authored prefab or TMP essentials import.
public static class RuntimeUI
{
    static Font font;

    public static Font DefaultFont =>
        font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        // Snaps text to whole pixels; off, scaled layouts leave glyphs on half pixels and blur them.
        canvas.pixelPerfect = true;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    // Clicks need an EventSystem; the project uses the Input System, so its UI module.
    public static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    public static RectTransform CreateRect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image CreateImage(Transform parent, string name, Color color)
    {
        var rect = CreateRect(parent, name);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    public static Text CreateText(Transform parent, string name, int size, TextAnchor anchor)
    {
        var rect = CreateRect(parent, name);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = DefaultFont;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = Color.white;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public static LayoutElement Size(Component c, float width, float height)
    {
        var layout = c.gameObject.AddComponent<LayoutElement>();
        if (width > 0f) layout.preferredWidth = width;
        if (height > 0f) layout.preferredHeight = height;
        return layout;
    }
}
