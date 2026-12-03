using UnityEngine;
using UnityEngine.UI;

// Score in the top-right corner (GDD §6.2), styled like the wave info. The text changes only on ScoreChanged.
public class ScoreHUD : MonoBehaviour
{
    [SerializeField] ScoreManager score;
    [Tooltip("Offset from the top-right corner, in reference pixels.")]
    [SerializeField] Vector2 offset = new Vector2(-24f, -24f);
    [Tooltip("Font of every text on the HUD, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;

    Text text;

    void Awake()
    {
        if (score == null) score = FindAnyObjectByType<ScoreManager>();
        Build();
    }

    void OnEnable()
    {
        if (score == null) return;
        score.ScoreChanged += Show;
        Show(score.Score);
    }

    void OnDisable()
    {
        if (score != null) score.ScoreChanged -= Show;
    }

    void Show(int value) => text.text = $"SCORE {value}";

    void Build()
    {
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "Score HUD", 20);
        text = RuntimeUI.CreateText(canvas.transform, "Score", 34, TextAnchor.UpperRight);
        if (headingFont != null) text.font = headingFont;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = offset;
        rect.sizeDelta = new Vector2(600f, 50f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.gameObject.AddComponent<Outline>().effectColor = Color.black;
    }
}
