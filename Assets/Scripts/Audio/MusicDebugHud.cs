using System.Text;
using UnityEngine;

// Scene helper for MusicTest: shows which layers are audible. Not part of the game.
public class MusicDebugHud : MonoBehaviour
{
  [SerializeField] MusicController music;
  [SerializeField] MusicConfigSO config;

  readonly StringBuilder text = new StringBuilder();
  float nextRefresh;

  void OnGUI()
  {
    if (music == null || config == null) return;
    if (Time.unscaledTime >= nextRefresh)
    {
      nextRefresh = Time.unscaledTime + 0.2f;
      text.Clear();
      text.Append("MUSIC  wave ").Append(music.Wave).Append("  ").Append(music.Bpm).Append(" BPM  drift ")
          .Append(music.MaxDriftSamples()).Append(" samples\n");
      for (int i = 0; i < config.layers.Count; i++)
        text.Append(config.layers[i].name).Append(" (od vlny ").Append(config.layers[i].fromWave).Append(")  ")
            .Append(Bar(music.LayerLevel(i))).Append('\n');
      text.Append("Boss  ").Append(Bar(music.BossLevel));
    }
    GUI.Label(new Rect(12, 90, 520, 200), text.ToString());
  }

  static string Bar(float level)
  {
    int n = Mathf.RoundToInt(level * 10f);
    return new string('#', n) + new string('.', 10 - n);
  }
}
