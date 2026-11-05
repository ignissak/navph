using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Creates the three passive items of GDD §8.2 as assets, registers them in the player's passive
// pool and builds the PassiveItemsTest scene (plain floor, player with a CD, gems to collect).
public static class PassiveItemsSceneBuilder
{
  const string ScenePath = "Assets/Scenes/PassiveItemsTest.unity";
  const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
  const string CdPath = "Assets/Data/Weapons/CD.asset";
  const string GemPrefabPath = "Assets/Prefabs/Enemies/XpGem.prefab";
  const string DataDir = "Assets/Data/Passives";
  const int PixelsPerUnit = 32;

  [MenuItem("Tools/Build Passive Items Test Scene")]
  public static void Build()
  {
    Directory.CreateDirectory(DataDir);

    // Level values are totals at that level (PassiveLevel), so level 2 of Magnet holds +100 %.
    var magnet = MakeItem("Magnet", "magnet", "Magnet",
      "Pulls XP gems from farther away.",
      Levels(3, l => new PassiveLevel { magnetBonus = 0.5f * l, upgradeText = $"+50% XP pickup radius (total +{50 * l}%)." }));
    var shoes = MakeItem("PlatformShoes", "platform_shoes", "Platform Shoes",
      "Move 10% faster.",
      Levels(3, l => new PassiveLevel { moveSpeedBonus = 0.1f * l, upgradeText = $"+10% movement speed (total +{10 * l}%)." }));
    var drink = MakeItem("EnergyDrink", "energy_drink", "Energy Drink",
      "Weapons attack 5% more often.",
      Levels(4, l => new PassiveLevel { intervalBonus = -0.05f * l, upgradeText = $"-5% attack interval (total -{5 * l}%)." }));

    AddToPlayerPool(magnet, shoes, drink);

    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
    var cam = camGo.AddComponent<Camera>();
    cam.orthographic = true;
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.backgroundColor = new Color32(0x24, 0x10, 0x3F, 0xFF);   // dark violet, GDD 5.3
    camGo.transform.position = new Vector3(0f, 0f, -10f);
    camGo.AddComponent<UniversalAdditionalCameraData>();
    var ppc = camGo.AddComponent<PixelPerfectCamera>();
    ppc.assetsPPU = PixelsPerUnit;
    ppc.refResolutionX = 1920;
    ppc.refResolutionY = 1080;
    ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
    camGo.AddComponent<CameraFollow>();

    new GameObject("Global Light 2D").AddComponent<Light2D>().lightType = Light2D.LightType.Global;

    var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
    player.transform.position = Vector3.zero;
    // The choice screen is not needed here: the link still hands the passive bonuses to the player.

    var managerGo = new GameObject("Enemy Manager");
    var manager = managerGo.AddComponent<EnemyManager>();
    var mso = new SerializedObject(manager);
    mso.FindProperty("gemPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<XpGem>(GemPrefabPath);
    mso.ApplyModifiedPropertiesWithoutUndo();

    var controls = new GameObject("Passive Test Controls").AddComponent<PassiveTestControls>();
    var cso = new SerializedObject(controls);
    cso.FindProperty("inventory").objectReferenceValue = player.GetComponent<PlayerInventory>();
    cso.FindProperty("stats").objectReferenceValue = player.GetComponent<PlayerStats>();
    cso.FindProperty("movement").objectReferenceValue = player.GetComponent<PlayerMovement>();
    cso.FindProperty("enemies").objectReferenceValue = manager;
    cso.FindProperty("startWeapon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(CdPath);
    // Reload by path: the instances made above are stale once NewScene has run.
    cso.FindProperty("magnet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PassiveItemSO>($"{DataDir}/Magnet.asset");
    cso.FindProperty("platformShoes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PassiveItemSO>($"{DataDir}/PlatformShoes.asset");
    cso.FindProperty("energyDrink").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PassiveItemSO>($"{DataDir}/EnergyDrink.asset");
    cso.ApplyModifiedPropertiesWithoutUndo();
    foreach (string field in new[] { "inventory", "stats", "movement", "enemies", "startWeapon", "magnet", "platformShoes", "energyDrink" })
      if (cso.FindProperty(field).objectReferenceValue == null)
        Debug.LogError($"PassiveItemsSceneBuilder: Passive Test Controls '{field}' is empty after wiring.");

    EditorSceneManager.SaveScene(scene, ScenePath);
    AssetDatabase.SaveAssets();
    Debug.Log("PassiveItemsSceneBuilder: built " + ScenePath);
  }

  static PassiveLevel[] Levels(int count, Func<int, PassiveLevel> make)
  {
    var levels = new PassiveLevel[count];
    for (int i = 0; i < count; i++) levels[i] = make(i + 1);
    return levels;
  }

  static PassiveItemSO MakeItem(string file, string id, string display, string description, PassiveLevel[] levels)
  {
    string path = $"{DataDir}/{file}.asset";
    var so = AssetDatabase.LoadAssetAtPath<PassiveItemSO>(path);
    if (so == null)
    {
      so = ScriptableObject.CreateInstance<PassiveItemSO>();
      AssetDatabase.CreateAsset(so, path);
    }
    so.id = id;
    so.displayName = display;
    so.description = description;
    so.levels = levels;
    EditorUtility.SetDirty(so);
    return so;
  }

  // Without this the level-up cards would never offer them in the real game.
  static void AddToPlayerPool(params PassiveItemSO[] items)
  {
    GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
    try
    {
      var inventory = root.GetComponent<PlayerInventory>();
      bool changed = false;
      foreach (var item in items)
        if (!inventory.passivePool.Contains(item)) { inventory.passivePool.Add(item); changed = true; }
      if (changed) PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
    }
    finally { PrefabUtility.UnloadPrefabContents(root); }
  }
}
