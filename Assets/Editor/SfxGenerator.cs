using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Renders the placeholder sound effects (own work, see Assets/Audio/Sfx/LICENSES.md) and the SfxConfig
// that uses them. Every sound is pitched on A (the key of the music) so the scale steps in
// SfxConfigSO land on notes that fit the soundtrack.
public static class SfxGenerator
{
  const string AudioDir = "Assets/Audio/Sfx";
  const string DataDir = "Assets/Data/Audio";
  const string ConfigPath = DataDir + "/SfxConfig.asset";
  const string WeaponDir = "Assets/Data/Weapons";
  const int Rate = 24000;

  [MenuItem("Tools/Generate Placeholder SFX")]
  public static void Generate()
  {
    Directory.CreateDirectory(AudioDir);
    Directory.CreateDirectory(DataDir);

    var sounds = new Dictionary<string, float[]>
    {
      { "LevelUp", LevelUp() }, { "Crit", Crit() }, { "GemPickup", Gem() }, { "PlayerHit", PlayerHit() }, { "BossSpawn", BossSpawn() },
      { "CD", Cd() }, { "BoomBox", BoomBox() }, { "Broom", Broom() }, { "DiscoBall", DiscoBall() },
      { "GlassBottle", GlassBottle() }, { "Guitar", Guitar() }, { "Glitter", Glitter() },
    };
    foreach (var pair in sounds) WavWriter.Write($"{AudioDir}/{pair.Key}.wav", pair.Value, Rate);
    AssetDatabase.Refresh();
    foreach (string name in sounds.Keys) ConfigureImport($"{AudioDir}/{name}.wav");
    AssetDatabase.SaveAssets();

    MakeConfig();
    Debug.Log("SfxGenerator: wrote " + sounds.Count + " clips and " + ConfigPath);
  }

  // ---------- config ----------

  static void MakeConfig()
  {
    var cfg = AssetDatabase.LoadAssetAtPath<SfxConfigSO>(ConfigPath);
    if (cfg == null)
    {
      cfg = ScriptableObject.CreateInstance<SfxConfigSO>();
      AssetDatabase.CreateAsset(cfg, ConfigPath);
    }
    cfg.maxVoices = 24;
    cfg.scale = new[] { 0, 3, 5, 7, 10, 12 };
    cfg.gemChainWindow = 0.6f;
    cfg.cues = new List<SfxCueEntry>
    {
      new SfxCueEntry { cue = SfxCue.LevelUp,   clip = Clip("LevelUp"),   volume = 0.9f, priority = 4, minInterval = 0.2f,  ignorePause = true },
      new SfxCueEntry { cue = SfxCue.Crit,      clip = Clip("Crit"),      volume = 0.8f, priority = 3, minInterval = 0.05f },
      new SfxCueEntry { cue = SfxCue.GemPickup, clip = Clip("GemPickup"), volume = 0.6f, priority = 1, minInterval = 0.03f },
      new SfxCueEntry { cue = SfxCue.PlayerHit, clip = Clip("PlayerHit"), volume = 0.9f, priority = 3, minInterval = 0.1f },
      new SfxCueEntry { cue = SfxCue.BossSpawn, clip = Clip("BossSpawn"), volume = 1f,   priority = 5, minInterval = 1f },
    };
    cfg.weapons = new List<WeaponSfxEntry>();
    AddWeapon(cfg, "CD", 0);
    AddWeapon(cfg, "BoomBox", 2);
    AddWeapon(cfg, "Broom", 1);
    AddWeapon(cfg, "DiscoBall", 3);
    AddWeapon(cfg, "GlassBottle", 4);
    AddWeapon(cfg, "Guitar", 0);
    AddWeapon(cfg, "Glitter", 2);
    EditorUtility.SetDirty(cfg);
    AssetDatabase.SaveAssets();
  }

  static void AddWeapon(SfxConfigSO cfg, string name, int startStep)
  {
    var weapon = AssetDatabase.LoadAssetAtPath<WeaponDataSO>($"{WeaponDir}/{name}.asset");
    if (weapon == null) { Debug.LogWarning($"SfxGenerator: {WeaponDir}/{name}.asset is missing, no sound for it."); return; }
    cfg.weapons.Add(new WeaponSfxEntry { weapon = weapon, clip = Clip(name), volume = 0.5f, startStep = startStep, minInterval = 0.05f });
  }

  static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{name}.wav");

  static void ConfigureImport(string path)
  {
    var imp = (AudioImporter)AssetImporter.GetAtPath(path);
    if (imp == null) return;
    imp.forceToMono = true;
    imp.loadInBackground = false;
    var s = imp.defaultSampleSettings;
    s.loadType = AudioClipLoadType.DecompressOnLoad;   // short sounds: no decoding cost when they play
    s.compressionFormat = AudioCompressionFormat.ADPCM;
    s.preloadAudioData = true;
    imp.defaultSampleSettings = s;
    imp.SaveAndReimport();
  }

  // ---------- sounds ----------

  static float[] LevelUp()
  {
    var b = new float[(int)(Rate * 0.7f)];
    float[] notes = { 440f, 523.25f, 659.25f, 880f };   // A C E A: the A minor arpeggio
    for (int i = 0; i < notes.Length; i++)
      Mix(b, (int)(Rate * 0.1f * i), Tri(notes[i], 0.35f, 5f), 0.8f);
    return b;
  }

  static float[] Crit()
  {
    var b = new float[(int)(Rate * 0.3f)];
    Mix(b, 0, Sine(1760f, 0.3f, 14f), 0.6f);
    Mix(b, 0, Sine(2637f, 0.2f, 22f), 0.4f);
    Mix(b, 0, Noise(0.03f, 1, 80f), 0.5f);
    return b;
  }

  static float[] Gem() => Sine(659.25f, 0.09f, 25f);   // E5

  static float[] PlayerHit()
  {
    var b = new float[(int)(Rate * 0.3f)];
    Mix(b, 0, Square(110f, 0.3f, 12f), 0.5f);
    Mix(b, 0, Noise(0.12f, 2, 25f), 0.5f);
    return b;
  }

  static float[] BossSpawn()
  {
    int n = (int)(Rate * 1.2f);
    var b = new float[n];
    float phase = 0f;
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float f = 55f + 55f * Mathf.Min(1f, t / 1.0f);                  // A1 rising to A2
      phase += f / Rate;
      float saw = 2f * (phase % 1f) - 1f;
      float env = Mathf.Min(1f, t * 20f) * Mathf.Exp(-Mathf.Max(0f, t - 0.8f) * 8f);
      b[i] = saw * env * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 9f * t));
    }
    return b;
  }

  static float[] Cd() => Sine(880f, 0.12f, 30f);       // A5 blip

  static float[] BoomBox()
  {
    int n = (int)(Rate * 0.3f);
    var b = new float[n];
    float phase = 0f;
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      phase += (110f * (1f + 1.2f * Mathf.Exp(-t * 35f))) / Rate;   // a thump that settles on A2
      b[i] = Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Exp(-t * 9f);
    }
    return b;
  }

  static float[] Broom()
  {
    int n = (int)(Rate * 0.28f);
    var b = new float[n];
    var rnd = new System.Random(3);
    float low = 0f;
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float env = Mathf.Sin(Mathf.PI * i / n);                      // rise and fall: a swish
      low += ((float)rnd.NextDouble() * 2f - 1f - low) * 0.25f;     // crude low-pass keeps it soft
      b[i] = (low * 0.9f + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.15f) * env;
    }
    return b;
  }

  static float[] DiscoBall()
  {
    var b = new float[(int)(Rate * 0.5f)];
    Mix(b, 0, Sine(880f, 0.5f, 7f), 0.5f);
    Mix(b, 0, Sine(1320f, 0.5f, 9f), 0.3f);
    Mix(b, 0, Sine(1760f, 0.4f, 12f), 0.25f);
    return b;
  }

  static float[] GlassBottle()
  {
    var b = new float[(int)(Rate * 0.25f)];
    Mix(b, 0, Sine(1760f, 0.25f, 22f), 0.5f);
    Mix(b, 0, Sine(2349f, 0.2f, 30f), 0.25f);
    Mix(b, 0, Noise(0.02f, 4, 120f), 0.5f);
    return b;
  }

  static float[] Guitar()
  {
    var rnd = new System.Random(5);
    int n = (int)(Rate * 0.4f);
    int period = Mathf.RoundToInt(Rate / 220f);                    // A3
    var line = new float[period];
    for (int i = 0; i < period; i++) line[i] = (float)rnd.NextDouble() * 2f - 1f;
    var b = new float[n];
    for (int i = 0; i < n; i++)
    {
      int k = i % period;
      line[k] = 0.5f * (line[k] + line[(k + 1) % period]) * 0.99f;
      b[i] = line[k] * Mathf.Min(1f, (n - i) / 400f);
    }
    return b;
  }

  static float[] Glitter()
  {
    var b = new float[(int)(Rate * 0.3f)];
    float[] notes = { 1760f, 2093f, 2637f };                        // A6 C7 E7
    for (int i = 0; i < notes.Length; i++)
      Mix(b, (int)(Rate * 0.04f * i), Sine(notes[i], 0.15f, 40f), 0.4f);
    return b;
  }

  // ---------- building blocks ----------

  static float[] Sine(float hz, float seconds, float decay)
  {
    int n = (int)(Rate * seconds);
    var s = new float[n];
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      s[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * decay) * Mathf.Min(1f, i / 40f) * Mathf.Min(1f, (n - i) / 200f);
    }
    return s;
  }

  static float[] Tri(float hz, float seconds, float decay)
  {
    int n = (int)(Rate * seconds);
    var s = new float[n];
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      float ph = (t * hz) % 1f;
      s[i] = (Mathf.Abs(ph * 4f - 2f) - 1f) * Mathf.Exp(-t * decay) * Mathf.Min(1f, i / 40f) * Mathf.Min(1f, (n - i) / 200f);
    }
    return s;
  }

  static float[] Square(float hz, float seconds, float decay)
  {
    int n = (int)(Rate * seconds);
    var s = new float[n];
    for (int i = 0; i < n; i++)
    {
      float t = i / (float)Rate;
      s[i] = ((t * hz) % 1f < 0.5f ? 1f : -1f) * Mathf.Exp(-t * decay) * Mathf.Min(1f, (n - i) / 200f);
    }
    return s;
  }

  static float[] Noise(float seconds, int seed, float decay)
  {
    var rnd = new System.Random(seed);
    int n = (int)(Rate * seconds);
    var s = new float[n];
    for (int i = 0; i < n; i++)
      s[i] = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-i / (float)Rate * decay);
    return s;
  }

  // Adds a sound into a buffer at a sample position; anything past the end is cut.
  static void Mix(float[] buf, int at, float[] sound, float gain)
  {
    for (int i = 0; i < sound.Length && at + i < buf.Length; i++) buf[at + i] += sound[i] * gain;
  }
}
