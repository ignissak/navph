using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One Guitar lightning bolt: a jagged line through the chain's points that flickers
// and fades out over `lifetime`. Visual only; GuitarWeapon deals the damage. A combo
// bolt is wider and takes the combo color. An optional core line follows the same path
// on top, and `tailTint` shades the line towards the end of the chain. With
// `embersPerLink` set, embers drift off the chain and the bolt returns to its pool
// only once they burn out.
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
    [Tooltip("Multiplies the color at the end of the chain. White = one color all along.")]
    [SerializeField] Color tailTint = Color.white;
    [Tooltip("Optional inner line drawn on the same path. Empty = a single line.")]
    [SerializeField] LineRenderer core;
    [SerializeField] Color coreColor = Color.white;
    [Tooltip("Embers left along each link of the chain. 0 = none.")]
    [SerializeField] int embersPerLink;
    [Tooltip("Each ember takes a random color between these two.")]
    [SerializeField] Color emberColor = new Color(1f, 0.85f, 0.3f, 1f);
    [SerializeField] Color emberColorAlt = new Color(1f, 0.4f, 0.1f, 1f);
    [Tooltip("Ember size, units.")]
    [SerializeField] float emberSize = 0.06f;
    [Tooltip("Seconds an ember lives, min and max.")]
    [SerializeField] Vector2 emberLifetime = new Vector2(0.35f, 0.6f);
    [Tooltip("Max ember drift speed, units per second. Embers also rise slowly.")]
    [SerializeField] float emberSpeed = 0.6f;

    readonly List<Vector3> points = new List<Vector3>();
    Vector3[] positions = new Vector3[32];

    IObjectPool<GuitarBolt> pool;
    LineRenderer line;
    ParticleSystem embers;
    float baseWidth;
    float coreBaseWidth;
    Color tint;
    float elapsed;
    float flickerLeft;
    bool playing;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        baseWidth = line.widthMultiplier;
        if (core != null)
        {
            core.useWorldSpace = true;
            coreBaseWidth = core.widthMultiplier;
        }
        if (embersPerLink > 0) embers = CreateEmbers();
    }

    // Built here rather than authored in the prefab: a few plain square sparks drawn
    // with the bolt's own material, emitted by hand in EmitEmbers.
    ParticleSystem CreateEmbers()
    {
        var go = new GameObject("Embers");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f; // a slow rise
        main.maxParticles = 64;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = fade;
        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = line.sharedMaterial;
        renderer.sortingLayerID = line.sortingLayerID;
        renderer.sortingOrder = line.sortingOrder + 2;
        return ps;
    }

    // `chain` is copied: the weapon reuses its list for the next shot.
    public void Play(IObjectPool<GuitarBolt> pool, List<Vector3> chain, bool combo)
    {
        this.pool = pool;
        points.Clear();
        points.AddRange(chain);
        tint = combo ? comboColor : color;
        line.widthMultiplier = combo ? baseWidth * comboWidth : baseWidth;
        if (core != null) core.widthMultiplier = combo ? coreBaseWidth * comboWidth : coreBaseWidth;

        elapsed = 0f;
        flickerLeft = 0f;
        playing = points.Count >= 2;
        if (!playing)
        {
            Finish();
            return;
        }
        Draw(0f);
        if (embers != null) EmitEmbers();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        if (elapsed < lifetime)
        {
            flickerLeft -= dt;
            Draw(elapsed / lifetime);
            return;
        }
        // The line is gone; the bolt stays out of the pool until its embers burn out.
        ClearLines();
        if (embers == null || !embers.IsAlive(true)) Finish();
    }

    void EmitEmbers()
    {
        embers.Play();
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i + 1 < points.Count; i++)
        {
            for (int e = 0; e < embersPerLink; e++)
            {
                p.position = Vector3.Lerp(points[i], points[i + 1], Random.value);
                p.velocity = Random.insideUnitCircle * emberSpeed;
                p.startLifetime = Random.Range(emberLifetime.x, emberLifetime.y);
                p.startSize = emberSize * Random.Range(0.7f, 1.3f);
                p.startColor = Color.Lerp(emberColor, emberColorAlt, Random.value);
                embers.Emit(p, 1);
            }
        }
    }

    void Draw(float t)
    {
        if (flickerLeft <= 0f)
        {
            flickerLeft = flickerStep;
            BuildZigzag();
        }

        float fade = 1f - t * t;
        Color c = tint;
        c.a *= fade;
        line.startColor = c;
        line.endColor = c * tailTint;
        if (core == null) return;
        Color k = coreColor;
        k.a *= fade;
        core.startColor = k;
        core.endColor = k * tailTint;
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
        if (core == null) return;
        core.positionCount = count;
        core.SetPositions(positions);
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
        ClearLines();
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }

    void ClearLines()
    {
        line.positionCount = 0;
        if (core != null) core.positionCount = 0;
    }
}
