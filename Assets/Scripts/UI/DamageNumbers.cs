using UnityEngine;

// Floating damage and heal numbers (GDD §1.3, §5.3, §6.2). Listens to DamageEvents, so damage
// code never references UI. A fixed ring of world-space TextMeshes: no Instantiate or Destroy,
// and when all are in use the oldest is reused. Number strings are cached, so a hit allocates nothing.
public class DamageNumbers : MonoBehaviour
{
  const int CachedStrings = 1000;
  const int FontSize = 64; // big font, small character size: sharp text

  [SerializeField] DamageNumberConfigSO config;
  [SerializeField] int sortingOrder = 50;

  static string[] numberStrings;

  TextMesh[] texts;
  Renderer[] renderers;
  Vector3[] origins;
  Vector2[] targets;
  Color[] colors;
  float[] ages;
  int next;

  public int ActiveCount
  {
    get
    {
      int count = 0;
      if (renderers != null)
        foreach (Renderer r in renderers) if (r.enabled) count++;
      return count;
    }
  }

  void Awake()
  {
    if (config == null)
    {
      Debug.LogError("DamageNumbers: assign a DamageNumberConfig.", this);
      enabled = false;
      return;
    }
    Build();
  }

  void OnEnable() => DamageEvents.DamageDealt += Show;

  void OnDisable() => DamageEvents.DamageDealt -= Show;

  void Build()
  {
    int count = Mathf.Max(1, config.maxActive);
    texts = new TextMesh[count];
    renderers = new Renderer[count];
    origins = new Vector3[count];
    targets = new Vector2[count];
    colors = new Color[count];
    ages = new float[count];
    Font font = config.font != null ? config.font : RuntimeUI.DefaultFont;

    for (int i = 0; i < count; i++)
    {
      var go = new GameObject("Damage Number", typeof(MeshRenderer), typeof(TextMesh));
      go.transform.SetParent(transform, false);
      TextMesh text = go.GetComponent<TextMesh>();
      text.font = font;
      text.fontSize = FontSize;
      text.anchor = TextAnchor.MiddleCenter;
      text.alignment = TextAlignment.Center;
      Renderer r = go.GetComponent<MeshRenderer>();
      r.sharedMaterial = font.material;
      r.sortingOrder = sortingOrder;
      r.enabled = false;
      texts[i] = text;
      renderers[i] = r;
    }
  }

  void Show(Vector2 position, float amount, DamageKind kind)
  {
    if (texts == null) return;

    int i = next;
    next = (next + 1) % texts.Length;

    bool onPlayer = kind == DamageKind.PlayerHit || kind == DamageKind.Heal;
    Vector2 offset = onPlayer ? config.playerOffset : config.enemyOffset;
    // Enemy numbers alternate sides with a small fixed spread per slot; player numbers go right, away from the player.
    float side = onPlayer ? 1f : (i % 2 == 0 ? 1f : -1f) * (0.7f + (i * 7) % 5 * 0.15f);

    origins[i] = new Vector3(position.x + offset.x, position.y + offset.y, 0f);
    targets[i] = new Vector2(config.side * side, config.rise);
    colors[i] = config.ColorFor(kind);
    ages[i] = 0f;

    TextMesh text = texts[i];
    text.text = Label(amount, kind == DamageKind.Heal);
    text.characterSize = config.SizeFor(amount);
    text.color = colors[i];
    text.transform.position = origins[i];
    text.transform.localScale = Vector3.one * config.startScale;
    renderers[i].enabled = true;
  }

  void Update()
  {
    if (texts == null) return;
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused: numbers wait with the game

    float life = Mathf.Max(0.01f, config.lifetime);
    for (int i = 0; i < texts.Length; i++)
    {
      if (!renderers[i].enabled) continue;
      ages[i] += dt;
      float t = ages[i] / life;
      if (t >= 1f)
      {
        renderers[i].enabled = false;
        continue;
      }
      // Up springs faster than sideways, so the number pops up first, then swings out in an arc.
      float up = config.Spring(ages[i]);
      float across = config.Spring(ages[i], 0.6f);
      Transform tr = texts[i].transform;
      tr.position = origins[i] + new Vector3(targets[i].x * across, targets[i].y * up, 0f);
      tr.localScale = Vector3.one * Mathf.LerpUnclamped(config.startScale, 1f, up);
      Color c = colors[i];
      c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
      texts[i].color = c;
    }
  }

  // Whole numbers, at least 1, so a 0.4 hit still shows. Heal gets a plus.
  static string Label(float amount, bool heal)
  {
    if (numberStrings == null)
    {
      numberStrings = new string[CachedStrings * 2];
      for (int n = 0; n < CachedStrings; n++)
      {
        numberStrings[n] = n.ToString();
        numberStrings[CachedStrings + n] = "+" + n;
      }
    }
    int value = Mathf.Max(1, Mathf.RoundToInt(amount));
    if (value >= CachedStrings) return (heal ? "+" : "") + value; // rare, so the allocation is fine
    return numberStrings[(heal ? CachedStrings : 0) + value];
  }
}
