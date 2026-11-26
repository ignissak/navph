using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// Plays the layered soundtrack (GDD §9). Every stem has its own AudioSource, all started at the same
// audio-clock time and all the same length, so they stay in phase. Layers are never started or
// stopped, only faded, so adding one is a volume change and cannot drift. A boss theme is one more
// stem that is crossfaded in while the main layers fade out.
public class MusicController : MonoBehaviour
{
  [SerializeField] MusicConfigSO config;
  [SerializeField] WaveManager waves;
  [SerializeField] RunStateManager run;
  [Tooltip("Empty: the Music group of the Settings mixer (Master/Music) is used.")]
  [SerializeField] AudioMixerGroup mixerGroup;
  [Tooltip("For the main menu: plays the quiet version of the theme from the start.")]
  [SerializeField] bool quietMode;
  [SerializeField] bool playOnStart = true;

  class Stem
  {
    public AudioSource source;
    public int fromWave;      // layers only
    public float target;      // 0 or 1
    public float level;       // current fade position, 0..1
    public float fadeSeconds;
  }

  readonly List<Stem> layers = new List<Stem>();
  readonly Dictionary<AudioClip, Stem> bossStems = new Dictionary<AudioClip, Stem>();
  readonly List<EnemySO> activeBosses = new List<EnemySO>();
  AudioClip bossClip;
  int wave = 1;
  float volume = 1f;
  bool started;
  bool paused;
  bool waitingForResume;   // Play was asked for while the game was paused (the weapon pick at the start)
  bool quiet;   // end-of-run screen or menu: only the base layers, quieter, and the pause does not stop it

  public int Wave => wave;
  public bool BossThemeActive => bossClip != null;
  public float Bpm => config != null ? config.bpm : 0f;
  public float Volume => volume;
  public int LayerCount => layers.Count;
  public bool IsStarted => started;

  void Awake()
  {
    if (config == null) { Debug.LogError("MusicController: no config assigned.", this); enabled = false; return; }
    volume = config.masterVolume;
    quiet = quietMode;
    if (run == null) run = FindAnyObjectByType<RunStateManager>();
    if (waves == null) waves = FindAnyObjectByType<WaveManager>();
    if (mixerGroup == null) mixerGroup = SettingsMusicGroup();
    foreach (MusicLayer l in config.layers)
      if (l.clip != null) layers.Add(MakeStem(l.clip, l.fromWave));
    foreach (BossTheme t in config.bossThemes) AddBoss(t.clip);
    AddBoss(config.fallbackBossTheme);
  }

  // Marek's Settings mixer: the Music slider changes this group's volume.
  static AudioMixerGroup SettingsMusicGroup()
  {
    AudioMixer mixer = SettingsService.Mixer;
    if (mixer == null) return null;
    AudioMixerGroup[] found = mixer.FindMatchingGroups("Master/Music");
    return found != null && found.Length > 0 ? found[0] : null;
  }

  void AddBoss(AudioClip clip)
  {
    if (clip == null || bossStems.ContainsKey(clip)) return;
    bossStems[clip] = MakeStem(clip, int.MaxValue);
  }

  Stem MakeStem(AudioClip clip, int fromWave)
  {
    var src = gameObject.AddComponent<AudioSource>();
    src.clip = clip;
    src.loop = true;
    src.playOnAwake = false;
    src.volume = 0f;
    src.spatialBlend = 0f;
    src.outputAudioMixerGroup = mixerGroup;
    if (Mathf.Abs(clip.length - config.LoopSeconds) > 0.01f)
      Debug.LogWarning($"MusicController: '{clip.name}' is {clip.length:F3} s, the loop is {config.LoopSeconds:F3} s. Stems will drift.", clip);
    return new Stem { source = src, fromWave = fromWave };
  }

  void OnEnable()
  {
    PauseManager.Paused += OnPaused;
    PauseManager.Resumed += OnResumed;
    if (run != null) run.RunEnded += OnRunEnded;
    if (waves == null) return;
    waves.RunStarted += OnRunStarted;
    waves.WaveStarted += OnWaveStarted;
    waves.BossSpawned += OnBossSpawned;
    waves.BossDefeated += OnBossDefeated;
    waves.RunWon += OnRunWon;
  }

  void OnDisable()
  {
    PauseManager.Paused -= OnPaused;
    PauseManager.Resumed -= OnResumed;
    if (run != null) run.RunEnded -= OnRunEnded;
    if (waves == null) return;
    waves.RunStarted -= OnRunStarted;
    waves.WaveStarted -= OnWaveStarted;
    waves.BossSpawned -= OnBossSpawned;
    waves.BossDefeated -= OnBossDefeated;
    waves.RunWon -= OnRunWon;
  }

  void Start()
  {
    if (playOnStart) Play();
  }

  // Starts every stem on the same tick of the audio clock.
  public void Play()
  {
    if (started || config == null) return;
    // The first weapon pick pauses the game before this runs; music must not play through a pause.
    if (PauseManager.IsPaused && !quiet) { waitingForResume = true; return; }
    waitingForResume = false;
    started = true;
    double at = AudioSettings.dspTime + 0.15;
    foreach (Stem s in layers) s.source.PlayScheduled(at);
    foreach (Stem s in bossStems.Values) s.source.PlayScheduled(at);
    if (waves != null) wave = Mathf.Max(1, waves.CurrentWave);
    Retarget();
    // First wave starts with its layers already audible instead of fading up from silence.
    foreach (Stem s in layers) s.level = s.target;
    ApplyVolumes();
  }

  // Master volume, 0..1. The Settings slider calls this until the mixer group is wired.
  public void SetVolume(float value)
  {
    volume = Mathf.Clamp01(value);
    ApplyVolumes();
  }

  public void SetWave(int newWave)
  {
    wave = Mathf.Max(1, newWave);
    Retarget();
  }

  public void EnterBoss(EnemySO boss)
  {
    activeBosses.Add(boss);
    bossClip = config.BossClip(boss);
    Retarget();
  }

  public void ExitBoss(EnemySO boss)
  {
    activeBosses.Remove(boss);
    bossClip = activeBosses.Count > 0 ? config.BossClip(activeBosses[activeBosses.Count - 1]) : null;
    Retarget();
  }

  // 0..1 audible level of a main layer; the playtest probe and the debug overlay read it.
  public float LayerLevel(int index) => index >= 0 && index < layers.Count ? layers[index].level : 0f;
  public float BossLevel => bossClip != null && bossStems.TryGetValue(bossClip, out Stem s) ? s.level : 0f;
  public bool IsPlayingAll()
  {
    foreach (Stem s in layers) if (!s.source.isPlaying) return false;
    foreach (Stem s in bossStems.Values) if (!s.source.isPlaying) return false;
    return started;
  }

  // Largest distance in playback position between the first running stem and any other, in samples.
  // The distance is measured around the loop, so a stem that has just wrapped does not count as far off.
  public int MaxDriftSamples()
  {
    AudioSource first = null;
    int worst = 0;
    foreach (Stem s in layers) Drift(s, ref first, ref worst);
    foreach (Stem s in bossStems.Values) Drift(s, ref first, ref worst);
    return worst;
  }

  static void Drift(Stem s, ref AudioSource first, ref int worst)
  {
    if (!s.source.isPlaying) return;
    if (first == null) { first = s.source; return; }
    int len = first.clip.samples;
    int d = Mathf.Abs(s.source.timeSamples - first.timeSamples);
    d = Mathf.Min(d, len - d);
    if (d > worst) worst = d;
  }

  void Retarget()
  {
    bool boss = bossClip != null && !quiet;
    foreach (Stem s in layers)
    {
      s.target = !boss && wave >= (quiet ? 1 : s.fromWave) && (!quiet || s.fromWave <= 1) ? 1f : 0f;
      s.fadeSeconds = boss ? config.bossFadeSeconds : config.fadeSeconds;
    }
    foreach (KeyValuePair<AudioClip, Stem> pair in bossStems)
    {
      pair.Value.target = boss && pair.Key == bossClip ? 1f : 0f;
      pair.Value.fadeSeconds = config.bossFadeSeconds;
    }
  }

  void Update()
  {
    if (!started || paused) return;
    float dt = Time.unscaledDeltaTime;
    foreach (Stem s in layers) Fade(s, dt);
    foreach (Stem s in bossStems.Values) Fade(s, dt);
    ApplyVolumes();
  }

  static void Fade(Stem s, float dt)
  {
    s.level = Mathf.MoveTowards(s.level, s.target, dt / s.fadeSeconds);
  }

  void ApplyVolumes()
  {
    float v = quiet ? volume * config.quietVolume : volume;
    foreach (Stem s in layers) s.source.volume = s.level * v;
    foreach (Stem s in bossStems.Values) s.source.volume = s.level * v;
  }

  // Pause keeps each source's position, so resuming continues in phase.
  void OnPaused()
  {
    if (quiet) return;
    paused = true;
    foreach (Stem s in layers) s.source.Pause();
    foreach (Stem s in bossStems.Values) s.source.Pause();
  }

  void OnResumed()
  {
    if (quiet) return;
    paused = false;
    if (waitingForResume) { Play(); return; }
    foreach (Stem s in layers) s.source.UnPause();
    foreach (Stem s in bossStems.Values) s.source.UnPause();
  }

  void OnRunStarted()
  {
    activeBosses.Clear();
    bossClip = null;
    SetWave(1);
  }

  void OnWaveStarted(int w) => SetWave(w);
  void OnBossSpawned(Enemy e) => EnterBoss(e != null ? e.Data : null);
  void OnBossDefeated(Enemy e) => ExitBoss(e != null ? e.Data : null);

  // The end screen pauses the game, but the music carries on quietly (only the base layers).
  void OnRunEnded(RunSummary summary)
  {
    quiet = true;
    paused = false;
    foreach (Stem s in layers) s.source.UnPause();
    foreach (Stem s in bossStems.Values) s.source.UnPause();
    Retarget();
  }

  void OnRunWon()
  {
    activeBosses.Clear();
    bossClip = null;
    Retarget();
  }
}
