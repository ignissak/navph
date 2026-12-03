using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Acknowledgments opened from the main menu: the school project, its authors and supervisors. Esc or Backspace goes back.
public class AcknowledgmentsScreen : MonoBehaviour
{
    const float Margin = 60f;
    const float TextWidth = 1400f;

    const string Intro = "This game was developed as a school project for subject \"Game Development\" at FIIT STU.";

    static readonly (string heading, string[] names)[] Sections =
    {
        ("Game created by:", new[] { "Bc. Jakub Bordáš", "Bc. Patrik Boržík", "Bc. Marek Šebesta", "Bc. Alžbeta Žiarovská" }),
        ("Art created by:", new[] { "Bc. Ádám Kemény" }),
        ("Supervised by:", new[] { "Mgr. Michal Ferko, PhD.", "Ing. Lujza Šufliarska" }),
    };

    [Tooltip("Menu that opens this screen and gets the focus back on Esc.")]
    [SerializeField] MainMenu menu;
    [Tooltip("Every text except the key hint, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;

    GameObject root;
    int openedFrame = -1;

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Build();
        root.SetActive(false);
    }

    void OnEnable()
    {
        if (menu != null) menu.AcknowledgmentsRequested += Open;
    }

    void OnDisable()
    {
        if (menu != null) menu.AcknowledgmentsRequested -= Open;
    }

    public void Open()
    {
        root.SetActive(true);
        if (menu != null) menu.Suspend();
        openedFrame = Time.frameCount; // the key that opened the screen is not ours
    }

    void Close()
    {
        root.SetActive(false);
        if (menu != null) menu.Resume();
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Close();
    }

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "AcknowledgmentsCanvas", 50);
        root = canvas.gameObject;

        // Raycast target: blocks clicks to the menu underneath.
        Image background = RuntimeUI.CreateImage(root.transform, "Background", NeonPalette.WithAlpha(NeonPalette.Dark, 0.9f));
        RuntimeUI.Stretch(background.rectTransform);

        Text heading = CreateText(root.transform, "Heading", 64, TextAnchor.MiddleLeft);
        heading.text = "ACKNOWLEDGMENTS";
        RectTransform headingRect = heading.rectTransform;
        headingRect.anchorMin = new Vector2(0f, 1f);
        headingRect.anchorMax = new Vector2(1f, 1f);
        headingRect.pivot = new Vector2(0.5f, 1f);
        headingRect.offsetMin = new Vector2(Margin, -116f);
        headingRect.offsetMax = new Vector2(-Margin, -36f);

        RectTransform column = RuntimeUI.CreateRect(root.transform, "Content");
        RuntimeUI.Stretch(column);
        column.offsetMin = new Vector2(Margin, 110f);
        column.offsetMax = new Vector2(-Margin, -140f);
        var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        Text intro = CreateText(column, "Intro", 30, TextAnchor.MiddleCenter);
        intro.text = Intro;
        RuntimeUI.Size(intro, TextWidth, 0f);

        foreach ((string title, string[] names) in Sections)
        {
            RuntimeUI.Size(RuntimeUI.CreateRect(column, "Gap"), 0f, 40f);

            Text label = CreateText(column, title, 28, TextAnchor.MiddleCenter);
            label.text = title;
            label.color = NeonPalette.Cyan;
            RuntimeUI.Size(label, TextWidth, 0f);

            Text list = CreateText(column, title + " names", 36, TextAnchor.MiddleCenter);
            list.text = string.Join("\n", names);
            list.lineSpacing = 1.15f;
            RuntimeUI.Size(list, TextWidth, 0f);
        }

        Text hint = RuntimeUI.CreateText(root.transform, "Hint", 24, TextAnchor.MiddleCenter);
        hint.text = "Esc: back";
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0f, 0f);
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.offsetMin = new Vector2(Margin, 30f);
        hintRect.offsetMax = new Vector2(-Margin, 80f);
    }

    Text CreateText(Transform parent, string name, int size, TextAnchor anchor)
    {
        Text text = RuntimeUI.CreateText(parent, name, size, anchor);
        if (headingFont != null) text.font = headingFont;
        return text;
    }
}
