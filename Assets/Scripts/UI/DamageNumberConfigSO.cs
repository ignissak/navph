using UnityEngine;

// Look of the floating damage numbers (GDD §5.3, §6.2). Size grows with the amount.
[CreateAssetMenu(fileName = "DamageNumberConfig", menuName = "Vampire Disco/Damage number config")]
public class DamageNumberConfigSO : ScriptableObject
{
  [Tooltip("Most numbers on screen at once. When full, the oldest one is reused.")]
  public int maxActive = 60;
  [Tooltip("Seconds a number stays. Game time, so numbers freeze while paused.")]
  public float lifetime = 0.7f;
  [Tooltip("Units a number rises over its lifetime.")]
  public float rise = 0.8f;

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
  public Color playerHit = new Color32(0xFF, 0x2E, 0x93, 0xFF);
  public Color heal = new Color32(0x4C, 0xE6, 0x6B, 0xFF);

  public float SizeFor(float amount) =>
    Mathf.Lerp(minSize, maxSize, amountForMaxSize > 0f ? Mathf.Clamp01(amount / amountForMaxSize) : 1f);

  public Color ColorFor(DamageKind kind)
  {
    switch (kind)
    {
      case DamageKind.Crit: return crit;
      case DamageKind.PlayerHit: return playerHit;
      case DamageKind.Heal: return heal;
      default: return normal;
    }
  }
}
