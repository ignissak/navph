using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// Plays the sound effects (GDD §9, issue #41). A fixed set of AudioSources is shared by every sound,
// so 300 enemies and thousands of hits never mean thousands of sources and nothing is allocated per hit.
// When every voice is busy a louder-priority sound takes the oldest weaker voice; otherwise it is dropped.
// Weapon shots walk up the scale of the music (A minor pentatonic), so they make a tune, not noise.
public class SfxService : MonoBehaviour
{
  [SerializeField] SfxConfigSO config;
  [SerializeField] PlayerStats player;
  [SerializeField] PlayerInventory inventory;
  [SerializeField] EnemyManager enemies;
  [SerializeField] WaveManager waves;
  [Tooltip("Empty: the SFX group of the Settings mixer (Master/SFX).")]
  [SerializeField] AudioMixerGroup mixerGroup;

  class Voice
  {
    public AudioSource source;
    public int priority;
    public float startedAt;
    public bool ignorePause;
    public bool paused;
  }

  Voice[] voices;
  float[] lastCue;
  int[] playedCue;
  float[] lastWeapon;
  int[] shotCount;
  int[] playedWeapon;
  int dropped;
  int chain;
  float lastGem = -999f;

  // Shots are subscribed per weapon; kept so they can be unsubscribed when the slots change.
  readonly List<Weapon> hooked = new List<Weapon>();
  readonly List<Action<WeaponStats, float>> handlers = new List<Action<WeaponStats, float>>();

  public SfxConfigSO Config => config;
  public int MaxVoices => voices != null ? voices.Length : 0;
  public int Dropped => dropped;
  public int TotalPlayed
  {
    get
    {
      int n = 0;
      if (playedCue != null) for (int i = 0; i < playedCue.Length; i++) n += playedCue[i];
      if (playedWeapon != null) for (int i = 0; i < playedWeapon.Length; i++) n += playedWeapon[i];
      return n;
    }
  }
  public int PlayedCue(SfxCue cue) => playedCue != null ? playedCue[(int)cue] : 0;
  public int PlayedWeapon(WeaponDataSO weapon)
  {
    if (config == null || playedWeapon == null) return 0;
    for (int i = 0; i < config.weapons.Count; i++)
      if (config.weapons[i].weapon == weapon) return playedWeapon[i];
    return 0;
  }

  public int VoicesInUse
  {
    get
    {
      int n = 0;
      if (voices == null) return 0;
      for (int i = 0; i < voices.Length; i++)
        if (voices[i].source.isPlaying || voices[i].paused) n++;
      return n;
    }
  }

  void Awake()
  {
    if (config == null) { Debug.LogError("SfxService: no config assigned.", this); enabled = false; return; }
    if (mixerGroup == null) mixerGroup = SettingsSfxGroup();
    voices = new Voice[config.maxVoices];
    for (int i = 0; i < voices.Length; i++)
    {
      var src = gameObject.AddComponent<AudioSource>();
      src.playOnAwake = false;
      src.loop = false;
      src.spatialBlend = 0f;
      src.outputAudioMixerGroup = mixerGroup;
      voices[i] = new Voice { source = src };
    }
    lastCue = new float[Enum.GetValues(typeof(SfxCue)).Length];
    playedCue = new int[lastCue.Length];
    for (int i = 0; i < lastCue.Length; i++) lastCue[i] = -999f;
    lastWeapon = new float[config.weapons.Count];
    shotCount = new int[config.weapons.Count];
    playedWeapon = new int[config.weapons.Count];
    for (int i = 0; i < lastWeapon.Length; i++) lastWeapon[i] = -999f;
  }

  static AudioMixerGroup SettingsSfxGroup()
  {
    AudioMixer mixer = SettingsService.Mixer;
    if (mixer == null) return null;
    AudioMixerGroup[] found = mixer.FindMatchingGroups("Master/SFX");
    return found != null && found.Length > 0 ? found[0] : null;
  }

  void OnEnable()
  {
    PauseManager.Paused += OnPaused;
    PauseManager.Resumed += OnResumed;
    DamageEvents.DamageDealt += OnDamage;
    if (voices != null) Bind();
  }

  void OnDisable()
  {
    PauseManager.Paused -= OnPaused;
    PauseManager.Resumed -= OnResumed;
    DamageEvents.DamageDealt -= OnDamage;
    Unbind();
  }

  void Start() => Bind();

  void Bind()
  {
    Unbind();
    if (player == null) player = FindAnyObjectByType<PlayerStats>();
    if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
    if (enemies == null) enemies = FindAnyObjectByType<EnemyManager>();
    if (waves == null) waves = FindAnyObjectByType<WaveManager>();
    if (player != null) player.LeveledUp += OnLevelUp;
    if (enemies != null) enemies.GemCollected += OnGem;
    if (waves != null) waves.BossSpawned += OnBoss;
    if (inventory != null)
    {
      inventory.SlotChanged += OnSlotChanged;
      HookWeapons();
    }
  }

  void Unbind()
  {
    if (player != null) player.LeveledUp -= OnLevelUp;
    if (enemies != null) enemies.GemCollected -= OnGem;
    if (waves != null) waves.BossSpawned -= OnBoss;
    if (inventory != null) inventory.SlotChanged -= OnSlotChanged;
    UnhookWeapons();
  }

  // ---------- weapons ----------

  void OnSlotChanged(SlotKind kind, int slot)
  {
    if (kind == SlotKind.Active) HookWeapons();
  }

  void HookWeapons()
  {
    UnhookWeapons();
    int count = inventory.SlotCount(SlotKind.Active);
    for (int i = 0; i < count; i++)
    {
      Weapon w = inventory.GetWeapon(i);
      if (w == null || w.data == null) continue;
      int index = WeaponIndex(w.data);
      if (index < 0) continue;
      Action<WeaponStats, float> handler = (stats, mult) => PlayWeapon(index);
      w.Fired += handler;
      hooked.Add(w);
      handlers.Add(handler);
    }
  }

  void UnhookWeapons()
  {
    for (int i = 0; i < hooked.Count; i++)
      if (hooked[i] != null) hooked[i].Fired -= handlers[i];
    hooked.Clear();
    handlers.Clear();
  }

  int WeaponIndex(WeaponDataSO data)
  {
    for (int i = 0; i < config.weapons.Count; i++)
      if (config.weapons[i].weapon == data) return i;
    return -1;
  }

  void PlayWeapon(int index)
  {
    WeaponSfxEntry e = config.weapons[index];
    int step = e.startStep + shotCount[index]++;
    float now = Time.unscaledTime;
    if (now - lastWeapon[index] < e.minInterval) return;
    lastWeapon[index] = now;
    if (Play(e.clip, e.volume, SfxConfigSO.Pitch(config.scale[step % config.scale.Length]), 1, false))
      playedWeapon[index]++;
  }

  // ---------- feedback ----------

  void OnDamage(Vector2 position, float amount, DamageKind kind)
  {
    if (kind == DamageKind.Crit) PlayCue(SfxCue.Crit, 0);
    else if (kind == DamageKind.PlayerHit) PlayCue(SfxCue.PlayerHit, 0);
  }

  void OnLevelUp(int level) => PlayCue(SfxCue.LevelUp, 0);
  void OnBoss(Enemy boss) => PlayCue(SfxCue.BossSpawn, 0);

  // Gems picked up one after another climb the scale: a run of pickups sounds like an arpeggio.
  void OnGem(float xp)
  {
    float now = Time.unscaledTime;
    chain = now - lastGem <= config.gemChainWindow ? Mathf.Min(chain + 1, config.scale.Length - 1) : 0;
    lastGem = now;
    PlayCue(SfxCue.GemPickup, config.scale[chain]);
  }

  void PlayCue(SfxCue cue, int semitones)
  {
    if (!config.TryGetCue(cue, out SfxCueEntry e)) return;
    float now = Time.unscaledTime;
    if (now - lastCue[(int)cue] < e.minInterval) return;
    lastCue[(int)cue] = now;
    if (Play(e.clip, e.volume, SfxConfigSO.Pitch(semitones), e.priority, e.ignorePause))
      playedCue[(int)cue]++;
  }

  // ---------- voices ----------

  bool Play(AudioClip clip, float volume, float pitch, int priority, bool ignorePause)
  {
    if (clip == null || voices == null) return false;
    Voice free = null, weakest = null;
    for (int i = 0; i < voices.Length; i++)
    {
      Voice v = voices[i];
      if (!v.paused && !v.source.isPlaying) { free = v; break; }
      if (weakest == null || v.priority < weakest.priority || (v.priority == weakest.priority && v.startedAt < weakest.startedAt))
        weakest = v;
    }
    Voice use = free;
    if (use == null && weakest != null && weakest.priority <= priority) use = weakest;
    if (use == null) { dropped++; return false; }

    AudioSource src = use.source;
    src.Stop();
    src.clip = clip;
    src.volume = volume;
    src.pitch = pitch;
    src.Play();
    use.priority = priority;
    use.startedAt = Time.unscaledTime;
    use.ignorePause = ignorePause;
    use.paused = false;
    return true;
  }

  // Sounds that are playing stop with the game and carry on where they were.
  void OnPaused()
  {
    if (voices == null) return;
    for (int i = 0; i < voices.Length; i++)
    {
      Voice v = voices[i];
      if (v.ignorePause || !v.source.isPlaying) continue;
      v.source.Pause();
      v.paused = true;
    }
  }

  void OnResumed()
  {
    if (voices == null) return;
    for (int i = 0; i < voices.Length; i++)
    {
      Voice v = voices[i];
      if (!v.paused) continue;
      v.source.UnPause();
      v.paused = false;
    }
  }
}
