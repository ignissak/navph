
using UnityEngine;
using System.Collections.Generic;
using System;

public static class TargetingService
{

  static Collider2D[] buffer = new Collider2D[64];

  // Domain reload is off: drop references to the previous Play session's objects.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    Array.Clear(buffer, 0, buffer.Length);
    scratch.Clear();
  }

  public static int Query(Vector2 origin, float radius, LayerMask mask, List<Target> results, bool onScreenOnly = true, float margin = 0.0f)
  {
    results.Clear();
    if (radius <= 0f) return 0;


    var filter = new ContactFilter2D { useTriggers = true };
    filter.SetLayerMask(mask);
    filter.useLayerMask = true;

    int count = Physics2D.OverlapCircle(origin, radius, filter, buffer);

    if (count >= buffer.Length)
    {
      buffer = new Collider2D[buffer.Length * 2];
      return Query(origin, radius, mask, results, onScreenOnly, margin); // retry with a bigger buffer
    }

    for (int i = 0; i < count; i++)
    {
      Collider2D hit = buffer[i];
      if (hit == null) continue;

      if (onScreenOnly)
      {
        Vector2 pos = hit.transform.position;
        if (onScreenOnly && !ScreenBounds.Contains(pos, margin)) continue;
      }

      results.Add(new Target
      {
        collider = hit,
        transform = hit.transform,
        sqrDistance = ((Vector2)hit.transform.position - origin).sqrMagnitude
      });
    }
    return results.Count;
  }

  public static bool Nearest(Vector2 origin, float radius, LayerMask mask, List<Target> scratch, out Target target)
  {
    Query(origin, radius, mask, scratch);
    return Nearest(scratch, out target);
  }

  public static bool Nearest(List<Target> candidates, out Target result)
  {
    result = default;
    if (candidates == null || candidates.Count == 0) return false;

    float bestSqr = float.MaxValue;
    foreach (var t in candidates)
      if (t.sqrDistance < bestSqr)
      {
        bestSqr = t.sqrDistance;
        result = t;
      }
    return true;
  }

  static readonly List<Target> scratch = new List<Target>(64);
  static float[] scores = new float[64];

  // Fills results with up to n candidates, highest score first. Each score is
  // computed once; results may be the same list as candidates.
  public static void TopN(List<Target> candidates, int n, Func<Target, float> score, List<Target> results)
  {
    if (candidates == null || candidates.Count == 0 || n <= 0 || score == null)
    {
      results.Clear();
      return;
    }

    scratch.Clear();
    scratch.AddRange(candidates);
    int count = scratch.Count;
    if (scores.Length < count) scores = new float[Mathf.NextPowerOfTwo(count)];
    for (int i = 0; i < count; i++) scores[i] = score(scratch[i]);

    // Partial selection sort: n is small (targets per shot), so n passes beat a full sort.
    results.Clear();
    int take = Math.Min(n, count);
    for (int k = 0; k < take; k++)
    {
      int best = k;
      for (int i = k + 1; i < count; i++)
        if (scores[i] > scores[best]) best = i;

      (scratch[k], scratch[best]) = (scratch[best], scratch[k]);
      (scores[k], scores[best]) = (scores[best], scores[k]);
      results.Add(scratch[k]);
    }
  }
}