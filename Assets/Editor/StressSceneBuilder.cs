using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the StressScene (#46): the generated club, the player and 300 chasing enemies of all
// five regular types. StressSceneRunner holds the crowd and writes the frame-time report.
public static class StressSceneBuilder
{
  public const string ScenePath = "Assets/Scenes/StressScene.unity";
  const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
  const string SettingsPath = "Assets/Data/Club/RoomSettings.asset";
  const string TileSetPath = "Assets/Data/Club/ClubTileSet.asset";
  const string EnemyDir = "Assets/Data/Enemies";
  const string PrefabDir = "Assets/Prefabs/Enemies";
  const string WeaponDir = "Assets/Data/Weapons";
  const string SfxPrefabPath = "Assets/Prefabs/SfxService.prefab";
  const int PixelsPerUnit = 32;

  [MenuItem("Tools/Build Stress Scene")]
  public static void Build()
  {
    var roster = new List<EnemySO>();
    var enemyPaths = new List<string>();
    var weaponPaths = new List<string>();
    foreach (string name in new[] { "DancingZombie", "Bat", "DrunkFriend", "DiscoSkeleton", "Spider" })
    {
      var so = Load<EnemySO>($"{EnemyDir}/{name}.asset");
      if (so == null) { Debug.LogError($"StressSceneBuilder: {EnemyDir}/{name}.asset is missing."); return; }
      roster.Add(so);
      enemyPaths.Add($"{EnemyDir}/{name}.asset");
    }
    var weapons = new List<WeaponDataSO>();
    foreach (string name in new[] { "CD", "BoomBox", "Broom", "DiscoBall", "GlassBottle", "Guitar" })
    {
      var w = Load<WeaponDataSO>($"{WeaponDir}/{name}.asset");
      if (w == null) { Debug.LogError($"StressSceneBuilder: {WeaponDir}/{name}.asset is missing."); return; }
      weapons.Add(w);
      weaponPaths.Add($"{WeaponDir}/{name}.asset");
    }

    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
    var cam = camGo.AddComponent<Camera>();
    cam.orthographic = true;
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.backgroundColor = new Color32(0x12, 0x08, 0x1F, 0xFF);
    cam.transparencySortMode = TransparencySortMode.CustomAxis;
    cam.transparencySortAxis = new Vector3(0f, 1f, 0f);
    camGo.AddComponent<UniversalAdditionalCameraData>();
    var ppc = camGo.AddComponent<PixelPerfectCamera>();
    ppc.assetsPPU = PixelsPerUnit;
    ppc.refResolutionX = 1920;
    ppc.refResolutionY = 1080;
    ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
    camGo.AddComponent<CameraFollow>();
    camGo.AddComponent<AudioListener>();   // without a listener nothing is heard and the sound cost is not measured

    var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
    light.lightType = Light2D.LightType.Global;
    light.intensity = 0.45f;
    light.color = new Color(0.55f, 0.5f, 0.85f);

    var settings = Load<RoomSettings>(SettingsPath);
    var world = new ClubWorld(settings);
    var start = world.FindSpawnTile(world.RoomAtCell(0, 0));
    var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PlayerPrefabPath));
    player.transform.position = new Vector3(start.x + 0.5f, start.y + 0.5f, 0f);
    player.GetComponent<PlayerStatsInventoryLink>().enabled = false;   // needs the item-choice screen
    // One slot per weapon so all six can be carried at once; the inventory sizes its slots in Awake.
    var iso = new SerializedObject(player.GetComponent<PlayerInventory>());
    iso.FindProperty("activeItemsSlotCount").intValue = weapons.Count;
    iso.ApplyModifiedPropertiesWithoutUndo();
    camGo.transform.position = new Vector3(start.x + 0.5f, start.y + 0.5f, -10f);

    var streamer = new GameObject("Club Streamer").AddComponent<ClubStreamer>();
    var sso = new SerializedObject(streamer);
    sso.FindProperty("settings").objectReferenceValue = settings;
    sso.FindProperty("tiles").objectReferenceValue = Load<ClubTileSet>(TileSetPath);
    sso.ApplyModifiedPropertiesWithoutUndo();

    var manager = new GameObject("Enemy Manager").AddComponent<EnemyManager>();
    var mso = new SerializedObject(manager);
    mso.FindProperty("gemPrefab").objectReferenceValue = Load<XpGem>($"{PrefabDir}/XpGem.prefab");
    mso.ApplyModifiedPropertiesWithoutUndo();

    // The sound effects run too, so the measurement includes their cost (voices, GC).
    var sfxPrefab = Load<GameObject>(SfxPrefabPath);
    SfxService sfx = sfxPrefab != null ? ((GameObject)PrefabUtility.InstantiatePrefab(sfxPrefab)).GetComponent<SfxService>() : null;
    if (sfx == null) Debug.LogWarning("StressSceneBuilder: no SfxService prefab, sound effects are not part of the measurement.");

    var runner = new GameObject("Stress Runner").AddComponent<StressSceneRunner>();
    var rso = new SerializedObject(runner);
    rso.FindProperty("enemies").objectReferenceValue = manager;
    rso.FindProperty("playerStats").objectReferenceValue = player.GetComponent<PlayerStats>();
    rso.FindProperty("inventory").objectReferenceValue = player.GetComponent<PlayerInventory>();
    rso.FindProperty("sfx").objectReferenceValue = sfx;
    // Reload by path: the instances loaded before NewScene are stale and would save as empty references.
    Fill(rso.FindProperty("roster"), enemyPaths.ConvertAll(x => Load<EnemySO>(x)));
    Fill(rso.FindProperty("weapons"), weaponPaths.ConvertAll(x => Load<WeaponDataSO>(x)));
    rso.ApplyModifiedPropertiesWithoutUndo();
    if (rso.FindProperty("roster").GetArrayElementAtIndex(0).objectReferenceValue == null || rso.FindProperty("weapons").GetArrayElementAtIndex(0).objectReferenceValue == null)
      Debug.LogError("StressSceneBuilder: roster or weapons are empty after wiring.");
    foreach (string field in new[] { "enemies", "playerStats", "inventory" })
      if (rso.FindProperty(field).objectReferenceValue == null)
        Debug.LogError($"StressSceneBuilder: Stress Runner '{field}' is empty after wiring.");

    EditorSceneManager.SaveScene(scene, ScenePath);
    AssetDatabase.SaveAssets();
    Debug.Log("StressSceneBuilder: built " + ScenePath);
  }

  static void Fill<T>(SerializedProperty list, List<T> items) where T : UnityEngine.Object
  {
    list.arraySize = items.Count;
    for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
  }

  static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);
}
