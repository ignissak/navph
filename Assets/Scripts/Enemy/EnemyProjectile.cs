using UnityEngine;
using UnityEngine.Pool;

// Straight-flying shot from a ranged enemy. Pooled by EnemyManager.
public class EnemyProjectile : MonoBehaviour
{
  const float PlayerRadius = 0.35f;

  [SerializeField] float hitRadius = 0.15f;
  [SerializeField] float lifetime = 4f;

  IObjectPool<EnemyProjectile> pool;
  PlayerStats target;
  Transform targetTransform;
  Collider2D targetBody;
  Vector2 velocity;
  float damage;
  float age;

  public void Launch(IObjectPool<EnemyProjectile> pool, Vector2 origin, Vector2 direction, float speed,
    float damage, PlayerStats target, Transform targetTransform)
  {
    this.pool = pool;
    this.target = target;
    this.targetTransform = targetTransform;
    targetBody = target != null ? target.GetComponent<Collider2D>() : null;
    this.damage = damage;
    velocity = direction.normalized * speed;
    age = 0f;
    transform.position = new Vector3(origin.x, origin.y, transform.position.z);
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused

    age += dt;
    Vector2 pos = (Vector2)transform.position + velocity * dt;
    transform.position = new Vector3(pos.x, pos.y, transform.position.z);

    if (targetBody != null && targetTransform != null && !target.IsDead)
    {
      float reach = hitRadius + PlayerRadius;
      if (((Vector2)targetTransform.position - pos).sqrMagnitude <= reach * reach)
      {
        DamageResolver.Apply(targetBody, damage, pos, 0f);
        Release();
        return;
      }
    }

    if (age >= lifetime) Release();
  }

  void Release()
  {
    if (pool != null) pool.Release(this);
    else Destroy(gameObject);
  }
}
