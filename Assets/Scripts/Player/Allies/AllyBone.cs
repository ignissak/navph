using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Bone thrown by an allied skeleton (Kostlivčí poklad, GDD §8). Same arc and art as the
// enemy skeleton's bone (LobbedProjectile), but it hurts enemies, not the player, and it is
// not an enemy shot, so the Broom leaves it alone. It hits the first enemy at the landing
// spot, or lies there `groundTime` and hits the first enemy that walks over it.
public class AllyBone : MonoBehaviour
{
  const float MinFlightTime = 0.2f;

  [Tooltip("Peak height of the arc, units.")]
  [SerializeField] float arcHeight = 1f;
  [Tooltip("Seconds it lies on the floor after landing.")]
  [SerializeField] float groundTime = 1f;
  [SerializeField] float hitRadius = 0.3f;
  [Tooltip("Child sprite lifted by the arc. The shadow stays on the root.")]
  [SerializeField] SpriteRenderer visual;
  [Tooltip("Optional spin animation, stopped on landing.")]
  [SerializeField] Animator spin;
  [Tooltip("Optional sprite shown while it lies on the floor.")]
  [SerializeField] Sprite restingSprite;

  readonly List<Target> overlaps = new List<Target>();

  IObjectPool<AllyBone> pool;
  DamageInfo hit;
  LayerMask enemyMask;
  Vector2 start;
  Vector2 landing;
  float flightTime;
  float age;
  bool landed;
  Sprite flyingSprite;

  void Awake()
  {
    if (visual != null) flyingSprite = visual.sprite;
  }

  public void Launch(IObjectPool<AllyBone> pool, Vector2 from, Vector2 to, float speed, in DamageInfo hit, LayerMask enemyMask)
  {
    this.pool = pool;
    this.hit = hit;
    this.enemyMask = enemyMask;
    start = from;
    // Aimed at where the enemy is now.
    landing = to;
    flightTime = Mathf.Max(MinFlightTime, Vector2.Distance(from, to) / Mathf.Max(0.01f, speed));
    age = 0f;
    landed = false;
    transform.position = new Vector3(from.x, from.y, transform.position.z);
    Lift(0f);
    SetResting(false);
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused

    age += dt;
    if (!landed)
    {
      float t = Mathf.Clamp01(age / flightTime);
      Vector2 pos = Vector2.Lerp(start, landing, t);
      transform.position = new Vector3(pos.x, pos.y, transform.position.z);
      Lift(4f * arcHeight * t * (1f - t));
      if (t < 1f) return;
      landed = true;
      SetResting(true);
    }

    TargetingService.Query(transform.position, hitRadius, enemyMask, overlaps, onScreenOnly: false);
    if (TargetingService.Nearest(overlaps, out Target target))
    {
      DamageResolver.Apply(target.collider, hit, transform.position);
      Release();
      return;
    }
    if (age >= flightTime + groundTime) Release();
  }

  void Lift(float height)
  {
    if (visual != null) visual.transform.localPosition = new Vector3(0f, height, 0f);
  }

  void SetResting(bool resting)
  {
    if (spin != null) spin.enabled = !resting;
    if (visual != null && restingSprite != null) visual.sprite = resting ? restingSprite : flyingSprite;
  }

  void Release()
  {
    if (pool != null) pool.Release(this);
    else Destroy(gameObject);
  }
}
