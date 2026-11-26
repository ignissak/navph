using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the SfxTest scene: the wave system without a club, a player with room for every weapon and
// the SfxService. Tools > Add SFX To Game Scenes puts the service into the full run (SemiFinal).
public static class SfxSceneBuilder
{
  const string ScenePath = "Assets/Scenes/SfxTest.unity";
  const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
  const string CdPath = "Assets/Data/Weapons/CD.asset";
  const string WaveConfigPath = "Assets/Data/Waves/WaveConfig.asset";
  const string SfxConfigPath = "Assets/Data/Audio/SfxConfig.asset";
  const string GemPath = "Assets/Prefabs/Enemies/XpGem.prefab";
  const string PrefabPath = "Assets/Prefabs/SfxService.prefab";
  const int PixelsPerUnit = 32;

  [MenuItem("Tools/Build SFX Test Scene")]
  public static void Build()
  {
    if (AssetDatabase.LoadAssetAtPath<SfxConfigSO>(SfxConfigPath) == null)
      SfxGenerator.Generate();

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
    // One slot per weapon so every weapon can be carried at once; the inventory sizes its slots in Awake.
    var config = Load<SfxConfigSO>(SfxConfigPath);
    var iso = new SerializedObject(player.GetComponent<PlayerInventory>());
    iso.FindProperty("activeItemsSlotCount").intValue = Mathf.Max(config.weapons.Count, 6);
    iso.ApplyModifiedPropertiesWithoutUndo();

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

    var sfx = new GameObject("Sfx Service").AddComponent<SfxService>();
    var sso = new SerializedObject(sfx);
    sso.FindProperty("config").objectReferenceValue = Load<SfxConfigSO>(SfxConfigPath);
    sso.ApplyModifiedPropertiesWithoutUndo();

    foreach (var (so, field) in new[] { (sso, "config"), (wso, "config"), (wso, "spawner") })
      if (so.FindProperty(field).objectReferenceValue == null)
        Debug.LogError($"SfxSceneBuilder: '{field}' is empty after wiring.");

    EditorSceneManager.SaveScene(scene, ScenePath);
    AssetDatabase.SaveAssets();
    Debug.Log("SfxSceneBuilder: built " + ScenePath);
  }

  // Puts the sound effects into the real run. Safe to run twice; the service finds everything itself.
  [MenuItem("Tools/Add SFX To Game Scenes")]
  public static void AddToGameScenes()
  {
    var go = new GameObject("Sfx Service");
    var svc = go.AddComponent<SfxService>();
    var so = new SerializedObject(svc);
    so.FindProperty("config").objectReferenceValue = Load<SfxConfigSO>(SfxConfigPath);
    so.ApplyModifiedPropertiesWithoutUndo();
    PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
    Object.DestroyImmediate(go);

    var scene = EditorSceneManager.OpenScene("Assets/Scenes/SemiFinal.unity", OpenSceneMode.Single);
    if (Object.FindAnyObjectByType<SfxService>() != null)
    {
      Debug.Log("SfxSceneBuilder: SemiFinal already has sound effects.");
      return;
    }
    PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabPath));
    EditorSceneManager.MarkSceneDirty(scene);
    EditorSceneManager.SaveScene(scene);
    Debug.Log("SfxSceneBuilder: added sound effects to SemiFinal");
  }

  static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);
}
