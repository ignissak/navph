using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One Broom sweep: the broom swings across `arc` degrees around the owner over `duration`
// and leaves a dust trail behind it. Enemies and enemy shots are hit when the broom
// passes over them, each enemy at most once per sweep. The trail fades out after the swing.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class BroomSweep : MonoBehaviour
{
    const float StepDegrees = 5f;
    const int MaxColumns = (int)(360f / StepDegrees) + 2;

    [Tooltip("The broom sprite: bristles at the bottom, leaning to the left as if dragged.")]
    [SerializeField] SpriteRenderer broom;
    [Tooltip("Distance from the bristle tips to the broom sprite's centre, units.")]
    [SerializeField] float broomInset = 0.5f;
    [Tooltip("Pulls swept enemies towards the owner instead of pushing them away (Vacuum). The hit's " +
        "knockback is the pull at the end of the reach; nearer enemies are pulled less, so none is pulled past the owner.")]
    [SerializeField] bool pull;

    [Header("Trail")]
    [SerializeField] Texture2D trailTexture;
    [Tooltip("Radial thickness of the trail at the end of the reach, units.")]
    [SerializeField] float trailWidth = 0.75f;
    [SerializeField] float pixelsPerUnit = 32f;
    [Tooltip("Alpha of the oldest end of the trail relative to the end at the broom.")]
    [Range(0f, 1f)] [SerializeField] float tailAlpha = 0.25f;
    [SerializeField] Color trailColor = Color.white;
    [Tooltip("Seconds the trail takes to fade after the swing.")]
    [SerializeField] float fadeTime = 0.15f;

    readonly HashSet<Collider2D> hitThisSweep = new HashSet<Collider2D>();
    readonly List<Target> overlaps = new List<Target>();
    readonly List<Vector3> vertices = new List<Vector3>(MaxColumns * 2);
    readonly List<Vector2> uvs = new List<Vector2>(MaxColumns * 2);
    readonly List<Color> colors = new List<Color>(MaxColumns * 2);
    readonly List<int> triangles = new List<int>(MaxColumns * 6);

    IObjectPool<BroomSweep> pool;
    Mesh mesh;
    Color broomColor;

    Transform owner;
    DamageInfo hit;
    LayerMask enemyMask;
    bool reflect;
    float startAngle;
    float arc;
    float reach;
    float duration;
    bool clockwise;

    bool playing;
    bool swingDone;
    float elapsed;

    void Awake()
    {
        mesh = new Mesh { name = "Broom Trail" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        var trail = GetComponent<MeshRenderer>();
        if (broom != null)
        {
            broomColor = broom.color;
            trail.sortingLayerID = broom.sortingLayerID;
            trail.sortingOrder = broom.sortingOrder - 1;
        }
        if (trailTexture != null)
        {
            var block = new MaterialPropertyBlock();
            block.SetTexture("_MainTex", trailTexture);
            trail.SetPropertyBlock(block);
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    public void Play(IObjectPool<BroomSweep> pool, Transform owner, Vector2 direction, float arc,
        float reach, float duration, bool clockwise, in DamageInfo hit, LayerMask enemyMask, bool reflect)
    {
        this.pool = pool;
        this.owner = owner;
        this.hit = hit;
        this.enemyMask = enemyMask;
        this.reflect = reflect;
        this.arc = Mathf.Clamp(arc, 0f, 360f);
        this.reach = Mathf.Max(reach, 0f);
        // Floored: an unauthored 0 makes an instant swing rather than a division by zero.
        this.duration = Mathf.Max(duration, 0.01f);
        this.clockwise = clockwise;
        float centre = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        startAngle = centre + (clockwise ? this.arc : -this.arc) * 0.5f;

        hitThisSweep.Clear();
        elapsed = 0f;
        swingDone = false;
        playing = true;
        FollowOwner();
        Draw(0f, 1f);
    }

    // Normalized swing angle at normalized time t: a fast start that slows at the end.
    public static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv;
    }

    // True when a circle of `radius` at `offset` from the sweep centre overlaps the part of
    // the arc swept so far: `swept` degrees from `startDir`, clockwise or counter-clockwise.
    public static bool InSwept(Vector2 offset, float radius, float reach, Vector2 startDir,
        float swept, bool clockwise)
    {
        float dist = offset.magnitude;
        if (dist > reach + radius) return false;
        if (dist <= Mathf.Epsilon) return true;

        float angle = Vector2.SignedAngle(startDir, offset);
        if (clockwise) angle = -angle;
        // The target's half-width seen from the centre, so its edge counts, not just its middle.
        float pad = Mathf.Asin(Mathf.Clamp01(radius / dist)) * Mathf.Rad2Deg;
        if (angle < -pad) angle += 360f;
        return angle <= swept + pad;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        FollowOwner();
        float t = Mathf.Clamp01(elapsed / duration);
        float swept = arc * EaseOut(t);

        if (!swingDone)
        {
            HitSwept(swept);
            swingDone = t >= 1f;
        }

        float fade = elapsed <= duration ? 1f : 1f - (elapsed - duration) / Mathf.Max(fadeTime, 0.01f);
        Draw(swept, Mathf.Clamp01(fade));
        if (fade <= 0f) Finish();
    }

    void HitSwept(float swept)
    {
        Vector2 center = transform.position;
        Vector2 startDir = AngleToDir(startAngle);

        // Not limited to the screen: the broom hits whatever it reaches.
        TargetingService.Query(center, reach, enemyMask, overlaps, onScreenOnly: false);
        for (int i = 0; i < overlaps.Count; i++)
        {
            Collider2D target = overlaps[i].collider;
            if (hitThisSweep.Contains(target)) continue;
            Vector2 offset = (Vector2)target.transform.position - center;
            if (!InSwept(offset, target.bounds.extents.x, reach, startDir, swept, clockwise)) continue;
            hitThisSweep.Add(target);
            DamageResolver.Apply(target, pull ? Pulled(offset) : hit, center);
        }

        // Backwards: a shot leaves the list when it is shattered or reflected.
        IReadOnlyList<IHostileProjectile> shots = HostileProjectiles.Active;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            IHostileProjectile shot = shots[i];
            Vector2 offset = shot.Position - center;
            if (!InSwept(offset, shot.Radius, reach, startDir, swept, clockwise)) continue;
            if (reflect) shot.Reflect(offset.sqrMagnitude > 0f ? offset.normalized : startDir, hit, enemyMask);
            else shot.Shatter();
        }
    }

    DamageInfo Pulled(Vector2 offset)
    {
        float share = reach > 0f ? Mathf.Clamp01(offset.magnitude / reach) : 0f;
        return new DamageInfo(hit.Amount, hit.Kind, hit.IsCombo, -hit.Knockback * share, hit.Source);
    }

    void Draw(float swept, float alpha)
    {
        float angle = startAngle + (clockwise ? -swept : swept);
        if (broom != null)
        {
            Transform b = broom.transform;
            b.localPosition = AngleToDir(angle) * (reach - broomInset);
            // Bristles (the sprite's bottom) point away from the player. The sprite's lean
            // trails a counter-clockwise swing; mirrored, it trails a clockwise one.
            b.localRotation = Quaternion.Euler(0f, 0f, angle + 90f);
            broom.flipX = clockwise;
            Color color = broomColor;
            color.a *= alpha;
            broom.color = color;
        }
        BuildTrail(swept, alpha);
    }

    void BuildTrail(float swept, float alpha)
    {
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        triangles.Clear();

        if (swept > 0f && alpha > 0f)
        {
            float outer = reach;
            float inner = Mathf.Max(reach - trailWidth, 0f);
            int columns = Mathf.Min(Mathf.CeilToInt(swept / StepDegrees) + 1, MaxColumns);
            float texWidth = trailTexture != null ? trailTexture.width : pixelsPerUnit;
            float sign = clockwise ? -1f : 1f;

            for (int i = 0; i < columns; i++)
            {
                float s = (float)i / (columns - 1);
                float along = swept * s;
                Vector2 dir = AngleToDir(startAngle + sign * along);
                // Texture fixed to the floor: one texel per sprite pixel along the outer edge.
                float u = along * Mathf.Deg2Rad * outer * pixelsPerUnit / texWidth;
                Color color = trailColor;
                color.a *= alpha * Mathf.Lerp(tailAlpha, 1f, s);

                vertices.Add(dir * inner);
                vertices.Add(dir * outer);
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                colors.Add(color);
                colors.Add(color);

                if (i == 0) continue;
                int v = i * 2;
                triangles.Add(v - 2); triangles.Add(v - 1); triangles.Add(v + 1);
                triangles.Add(v - 2); triangles.Add(v + 1); triangles.Add(v);
            }
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        // Clockwise sweeps wind the strip the other way; sprite shaders don't cull, so both draw.
        mesh.SetTriangles(triangles, 0);
    }

    static Vector2 AngleToDir(float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
    }

    // With the owner gone the sweep finishes where it is.
    void FollowOwner()
    {
        if (owner == null) return;
        Vector3 p = owner.position;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        owner = null;
        hitThisSweep.Clear();
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
