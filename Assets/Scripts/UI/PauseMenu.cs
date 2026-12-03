using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pause menu (GDD §6.1): Esc during a run opens Continue, Settings and Back to menu; Esc again continues.
// Opens only while nothing else pauses the game, so never over the level-up or the end screen.
// Up/Down or W/S select, Enter/Space confirm; mouse works too. Runs at timeScale 0.
public class PauseMenu : MonoBehaviour
{
    [Tooltip("Back to menu goes through it. Empty = found in the scene.")]
    [SerializeField] RunStateManager runState;
    [Tooltip("Opened by Settings. Empty = found in the scene, or added to this object.")]
    [SerializeField] SettingsScreen settings;
    [Tooltip("Scene loaded by Back to menu when the scene has no RunStateManager.")]
    [SerializeField] string menuScene = "main-menu-test";
    [Tooltip("Font of every text except the key hint, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;

    static readonly Color Pink = new Color32(0xFF, 0x2E, 0x93, 0xFF);
    static readonly Color Panel = new Color32(0x12, 0x08, 0x1F, 0xF0);
    static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color ButtonColor = new Color(0.16f, 0.08f, 0.24f, 1f);
    static readonly Color ButtonSelected = new Color(0.55f, 0.15f, 0.6f, 1f);

    GameObject root;
    readonly Image[] buttons = new Image[3];
    PlayerMovement movement;
    bool open;
    bool inSettings;
    int selected;
    int changedFrame = -1;

    public bool IsOpen => open;

    void Awake()
    {
        if (runState == null) runState = FindAnyObjectByType<RunStateManager>();
        if (settings == null) settings = FindAnyObjectByType<SettingsScreen>();
        if (settings == null)
        {
            settings = gameObject.AddComponent<SettingsScreen>();
            settings.SetHeadingFont(headingFont);
        }
        movement = FindAnyObjectByType<PlayerMovement>();
        Build();
        root.SetActive(false);
    }

    void OnDestroy() => PauseManager.Resume(this);

    void Update()
    {
        // The Esc that opened or closed a screen this frame is not ours.
        if (inSettings || Time.frameCount == changedFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (!open)
        {
            if (kb.escapeKey.wasPressedThisFrame && CanOpen()) Open();
            return;
        }

        if (kb.escapeKey.wasPressedThisFrame) Continue();
        else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select(selected - 1);
        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select(selected + 1);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            Press(selected);
    }

    bool CanOpen() => !PauseManager.IsPaused && (runState == null || !runState.IsOver);

    void Open()
    {
        open = true;
        changedFrame = Time.frameCount;
        PauseManager.Pause(this);
        // timeScale 0 already stops movement; this also keeps the sprite from turning on input.
        if (movement != null) movement.enabled = false;
        Select(0);
        root.SetActive(true);
    }

    void Continue()
    {
        open = false;
        changedFrame = Time.frameCount;
        root.SetActive(false);
        if (movement != null) movement.enabled = true;
        PauseManager.Resume(this);
    }

    void OpenSettings()
    {
        inSettings = true;
        root.SetActive(false);
        settings.Open(OnSettingsClosed);
    }

    void OnSettingsClosed()
    {
        inSettings = false;
        changedFrame = Time.frameCount;
        root.SetActive(true);
    }

    void BackToMenu()
    {
        if (runState != null)
        {
            runState.GoToMenu();
            return;
        }
        if (string.IsNullOrEmpty(menuScene) || !Application.CanStreamedLevelBeLoaded(menuScene))
        {
            Debug.LogWarning($"PauseMenu: menu scene '{menuScene}' is not in the build settings.", this);
            return;
        }
        PauseManager.ResumeAll();
        SceneManager.LoadScene(menuScene);
    }

    void Select(int index)
    {
        selected = (index % buttons.Length + buttons.Length) % buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].color = i == selected ? ButtonSelected : ButtonColor;
    }

    void Press(int index)
    {
        if (!open || inSettings) return;
        Select(index);
        if (index == 0) Continue();
        else if (index == 1) OpenSettings();
        else BackToMenu();
    }

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "PauseCanvas", 250);
        root = canvas.gameObject;

        Image dim = RuntimeUI.CreateImage(root.transform, "Dim", Dim);
        RuntimeUI.Stretch(dim.rectTransform);

        Image back = RuntimeUI.CreateImage(root.transform, "Panel", Panel);
        RectTransform rect = back.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(700f, 620f);

        var column = back.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 48, 48);
        column.spacing = 24f;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;

        Text title = CreateText(back.transform, "Title", 88, TextAnchor.MiddleCenter);
        title.text = "PAUSED";
        title.color = Pink;
        title.gameObject.AddComponent<Outline>().effectColor = Color.black;
        RuntimeUI.Size(title, 0f, 120f);

        buttons[0] = BuildButton(back.transform, "Continue", 0);
        buttons[1] = BuildButton(back.transform, "Settings", 1);
        buttons[2] = BuildButton(back.transform, "Back to menu", 2);

        Text hint = RuntimeUI.CreateText(back.transform, "Hint", 24, TextAnchor.MiddleCenter);
        hint.text = "Up/Down select   Enter confirm   Esc continue";
        hint.color = new Color(1f, 1f, 1f, 0.5f);
        RuntimeUI.Size(hint, 0f, 36f);
    }

    Image BuildButton(Transform parent, string label, int index)
    {
        Image image = RuntimeUI.CreateImage(parent, label, ButtonColor);
        RuntimeUI.Size(image, 0f, 90f);
        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; // keys are handled in Update
        button.onClick.AddListener(() => Press(index));

        Text text = CreateText(image.transform, "Label", 40, TextAnchor.MiddleCenter);
        text.text = label.ToUpperInvariant();
        RuntimeUI.Stretch(text.rectTransform);
        return image;
    }

    Text CreateText(Transform parent, string name, int size, TextAnchor anchor)
    {
        Text text = RuntimeUI.CreateText(parent, name, size, anchor);
        if (headingFont != null) text.font = headingFont;
        return text;
    }
}
