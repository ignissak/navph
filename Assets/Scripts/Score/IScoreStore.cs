// Where the best score is kept. SaveScoreStore keeps it in the save file (#39).
public interface IScoreStore
{
  int BestScore { get; }
  void SaveBest(int score);
}
