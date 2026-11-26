using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// One-click setup for the player HUD (GDD §6.2). Tools → Vampire Disco → Set Up Player HUD:
//  - adds PlayerStats + PlayerHealthBar to Prefabs/Player.prefab
//  - builds Prefabs/HUD.prefab (top-left XP bar + level) the first time
//  - places the HUD in the open scene and links it to the scene's Player
//  - adds the temporary PlayerStatsDebug to the scene's Player (not to the prefab)
// Safe to run again, and once per scene.
public static class PlayerHudBuilder
{
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    const string HudPrefabPath = "Assets/Prefabs/HUD.prefab";

    // GDD §5.3 palette
    static readonly Color32 Dark = new Color32(0x12, 0x08, 0x1F, 0xD9);
    static readonly Color32 Cyan = new Color32(0x19, 0xD3, 0xF3, 0xFF);
    static readonly Color32 Purple = new Color32(0x7B, 0x2F, 0xF7, 0xFF);
    static readonly Color32 Gold = new Color32(0xFF, 0xC9, 0x4D, 0xFF);

    const float Margin = 24f;
    static readonly Vector2 XpBarSize = new Vector2(420f, 28f);

    [MenuItem("Tools/Vampire Disco/Set Up Player HUD")]
    static void SetUp()
    {
        if (Resources.Load<TMP_Settings>("TMP Settings") == null)
        {
            EditorUtility.DisplayDialog("TMP Essentials missing",
                "Import them first: Window → TextMeshPro → Import TMP Essential Resources, then run this again.", "OK");
            return;
        }

        SetUpPlayerPrefab();

        GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        if (hudPrefab == null) hudPrefab = BuildHudPrefab();

        PlaceInOpenScene(hudPrefab);
    }

    static void SetUpPlayerPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            if (!root.TryGetComponent(out PlayerStats stats)) stats = root.AddComponent<PlayerStats>();
            if (!root.TryGetComponent(out PlayerHealthBar bar)) bar = root.AddComponent<PlayerHealthBar>();

            var so = new SerializedObject(bar);
            so.FindProperty("player").objectReferenceValue = stats;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static GameObject BuildHudPrefab()
    {
        var hud = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f); // GDD §3.2 base resolution
        scaler.matchWidthOrHeight = 0.5f;

        // XP bar, top-left
        RectTransform bg = CreateImage("XpBar", hud.transform, Dark);
        AnchorTopLeft(bg, new Vector2(Margin, -Margin), XpBarSize);
        var outline = bg.gameObject.AddComponent<Outline>();
        outline.effectColor = Purple;
        outline.effectDistance = new Vector2(2f, -2f);

        // XpBarUI drives anchorMax.x of the fill
        RectTransform fill = CreateImage("Fill", bg, Cyan);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        TMP_Text xpLabel = CreateLabel("XpLabel", bg, "0/14", 18f, Color.white, TextAlignmentOptions.Center);
        xpLabel.rectTransform.anchorMin = Vector2.zero;
        xpLabel.rectTransform.anchorMax = Vector2.one;
        xpLabel.rectTransform.offsetMin = Vector2.zero;
        xpLabel.rectTransform.offsetMax = Vector2.zero;

        // Level, right of the bar (gold = level-up per §5.3)
        TMP_Text levelLabel = CreateLabel("LevelLabel", hud.transform, "LVL 1", 28f, Gold, TextAlignmentOptions.Left);
        AnchorTopLeft(levelLabel.rectTransform, new Vector2(Margin + XpBarSize.x + 16f, -Margin + 4f), new Vector2(160f, 36f));

        var xpBar = bg.gameObject.AddComponent<XpBarUI>();
        var so = new SerializedObject(xpBar);
        so.FindProperty("fill").objectReferenceValue = fill;
        so.FindProperty("levelLabel").objectReferenceValue = levelLabel;
        so.FindProperty("xpLabel").objectReferenceValue = xpLabel;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(hud, HudPrefabPath);
        Object.DestroyImmediate(hud);
        return prefab;
    }

    static void PlaceInOpenScene(GameObject hudPrefab)
    {
        XpBarUI xpBar = Object.FindAnyObjectByType<XpBarUI>(FindObjectsInactive.Include);
        if (xpBar == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);
            Undo.RegisterCreatedObjectUndo(instance, "Add HUD");
            xpBar = instance.GetComponentInChildren<XpBarUI>(true);
        }

        // One-time editor lookup to inject the reference; nothing searches at runtime.
        PlayerStats player = Object.FindAnyObjectByType<PlayerStats>(FindObjectsInactive.Include);
        if (player == null)
        {
            Debug.LogWarning("PlayerHudBuilder: no Player in the open scene. HUD added, but drag the Player into XpBarUI → Player.", xpBar);
        }
        else
        {
            var so = new SerializedObject(xpBar);
            so.FindProperty("player").objectReferenceValue = player;
            so.ApplyModifiedProperties();

            if (!player.TryGetComponent(out PlayerStatsDebug _))
                Undo.AddComponent<PlayerStatsDebug>(player.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(xpBar.gameObject.scene);
        Selection.activeObject = xpBar.gameObject;
        Debug.Log("PlayerHudBuilder: HUD set up. Save the scene (Ctrl+S).", xpBar);
    }

    static RectTransform CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    static TMP_Text CreateLabel(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    static void AnchorTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
