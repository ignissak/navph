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

  [Header("Look")]
  [Tooltip("Bubbles popping inside the puddle while it lasts. Optional.")]
  [SerializeField] ParticleSystem bubbles;
  [Tooltip("Bubbles per second per square unit of puddle.")]
  [SerializeField] float bubbleDensity = 4f;
  [Tooltip("Fumes rising from the puddle while it lasts. Optional.")]
  [SerializeField] ParticleSystem fumes;
  [Tooltip("Fume puffs per second per square unit of puddle.")]
  [SerializeField] float fumeDensity = 1.5f;
  [Tooltip("Drops thrown out when the bleach lands. Optional.")]
  [SerializeField] ParticleSystem splash;
  [SerializeField] int splashCount = 24;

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
  bool drying;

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
    FillArea(bubbles, radius * 0.85f, bubbleDensity);
    FillArea(fumes, radius * 0.7f, fumeDensity);
    if (splash != null)
    {
      // With drag d a drop launched at v travels about v / d, so the drops land inside the puddle.
      float reach = radius * Mathf.Max(splash.limitVelocityOverLifetime.drag.constant, 0.01f);
      ParticleSystem.MainModule main = splash.main;
      main.startSpeed = new ParticleSystem.MinMaxCurve(reach * 0.3f, reach * 0.9f);
    }
  }

  // Emits over a circle of `area` radius at a fixed density, so a bigger puddle is not sparser.
  static void FillArea(ParticleSystem ps, float area, float density)
  {
    if (ps == null) return;
    ParticleSystem.ShapeModule shape = ps.shape;
    shape.radius = area;
    ParticleSystem.EmissionModule emission = ps.emission;
    emission.rateOverTime = density * Mathf.PI * area * area;
  }

  void Play(Vector2 at, float damage)
  {
    this.damage = damage;
    age = 0f;
    drying = false;
    transform.position = new Vector3(at.x, at.y, transform.position.z);
    if (sprite != null) sprite.color = baseColor;
    player = PlayerLocator.Find();
    playerBody = player != null ? player.GetComponent<Collider2D>() : null;
    Restart(bubbles);
    Restart(fumes);
    if (splash != null)
    {
      Restart(splash);
      // Played with no emission of its own, so the emitted drops simulate.
      splash.Emit(splashCount);
    }
  }

  // Called after the move, so nothing is emitted at the puddle's last spot.
  static void Restart(ParticleSystem ps)
  {
    if (ps == null) return;
    ps.Clear(true);
    ps.Play(true);
  }

  static void StopEmitting(ParticleSystem ps)
  {
    if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
  }

  static bool IsAlive(ParticleSystem ps) => ps != null && ps.IsAlive(true);

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused

    age += dt;
    if (age > lifetime - fadeTime && !drying)
    {
      // Dries up: what is already out finishes, nothing new appears.
      drying = true;
      StopEmitting(bubbles);
      StopEmitting(fumes);
    }
    if (sprite != null && drying)
    {
      Color c = baseColor;
      c.a *= fadeTime > 0f ? Mathf.Clamp01((lifetime - age) / fadeTime) : 0f;
      sprite.color = c;
    }
    if (age >= lifetime)
    {
      // Harmless now; back to the pool once the last fumes have drifted off.
      if (!IsAlive(bubbles) && !IsAlive(fumes) && !IsAlive(splash)) pool.Release(this);
      return;
    }

    if (playerBody == null || damage <= 0f || Time.time < nextTickAt) return;
    if (((Vector2)player.position - (Vector2)transform.position).sqrMagnitude > radius * radius) return;
    nextTickAt = Time.time + tickInterval;
    DamageResolver.Apply(playerBody, new DamageInfo(damage, DamageKind.PlayerHit, false, 0f, gameObject), transform.position);
  }
}
