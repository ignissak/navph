using UnityEngine;
using UnityEngine.Pool;

// One glitter throw: a sparkly streak that flies from the player to a fixed landing point,
// swinging side to side on the way, and bursts into a GlitterCloud when it gets there.
// Visual only; the cloud deals the damage. After landing the streak's tail catches up and
// the shed sparkles die out before the throw returns to the pool.
[RequireComponent(typeof(LineRenderer))]
public class GlitterThrow : MonoBehaviour
{
    [Tooltip("Sideways swing of the path at its widest, units. 0 throws in a straight line.")]
    [SerializeField] float waveAmplitude = 0.3f;
    [Tooltip("Swing never exceeds this share of the throw distance, so short throws stay readable.")]
    [SerializeField] float maxWaveShare = 0.15f;
    [Tooltip("Half-swings over the whole throw.")]
    [SerializeField] float waveCount = 3f;
    [Tooltip("Length of the streak as a share of the throw.")]
    [Range(0.05f, 1f)] [SerializeField] float trailShare = 0.35f;
    [Tooltip("Points the streak is drawn with.")]
    [SerializeField] int trailPoints = 12;
    [Tooltip("Specks the throw sheds along its path. Optional.")]
    [SerializeField] ParticleSystem sparkles;
    [Tooltip("Streak colors for a combo throw. The normal colors are the line's own.")]
    [SerializeField] Gradient comboColors = new Gradient();

    IObjectPool<GlitterThrow> pool;
    LineRenderer line;
    Gradient baseColors;
    Vector3[] positions;

    GlitterDrop cloud;
    LayerMask enemyMask;
    Vector2 from;
    Vector2 to;
    Vector2 side;
    float flightTime;

    bool playing;
    bool landed;
    float elapsed;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        baseColors = line.colorGradient;
        positions = new Vector3[Mathf.Max(2, trailPoints)];
    }

    public void Launch(IObjectPool<GlitterThrow> pool, Vector2 from, Vector2 to, float speed,
        in GlitterDrop cloud, LayerMask enemyMask)
    {
        this.pool = pool;
        this.from = from;
        this.to = to;
        this.cloud = cloud;
        this.enemyMask = enemyMask;

        Vector2 along = to - from;
        float distance = along.magnitude;
        // Floored: an unauthored speed of 0 would never land, a zero distance would divide by 0.
        flightTime = Mathf.Max(distance / Mathf.Max(speed, 0.01f), 0.05f);
        float amplitude = Mathf.Min(waveAmplitude, distance * maxWaveShare);
        // Random side, so two clouds thrown the same way do not draw the same curve.
        Vector2 normal = distance > 0.0001f ? new Vector2(-along.y, along.x) / distance : Vector2.zero;
        side = normal * (Random.value < 0.5f ? -amplitude : amplitude);

        line.colorGradient = cloud.Combo ? comboColors : baseColors;
        elapsed = 0f;
        landed = false;
        playing = true;

        // Moved before the sparkles start, or they would shed along the jump from the last throw.
        transform.position = new Vector3(from.x, from.y, transform.position.z);
        if (sparkles != null)
        {
            sparkles.Clear(true);
            sparkles.Play(true);
        }
        Draw(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        float head = elapsed / flightTime;
        if (!landed && head >= 1f) Land();

        Draw(head);
        if (head - trailShare < 1f) return;

        // Streak gone; wait for the shed specks to die out.
        line.positionCount = 0;
        if (sparkles == null || !sparkles.IsAlive(true)) Finish();
    }

    void Land()
    {
        landed = true;
        if (sparkles != null) sparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (cloud.IsValid) cloud.Pool.Get().Play(cloud.Pool, to, cloud, enemyMask);
        cloud = default;
    }

    // `head` is the share of the flight done; past 1 only the tail still moves.
    void Draw(float head)
    {
        float front = Mathf.Clamp01(head);
        float back = Mathf.Clamp01(head - trailShare);
        Vector3 at = PathAt(front);
        if (!landed) transform.position = at; // the sparkles follow the head

        int count = positions.Length;
        for (int i = 0; i < count; i++)
            positions[i] = PathAt(Mathf.Lerp(back, front, (float)i / (count - 1)));
        line.positionCount = count;
        line.SetPositions(positions);
    }

    // Straight line plus a swing that is 0 at both ends, so it leaves the player and
    // lands exactly on its points.
    Vector3 PathAt(float t)
    {
        Vector2 p = Vector2.Lerp(from, to, t) + side * (Mathf.Sin(t * Mathf.PI * waveCount) * Mathf.Sin(t * Mathf.PI));
        return new Vector3(p.x, p.y, transform.position.z);
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        line.positionCount = 0;
        if (sparkles != null) sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
