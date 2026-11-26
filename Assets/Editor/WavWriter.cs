using System.IO;
using UnityEngine;

// Writes a mono 16-bit WAV file; shared by the music and sound-effect generators.
public static class WavWriter
{
  // Samples are scaled down if they would clip.
  public static void Write(string path, float[] samples, int rate)
  {
    float peak = 0f;
    foreach (float v in samples) peak = Mathf.Max(peak, Mathf.Abs(v));
    float scale = peak > 0.9f ? 0.9f / peak : 1f;

    using (var fs = new FileStream(path, FileMode.Create))
    using (var w = new BinaryWriter(fs))
    {
      int bytes = samples.Length * 2;
      w.Write(new[] { 'R', 'I', 'F', 'F' });
      w.Write(36 + bytes);
      w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
      w.Write(16);
      w.Write((short)1);            // PCM
      w.Write((short)1);            // mono
      w.Write(rate);
      w.Write(rate * 2);
      w.Write((short)2);
      w.Write((short)16);
      w.Write(new[] { 'd', 'a', 't', 'a' });
      w.Write(bytes);
      foreach (float v in samples) w.Write((short)Mathf.Clamp(v * scale * 32767f, -32767f, 32767f));
    }
  }
}
