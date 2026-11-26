using UnityEngine;
using UnityEngine.Pool;

// Poison puddle left by Upratovačka's bleach (GDD §3.5). Hurts the player every `tickInterval`
// while they stand in it, as a PlayerHit through DamageResolver, and dries up after `lifetime`.
// Puddles don't stack: standing in two hurts like standing in one. Pooled per scene.
public class PoisonPuddle : MonoBehaviour
{
  [Tooltip("Units. The player is in it when their centre is inside.")]
  [SerializeField] float radius = 1.2f;
  [SerializeField] float lifetime = 5f;
  [SerializeField] float tickInterval = 0.5f;
  [Tooltip("Seconds it fades out at the end of its lifetime.")]
  [SerializeField] float fadeTime = 0.6f;
  [Tooltip("Puddles created up front.")]
  [SerializeField] int prewarmCount = 4;

  static ObjectPool<PoisonPuddle> pool;
  static Transform holder;
  // Shared by every puddle, so overlapping puddles tick once.
  static float nextTickAt;

  // Domain reload is off: drop the previous Play session's pool.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    pool = null;
    holder = null;
    nextTickAt = 0f;
  }

  SpriteRenderer sprite;
  Color baseColor;
  Transform player;
  Collider2D playerBody;
  float damage;
  float age;

  public float Radius => radius;

  // The pool lives under a scene object, so a scene reload drops it with its puddles.
  static ObjectPool<PoisonPuddle> PoolFor(PoisonPuddle prefab)
  {
    if (holder != null && pool != null) return pool;
    holder = new GameObject("Poison Puddles").transform;
    pool = new ObjectPool<PoisonPuddle>(
      () =>
      {
        PoisonPuddle p = Instantiate(prefab, holder);
        p.gameObject.SetActive(false);
        return p;
      },
      p => p.gameObject.SetActive(true),
      p => p.gameObject.SetActive(false),
      p => { if (p != null) Destroy(p.gameObject); },
      collectionCheck: false,
      defaultCapacity: 4);
    return pool;
  }

  public static void Prewarm(PoisonPuddle prefab)
  {
    if (prefab == null || (holder != null && pool != null)) return;
    ObjectPool<PoisonPuddle> p = PoolFor(prefab);
    var warm = new PoisonPuddle[Mathf.Max(0, prefab.prewarmCount)];
    for (int i = 0; i < warm.Length; i++) warm[i] = p.Get();
    for (int i = 0; i < warm.Length; i++) p.Release(warm[i]);
  }

  public static void Spawn(PoisonPuddle prefab, Vector2 at, float damage)
  {
    if (prefab == null) return;
    PoolFor(prefab).Get().Play(at, damage);
  }

  void Awake()
  {
    sprite = GetComponent<SpriteRenderer>();
    if (sprite != null) baseColor = sprite.color;
  }

  void Play(Vector2 at, float damage)
  {
    this.damage = damage;
    age = 0f;
    transform.position = new Vector3(at.x, at.y, transform.position.z);
    if (sprite != null) sprite.color = baseColor;
    player = PlayerLocator.Find();
    playerBody = player != null ? player.GetComponent<Collider2D>() : null;
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused

    age += dt;
    if (age >= lifetime)
    {
      pool.Release(this);
      return;
    }
    if (sprite != null && age > lifetime - fadeTime)
    {
      Color c = baseColor;
      c.a *= Mathf.Clamp01((lifetime - age) / fadeTime);
      sprite.color = c;
    }

    if (playerBody == null || damage <= 0f || Time.time < nextTickAt) return;
    if (((Vector2)player.position - (Vector2)transform.position).sqrMagnitude > radius * radius) return;
    nextTickAt = Time.time + tickInterval;
    DamageResolver.Apply(playerBody, new DamageInfo(damage, DamageKind.PlayerHit, false, 0f, gameObject), transform.position);
  }
}
