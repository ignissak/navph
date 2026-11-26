using UnityEngine;
using UnityEngine.UI;

// Run time and wave number top-left, boss health bar top-centre while a boss lives (GDD §6.2).
// Builds its own uGUI so it needs no prefab; text changes only when the shown value changes.
public class WaveHUD : MonoBehaviour
{
  [SerializeField] WaveManager waves;
  [Tooltip("Offset from the top-left corner, in reference pixels. Leave room for the XP bar.")]
  [SerializeField] Vector2 infoOffset = new Vector2(24f, -24f);
  [Tooltip("Font of every text on the HUD, same as the menu. Empty = the built-in font.")]
  [SerializeField] Font headingFont;

  static readonly Color Pink = new Color32(0xFF, 0x2E, 0x93, 0xFF);
  static readonly Color Gold = new Color32(0xFF, 0xC9, 0x4D, 0xFF);
  static readonly Color Dark = new Color32(0x12, 0x08, 0x1F, 0xE0);

  Text info;
  GameObject bossRoot;
  RectTransform bossFill;
  Text bossName;
  Enemy boss;
  int shownSecond = -1;
  int shownWave = -1;

  public bool BossBarVisible => bossRoot != null && bossRoot.activeSelf;

  void Awake() => Build();

  void OnEnable()
  {
    if (waves == null) return;
    waves.RunStarted += OnRunStarted;
    waves.BossSpawned += OnBossSpawned;
    waves.BossDefeated += OnBossDefeated;
  }

  void OnDisable()
  {
    if (waves != null)
    {
      waves.RunStarted -= OnRunStarted;
      waves.BossSpawned -= OnBossSpawned;
      waves.BossDefeated -= OnBossDefeated;
    }
    Unbind();
  }

  void Build()
  {
    Canvas canvas = RuntimeUI.CreateCanvas(transform, "Wave HUD", 20);

    info = RuntimeUI.CreateText(canvas.transform, "Run info", 34, TextAnchor.UpperLeft);
    if (headingFont != null) info.font = headingFont;
    info.rectTransform.anchorMin = info.rectTransform.anchorMax = new Vector2(0f, 1f);
    info.rectTransform.pivot = new Vector2(0f, 1f);
    info.rectTransform.anchoredPosition = infoOffset;
    info.rectTransform.sizeDelta = new Vector2(700f, 50f);
    info.horizontalOverflow = HorizontalWrapMode.Overflow;
    info.gameObject.AddComponent<Outline>().effectColor = Color.black;

    RectTransform root = RuntimeUI.CreateRect(canvas.transform, "Boss bar");
    root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
    root.pivot = new Vector2(0.5f, 1f);
    root.anchoredPosition = new Vector2(0f, -24f);
    root.sizeDelta = new Vector2(760f, 64f);
    bossRoot = root.gameObject;

    Image back = RuntimeUI.CreateImage(root, "Back", Dark);
    back.rectTransform.anchorMin = new Vector2(0f, 0f);
    back.rectTransform.anchorMax = new Vector2(1f, 0.45f);
    back.rectTransform.offsetMin = back.rectTransform.offsetMax = Vector2.zero;

    Image fill = RuntimeUI.CreateImage(back.transform, "Fill", Pink);
    bossFill = fill.rectTransform;
    RuntimeUI.Stretch(bossFill);

    bossName = RuntimeUI.CreateText(root, "Name", 28, TextAnchor.LowerCenter);
    if (headingFont != null) bossName.font = headingFont;
    bossName.color = Gold;
    bossName.rectTransform.anchorMin = new Vector2(0f, 0.45f);
    bossName.rectTransform.anchorMax = Vector2.one;
    bossName.rectTransform.offsetMin = bossName.rectTransform.offsetMax = Vector2.zero;
    bossName.gameObject.AddComponent<Outline>().effectColor = Color.black;

    bossRoot.SetActive(false);
  }

  void Update()
  {
    if (waves == null || info == null) return;
    int second = Mathf.FloorToInt(waves.RunTime);
    if (second == shownSecond && waves.CurrentWave == shownWave) return;
    shownSecond = second;
    shownWave = waves.CurrentWave;
    info.text = $"WAVE {shownWave}/{waves.TotalWaves}   {second / 60:00}:{second % 60:00}";
  }

  void OnBossSpawned(Enemy newBoss)
  {
    Unbind();
    boss = newBoss;
    boss.HpChanged += OnBossHp;
    bossName.text = boss.Data.displayName.ToUpperInvariant();
    OnBossHp(boss.Hp, boss.MaxHp);
    bossRoot.SetActive(true);
  }

  void OnBossDefeated(Enemy dead)
  {
    if (dead != boss) return; // the bar shows another boss that is still alive
    // Another boss may still be alive (wave 10's boss at wave 20): show the newest one left.
    Enemy next = waves.NewestBoss;
    if (next != null) OnBossSpawned(next);
    else HideBossBar();
  }

  // A restart clears enemies without killing them, so no BossDefeated arrives.
  void OnRunStarted() => HideBossBar();

  void HideBossBar()
  {
    Unbind();
    bossRoot.SetActive(false);
  }

  void Unbind()
  {
    if (boss != null) boss.HpChanged -= OnBossHp;
    boss = null;
  }

  void OnBossHp(float hp, float max)
  {
    float fraction = max <= 0f ? 0f : Mathf.Clamp01(hp / max);
    bossFill.anchorMax = new Vector2(fraction, 1f);
  }
}
