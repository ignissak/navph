using System;
using UnityEngine;
using UnityEngine.Pool;

// A Stake Bomb stake stuck in an enemy: rides along with it until StakeBombWeapon detonates it, and stays where the enemy was if it dies or leaves first. Visual only; placeholder until the stake has a sprite.
[RequireComponent(typeof(LineRenderer))]
public class StuckStake : MonoBehaviour
{
    [Tooltip("Length of the part sticking out of the enemy, units.")]
    [SerializeField] float length = 0.5f;
    [SerializeField] Color color = new Color(0.78f, 0.55f, 0.32f, 1f);
    [SerializeField] Color comboColor = new Color(1f, 0.85f, 0.3f, 1f);

    readonly Vector3[] positions = new Vector3[2];

    IObjectPool<StuckStake> pool;
    LineRenderer line;
    Action onTargetDied;
    Collider2D target;
    IKillable killable;
    Vector2 offset;
    Vector2 dir;
    Vector2 position;

    // Where the stake is now: on its enemy, or where the enemy was when it died or left.
    public Vector2 Position => position;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        onTargetDied = OnTargetDied;
    }

    // `at` is where the stake went in; `dir` is the stab's direction.
    public void Stick(IObjectPool<StuckStake> pool, Collider2D target, Vector2 at, Vector2 dir, bool combo)
    {
        this.pool = pool;
        this.dir = dir;
        position = at;
        Color c = combo ? comboColor : color;
        line.startColor = c;
        line.endColor = c;

        // The stab may already have killed it: then the stake stays where it went in.
        if (target != null && target.isActiveAndEnabled)
        {
            target.TryGetComponent(out IKillable hit);
            if (hit == null || !hit.IsDead)
            {
                this.target = target;
                offset = at - (Vector2)target.transform.position;
                // A pooled enemy can be respawned elsewhere before the next frame, so its death is not polled.
                killable = hit;
                if (killable != null) killable.Killed += onTargetDied;
            }
        }
        Draw();
    }

    // After the enemies moved this frame.
    void LateUpdate()
    {
        if (target != null)
        {
            if (target.isActiveAndEnabled) Follow();
            else Detach();
        }
        Draw();
    }

    void Follow() => position = (Vector2)target.transform.position + offset;

    void OnTargetDied()
    {
        Follow();
        Detach();
    }

    void Detach()
    {
        if (killable != null) killable.Killed -= onTargetDied;
        killable = null;
        target = null;
    }

    // The stake's tip sits at `position`, its back end sticks out toward where it came from.
    void Draw()
    {
        Vector2 back = position - dir * length;
        positions[0] = new Vector3(back.x, back.y, 0f);
        positions[1] = new Vector3(position.x, position.y, 0f);
        line.SetPositions(positions);
    }

    public void Release()
    {
        Detach();
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
