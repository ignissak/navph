using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the MusicTest scene: the wave system without a club (the music only needs wave and boss
// events), the player with a CD and the MusicController with its debug panel.
public static class MusicSceneBuilder
{
  const string ScenePath = "Assets/Scenes/MusicTest.unity";
  const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
  const string CdPath = "Assets/Data/Weapons/CD.asset";
  const string WaveConfigPath = "Assets/Data/Waves/WaveConfig.asset";
  const string MusicConfigPath = "Assets/Data/Audio/MusicConfig.asset";
  const string GemPath = "Assets/Prefabs/Enemies/XpGem.prefab";
  const int PixelsPerUnit = 32;

  [MenuItem("Tools/Build Music Test Scene")]
  public static void Build()
  {
    if (AssetDatabase.LoadAssetAtPath<MusicConfigSO>(MusicConfigPath) == null)
      MusicStemGenerator.Generate();

    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
    var cam = camGo.AddComponent<Camera>();
    cam.orthographic = true;
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.backgroundColor = new Color32(0x12, 0x08, 0x1F, 0xFF);
    camGo.AddComponent<UniversalAdditionalCameraData>();
    camGo.AddComponent<AudioListener>();
    var ppc = camGo.AddComponent<PixelPerfectCamera>();
    ppc.assetsPPU = PixelsPerUnit;
    ppc.refResolutionX = 1920;
    ppc.refResolutionY = 1080;
    camGo.AddComponent<CameraFollow>();
    camGo.transform.position = new Vector3(0f, 0f, -10f);

    var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
    light.lightType = Light2D.LightType.Global;
    light.intensity = 0.8f;

    var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PlayerPrefabPath));
    player.transform.position = Vector3.zero;
    player.GetComponent<PlayerStatsInventoryLink>().enabled = false;   // needs the item-choice screen

    var manager = new GameObject("Enemy Manager").AddComponent<EnemyManager>();
    var mso = new SerializedObject(manager);
    mso.FindProperty("gemPrefab").objectReferenceValue = Load<XpGem>(GemPath);
    mso.ApplyModifiedPropertiesWithoutUndo();

    var spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
    var spo = new SerializedObject(spawner);
    spo.FindProperty("enemies").objectReferenceValue = manager;
    spo.ApplyModifiedPropertiesWithoutUndo();

    var waves = new GameObject("Wave Manager").AddComponent<WaveManager>();
    var wso = new SerializedObject(waves);
    wso.FindProperty("config").objectReferenceValue = Load<WaveConfigSO>(WaveConfigPath);
    wso.FindProperty("enemies").objectReferenceValue = manager;
    wso.FindProperty("spawner").objectReferenceValue = spawner;
    wso.ApplyModifiedPropertiesWithoutUndo();

    var hud = new GameObject("Wave HUD").AddComponent<WaveHUD>();
    var hso = new SerializedObject(hud);
    hso.FindProperty("waves").objectReferenceValue = waves;
    hso.ApplyModifiedPropertiesWithoutUndo();

    var controls = new GameObject("Wave Test Controls").AddComponent<WaveTestControls>();
    var cso = new SerializedObject(controls);
    cso.FindProperty("waves").objectReferenceValue = waves;
    cso.FindProperty("enemies").objectReferenceValue = manager;
    cso.FindProperty("playerStats").objectReferenceValue = player.GetComponent<PlayerStats>();
    cso.FindProperty("inventory").objectReferenceValue = player.GetComponent<PlayerInventory>();
    cso.FindProperty("startWeapon").objectReferenceValue = Load<WeaponDataSO>(CdPath);
    cso.ApplyModifiedPropertiesWithoutUndo();

    var music = new GameObject("Music Controller").AddComponent<MusicController>();
    var muso = new SerializedObject(music);
    muso.FindProperty("config").objectReferenceValue = Load<MusicConfigSO>(MusicConfigPath);
    muso.FindProperty("waves").objectReferenceValue = waves;
    muso.ApplyModifiedPropertiesWithoutUndo();

    var dbg = new GameObject("Music Debug HUD").AddComponent<MusicDebugHud>();
    var dso = new SerializedObject(dbg);
    dso.FindProperty("music").objectReferenceValue = music;
    dso.FindProperty("config").objectReferenceValue = Load<MusicConfigSO>(MusicConfigPath);
    dso.ApplyModifiedPropertiesWithoutUndo();

    foreach (var (so, field) in new[] { (muso, "config"), (muso, "waves"), (dso, "music"), (dso, "config"), (wso, "config") })
      if (so.FindProperty(field).objectReferenceValue == null)
        Debug.LogError($"MusicSceneBuilder: '{field}' is empty after wiring.");

    EditorSceneManager.SaveScene(scene, ScenePath);
    AssetDatabase.SaveAssets();
    Debug.Log("MusicSceneBuilder: built " + ScenePath);
  }

  static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);
}
