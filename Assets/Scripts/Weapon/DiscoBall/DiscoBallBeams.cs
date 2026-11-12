using System.Collections.Generic;
using UnityEngine;

// The Disco Ball's light beams: one wedge per beam, fanned out from this transform.
// Each beam steps through a disco palette; a combo tick flashes them all white. They fade
// in when the weapon lights up and out when it goes dark. DiscoBallWeapon draws them
// every unpaused frame, so they freeze with the game.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DiscoBallBeams : MonoBehaviour
{
    [SerializeField] Texture2D beamTexture;
    [Tooltip("Beams start this far from the centre, just outside the player, units.")]
    [SerializeField] float innerRadius = 0.4f;
    [Range(0f, 1f)] [SerializeField] float baseAlpha = 0.55f;
    [Tooltip("Alpha at the tip relative to the base of the beam.")]
    [Range(0f, 1f)] [SerializeField] float tipAlpha = 0.2f;
    [SerializeField] Color[] palette = { Color.magenta, Color.cyan, Color.yellow };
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

    Mesh mesh;
    float colorClock;
    float flashLeft;
    float visibility;

    void Awake()
    {
        mesh = new Mesh { name = "Disco Beams" };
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

    // `firstAngle` is the first beam's direction in degrees; the rest follow 360/count apart.
    public void Draw(float firstAngle, int count, float length, float spread, bool lit, float dt)
    {
        float wasVisible = visibility;
        visibility = Mathf.MoveTowards(visibility, lit ? 1f : 0f, fadeTime > 0f ? dt / fadeTime : 1f);
        // Dark and already cleared: nothing to rebuild.
        if (visibility <= 0f && wasVisible <= 0f) return;

        colorClock = colorStep > 0f ? Mathf.Repeat(colorClock + dt, colorStep * Mathf.Max(palette.Length, 1)) : 0f;
        flashLeft = Mathf.Max(flashLeft - dt, 0f);

        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        triangles.Clear();

        if (visibility > 0f && count > 0 && length > innerRadius)
        {
            float half = spread * 0.5f;
            float gap = 360f / count;
            int shift = colorStep > 0f ? (int)(colorClock / colorStep) : 0;
            float flash = flashTime > 0f ? flashLeft / flashTime : 0f;
            float alpha = Mathf.Lerp(baseAlpha, 1f, flash) * visibility;

            for (int i = 0; i < count; i++)
            {
                float angle = firstAngle + i * gap;
                Vector2 left = AngleToDir(angle + half);
                Vector2 right = AngleToDir(angle - half);

                Color color = palette.Length > 0 ? palette[(i + shift) % palette.Length] : Color.white;
                color = Color.Lerp(color, Color.white, flash);
                color.a = alpha;
                Color tip = color;
                tip.a = alpha * tipAlpha;

                int v = vertices.Count;
                vertices.Add(left * innerRadius);
                vertices.Add(right * innerRadius);
                vertices.Add(left * length);
                vertices.Add(right * length);
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                colors.Add(color);
                colors.Add(color);
                colors.Add(tip);
                colors.Add(tip);

                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
                triangles.Add(v); triangles.Add(v + 3); triangles.Add(v + 1);
            }
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
    }

    static Vector2 AngleToDir(float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
    }
}
