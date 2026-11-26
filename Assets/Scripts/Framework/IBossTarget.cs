// A target that counts as a boss: combo hits on it deal x3 instead of x2 (GDD §3.1).
public interface IBossTarget
{
  bool IsBoss { get; }
}
