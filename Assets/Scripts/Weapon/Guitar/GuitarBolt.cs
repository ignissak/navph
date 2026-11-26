using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One Guitar lightning bolt: a jagged line through the chain's points that flickers
// and fades out over `lifetime`. Visual only; GuitarWeapon deals the damage. A combo
// bolt is wider and takes the combo color.
[RequireComponent(typeof(LineRenderer))]
public class GuitarBolt : MonoBehaviour
{
    [Tooltip("Seconds the bolt stays visible.")]
    [SerializeField] float lifetime = 0.18f;
    [Tooltip("Length of one zigzag step, units.")]
    [SerializeField] float stepLength = 0.25f;
    [Tooltip("Max sideways offset of a zigzag point, units.")]
    [SerializeField] float jitter = 0.22f;
    [Tooltip("Seconds between re-rolls of the zigzag.")]
    [SerializeField] float flickerStep = 0.04f;
    [SerializeField] Color color = new Color(0.55f, 0.95f, 1f, 1f);
    [SerializeField] Color comboColor = new Color(1f, 0.95f, 0.55f, 1f);
    [Tooltip("Line width multiplier for a combo bolt.")]
    [SerializeField] float comboWidth = 1.8f;

    readonly List<Vector3> points = new List<Vector3>();
    Vector3[] positions = new Vector3[32];

    IObjectPool<GuitarBolt> pool;
    LineRenderer line;
    float baseWidth;
    Color tint;
    float elapsed;
    float flickerLeft;
    bool playing;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        baseWidth = line.widthMultiplier;
    }

    // `chain` is copied: the weapon reuses its list for the next shot.
    public void Play(IObjectPool<GuitarBolt> pool, List<Vector3> chain, bool combo)
    {
        this.pool = pool;
        points.Clear();
        points.AddRange(chain);
        tint = combo ? comboColor : color;
        line.widthMultiplier = combo ? baseWidth * comboWidth : baseWidth;

        elapsed = 0f;
        flickerLeft = 0f;
        playing = points.Count >= 2;
        if (!playing)
        {
            Finish();
            return;
        }
        Draw(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        flickerLeft -= dt;
        if (elapsed >= lifetime) Finish();
        else Draw(elapsed / lifetime);
    }

    void Draw(float t)
    {
        if (flickerLeft <= 0f)
        {
            flickerLeft = flickerStep;
            BuildZigzag();
        }

        Color c = tint;
        c.a *= 1f - t * t;
        line.startColor = c;
        line.endColor = c;
    }

    // Splits every link into steps and pushes the inner points sideways at random.
    // The chain's own points stay put, so the bolt always touches each enemy.
    void BuildZigzag()
    {
        float step = Mathf.Max(stepLength, 0.05f);
        int count = 0;
        for (int i = 0; i + 1 < points.Count; i++)
        {
            Vector3 a = points[i];
            Vector3 b = points[i + 1];
            Vector3 along = b - a;
            int steps = Mathf.Max(1, Mathf.CeilToInt(along.magnitude / step));
            Vector3 side = new Vector3(-along.y, along.x, 0f).normalized;

            for (int s = 0; s < steps; s++)
            {
                Vector3 p = a + along * ((float)s / steps);
                if (s > 0) p += side * Random.Range(-jitter, jitter);
                Add(p, ref count);
            }
        }
        Add(points[points.Count - 1], ref count);

        line.positionCount = count;
        line.SetPositions(positions);
    }

    void Add(Vector3 p, ref int count)
    {
        if (count == positions.Length) System.Array.Resize(ref positions, positions.Length * 2);
        positions[count++] = p;
    }

    void Finish()
    {
        playing = false;
        points.Clear();
        line.positionCount = 0;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
