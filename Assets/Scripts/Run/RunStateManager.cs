using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum RunState
{
  Playing,
  Won,
  Lost
}

// What the end-of-run screen shows (GDD §6.1).
public readonly struct RunSummary
{
  public readonly bool Won;
  public readonly int Wave;
  public readonly int TotalWaves;
  public readonly int Level;
  public readonly float RunTime;
  public readonly int? Score; // TODO(#36): null until the score system lands

  public RunSummary(bool won, int wave, int totalWaves, int level, float runTime, int? score)
  {
    Won = won;
    Wave = wave;
    TotalWaves = totalWaves;
    Level = level;
    RunTime = runTime;
    Score = score;
  }
}

// Owns the outcome of a run (GDD §3.8): the player's death loses it, the wave-30 boss wins it.
// Whichever comes first ends the run once; the other is ignored. On the end the game pauses
// and stays paused until Play again or Menu, which reload a scene so nothing leaks into the next run.
public class RunStateManager : MonoBehaviour
{
  [SerializeField] WaveManager waves;
  [SerializeField] PlayerStats player;
  [Tooltip("Scene loaded by Menu. Until the main menu exists (#37) the current scene reloads instead.")]
  [SerializeField] string menuScene = "MainMenu";

  PlayerMovement movement;

  public RunState State { get; private set; } = RunState.Playing;
  public bool IsOver => State != RunState.Playing;
  public RunSummary Summary { get; private set; }

  public event Action<RunSummary> RunEnded; // once per run

  void Awake()
  {
    if (waves == null) waves = FindAnyObjectByType<WaveManager>();
    if (player == null) player = FindAnyObjectByType<PlayerStats>();
    if (player != null) movement = player.GetComponent<PlayerMovement>();
    if (waves == null || player == null)
      Debug.LogError("RunStateManager: needs a WaveManager and the player's PlayerStats.", this);
  }

  void OnEnable()
  {
    if (player != null) player.Died += OnPlayerDied;
    if (waves != null) waves.RunWon += OnRunWon;
  }

  void OnDisable()
  {
    if (player != null) player.Died -= OnPlayerDied;
    if (waves != null) waves.RunWon -= OnRunWon;
  }

  void OnDestroy() => PauseManager.Resume(this);

  void OnPlayerDied() => End(RunState.Lost);

  void OnRunWon() => End(RunState.Won);

  void End(RunState result)
  {
    if (IsOver) return;
    State = result;
    Summary = new RunSummary(
      result == RunState.Won,
      waves != null ? waves.CurrentWave : 0,
      waves != null ? waves.TotalWaves : 0,
      player != null ? player.Level : 0,
      waves != null ? waves.RunTime : 0f,
      null);

    PauseManager.Pause(this);
    // timeScale 0 already stops movement; this also keeps the sprite from turning on input.
    if (movement != null) movement.enabled = false;
    RunEnded?.Invoke(Summary);
  }

  // A fresh copy of this scene: new player, inventory, waves and pools. Runs the weapon pick again.
  public void PlayAgain() => Load(SceneManager.GetActiveScene());

  public void GoToMenu()
  {
    if (!string.IsNullOrEmpty(menuScene) && Application.CanStreamedLevelBeLoaded(menuScene))
    {
      PauseManager.ResetAll();
      SceneManager.LoadScene(menuScene);
      return;
    }
    Debug.LogWarning($"RunStateManager: menu scene '{menuScene}' is not in the build settings, restarting the run.", this);
    PlayAgain();
  }

  static void Load(Scene scene)
  {
    // Static pause sources survive a scene load; a clean run starts unpaused at timeScale 1.
    PauseManager.ResetAll();
    if (scene.buildIndex >= 0)
    {
      SceneManager.LoadScene(scene.buildIndex);
      return;
    }
#if UNITY_EDITOR
    // Test scenes are not in the build settings; the editor can still load them by path.
    UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
      scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
    Debug.LogError($"RunStateManager: scene '{scene.name}' is not in the build settings.");
#endif
  }
}
