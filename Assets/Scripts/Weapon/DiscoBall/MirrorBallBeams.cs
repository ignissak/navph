using System.Collections.Generic;
using UnityEngine;

// The Mirror Ball's beams: one strip per beam along its reflected path (MirrorBallWeapon.TracePath).
// Same look rules as the Disco Ball: palette steps, white flash on a combo, fade in and out,
// and the beam gets fainter towards its tip. The paths are traced in world space every frame,
// so the reflections stay on the screen edges while the player moves.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class MirrorBallBeams : MonoBehaviour
{
    [SerializeField] Texture2D beamTexture;
    [Tooltip("Beams start this far from the centre, just outside the player, units.")]
    [SerializeField] float innerRadius = 0.4f;
    [Range(0f, 1f)] [SerializeField] float baseAlpha = 0.6f;
    [Tooltip("Alpha at the tip relative to the base of the beam.")]
    [Range(0f, 1f)] [SerializeField] float tipAlpha = 0.25f;
    [SerializeField] Color[] palette = { Color.white, Color.cyan, Color.magenta };
    [Tooltip("Seconds a beam keeps one color.")]
    [SerializeField] float colorStep = 0.4f;
    [Tooltip("Seconds the beams flash white after a combo tick.")]
    [SerializeField] float flashTime = 0.3f;
    [Tooltip("Seconds the beams take to fade in or out.")]
    [SerializeField] float fadeTime = 0.15f;

    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Color> colors = new List<Color>();
    readonly List<int> triangles = new List<int>();
    readonly List<Vector2> path = new List<Vector2>();

    Mesh mesh;
    float colorClock;
    float flashLeft;
    float visibility;

    void Awake()
    {
        mesh = new Mesh { name = "Mirror Beams" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        if (beamTexture != null)
        {
            var block = new MaterialPropertyBlock();
            block.SetTexture("_MainTex", beamTexture);
            GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    public void Flash() => flashLeft = flashTime;

    public void Draw(float firstAngle, int count, float length, int bounces, Rect bounds, float width, bool lit, float dt)
    {
        float wasVisible = visibility;
        visibility = Mathf.MoveTowards(visibility, lit ? 1f : 0f, fadeTime > 0f ? dt / fadeTime : 1f);
        if (visibility <= 0f && wasVisible <= 0f) return;

        colorClock = colorStep > 0f ? Mathf.Repeat(colorClock + dt, colorStep * Mathf.Max(palette.Length, 1)) : 0f;
        flashLeft = Mathf.Max(flashLeft - dt, 0f);

        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        triangles.Clear();

        if (visibility > 0f && count > 0 && length > innerRadius)
        {
            Vector2 origin = transform.position;
            float gap = 360f / count;
            int shift = colorStep > 0f ? (int)(colorClock / colorStep) : 0;
            float flash = flashTime > 0f ? flashLeft / flashTime : 0f;
            float alpha = Mathf.Lerp(baseAlpha, 1f, flash) * visibility;
            float half = width * 0.5f;

            for (int i = 0; i < count; i++)
            {
                MirrorBallWeapon.TracePath(origin, firstAngle + i * gap, length, bounces, bounds, path);
                Color color = palette.Length > 0 ? palette[(i + shift) % palette.Length] : Color.white;
                color = Color.Lerp(color, Color.white, flash);

                float travelled = 0f;
                for (int k = 1; k < path.Count; k++)
                {
                    Vector2 a = path[k - 1], b = path[k];
                    float segment = Vector2.Distance(a, b);
                    float from = travelled, to = travelled + segment;
                    travelled = to;
                    // The first innerRadius units stay dark so the beam starts outside the player.
                    if (to <= innerRadius || segment <= 0f) continue;
                    if (from < innerRadius)
                    {
                        a = Vector2.Lerp(a, b, (innerRadius - from) / segment);
                        from = innerRadius;
                    }
                    AddStrip(a, b, half, color, from / length, to / length, alpha);
                }
            }
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
    }

    // One quad from a to b (world), `half` wide on each side; u and alpha run along the whole beam.
    void AddStrip(Vector2 a, Vector2 b, float half, Color color, float u0, float u1, float alpha)
    {
        Vector2 dir = (b - a).normalized;
        Vector2 side = new Vector2(-dir.y, dir.x) * half;
        Color c0 = color, c1 = color;
        c0.a = alpha * Mathf.Lerp(1f, tipAlpha, u0);
        c1.a = alpha * Mathf.Lerp(1f, tipAlpha, u1);

        int v = vertices.Count;
        // World to local, so a flipped or scaled player does not bend the beams.
        vertices.Add(transform.InverseTransformPoint(a + side));
        vertices.Add(transform.InverseTransformPoint(a - side));
        vertices.Add(transform.InverseTransformPoint(b + side));
        vertices.Add(transform.InverseTransformPoint(b - side));
        uvs.Add(new Vector2(u0, 1f));
        uvs.Add(new Vector2(u0, 0f));
        uvs.Add(new Vector2(u1, 1f));
        uvs.Add(new Vector2(u1, 0f));
        colors.Add(c0);
        colors.Add(c0);
        colors.Add(c1);
        colors.Add(c1);
        triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
        triangles.Add(v); triangles.Add(v + 3); triangles.Add(v + 1);
    }
}
