using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Renders the placeholder soundtrack (own work, see Assets/Audio/Music/LICENSES.md) and the
// MusicConfig that uses it: six stems of one theme in A minor, 120 BPM, 8 bars, plus one full
// variation per boss. Every clip has exactly the same length so the loops stay in phase.
public static class MusicStemGenerator
{
  const string AudioDir = "Assets/Audio/Music";
  const string DataDir = "Assets/Data/Audio";
  const string ConfigPath = DataDir + "/MusicConfig.asset";
  const int Rate = 24000;
  const float Bpm = 120f;
  const int Bars = 8;

  static readonly int Beat = Mathf.RoundToInt(Rate * 60f / Bpm);   // 12000 samples
  static readonly int Step = Beat / 4;                              // one 16th note
  static readonly int Length = Beat * 4 * Bars;

  // Am - F - C - G, two bars each: the root of every chord as a MIDI note.
  static readonly int[] Roots = { 33, 29, 36, 31 };                 // A1 F1 C2 G1

  [MenuItem("Tools/Generate Placeholder Music")]
  public static void Generate()
  {
    Directory.CreateDirectory(AudioDir);
    Directory.CreateDirectory(DataDir);

    Write("Drums", RenderDrums());
    Write("Bass", RenderBass());
    Write("Synth", RenderSynth());
    Write("Percussion", RenderPercussion());
    Write("Guitar", RenderGuitar());
    Write("Lead", RenderLead());
    Write("BossDJ", RenderBossDj());
    Write("BossBouncer", RenderBossBrass());
    Write("BossCleaner", RenderBossLounge());
    AssetDatabase.Refresh();

    foreach (string n in new[] { "Drums", "Bass", "Synth", "Percussion", "Guitar", "Lead", "BossDJ", "BossBouncer", "BossCleaner" })
      ConfigureImport($"{AudioDir}/{n}.wav");
    AssetDatabase.SaveAssets();

    MakeConfig();
    Debug.Log("MusicStemGenerator: wrote 9 clips and " + ConfigPath);
  }

  // ---------- config ----------

  static void MakeConfig()
  {
    var cfg = AssetDatabase.LoadAssetAtPath<MusicConfigSO>(ConfigPath);
    if (cfg == null)
    {
      cfg = ScriptableObject.CreateInstance<MusicConfigSO>();
      AssetDatabase.CreateAsset(cfg, ConfigPath);
    }
    cfg.bpm = Bpm;
    cfg.bars = Bars;
    cfg.layers = new System.Collections.Generic.List<MusicLayer>
    {
      new MusicLayer { name = "Bicie",       clip = Clip("Drums"),      fromWave = 1 },
      new MusicLayer { name = "Basa",        clip = Clip("Bass"),       fromWave = 1 },
      new MusicLayer { name = "Syntetizátor", clip = Clip("Synth"),     fromWave = 4 },
      new MusicLayer { name = "Perkusie",    clip = Clip("Percussion"), fromWave = 8 },
      new MusicLayer { name = "Gitara",      clip = Clip("Guitar"),     fromWave = 13 },
      new MusicLayer { name = "Melódia",     clip = Clip("Lead"),       fromWave = 21 },
    };
    cfg.bossThemes = new System.Collections.Generic.List<BossTheme>
    {
      new BossTheme { boss = Load<EnemySO>("Assets/Data/Enemies/TestBossDJ.asset"),          clip = Clip("BossDJ") },
      new BossTheme { boss = Load<EnemySO>("Assets/Data/Enemies/TestBossSBSkar.asset"),      clip = Clip("BossBouncer") },
      new BossTheme { boss = Load<EnemySO>("Assets/Data/Enemies/TestBossUpratovacka.asset"), clip = Clip("BossCleaner") },
    };
    cfg.fallbackBossTheme = Clip("BossDJ");
    cfg.fadeSeconds = 2f;
    cfg.bossFadeSeconds = 1.5f;
    cfg.masterVolume = 0.8f;
    EditorUtility.SetDirty(cfg);
    AssetDatabase.SaveAssets();
  }

  static AudioClip Clip(string name) => Load<AudioClip>($"{AudioDir}/{name}.wav");
  static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);

  static void ConfigureImport(string path)
  {
    var imp = (AudioImporter)AssetImporter.GetAtPath(path);
    if (imp == null) return;
    imp.forceToMono = true;
    imp.loadInBackground = false;
    var s = imp.defaultSampleSettings;
    s.loadType = AudioClipLoadType.CompressedInMemory;
    s.compressionFormat = AudioCompressionFormat.Vorbis;
    s.quality = 0.6f;
    s.preloadAudioData = true;
    imp.defaultSampleSettings = s;
    imp.SaveAndReimport();
  }

  // ---------- stems ----------

  static float[] RenderDrums()
  {
    var b = New();
    for (int beat = 0; beat < Bars * 4; beat++)
    {
      int at = beat * Beat;
      Add(b, at, Kick(), 0.9f);
      if (beat % 2 == 1) Add(b, at, Clap(1), 0.5f);
      Add(b, at + Beat / 2, Hat(2), 0.28f);
    }
    return b;
  }

  static float[] RenderBass()
  {
    var b = New();
    int[] steps = { 0, 3, 6, 8, 10, 12, 14 };
    for (int bar = 0; bar < Bars; bar++)
    {
      int root = Roots[bar / 2 % 4];
      foreach (int st in steps)
      {
        int note = root + (st == 6 || st == 14 ? 12 : 0);
        Add(b, bar * 4 * Beat + st * Step, Saw(note, 0.9f * Step * 1.6f, 0.25f), 0.6f);
      }
    }
    return b;
  }

  static float[] RenderSynth()
  {
    var b = New();
    for (int bar = 0; bar < Bars; bar++)
    {
      int ci = bar / 2 % 4;
      int[] tones = ChordTones(ci, 60);
      for (int st = 0; st < 16; st++)
        Add(b, bar * 4 * Beat + st * Step, Saw(tones[st % tones.Length], Step * 0.9f, 0.1f), 0.32f);
    }
    return b;
  }

  static float[] RenderPercussion()
  {
    var b = New();
    for (int bar = 0; bar < Bars; bar++)
      for (int st = 0; st < 16; st++)
      {
        int at = bar * 4 * Beat + st * Step;
        Add(b, at, Hat(30 + st), st % 2 == 0 ? 0.12f : 0.2f);
        if (st == 3 || st == 7 || st == 11 || st == 15) Add(b, at, Cowbell(), 0.22f);
      }
    return b;
  }

  static float[] RenderGuitar()
  {
    var b = New();
    int[] steps = { 2, 5, 7, 10, 13 };
    for (int bar = 0; bar < Bars; bar++)
    {
      int[] tones = ChordTones(bar / 2 % 4, 52);
      foreach (int st in steps)
        for (int t = 0; t < 3; t++)
          Add(b, bar * 4 * Beat + st * Step, Pluck(tones[t], Step * 1.4f, 100 + st + t), 0.3f);
    }
    return b;
  }

  static float[] RenderLead()
  {
    var b = New();
    int[][] melody =
    {
      new[] { 69, 72, 76, 72 }, new[] { 69, 65, 72, 69 }, new[] { 67, 72, 76, 79 }, new[] { 74, 71, 67, 71 },
    };
    for (int bar = 0; bar < Bars; bar++)
      for (int q = 0; q < 4; q++)
        Add(b, bar * 4 * Beat + q * Beat, Tri(melody[bar / 2 % 4][q], Beat * 0.95f), 0.4f);
    return b;
  }

  // DJ: electronic, hard 4-on-the-floor with a fast square arpeggio and a sub bass.
  static float[] RenderBossDj()
  {
    var b = New();
    for (int beat = 0; beat < Bars * 4; beat++)
    {
      Add(b, beat * Beat, Kick(), 1f);
      Add(b, beat * Beat + Beat / 2, Hat(5), 0.3f);
      if (beat % 2 == 1) Add(b, beat * Beat, Clap(9), 0.45f);
    }
    for (int bar = 0; bar < Bars; bar++)
    {
      int ci = bar / 2 % 4;
      int[] tones = ChordTones(ci, 57);
      for (int st = 0; st < 16; st++)
      {
        int at = bar * 4 * Beat + st * Step;
        Add(b, at, Square(tones[(st * 3) % tones.Length] + (st % 8 >= 4 ? 12 : 0), Step * 0.8f), 0.22f);
        if (st % 2 == 0) Add(b, at, Sine(Roots[ci] - 12 + 12, Step * 1.8f), 0.55f);
      }
    }
    return b;
  }

  // Bouncer: brass stabs over a heavy backbeat.
  static float[] RenderBossBrass()
  {
    var b = New();
    for (int beat = 0; beat < Bars * 4; beat++)
    {
      Add(b, beat * Beat, Kick(), 0.95f);
      if (beat % 2 == 1) Add(b, beat * Beat, Clap(3), 0.6f);
      Add(b, beat * Beat + Beat / 2, Hat(7), 0.25f);
    }
    for (int bar = 0; bar < Bars; bar++)
    {
      int ci = bar / 2 % 4;
      int[] tones = ChordTones(ci, 55);
      foreach (int st in new[] { 0, 6, 10 })
        for (int t = 0; t < 3; t++)
          Add(b, bar * 4 * Beat + st * Step, Brass(tones[t], Step * 2.4f), 0.2f);
      foreach (int st in new[] { 0, 3, 8, 11 })
        Add(b, bar * 4 * Beat + st * Step, Saw(Roots[ci], Step * 2f, 0.25f), 0.55f);
    }
    return b;
  }

  // Cleaner: lounge. Brushes, walking bass and a soft electric piano.
  static float[] RenderBossLounge()
  {
    var b = New();
    for (int beat = 0; beat < Bars * 4; beat++)
    {
      Add(b, beat * Beat, Hat(11), 0.22f);
      Add(b, beat * Beat + Beat / 2, Hat(12), 0.12f);
      Add(b, beat * Beat, Kick(), 0.35f);
    }
    for (int bar = 0; bar < Bars; bar++)
    {
      int ci = bar / 2 % 4;
      int[] walk = { Roots[ci], Roots[ci] + 4, Roots[ci] + 7, Roots[ci] + 5 };
      for (int q = 0; q < 4; q++)
        Add(b, bar * 4 * Beat + q * Beat, Sine(walk[q], Beat * 0.9f), 0.6f);
      int[] tones = ChordTones(ci, 60);
      foreach (int st in new[] { 0, 10 })
        for (int t = 0; t < 4; t++)
          Add(b, bar * 4 * Beat + st * Step, EPiano(tones[t], Beat * 1.8f), 0.18f);
    }
    return b;
  }

  // ---------- music helpers ----------

  // Notes of chord ci, starting at the given MIDI octave floor above its root.
  static int[] ChordTones(int ci, int floorMidi)
  {
    int root = Roots[ci];
    while (root < floorMidi) root += 12;
    // Am is minor; the others are major.
    int[] shape = ci == 0 ? new[] { 0, 3, 7, 12 } : new[] { 0, 4, 7, 12 };
    var tones = new int[shape.Length];
    for (int i = 0; i < shape.Length; i++) tones[i] = root + shape[i];
    return tones;
  }

  static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

  // ---------- sounds ----------

  static float[] Kick()
  {
    int n = (int)(Rate * 0.28f);
    var s = new float[n];
    float phase = 0f;
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float f = 45f + 110f * Mathf.Exp(-t * 30f);
      phase += 2f * Mathf.PI * f / Rate;
      s[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 9f);
    }
    return s;
  }

  static float[] Clap(int seed)
  {
    var rnd = new System.Random(seed);
    int n = (int)(Rate * 0.14f);
    var s = new float[n];
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float env = Mathf.Exp(-t * 28f) * (i < 60 ? 0.6f : 1f);
      s[i] = ((float)rnd.NextDouble() * 2f - 1f) * env;
    }
    return s;
  }

  // Crude high-passed noise: the difference of neighbouring noise samples.
  static float[] Hat(int seed)
  {
    var rnd = new System.Random(seed);
    int n = (int)(Rate * 0.06f);
    var s = new float[n];
    float prev = 0f;
    for (int i = 0; i < n; i++)
    {
      float v = (float)rnd.NextDouble() * 2f - 1f;
      s[i] = (v - prev) * 0.5f * Mathf.Exp(-i / (float)Rate * 70f);
      prev = v;
    }
    return s;
  }

  static float[] Cowbell()
  {
    int n = (int)(Rate * 0.18f);
    var s = new float[n];
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float sq = (Mathf.Sin(2f * Mathf.PI * 540f * t) > 0 ? 1f : -1f) + (Mathf.Sin(2f * Mathf.PI * 800f * t) > 0 ? 1f : -1f);
      s[i] = sq * 0.25f * Mathf.Exp(-t * 22f);
    }
    return s;
  }

  // Saw wave with an exponential decay; "bright" shapes how fast the decay is.
  static float[] Saw(int midi, float length, float decay)
  {
    int n = (int)length;
    var s = new float[n];
    float f = Hz(midi);
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float ph = (t * f) % 1f;
      s[i] = (2f * ph - 1f) * Mathf.Exp(-t / (decay * 1.5f + 0.001f) * 1.2f) * Fade(i, n);
    }
    return s;
  }

  static float[] Square(int midi, float length)
  {
    int n = (int)length;
    var s = new float[n];
    float f = Hz(midi);
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      s[i] = ((t * f) % 1f < 0.5f ? 1f : -1f) * Mathf.Exp(-t * 18f) * Fade(i, n);
    }
    return s;
  }

  static float[] Sine(int midi, float length)
  {
    int n = (int)length;
    var s = new float[n];
    float f = Hz(midi);
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      s[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 4f) * Fade(i, n);
    }
    return s;
  }

  static float[] Tri(int midi, float length)
  {
    int n = (int)length;
    var s = new float[n];
    float f = Hz(midi);
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float ph = (t * f) % 1f;
      s[i] = (Mathf.Abs(ph * 4f - 2f) - 1f) * Mathf.Exp(-t * 2.5f) * Fade(i, n);
    }
    return s;
  }

  static float[] Brass(int midi, float length)
  {
    int n = (int)length;
    var s = new float[n];
    float f = Hz(midi);
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float v = 0f;
      for (int h = 1; h <= 5; h++) v += Mathf.Sin(2f * Mathf.PI * f * h * t) / h;
      float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 5f);
      s[i] = v * 0.5f * env * Fade(i, n);
    }
    return s;
  }

  static float[] EPiano(int midi, float length)
  {
    int n = (int)length;
    var s = new float[n];
    float f = Hz(midi);
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float v = Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * f * 2f * t) * Mathf.Exp(-t * 8f);
      s[i] = v * Mathf.Exp(-t * 2.2f) * Fade(i, n);
    }
    return s;
  }

  // Karplus-Strong plucked string: a noise burst through a damped delay line.
  static float[] Pluck(int midi, float length, int seed)
  {
    var rnd = new System.Random(seed);
    int n = (int)length;
    int period = Mathf.Max(2, Mathf.RoundToInt(Rate / Hz(midi)));
    var line = new float[period];
    for (int i = 0; i < period; i++) line[i] = (float)rnd.NextDouble() * 2f - 1f;
    var s = new float[n];
    for (int i = 0; i < n; i++)
    {
      int k = i % period;
      float next = line[(k + 1) % period];
      line[k] = 0.5f * (line[k] + next) * 0.985f;
      s[i] = line[k] * Fade(i, n);
    }
    return s;
  }

  // Short release so a note never ends on a click.
  static float Fade(int i, int n)
  {
    int r = Mathf.Min(200, n / 4);
    return i > n - r ? Mathf.Max(0f, (n - i) / (float)r) : 1f;
  }

  // ---------- mixing and files ----------

  static float[] New() => new float[Length];

  // Adds a sound at a position; whatever runs past the end wraps to the start so the loop is seamless.
  static void Add(float[] buf, int at, float[] sound, float gain)
  {
    for (int i = 0; i < sound.Length; i++)
    {
      int p = (at + i) % buf.Length;
      buf[p] += sound[i] * gain;
    }
  }

  static void Write(string name, float[] buf)
  {
    float peak = 0f;
    foreach (float v in buf) peak = Mathf.Max(peak, Mathf.Abs(v));
    float scale = peak > 0.9f ? 0.9f / peak : 1f;

    string path = $"{AudioDir}/{name}.wav";
    using (var fs = new FileStream(path, FileMode.Create))
    using (var w = new BinaryWriter(fs))
    {
      int bytes = buf.Length * 2;
      w.Write(new[] { 'R', 'I', 'F', 'F' });
      w.Write(36 + bytes);
      w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
      w.Write(16);
      w.Write((short)1);            // PCM
      w.Write((short)1);            // mono
      w.Write(Rate);
      w.Write(Rate * 2);
      w.Write((short)2);
      w.Write((short)16);
      w.Write(new[] { 'd', 'a', 't', 'a' });
      w.Write(bytes);
      foreach (float v in buf) w.Write((short)Mathf.Clamp(v * scale * 32767f, -32767f, 32767f));
    }
  }
}
