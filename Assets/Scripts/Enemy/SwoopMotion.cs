using UnityEngine;

// Swoop movement: circle the player on an ellipse, then dive in a straight line through the
// point where the player was. A value type inside Enemy, so fliers allocate nothing.
internal struct SwoopMotion
{
  const float LeadRadians = 35f * Mathf.Deg2Rad; // how far ahead on the ellipse the flier steers
  const float NearEllipse = 1.3f;                // circling time only counts this close to the ellipse

  // Steering at a point ahead on the ellipse alone would settle on an inner ellipse
  // (cos of the lead angle); aiming this much further out keeps the flier on the real one.
  static readonly float LeadReach = 1f / Mathf.Cos(LeadRadians);

  bool diving;
  float timer;
  float side; // +1 counter-clockwise, -1 clockwise
  Vector2 diveDir;

  public void Reset(EnemySO data)
  {
    diving = false;
    // Spread the first dive so a group spawned together does not dive in sync.
    timer = data.swoopCircleTime * Random.Range(0.5f, 1f);
    side = Random.value < 0.5f ? -1f : 1f;
    diveDir = Vector2.zero;
  }

  // `dir` and `dist` point from the enemy to the player. Returns the velocity in units of
  // the enemy's speed: length 1 while circling, the dive multiplier while diving.
  public Vector2 Step(EnemySO data, Vector2 dir, float dist, float dt)
  {
    if (diving)
    {
      timer -= dt;
      if (timer > 0f) return diveDir * data.swoopDiveSpeedMultiplier;
      diving = false;
      timer = data.swoopCircleTime;
    }

    float rx = data.orbitRadius;
    float ry = rx * data.swoopEllipseRatio;
    // Offset from the player, scaled so the ellipse becomes the unit circle.
    Vector2 offset = -dir * dist;
    Vector2 local = new Vector2(offset.x / rx, offset.y / ry);

    if (local.sqrMagnitude <= NearEllipse * NearEllipse)
    {
      timer -= dt;
      if (timer <= 0f && dist > 0.0001f) return StartDive(data, dir, dist);
    }

    float angle = Mathf.Atan2(local.y, local.x) + side * LeadRadians;
    Vector2 target = new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry) * LeadReach;
    Vector2 toTarget = target - offset;
    float len = toTarget.magnitude;
    return len > 0.0001f ? toTarget / len : Vector2.zero;
  }

  Vector2 StartDive(EnemySO data, Vector2 dir, float dist)
  {
    diving = true;
    // Locked at the start: the dive does not follow the player, so it can be dodged.
    diveDir = dir;
    float diveSpeed = Mathf.Max(0.01f, data.SpeedUnits * data.swoopDiveSpeedMultiplier);
    timer = (dist + data.swoopDiveOvershoot) / diveSpeed;
    return diveDir * data.swoopDiveSpeedMultiplier;
  }
}
