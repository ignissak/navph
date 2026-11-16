using UnityEngine;

// Where the best score is kept. The save system (#39) replaces the in-memory one with a file.
public interface IScoreStore
{
  int BestScore { get; }
  void SaveBest(int score);
}

// Lives until the game quits. Static, so it survives the scene reload of Play again.
public class InMemoryScoreStore : IScoreStore
{
  static int best;

  // Domain reload is off: start every Play session from zero.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics() => best = 0;

  public int BestScore => best;

  public void SaveBest(int score) => best = Mathf.Max(best, score);
}
