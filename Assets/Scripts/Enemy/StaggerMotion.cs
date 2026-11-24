using UnityEngine;

// Staggering walk (drunk friend, GDD §3.7): heads for the player but swerves from side to
// side by Perlin noise, so the path wanders irregularly without ever turning away.
// A value type inside Enemy, so it allocates nothing.
internal struct StaggerMotion
{
  float seed; // own noise row, so a group spawned together does not sway in sync
  float time; // noise steps walked so far

  public void Reset()
  {
    seed = Random.Range(0f, 1000f);
    time = 0f;
  }

  public Vector2 Step(EnemySO data, Vector2 dir, float dt)
  {
    time += dt * data.staggerFrequency;
    // Noise is about 0..1; centred on 0 it swerves to either side of the line to the player.
    float noise = Mathf.Clamp01(Mathf.PerlinNoise(seed, time)) * 2f - 1f;
    float angle = noise * data.staggerAngle * Mathf.Deg2Rad;
    float cos = Mathf.Cos(angle);
    float sin = Mathf.Sin(angle);
    return new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
  }
}
