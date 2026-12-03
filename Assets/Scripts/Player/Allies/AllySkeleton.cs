using System.Collections.Generic;
using UnityEngine;

// One allied skeleton from Kostlivčí poklad (GDD §8). It walks to its spot next to the
// player, throws a bone at the nearest enemy in range every throw interval, and lures
// non-boss enemies that come within `lure` (Enemy asks Nearest). It does not heal and has
// no armor; it falls apart at 0 HP or when its lifetime runs out.
[RequireComponent(typeof(Collider2D))]
public class AllySkeleton : MonoBehaviour, IDamageable
{
  const float FlashTime = 0.08f;

  static readonly List<AllySkeleton> active = new List<AllySkeleton>();

  // Domain reload is off: drop the previous Play session's skeletons.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics() => active.Clear();

  // Nearest skeleton whose lure reaches `from`, or null.
  public static AllySkeleton Nearest(Vector2 from)
  {
    AllySkeleton best = null;
    float bestSqr = float.MaxValue;
    for (int i = 0; i < active.Count; i++)
    {
      AllySkeleton s = active[i];
      float sqr = ((Vector2)s.transform.position - from).sqrMagnitude;
      if (sqr <= s.lure * s.lure && sqr < bestSqr)
      {
        best = s;
        bestSqr = sqr;
      }
    }
    return best;
  }

  [Tooltip("Half the body's width, units. Enemies in contact range of it can hit it.")]
  [SerializeField] float bodyRadius = 0.3f;
  [Tooltip("Where a bone leaves the skeleton, relative to it.")]
  [SerializeField] Vector2 throwOrigin = new Vector2(0f, 0.3f);
  [Tooltip("Seconds before the first bone after it appears.")]
  [SerializeField] float firstThrowDelay = 0.5f;

  readonly List<Target> candidates = new List<Target>();

  SkeletonSquad squad;
  SpriteRenderer sprite;
  SpriteFlash flash;
  Collider2D body;
  float lifeLeft;
  float throwTimer;
  float flashTimer;
  float speed;
  float lure;

  public int Slot { get; private set; }
  public float Hp { get; private set; }
  public float MaxHp { get; private set; }
  public float Radius => bodyRadius;
  public Collider2D Body => body;
  public Vector2 Position => transform.position;

  void Awake()
  {
    sprite = GetComponent<SpriteRenderer>();
    flash = new SpriteFlash(sprite);
    body = GetComponent<Collider2D>();
  }

  void OnDisable() => active.Remove(this);

  public void Play(SkeletonSquad squad, int slot, Vector2 position, float hp, float lifetime, float speed, float lure)
  {
    this.squad = squad;
    Slot = slot;
    MaxHp = Mathf.Max(1f, hp);
    Hp = MaxHp;
    lifeLeft = lifetime;
    this.speed = speed;
    this.lure = lure;
    throwTimer = firstThrowDelay;
    flashTimer = 0f;
    flash.Set(false);
    transform.position = new Vector3(position.x, position.y, transform.position.z);
    active.Add(this);
  }

  public void TakeDamage(DamageInfo info)
  {
    if (squad == null || info.Amount <= 0f) return;
    Hp -= info.Amount;
    flashTimer = FlashTime;
    flash.Set(true);
    if (Hp <= 0f) FallApart();
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (squad == null || dt <= 0f) return; // paused

    lifeLeft -= dt;
    if (lifeLeft <= 0f)
    {
      FallApart();
      return;
    }
    Follow(dt);
    Throw(dt);

    if (flashTimer > 0f)
    {
      flashTimer -= dt;
      if (flashTimer <= 0f) flash.Set(false);
    }
  }

  void Follow(float dt)
  {
    Vector2 pos = transform.position;
    Vector2 spot = (Vector2)squad.transform.position + squad.SlotOffset(Slot);
    Vector2 next = Vector2.MoveTowards(pos, spot, speed * dt);
    float moveX = next.x - pos.x;
    if (sprite != null && Mathf.Abs(moveX) > 0.0001f) sprite.flipX = moveX < 0f;
    transform.position = new Vector3(next.x, next.y, transform.position.z);
  }

  // Waits at zero while no enemy is in range, so it throws as soon as one comes close.
  void Throw(float dt)
  {
    throwTimer = Mathf.Max(0f, throwTimer - dt);
    if (throwTimer > 0f) return;
    Vector2 from = (Vector2)transform.position + throwOrigin;
    TargetingService.Query(transform.position, squad.ThrowRange, squad.EnemyMask, candidates, onScreenOnly: false);
    if (!TargetingService.Nearest(candidates, out Target target)) return;
    squad.ThrowBone(this, from, target.collider.bounds.center);
    throwTimer = squad.ThrowInterval;
  }

  internal void FallApart()
  {
    active.Remove(this);
    SkeletonSquad owner = squad;
    squad = null;
    flash.Set(false);
    owner.Release(this);
  }
}
