using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// The pixel-perfect camera renders at 1920x1080 and then scales the picture to the Game view. In a window of another
// size the scaling is not a whole number, so one pixel wide lines (the gaps between floor tiles) get thicker and
// thinner while the view moves. Pressing Play in a test scene therefore selects a fixed 1920x1080 Game view.
[InitializeOnLoad]
static class GameViewResolution
{
    const string SizeName = "Full HD 1920x1080 (pixel-perfect)";
    static readonly string[] Scenes = { "CameraInfiniteMapTest", "BarRoomsTest" };

    static GameViewResolution() => EditorApplication.playModeStateChanged += OnPlayMode;

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        if (Array.IndexOf(Scenes, SceneManager.GetActiveScene().name) < 0) return;
        try { Apply(1920, 1080); }
        catch (Exception e) { Debug.LogWarning($"GameViewResolution: could not set the Game view size ({e.Message}); set it to 1920x1080 by hand."); }
    }

    [MenuItem("Tools/Game View/Full HD 1920x1080")]
    static void ApplyMenu() => Apply(1920, 1080);

    static void Apply(int width, int height)
    {
        var editorAsm = typeof(Editor).Assembly;
        var sizesType = editorAsm.GetType("UnityEditor.GameViewSizes");
        var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group = sizesType.GetMethod("GetGroup").Invoke(singleton, new object[] { 0 });   // 0 = Standalone
        var groupType = group.GetType();
        int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
        var getSize = groupType.GetMethod("GetGameViewSize");

        int index = -1;
        for (int i = 0; i < count && index < 0; i++)
        {
            var size = getSize.Invoke(group, new object[] { i });
            var t = size.GetType();
            if ((int)t.GetProperty("width").GetValue(size) == width && (int)t.GetProperty("height").GetValue(size) == height
                && t.GetProperty("sizeType").GetValue(size).ToString() == "FixedResolution") index = i;
        }
        if (index < 0)
        {
            var sizeType = editorAsm.GetType("UnityEditor.GameViewSize");
            var enumType = editorAsm.GetType("UnityEditor.GameViewSizeType");
            var fixedRes = Enum.Parse(enumType, "FixedResolution");
            var size = Activator.CreateInstance(sizeType, fixedRes, width, height, SizeName);
            groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
            index = count;
        }

        var gameViewType = editorAsm.GetType("UnityEditor.GameView");
        var window = EditorWindow.GetWindow(gameViewType, false, null, false);
        gameViewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(window, index);
        window.Repaint();
    }
}
