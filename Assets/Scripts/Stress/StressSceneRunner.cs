using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Benchmark helper for the StressScene (#46). Keeps the target number of enemies alive around a
// walking player and measures frame time and GC allocation in two phases: enemies only,
// then with every weapon at its top level. The result goes to a text file and the game quits.
public class StressSceneRunner : MonoBehaviour
{
  [SerializeField] EnemyManager enemies;
  [SerializeField] PlayerStats playerStats;
  [SerializeField] PlayerInventory inventory;
  [Tooltip("Optional. When set, the report also says how the sound effects coped.")]
  [SerializeField] SfxService sfx;
  [SerializeField] List<EnemySO> roster = new List<EnemySO>();
  [SerializeField] List<WeaponDataSO> weapons = new List<WeaponDataSO>();
  [SerializeField] int targetEnemies = 300;
  [SerializeField] float warmupSeconds = 5f;
  [SerializeField] float phaseSeconds = 30f;
  [Tooltip("Units per second along the loop the player walks.")]
  [SerializeField] float walkSpeed = 3f;
  [SerializeField] float loopRadius = 12f;

  enum Phase { Warmup, EnemiesOnly, WithWeapons, Done }

  class Result
  {
    public float[] frames;
    public int count;
    public long allocTotal, allocWorst;
    public int allocFrames;
    public long enemySum;
    public int kills;
    public int sfxMaxVoices, sfxDropped, sfxPlayed;
  }

  Phase phase = Phase.Warmup;
  float phaseTime;
  int sfxDroppedAtStart, sfxPlayedAtStart;
  Result current;
  readonly Result[] results = new Result[2];
  Rigidbody2D playerBody;
  Camera view;
  Vector2 center;
  float angle;
  long lastAlloc;
  int killsThisPhase;
  float fpsText;
  string equipLog = "";

  void Start()
  {
    Application.targetFrameRate = -1;   // measure what the machine can do, not the cap
    QualitySettings.vSyncCount = 0;
    float seconds = ArgFloat("-stressSeconds", phaseSeconds);
    phaseSeconds = seconds;
    if (enemies != null && playerStats != null) enemies.SetPlayer(playerStats.transform);
    if (enemies != null) enemies.EnemyDied += _ => killsThisPhase++;
    if (playerStats != null)
    {
      playerBody = playerStats.GetComponent<Rigidbody2D>();
      center = playerStats.transform.position;
    }
    view = Camera.main;
    // The frame buffers are made once, before anything is measured.
    int capacity = Mathf.CeilToInt(phaseSeconds * 1000f) + 1000;
    for (int i = 0; i < results.Length; i++) results[i] = new Result { frames = new float[capacity] };
    lastAlloc = GC.GetAllocatedBytesForCurrentThread();
  }

  void Update()
  {
    if (phase == Phase.Done || enemies == null || roster.Count == 0) return;
    float dt = Time.unscaledDeltaTime;
    phaseTime += dt;

    long alloc = GC.GetAllocatedBytesForCurrentThread();
    long frameAlloc = alloc - lastAlloc;

    Walk(Time.deltaTime);
    KeepAlive();
    TopUp();

    if (current != null && current.count < current.frames.Length)
    {
      current.frames[current.count++] = dt;
      current.allocTotal += frameAlloc;
      if (frameAlloc > 0) current.allocFrames++;
      if (frameAlloc > current.allocWorst) current.allocWorst = frameAlloc;
      current.enemySum += enemies.ActiveCount;
      if (sfx != null)
      {
        current.sfxMaxVoices = Mathf.Max(current.sfxMaxVoices, sfx.VoicesInUse);
        current.sfxDropped = sfx.Dropped - sfxDroppedAtStart;
        current.sfxPlayed = sfx.TotalPlayed - sfxPlayedAtStart;
      }
    }
    fpsText = Mathf.Lerp(fpsText, 1f / Mathf.Max(dt, 0.0001f), 0.05f);
    Advance();
    lastAlloc = GC.GetAllocatedBytesForCurrentThread();
  }

  void Advance()
  {
    switch (phase)
    {
      case Phase.Warmup:
        if (phaseTime < warmupSeconds) return;
        Enter(Phase.EnemiesOnly, results[0]);
        break;
      case Phase.EnemiesOnly:
        if (phaseTime < phaseSeconds) return;
        results[0].kills = killsThisPhase;
        EquipEverything();
        Enter(Phase.WithWeapons, results[1]);
        break;
      case Phase.WithWeapons:
        if (phaseTime < phaseSeconds) return;
        results[1].kills = killsThisPhase;
        Finish();
        break;
    }
  }

  void Enter(Phase next, Result into)
  {
    phase = next;
    phaseTime = 0f;
    current = into;
    killsThisPhase = 0;
    if (sfx != null) { sfxDroppedAtStart = sfx.Dropped; sfxPlayedAtStart = sfx.TotalPlayed; }
    Debug.Log($"[STRESS] phase {next}");
  }

  void EquipEverything()
  {
    if (inventory == null) return;
    var sb = new StringBuilder();
    foreach (WeaponDataSO w in weapons)
    {
      bool ok = inventory.Equip(w);
      int guard = 0;
      while (inventory.Upgrade(w) && guard++ < 20) { }
      sb.Append(w != null ? w.displayName : "null").Append(ok ? " L" + inventory.LevelOf(w) : " NOT EQUIPPED").Append("; ");
    }
    equipLog = sb.ToString();
    Debug.Log("[STRESS] weapons: " + equipLog);
  }

  // The player walks a loop so the club streams and enemies keep chasing a moving target.
  void Walk(float dt)
  {
    if (playerStats == null) return;
    angle += walkSpeed / loopRadius * dt;
    Vector2 pos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * loopRadius;
    playerStats.transform.position = new Vector3(pos.x, pos.y, playerStats.transform.position.z);
    if (playerBody != null) { playerBody.position = pos; playerBody.linearVelocity = Vector2.zero; }
  }

  void KeepAlive()
  {
    if (playerStats != null && !playerStats.IsDead && playerStats.CurrentHp < playerStats.MaxHp)
      playerStats.Heal(playerStats.MaxHp);
  }

  // Refills to the target just outside the camera, a few per frame so the refill itself is not a spike.
  void TopUp()
  {
    int missing = targetEnemies - enemies.ActiveCount;
    int perFrame = phase == Phase.Warmup ? 60 : 10;
    for (int i = 0; i < missing && i < perFrame; i++)
      enemies.Spawn(roster[UnityEngine.Random.Range(0, roster.Count)], RingPoint(), 1f);
  }

  Vector2 RingPoint()
  {
    Vector2 c = view != null ? (Vector2)view.transform.position : center;
    float halfH = view != null ? view.orthographicSize : 10f;
    float halfW = view != null ? halfH * view.aspect : 18f;
    float radius = Mathf.Sqrt(halfW * halfW + halfH * halfH) + 2f;
    float a = UnityEngine.Random.value * Mathf.PI * 2f;
    return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
  }

  void Finish()
  {
    phase = Phase.Done;
    var sb = new StringBuilder();
    sb.AppendLine("Vampire Disco stress scene");
    sb.AppendLine($"date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    sb.AppendLine($"build: {(Application.isEditor ? "editor" : Debug.isDebugBuild ? "development player" : "release player")}, {Application.platform}, Unity {Application.unityVersion}");
    sb.AppendLine($"cpu: {SystemInfo.processorType} ({SystemInfo.processorCount} threads)");
    sb.AppendLine($"gpu: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB)");
    sb.AppendLine($"ram: {SystemInfo.systemMemorySize} MB");
    sb.AppendLine($"screen: {Screen.width}x{Screen.height}, vsync {QualitySettings.vSyncCount}");
    sb.AppendLine($"target: {targetEnemies} enemies, {roster.Count} types, phase length {phaseSeconds:0} s");
    sb.AppendLine("weapons: " + (equipLog.Length > 0 ? equipLog : "none"));
    Report(sb, "enemies only", results[0]);
    Report(sb, "enemies + all weapons at max level", results[1]);

    string path = ArgString("-stressOut", Path.Combine(Application.persistentDataPath, "stress-result.txt"));
    try { File.WriteAllText(path, sb.ToString()); }
    catch (Exception e) { Debug.LogError("[STRESS] could not write " + path + ": " + e.Message); }
    Debug.Log("[STRESS] result written to " + path + "\n" + sb);
    Debug.Log("[STRESS] finished");
#if UNITY_EDITOR
    UnityEditor.EditorApplication.isPlaying = false;
#else
    Application.Quit();
#endif
  }

  static void Report(StringBuilder sb, string title, Result r)
  {
    int n = r.count;
    if (n == 0) { sb.AppendLine($"[{title}] no frames measured"); return; }
    var sorted = new float[n];
    Array.Copy(r.frames, sorted, n);
    Array.Sort(sorted);
    double total = 0;
    for (int i = 0; i < n; i++) total += sorted[i];
    int slow = Mathf.Max(1, n / 100);
    double slowSum = 0;
    for (int i = n - slow; i < n; i++) slowSum += sorted[i];
    float avgFps = (float)(n / total);
    float lowFps = (float)(slow / slowSum);
    sb.AppendLine($"[{title}]");
    sb.AppendLine($"  frames {n}, average {avgFps:0.0} FPS, 1% low {lowFps:0.0} FPS, worst frame {sorted[n - 1] * 1000f:0.0} ms, median {sorted[n / 2] * 1000f:0.00} ms");
    sb.AppendLine($"  GC allocation per frame: average {r.allocTotal / (float)n:0.0} B, {r.allocFrames} of {n} frames allocate, worst frame {r.allocWorst} B");
    sb.AppendLine($"  enemies alive: average {r.enemySum / (float)n:0.0}, kills {r.kills}");
    if (r.sfxPlayed > 0 || r.sfxMaxVoices > 0) sb.AppendLine($"  sound effects: {r.sfxPlayed} played, most voices at once {r.sfxMaxVoices}, dropped {r.sfxDropped}");
    sb.AppendLine($"  verdict: {(avgFps >= 60f && lowFps >= 60f ? "60 FPS held" : avgFps >= 60f ? "average above 60, dips below" : "below 60 FPS")}");
  }

  void OnGUI()
  {
    GUI.Label(new Rect(10, 10, 600, 24), $"{phase}  {fpsText:0} FPS  enemies {(enemies != null ? enemies.ActiveCount : 0)}  {phaseTime:0}s");
  }

  static string ArgString(string name, string fallback)
  {
    string[] args = Environment.GetCommandLineArgs();
    for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
    return fallback;
  }

  static float ArgFloat(string name, float fallback) =>
    float.TryParse(ArgString(name, null), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;
}
