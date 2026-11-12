using UnityEngine;

// Zig-zag movement (spider, GDD §3.7): straight legs that alternate to either side of the
// line to the player, so the path is a sharp zig-zag, not a smooth wave. A value type
// inside Enemy, so it allocates nothing.
internal struct ZigZagMotion
{
  const float MaxSideSine = 0.9f; // caps the leg angle (~64°) so the enemy always closes in

  float side;     // +1 or -1: which side of the line to the player the current leg heads to
  float legTimer; // seconds left in the current leg

  public void Reset(EnemySO data)
  {
    side = Random.value < 0.5f ? -1f : 1f;
    legTimer = data.zigZagPeriod * 0.25f * Random.Range(0.5f, 1.5f);
  }
  public Vector2 Step(EnemySO data, Vector2 dir, float dt)
  {
    legTimer -= dt;
    if (legTimer <= 0f)
    {
      side = -side;
      float leg = data.zigZagPeriod * 0.5f;
      legTimer += leg;
      if (legTimer <= 0f) legTimer = leg; // a long frame must not flip several times
    }

    float sine = SideSine(data);
    float cosine = Mathf.Sqrt(1f - sine * sine);
    Vector2 normal = new Vector2(-dir.y, dir.x);
    return dir * cosine + normal * (side * sine);
  }

  // A leg covers the full swing (2 x amplitude) sideways in half a period, so the sideways
  // share of the speed is 4A / (T v).
  static float SideSine(EnemySO data)
  {
    float sideways = data.zigZagPeriod * data.speedPx;
    if (sideways <= 0f) return 0f;
    return Mathf.Min(MaxSideSine, 4f * data.zigZagAmplitudePx / sideways);
  }
}
