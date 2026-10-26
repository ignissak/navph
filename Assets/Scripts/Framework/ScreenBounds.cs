using UnityEngine;

public static class ScreenBounds
{
  static Camera cam;
  static int cachedFrame = -1;
  static Rect cached;

  // Domain reload is off: statics would otherwise carry over between Play sessions.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    cam = null;
    cachedFrame = -1;
    cached = default;
  }

  // Without a camera there is no "screen", so nothing is filtered out. Finite on
  // purpose: infinite bounds make Rect's x + width NaN and Contains always false.
  static readonly Rect Everything = Rect.MinMaxRect(-1e9f, -1e9f, 1e9f, 1e9f);

  public static Rect World
  {
    get
    {
      if (cachedFrame == Time.frameCount) return cached;
      if (cam == null) cam = Camera.main;
      if (cam == null) return Everything; // not cached: pick the camera up once it exists

      Vector2 min = cam.ViewportToWorldPoint(Vector2.zero);
      Vector2 max = cam.ViewportToWorldPoint(Vector2.one);
      cached = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
      cachedFrame = Time.frameCount;
      return cached;
    }
  }

  public static bool Contains(Vector2 p, float margin = 0f)
  {
    Rect bounds = World;
    bounds.xMin -= margin;
    bounds.yMin -= margin;
    bounds.xMax += margin;
    bounds.yMax += margin;
    return bounds.Contains(p);
  }
}