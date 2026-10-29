using UnityEngine;

// Testing aid until enemies exist: takes hits, flashes, and respawns.
[RequireComponent(typeof(Collider2D))]
public class TrainingDummy : MonoBehaviour, IDamageable, IKnockbackable
{
  [SerializeField] float maxHp = 30f;
  [SerializeField] float respawnDelay = 1.5f;
  [SerializeField] Color hitColor = Color.white;

  SpriteRenderer sprite;
  Collider2D body;
  Color baseColor;
  float hp;
  float flashTimer;
  float respawnTimer;

  public int HitCount { get; private set; }
  public float DamageTaken { get; private set; }

  void Awake()
  {
    sprite = GetComponent<SpriteRenderer>();
    body = GetComponent<Collider2D>();
    if (sprite != null) baseColor = sprite.color;
    hp = maxHp;
  }

  public void TakeDamage(float amount)
  {
    if (hp <= 0f) return;
    HitCount++;
    DamageTaken += amount;
    hp -= amount;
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
      if (sprite != null) sprite.color = flashTimer > 0f ? hitColor : baseColor;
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

    public void TakeDamage(DamageInfo info)
    {
        throw new System.NotImplementedException();
    }
}
