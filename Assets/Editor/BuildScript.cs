using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// One menu item (or one command line) per platform; output goes to Builds/<platform>/, which git ignores.
//   Unity.exe -batchmode -nographics -projectPath Game -executeMethod BuildScript.Windows -logFile build.log
// The StressScene variant puts the stress scene first and builds a development player, so the
// profiler and the frame report can be used on the real machine.
public static class BuildScript
{
  const string Root = "Builds";
  const string Name = "VampireDisco";

  // A release player ships only the menu and the game; the test scenes in Build Settings stay for the editor.
  static readonly string[] ReleaseScenes =
  {
    "Assets/Scenes/main-menu-test.unity",
    "Assets/Scenes/SemiFinal.unity",
  };

  [MenuItem("Tools/Build/Windows")]
  public static void Windows() => Run(BuildTarget.StandaloneWindows64, "Windows", Name + ".exe", false);

  [MenuItem("Tools/Build/macOS")]
  public static void MacOS() => Run(BuildTarget.StandaloneOSX, "macOS", Name + ".app", false);

  [MenuItem("Tools/Build/Linux")]
  public static void Linux() => Run(BuildTarget.StandaloneLinux64, "Linux", Name + ".x86_64", false);

  [MenuItem("Tools/Build/Windows (stress scene)")]
  public static void WindowsStress() => Run(BuildTarget.StandaloneWindows64, "WindowsStress", Name + ".exe", true);

  [MenuItem("Tools/Build/All platforms")]
  public static void All()
  {
    Windows();
    MacOS();
    Linux();
  }

  static void Run(BuildTarget target, string folder, string file, bool stress)
  {
    var scenes = stress
      ? EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList()
      : ReleaseScenes.Where(File.Exists).ToList();
    if (stress)
    {
      scenes.Remove(StressSceneBuilder.ScenePath);
      scenes.Insert(0, StressSceneBuilder.ScenePath);   // the first scene is the one the player starts in
    }
    if (scenes.Count == 0) { Fail($"no scenes to build for {folder}"); return; }

    var options = new BuildPlayerOptions
    {
      scenes = scenes.ToArray(),
      target = target,
      targetGroup = BuildPipeline.GetBuildTargetGroup(target),
      locationPathName = Path.Combine(Root, folder, file),
      options = stress ? BuildOptions.Development : BuildOptions.None,
    };
    if (!BuildPipeline.IsBuildTargetSupported(options.targetGroup, target))
    {
      Fail($"{target} is not supported by this editor install (add the build module in Unity Hub)");
      return;
    }

    Directory.CreateDirectory(Path.GetDirectoryName(options.locationPathName));
    BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
    Debug.Log($"BuildScript: {folder} {summary.result}, {summary.totalErrors} errors, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime:g}");
    if (summary.result != BuildResult.Succeeded) Fail($"{folder} build failed");
  }

  static void Fail(string message)
  {
    Debug.LogError("BuildScript: " + message);
    if (Application.isBatchMode) EditorApplication.Exit(1);
  }
}
