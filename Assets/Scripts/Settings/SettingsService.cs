using System;
using UnityEngine;
using UnityEngine.Audio;

// Applies the player's settings (GDD §6.1, §9) to the game and keeps them saved.
// Loaded once at game start, so every scene starts with the saved volumes, window mode and
// reduce flashing. The setters apply at once and save through the store (debounced).
public static class SettingsService
{
  public const string MixerResource = "MainMixer"; // Assets/Audio/Resources/MainMixer.mixer
  public const string MusicParameter = "MusicVolume";
  public const string SfxParameter = "SfxVolume";
  public const float MinDecibels = -80f;

  // Shown on the Settings screen. Fullscreen is borderless, the same on Windows, macOS and Linux.
  public static readonly FullScreenMode[] WindowModes = { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

  static ISettingsStore store;
  static SettingsData current;
  static AudioMixer mixer;

  public static ISettingsStore Store
  {
    get => store ??= new SaveSettingsStore();
    set
    {
      store = value;
      current = null; // reload from the new store
    }
  }

  // Read-only view for the UI; change values through the setters.
  public static SettingsData Current
  {
    get
    {
      if (current == null) Load();
      return current;
    }
  }

  // Music and SFX AudioSources route to its groups (#40, #41).
  public static AudioMixer Mixer => mixer != null ? mixer : mixer = Resources.Load<AudioMixer>(MixerResource);

  public static event Action<SettingsData> Changed;

  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    store = null;
    current = null;
    mixer = null;
    Changed = null;
  }

  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void ApplyOnStart()
  {
    ApplyAll();
    // A mixer can ignore SetFloat before its first frame, so set the volumes again in Start.
    var go = new GameObject("Settings Applier");
    go.hideFlags = HideFlags.HideInHierarchy;
    go.AddComponent<Applier>();
  }

  static void Load()
  {
    current = Store.Load() ?? new SettingsData();
    current.Sanitize();
  }

  public static void ApplyAll()
  {
    ApplyVolumes();
    ApplyWindowMode(Current.windowMode);
    AccessibilitySettings.ReduceFlashing = Current.reduceFlashing;
  }

  public static void SetMusicVolume(float volume)
  {
    Current.musicVolume = Mathf.Clamp01(volume);
    ApplyVolumes();
    Commit();
  }

  public static void SetSfxVolume(float volume)
  {
    Current.sfxVolume = Mathf.Clamp01(volume);
    ApplyVolumes();
    Commit();
  }

  public static void SetWindowMode(FullScreenMode mode)
  {
    Current.windowMode = mode;
    ApplyWindowMode(mode);
    Commit();
  }

  public static void SetReduceFlashing(bool on)
  {
    Current.reduceFlashing = on;
    AccessibilitySettings.ReduceFlashing = on;
    Commit();
  }

  static void Commit()
  {
    Store.Save(current);
    Changed?.Invoke(current);
  }

  // Loudness is heard logarithmically: half the slider is -6 dB, not half the dB range.
  public static float ToDecibels(float volume) =>
    volume <= 0.0001f ? MinDecibels : Mathf.Max(MinDecibels, 20f * Mathf.Log10(Mathf.Min(volume, 1f)));

  static void ApplyVolumes()
  {
    AudioMixer m = Mixer;
    if (m == null) return;
    m.SetFloat(MusicParameter, ToDecibels(Current.musicVolume));
    m.SetFloat(SfxParameter, ToDecibels(Current.sfxVolume));
  }

  // Fullscreen takes the size of the display the window is on. Display.main is only the main
  // display: on a second monitor of another size the game ran at the wrong size, with black bars,
  // and Unity kept that size for the next launch. A fullscreen game at any other size is resized
  // here at start, which also repairs a size saved by older builds.
  static void ApplyWindowMode(FullScreenMode mode)
  {
    // The editor's Game view can't change it; only a build switches.
    if (Application.isEditor) return;
    DisplayInfo display = Screen.mainWindowDisplayInfo;
    int width = display.width > 0 ? display.width : Display.main.systemWidth;
    int height = display.height > 0 ? display.height : Display.main.systemHeight;
    if (mode == FullScreenMode.Windowed)
    {
      if (Screen.fullScreenMode != mode)
        Screen.SetResolution(Mathf.RoundToInt(width * 0.75f), Mathf.RoundToInt(height * 0.75f), mode);
    }
    else if (Screen.fullScreenMode != mode || Screen.width != width || Screen.height != height)
      Screen.SetResolution(width, height, mode);
  }

  sealed class Applier : MonoBehaviour
  {
    void Start()
    {
      ApplyVolumes();
      Destroy(gameObject);
    }
  }
}
