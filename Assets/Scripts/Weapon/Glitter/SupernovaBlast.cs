using UnityEngine;
using UnityEngine.Pool;

// One Supernova explosion: a ring that flashes out to the blast radius and fades, plus a burst
// of glitter specks. Visual only; SupernovaWeapon deals the damage. Placeholder look until there
// is art (#112).
[RequireComponent(typeof(LineRenderer))]
public class SupernovaBlast : MonoBehaviour
{
    [Tooltip("Seconds the ring takes to reach the blast radius and fade.")]
    [SerializeField] float lifetime = 0.35f;
    [Tooltip("Ring size at the start, as a share of the blast radius.")]
    [Range(0f, 1f)] [SerializeField] float startScale = 0.3f;
    [SerializeField] int ringSegments = 40;
    [SerializeField] Color color = new Color(1f, 0.8f, 1f, 0.9f);
    [SerializeField] Color comboColor = new Color(1f, 0.95f, 0.55f, 1f);
    [Tooltip("Specks thrown out by the blast. Optional.")]
    [SerializeField] ParticleSystem burst;
    [Tooltip("Burst specks per unit of radius.")]
    [SerializeField] float burstPerUnit = 60f;

    IObjectPool<SupernovaBlast> pool;
    LineRenderer ring;
    Vector3[] points;
    Color tint;
    float radius;
    float elapsed;
    bool playing;

    void Awake()
    {
        ring = GetComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        points = new Vector3[Mathf.Max(8, ringSegments)];
    }

    public void Play(IObjectPool<SupernovaBlast> pool, Vector2 at, float radius, bool combo)
    {
        this.pool = pool;
        this.radius = Mathf.Max(radius, 0f);
        transform.position = new Vector3(at.x, at.y, transform.position.z);
        tint = combo ? comboColor : color;
        elapsed = 0f;
        playing = true;

        if (burst != null)
        {
            ParticleSystem.MainModule main = burst.main;
            main.startColor = tint;
            float drag = burst.limitVelocityOverLifetime.drag.constant;
            // As in GlitterCloud: with drag d a speck launched at v travels about v / d.
            float reach = this.radius * Mathf.Max(drag, 0.01f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(reach * 0.5f, reach * 1.1f);
            burst.Clear(true);
            burst.Play(true);
            burst.Emit(Mathf.Max(1, Mathf.RoundToInt(burstPerUnit * this.radius)));
        }
        Draw(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        float t = elapsed / Mathf.Max(lifetime, 0.01f);
        if (t < 1f)
        {
            Draw(t);
            return;
        }

        ring.positionCount = 0;
        if (burst == null || !burst.IsAlive(true)) Finish();
    }

    // Fast out, then holds at the radius while it fades.
    void Draw(float t)
    {
        float grow = 1f - (1f - t) * (1f - t);
        float r = radius * Mathf.Lerp(startScale, 1f, grow);
        Color c = tint;
        c.a *= 1f - t;
        ring.startColor = c;
        ring.endColor = c;

        for (int i = 0; i < points.Length; i++)
        {
            float a = i * Mathf.PI * 2f / points.Length;
            points[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
        }
        ring.positionCount = points.Length;
        ring.SetPositions(points);
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        ring.positionCount = 0;
        if (burst != null) burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
