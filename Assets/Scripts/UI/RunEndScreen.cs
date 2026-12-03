using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// End-of-run screen (GDD §6.1): result, score, wave, level and time, then Play again or Menu.
// A win fades the club to warm light (the sunrise, §3.8), a loss to dark red. The fade is slow
// on purpose, no flash. Pure view: the buttons call RunStateManager, never load scenes.
// Select with arrows/W-S/A-D + Enter/Space, or a mouse click.
public class RunEndScreen : MonoBehaviour
{
    [SerializeField] RunStateManager runState;
    [Tooltip("Font of every text on the screen, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;
    [Tooltip("Seconds of fade before the panel shows. Unscaled: the game is paused by then.")]
    [SerializeField] float fadeDuration = 1.5f;
    [SerializeField] Color winFade = new Color(1f, 0.85f, 0.55f, 0.85f);
    [SerializeField] Color loseFade = new Color(0.25f, 0f, 0.05f, 0.85f);

    static readonly Color Pink = new Color32(0xFF, 0x2E, 0x93, 0xFF);
    static readonly Color Gold = new Color32(0xFF, 0xC9, 0x4D, 0xFF);
    static readonly Color Panel = new Color32(0x12, 0x08, 0x1F, 0xF0);
    static readonly Color ButtonColor = new Color(0.16f, 0.08f, 0.24f, 1f);
    static readonly Color ButtonSelected = new Color(0.55f, 0.15f, 0.6f, 1f);

    GameObject root;
    Image fade;
    GameObject panel;
    Text title;
    Text subtitle;
    Text stats;
    readonly Image[] buttons = new Image[2];
    Color fadeTarget;
    float fadeTime;
    int selected;

    public bool IsOpen => root != null && root.activeSelf;
    public bool PanelVisible => panel != null && panel.activeSelf;

    void Awake()
    {
        if (runState == null) runState = FindAnyObjectByType<RunStateManager>();
        Build();
        root.SetActive(false);
    }

    void OnEnable()
    {
        if (runState != null) runState.RunEnded += Show;
    }

    void OnDisable()
    {
        if (runState != null) runState.RunEnded -= Show;
    }

    void Show(RunSummary summary)
    {
        title.text = summary.Won ? "SUNRISE!" : "GAME OVER";
        title.color = summary.Won ? Gold : Pink;
        subtitle.text = summary.Won
            ? "The club floods with light and the vampire slips out."
            : "The night is over for you.";

        int seconds = Mathf.FloorToInt(summary.RunTime);
        string score = summary.Score.HasValue ? summary.Score.Value.ToString() : "-";
        string best = !summary.Score.HasValue ? ""
            : summary.IsNewBest ? "   NEW BEST!"
            : $"   (best {summary.BestScore})";
        stats.text =
            $"SCORE   {score}{best}\n" +
            $"WAVE   {summary.Wave}/{summary.TotalWaves}\n" +
            $"LEVEL   {summary.Level}\n" +
            $"TIME   {seconds / 60:00}:{seconds % 60:00}";

        fadeTarget = summary.Won ? winFade : loseFade;
        fade.color = new Color(fadeTarget.r, fadeTarget.g, fadeTarget.b, 0f);
        fadeTime = 0f;
        panel.SetActive(false);
        Select(0);
        root.SetActive(true);
    }

    // Runs at timeScale 0, so everything here uses unscaled time.
    void Update()
    {
        if (!IsOpen) return;

        if (!PanelVisible)
        {
            fadeTime += Time.unscaledDeltaTime;
            float t = fadeDuration > 0f ? Mathf.Clamp01(fadeTime / fadeDuration) : 1f;
            fade.color = new Color(fadeTarget.r, fadeTarget.g, fadeTarget.b, fadeTarget.a * t);
            // Keys are ignored during the fade so a held attack key can't skip the screen.
            if (t >= 1f) panel.SetActive(true);
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame
            || kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
            Select(selected - 1);
        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame
            || kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
            Select(selected + 1);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            Press(selected);
    }

    void Select(int index)
    {
        selected = (index % buttons.Length + buttons.Length) % buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].color = i == selected ? ButtonSelected : ButtonColor;
    }

    void Press(int index)
    {
        if (!PanelVisible || runState == null) return;
        if (index == 0) runState.PlayAgain();
        else runState.GoToMenu();
    }

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "RunEndCanvas", 200);
        root = canvas.gameObject;

        fade = RuntimeUI.CreateImage(root.transform, "Fade", Color.clear);
        RuntimeUI.Stretch(fade.rectTransform);

        Image back = RuntimeUI.CreateImage(root.transform, "Panel", Panel);
        panel = back.gameObject;
        RectTransform rect = back.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(900f, 720f);

        var column = panel.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 48, 48);
        column.spacing = 24f;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;

        title = CreateText(panel.transform, "Title", 88, TextAnchor.MiddleCenter);
        title.gameObject.AddComponent<Outline>().effectColor = Color.black;
        RuntimeUI.Size(title, 0f, 110f);

        subtitle = CreateText(panel.transform, "Subtitle", 30, TextAnchor.MiddleCenter);
        subtitle.color = new Color(1f, 1f, 1f, 0.75f);
        RuntimeUI.Size(subtitle, 0f, 50f);

        stats = CreateText(panel.transform, "Stats", 40, TextAnchor.MiddleCenter);
        stats.lineSpacing = 1.2f;
        RuntimeUI.Size(stats, 0f, 240f);

        var row = RuntimeUI.CreateRect(panel.transform, "Buttons");
        RuntimeUI.Size(row, 0f, 90f);
        var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 40f;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = true;

        buttons[0] = BuildButton(row, "Play again", 0);
        buttons[1] = BuildButton(row, "Menu", 1);
        panel.SetActive(false);
    }

    Image BuildButton(Transform parent, string label, int index)
    {
        Image image = RuntimeUI.CreateImage(parent, label, ButtonColor);
        RuntimeUI.Size(image, 320f, 0f);
        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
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
