using UnityEngine;

// Testing aid until enemies exist: takes hits, flashes, and respawns.
[RequireComponent(typeof(Collider2D))]
public class TrainingDummy : MonoBehaviour, IDamageable, IKnockbackable
{
  [SerializeField] float maxHp = 30f;
  [SerializeField] float respawnDelay = 1.5f;
  [SerializeField] Color hitColor = Color.white;
  [Tooltip("Flash colour for crit / combo hits (crit = yellow).")]
  [SerializeField] Color critColor = Color.yellow;

  [Header("Runtime (read only, reset on Play)")]
  [SerializeField] float hp;
  [SerializeField] int hitCount;
  [SerializeField] int critCount;
  [SerializeField] float lastHitAmount;
  [SerializeField] DamageKind lastHitKind;

  SpriteRenderer sprite;
  Collider2D body;
  Color baseColor;
  Color flashColor;
  float flashTimer;
  float respawnTimer;

  public int HitCount => hitCount;
  public int CritCount => critCount;
  public float DamageTaken { get; private set; }
  public DamageInfo LastHit { get; private set; }

  void Awake()
  {
    sprite = GetComponent<SpriteRenderer>();
    body = GetComponent<Collider2D>();
    if (sprite != null) baseColor = sprite.color;
    hp = maxHp;
    hitCount = 0;
    critCount = 0;
    lastHitAmount = 0f;
    lastHitKind = DamageKind.Normal;
  }

  public void TakeDamage(DamageInfo info)
  {
    if (hp <= 0f) return;
    hitCount++;
    if (info.IsCrit) critCount++;
    LastHit = info;
    lastHitAmount = info.Amount;
    lastHitKind = info.Kind;
    DamageTaken += info.Amount;
    hp -= info.Amount;
    flashColor = info.IsCrit ? critColor : hitColor;
    flashTimer = 0.1f;
    if (hp <= 0f) SetAlive(false);
  }

  // Dummies stay put; knockback is accepted so the resolver path is exercised.
  public void ApplyKnockback(Vector2 direction, float force) { }

  void Update()
  {
    if (flashTimer > 0f)
    {
      flashTimer -= Time.deltaTime;
      if (sprite != null) sprite.color = flashTimer > 0f ? flashColor : baseColor;
    }

    if (hp > 0f) return;
    respawnTimer -= Time.deltaTime;
    if (respawnTimer <= 0f)
    {
      hp = maxHp;
      SetAlive(true);
    }
  }

  void SetAlive(bool alive)
  {
    respawnTimer = respawnDelay;
    body.enabled = alive;
    if (sprite != null) sprite.enabled = alive;
  }
}
