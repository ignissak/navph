using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Entry screen (GDD §5.1): Play, Collection, Settings, Acknowledgments, Quit.
// Arrows or W/S move, Enter/Space confirms (GDD §3.2); the mouse hovers and clicks.
public class MainMenu : MonoBehaviour
{
    [Tooltip("Scene that starts a run with the weapon pick. Must be in the Build Settings.")]
    [SerializeField] string gameScene = "";
    [Tooltip("Title animation frames, looped. Empty = text title.")]
    [SerializeField] Sprite[] titleFrames = new Sprite[0];
    [SerializeField] float titleFramesPerSecond = 8f;
    [SerializeField] float titleScale = 3f;
    [Tooltip("Buttons and the text title. Empty = the built-in font.")]
    [SerializeField] Font headingFont;
    [SerializeField] Color buttonColor = NeonPalette.WithAlpha(NeonPalette.Violet, 0.35f);
    [SerializeField] Color buttonSelectedColor = NeonPalette.Violet;
    [SerializeField] SettingsScreen settings;

    // The Collection and Acknowledgments screens open themselves on these.
    public event Action CollectionRequested;
    public event Action AcknowledgmentsRequested;

    class Entry
    {
        public Action action;
        public Image background;
        public Outline outline;
        public Text label;
    }

    Entry[] entries;
    GameObject content;
    Image title;
    int selected;
    int titleFrame;
    float titleTimer;
    bool suspended;
    int resumedFrame = -1;

    void Awake()
    {
        // Back from a run: never start the menu frozen by a pause left behind.
        PauseManager.ResumeAll();
        Build();
        Select(0);
    }

    // Another screen (Collection) takes over the input and the foreground.
    public void Suspend()
    {
        suspended = true;
        if (content != null) content.SetActive(false);
    }

    public void Resume()
    {
        suspended = false;
        if (content != null) content.SetActive(true);
        resumedFrame = Time.frameCount; // the key that closed the other screen is not ours
    }

    void Update()
    {
        AnimateTitle();
        if (suspended || Time.frameCount == resumedFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select(selected - 1);
        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select(selected + 1);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            Activate(selected);
    }

    void Select(int index)
    {
        selected = (index % entries.Length + entries.Length) % entries.Length;
        for (int i = 0; i < entries.Length; i++)
        {
            bool on = i == selected;
            entries[i].background.color = on ? buttonSelectedColor : buttonColor;
            entries[i].outline.enabled = on;
            entries[i].label.color = on ? NeonPalette.Cyan : Color.white;
        }
    }

    void Activate(int index)
    {
        if (suspended) return;
        Select(index);
        entries[selected].action();
    }

    void Play()
    {
        if (string.IsNullOrEmpty(gameScene))
        {
            Debug.LogError("MainMenu: no game scene set.", this);
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(gameScene))
        {
            Debug.LogError($"MainMenu: scene '{gameScene}' is not in the Build Settings.", this);
            return;
        }
        PauseManager.ResumeAll();
        SceneManager.LoadScene(gameScene);
    }

    void OpenCollection()
    {
        if (CollectionRequested != null) CollectionRequested();
        else Debug.LogWarning("MainMenu: no Collection screen is linked to this menu.", this);
    }

    void OpenAcknowledgments()
    {
        if (AcknowledgmentsRequested != null) AcknowledgmentsRequested();
        else Debug.LogWarning("MainMenu: no Acknowledgments screen is linked to this menu.", this);
    }

    void OpenSettings()
    {
        if (settings == null)
        {
            Debug.LogWarning("MainMenu: no Settings screen is linked to this menu.", this);
            return;
        }
        Suspend();
        settings.Open(Resume);
    }

    void Quit()
    {
#if UNITY_EDITOR
        Debug.Log("MainMenu: Quit only exits a build.", this);
#else
        Application.Quit();
#endif
    }

    void AnimateTitle()
    {
        if (title == null || titleFrames.Length < 2 || titleFramesPerSecond <= 0f) return;
        titleTimer += Time.unscaledDeltaTime;
        float frameTime = 1f / titleFramesPerSecond;
        if (titleTimer < frameTime) return;
        titleTimer %= frameTime;
        titleFrame = (titleFrame + 1) % titleFrames.Length;
        if (titleFrames[titleFrame] != null) title.sprite = titleFrames[titleFrame];
    }

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "MainMenuCanvas", 0);
        DiscoFloor.Create(canvas.transform);
        Image dim = RuntimeUI.CreateImage(canvas.transform, "Dim", NeonPalette.WithAlpha(NeonPalette.Dark, 0.6f));
        dim.raycastTarget = false;
        RuntimeUI.Stretch(dim.rectTransform);

        RectTransform column = RuntimeUI.CreateRect(canvas.transform, "Content");
        RuntimeUI.Stretch(column);
        content = column.gameObject;
        var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 20f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        BuildTitle(column);
        RuntimeUI.Size(RuntimeUI.CreateRect(column, "Gap"), 0f, 30f);

        entries = new[]
        {
            BuildEntry(column, "Play", Play),
            BuildEntry(column, "Collection", OpenCollection),
            BuildEntry(column, "Settings", OpenSettings),
            BuildEntry(column, "Acknowledgments", OpenAcknowledgments),
            BuildEntry(column, "Quit", Quit),
        };
        for (int i = 0; i < entries.Length; i++)
        {
            int index = i;
            var relay = entries[i].background.gameObject.AddComponent<UIPointerRelay>();
            relay.Entered = () => { if (!suspended) Select(index); };
            relay.Clicked = () => Activate(index);
        }

        RuntimeUI.Size(RuntimeUI.CreateRect(column, "Gap"), 0f, 30f);
        Text hint = RuntimeUI.CreateText(column, "Hint", 24, TextAnchor.MiddleCenter);
        hint.text = "Arrows or W/S to move, Enter or Space to confirm";
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        RuntimeUI.Size(hint, 1200f, 36f);
    }

    void BuildTitle(Transform parent)
    {
        Sprite first = titleFrames.Length > 0 ? titleFrames[0] : null;
        if (first != null)
        {
            title = RuntimeUI.CreateImage(parent, "Title", Color.white);
            title.sprite = first;
            title.preserveAspect = true;
            title.raycastTarget = false;
            RuntimeUI.Size(title, first.rect.width * titleScale, first.rect.height * titleScale);
            return;
        }

        Text text = RuntimeUI.CreateText(parent, "Title", 112, TextAnchor.MiddleCenter);
        if (headingFont != null) text.font = headingFont;
        text.text = "VAMPIRE DISCO";
        text.color = NeonPalette.Pink;
        RuntimeUI.Size(text, 1400f, 160f);
    }

    Entry BuildEntry(Transform parent, string label, Action action)
    {
        Image background = RuntimeUI.CreateImage(parent, label, buttonColor);
        RuntimeUI.Size(background, 600f, 84f);

        Outline outline = background.gameObject.AddComponent<Outline>();
        outline.effectColor = NeonPalette.Cyan;
        outline.effectDistance = new Vector2(4f, -4f);

        Text text = RuntimeUI.CreateText(background.transform, "Label", 40, TextAnchor.MiddleCenter);
        if (headingFont != null) text.font = headingFont;
        text.text = label.ToUpperInvariant();
        RuntimeUI.Stretch(text.rectTransform);

        return new Entry { action = action, background = background, outline = outline, label = text };
    }
}
