using UnityEngine;

// Look and motion of the floating damage numbers (GDD §5.3, §6.2). Size grows with the amount.
[CreateAssetMenu(fileName = "DamageNumberConfig", menuName = "Vampire Disco/Damage number config")]
public class DamageNumberConfigSO : ScriptableObject
{
  [Tooltip("Most numbers on screen at once. When full, the oldest one is reused.")]
  public int maxActive = 60;
  [Tooltip("Seconds a number stays. Game time, so numbers freeze while paused.")]
  public float lifetime = 0.8f;
  [Tooltip("Font of the numbers, same as the menu. Empty = the built-in font.")]
  public Font font;

  [Header("Motion")]
  [Tooltip("Where an enemy number starts, relative to the hit.")]
  public Vector2 enemyOffset = new Vector2(0f, 0.2f);
  [Tooltip("Units a number rises.")]
  public float rise = 0.8f;
  [Tooltip("Units a number drifts to the side. Enemy numbers alternate left and right.")]
  public float side = 0.5f;
  [Tooltip("Spring speed. Higher = snappier.")]
  public float springFrequency = 14f;
  [Tooltip("Spring damping. Lower = more overshoot and wobble.")]
  public float springDamping = 6f;
  [Tooltip("Size a number pops in from, as a fraction of its full size.")]
  [Range(0f, 1f)] public float startScale = 0.3f;

  [Header("Size")]
  [Tooltip("Character size of the smallest and the biggest number, in world units.")]
  public float minSize = 0.07f;
  public float maxSize = 0.11f;
  [Tooltip("Damage that gets the biggest size; anything above is capped.")]
  public float amountForMaxSize = 50f;

  [Header("Player")]
  [Tooltip("Damage and heal on the player show here, relative to the player (§6.2).")]
  public Vector2 playerOffset = new Vector2(0.6f, 1.6f);

  [Header("Colours (§5.3)")]
  public Color normal = Color.white;
  public Color crit = new Color32(0xFF, 0xE0, 0x3D, 0xFF);
  public Color reduced = new Color32(0xFF, 0xA5, 0x00, 0xFF);
  public Color playerHit = new Color32(0xFF, 0x2E, 0x93, 0xFF);
  public Color heal = new Color32(0x4C, 0xE6, 0x6B, 0xFF);

  public float SizeFor(float amount) =>
    Mathf.Lerp(minSize, maxSize, amountForMaxSize > 0f ? Mathf.Clamp01(amount / amountForMaxSize) : 1f);

  // Damped spring from 0 to 1 that overshoots, then settles. Seconds since the number appeared.
  public float Spring(float seconds, float frequencyScale = 1f) =>
    1f - Mathf.Exp(-springDamping * seconds) * Mathf.Cos(springFrequency * frequencyScale * seconds);

  public Color ColorFor(DamageKind kind)
  {
    switch (kind)
    {
      case DamageKind.Crit: return crit;
      case DamageKind.PlayerHit: return playerHit;
      case DamageKind.Reduced: return reduced;
      case DamageKind.Heal: return heal;
      default: return normal;
    }
  }
}
