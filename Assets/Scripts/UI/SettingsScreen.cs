using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Settings screen (GDD §6.1): music and effects volume, window mode, reduce flashing and the controls.
// Opened by the main menu (#37) and the pause menu (#3) through Open(onClosed); the caller shows
// itself again in onClosed, so Back returns to whoever opened it. It doesn't pause on its own.
// Every change applies and saves at once through SettingsService. Works at timeScale 0.
// Up/Down or W/S select, Left/Right or A/D change, Enter/Space toggle, Esc goes back; mouse works too.
public class SettingsScreen : MonoBehaviour
{
    [Tooltip("Font of every text except the key hint, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;

    const float VolumeStep = 0.05f;

    static readonly Color Pink = new Color32(0xFF, 0x2E, 0x93, 0xFF);
    static readonly Color Gold = new Color32(0xFF, 0xC9, 0x4D, 0xFF);
    static readonly Color Panel = new Color32(0x12, 0x08, 0x1F, 0xF0);
    static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color Row = new Color(1f, 1f, 1f, 0f);
    static readonly Color RowSelected = new Color(0.55f, 0.15f, 0.6f, 0.6f);
    static readonly Color Track = new Color(0.16f, 0.08f, 0.24f, 1f);

    // GDD §3.1. Move, combo and confirm match InputSystem_Actions; Esc comes with #3.
    static readonly string[,] Controls =
    {
        { "Move", "W A S D" },
        { "Combo", "Arrow keys" },
        { "Pause", "Esc" },
        { "Confirm / select", "Enter / Space" },
    };

    enum Item { Music, Sfx, WindowMode, ReduceFlashing, Back }
    const int ItemCount = 5;

    GameObject root;
    readonly Image[] rows = new Image[ItemCount];
    Slider music;
    Slider sfx;
    Text musicValue;
    Text sfxValue;
    Text windowValue;
    Text flashingValue;
    int selected;
    int openedFrame;
    Action onClosed;
    readonly List<Text> styled = new List<Text>();

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Build();
        root.SetActive(false);
    }

    public void Open(Action closed = null)
    {
        if (root == null) Build();
        onClosed = closed;
        Refresh();
        Select(0);
        root.SetActive(true);
        // The key that opened the screen must not also press the first row.
        openedFrame = Time.frameCount;
    }

    // For a screen added at runtime, which has no font set in the Inspector.
    public void SetHeadingFont(Font font)
    {
        headingFont = font;
        foreach (Text text in styled) text.font = font != null ? font : RuntimeUI.DefaultFont;
    }

    public void Close()
    {
        if (!IsOpen) return;
        root.SetActive(false);
        Action callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame) Close();
        else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select(selected - 1);
        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select(selected + 1);
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Change(-1);
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Change(1);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            Press((Item)selected);
    }

    void Select(int index)
    {
        selected = (index % ItemCount + ItemCount) % ItemCount;
        for (int i = 0; i < ItemCount; i++) rows[i].color = i == selected ? RowSelected : Row;
    }

    void Change(int direction)
    {
        switch ((Item)selected)
        {
            case Item.Music: music.value += direction * VolumeStep; break;
            case Item.Sfx: sfx.value += direction * VolumeStep; break;
            case Item.WindowMode: CycleWindowMode(direction); break;
            case Item.ReduceFlashing: ToggleFlashing(); break;
        }
    }

    void Press(Item item)
    {
        switch (item)
        {
            case Item.WindowMode: CycleWindowMode(1); break;
            case Item.ReduceFlashing: ToggleFlashing(); break;
            case Item.Back: Close(); break;
        }
    }

    void CycleWindowMode(int direction)
    {
        FullScreenMode[] modes = SettingsService.WindowModes;
        int i = Math.Max(0, Array.IndexOf(modes, SettingsService.Current.windowMode));
        SettingsService.SetWindowMode(modes[(i + direction + modes.Length) % modes.Length]);
        Refresh();
    }

    void ToggleFlashing()
    {
        SettingsService.SetReduceFlashing(!SettingsService.Current.reduceFlashing);
        Refresh();
    }

    void Refresh()
    {
        SettingsData s = SettingsService.Current;
        music.SetValueWithoutNotify(s.musicVolume);
        sfx.SetValueWithoutNotify(s.sfxVolume);
        musicValue.text = Percent(s.musicVolume);
        sfxValue.text = Percent(s.sfxVolume);
        windowValue.text = s.windowMode == FullScreenMode.Windowed ? "< WINDOWED >" : "< FULLSCREEN >";
        flashingValue.text = s.reduceFlashing ? "ON" : "OFF";
        flashingValue.color = s.reduceFlashing ? Gold : Color.white;
    }

    static string Percent(float v) => $"{Mathf.RoundToInt(v * 100f)} %";

    void OnMusic(float v)
    {
        SettingsService.SetMusicVolume(v);
        musicValue.text = Percent(v);
    }

    void OnSfx(float v)
    {
        SettingsService.SetSfxVolume(v);
        sfxValue.text = Percent(v);
    }

    // ---- building

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "SettingsCanvas", 300);
        root = canvas.gameObject;

        Image dim = RuntimeUI.CreateImage(root.transform, "Dim", Dim);
        RuntimeUI.Stretch(dim.rectTransform);

        Image back = RuntimeUI.CreateImage(root.transform, "Panel", Panel);
        back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        back.rectTransform.sizeDelta = new Vector2(1100f, 980f);
        var column = back.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 40, 40);
        column.spacing = 12f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        Transform panel = back.transform;

        Text title = CreateText(panel, "Title", 64, TextAnchor.MiddleCenter);
        title.text = "SETTINGS";
        title.color = Pink;
        title.gameObject.AddComponent<Outline>().effectColor = Color.black;
        RuntimeUI.Size(title, 0f, 90f);

        Transform row = BuildRow(panel, Item.Music, "Music volume");
        music = BuildSlider(row, OnMusic);
        musicValue = BuildValue(row);

        row = BuildRow(panel, Item.Sfx, "Effects volume");
        sfx = BuildSlider(row, OnSfx);
        sfxValue = BuildValue(row);

        row = BuildRow(panel, Item.WindowMode, "Window mode");
        windowValue = BuildButtonText(row, () => { Select((int)Item.WindowMode); CycleWindowMode(1); });

        row = BuildRow(panel, Item.ReduceFlashing, "Reduce flashing");
        flashingValue = BuildButtonText(row, () => { Select((int)Item.ReduceFlashing); ToggleFlashing(); });

        Text heading = CreateText(panel, "Controls title", 36, TextAnchor.LowerLeft);
        heading.text = "CONTROLS";
        heading.color = Gold;
        RuntimeUI.Size(heading, 0f, 70f);
        for (int i = 0; i < Controls.GetLength(0); i++)
        {
            Transform line = BuildLine(panel, 40f);
            Text action = CreateText(line, "Action", 30, TextAnchor.MiddleLeft);
            action.text = Controls[i, 0];
            RuntimeUI.Size(action, 400f, 40f);
            Text key = CreateText(line, "Key", 30, TextAnchor.MiddleLeft);
            key.text = Controls[i, 1];
            key.color = new Color(1f, 1f, 1f, 0.75f);
            RuntimeUI.Size(key, 560f, 40f);
        }

        row = BuildRow(panel, Item.Back, "");
        var spacer = row.GetChild(0).GetComponent<LayoutElement>();
        spacer.preferredWidth = 0f;
        Text backLabel = BuildButtonText(row, () => { Select((int)Item.Back); Close(); });
        backLabel.text = "BACK";
        backLabel.alignment = TextAnchor.MiddleCenter;
        backLabel.GetComponent<LayoutElement>().preferredWidth = 900f;

        Text hint = RuntimeUI.CreateText(panel, "Hint", 24, TextAnchor.MiddleCenter);
        hint.text = "Up/Down select   Left/Right change   Enter toggle   Esc back";
        hint.color = new Color(1f, 1f, 1f, 0.5f);
        RuntimeUI.Size(hint, 0f, 36f);
    }

    Transform BuildLine(Transform parent, float height)
    {
        RectTransform line = RuntimeUI.CreateRect(parent, "Line");
        RuntimeUI.Size(line, 0f, height);
        var layout = line.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 20f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return line;
    }

    Transform BuildRow(Transform parent, Item item, string label)
    {
        Image background = RuntimeUI.CreateImage(parent, item.ToString(), Row);
        rows[(int)item] = background;
        RuntimeUI.Size(background, 0f, 72f);
        var layout = background.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 0, 0);
        layout.spacing = 20f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        Text text = CreateText(background.transform, "Label", 36, TextAnchor.MiddleLeft);
        text.text = label;
        RuntimeUI.Size(text, 380f, 60f);
        return background.transform;
    }

    Slider BuildSlider(Transform row, Action<float> changed)
    {
        Image track = RuntimeUI.CreateImage(row, "Slider", Track);
        RuntimeUI.Size(track, 400f, 28f);

        RectTransform fillArea = RuntimeUI.CreateRect(track.transform, "Fill Area");
        RuntimeUI.Stretch(fillArea);
        Image fill = RuntimeUI.CreateImage(fillArea, "Fill", Pink);
        fill.raycastTarget = false;
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;

        RectTransform handleArea = RuntimeUI.CreateRect(track.transform, "Handle Area");
        RuntimeUI.Stretch(handleArea);
        Image handle = RuntimeUI.CreateImage(handleArea, "Handle", Color.white);
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(20f, 16f);

        var slider = track.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None }; // keys are handled in Update
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.onValueChanged.AddListener(v => changed(v));
        return slider;
    }

    Text BuildValue(Transform row)
    {
        Text value = CreateText(row, "Value", 32, TextAnchor.MiddleRight);
        RuntimeUI.Size(value, 140f, 60f);
        return value;
    }

    Text BuildButtonText(Transform row, Action clicked)
    {
        Text text = CreateText(row, "Value", 36, TextAnchor.MiddleLeft);
        text.raycastTarget = true; // the label is the click target
        RuntimeUI.Size(text, 560f, 60f);
        var button = text.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => clicked());
        return text;
    }

    Text CreateText(Transform parent, string name, int size, TextAnchor anchor)
    {
        Text text = RuntimeUI.CreateText(parent, name, size, anchor);
        if (headingFont != null) text.font = headingFont;
        styled.Add(text);
        return text;
    }
}
