using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the WaveSystemTest scene: the generated club, the player with a CD, and the full
// wave system with placeholder enemies. Bosses use the GDD §3.5 numbers.
public static class WaveSystemSceneBuilder
{
  const string ScenePath = "Assets/Scenes/WaveSystemTest.unity";
  const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
  const string CdPath = "Assets/Data/Weapons/CD.asset";
  const string SettingsPath = "Assets/Data/Club/RoomSettings.asset";
  const string TileSetPath = "Assets/Data/Club/ClubTileSet.asset";
  const string EnemyDir = "Assets/Data/Enemies";
  const string PrefabDir = "Assets/Prefabs/Enemies";
  const string WaveDir = "Assets/Data/Waves";
  // The test scene has its own config with the GDD numbers, so the tuned WaveConfig.asset of the real game stays untouched.
  const string TestConfigPath = WaveDir + "/WaveSystemTestConfig.asset";
  const int PixelsPerUnit = 32;

  [MenuItem("Tools/Build Wave System Test Scene")]
  public static void Build()
  {
    Directory.CreateDirectory(WaveDir);
    EnemySO zombie = Load<EnemySO>($"{EnemyDir}/DancingZombie.asset");
    EnemySO bat = Load<EnemySO>($"{EnemyDir}/Bat.asset");
    EnemySO drunk = Load<EnemySO>($"{EnemyDir}/DrunkFriend.asset");
    EnemySO spider = Load<EnemySO>($"{EnemyDir}/Spider.asset");
    EnemySO skeleton = Load<EnemySO>($"{EnemyDir}/DiscoSkeleton.asset");
    EnemySO dj = Load<EnemySO>($"{EnemyDir}/DJ.asset");
    if (zombie == null || bat == null || drunk == null || spider == null || skeleton == null || dj == null)
    {
      Debug.LogError($"WaveSystemSceneBuilder: an enemy asset is missing in {EnemyDir} (DancingZombie, Bat, DrunkFriend, Spider, DiscoSkeleton, DJ).");
      return;
    }

    var circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
    Enemy bossPrefab = MakeBossPrefab(circle);
    EnemySO bouncer = MakeBoss("TestBossSBSkar", "SBSkar", bossPrefab, 1500f, 18f, 70f, 100f);
    EnemySO cleaner = MakeBoss("TestBossUpratovacka", "Upratovacka", bossPrefab, 3000f, 15f, 60f, 200f);

    WaveConfigSO config = Load<WaveConfigSO>(TestConfigPath);
    if (config == null)
    {
      config = ScriptableObject.CreateInstance<WaveConfigSO>();
      AssetDatabase.CreateAsset(config, TestConfigPath);
    }
    config.waveDuration = 30f; config.totalWaves = 30;
    config.baseCount = 10; config.countPerWave = 3;
    config.hpGrowthPerWave = 0.08f; config.hpGrowth = HpGrowthMode.Linear; config.damageGrowthPerWave = 0.04f;
    config.enrageAfter = 45f; config.enrageEvery = 30f; config.enrageBonus = 0.25f;
    config.spawnInterval = 0.5f; config.maxAlive = 300; config.spawnMargin = 2f;
    config.roster = new List<RosterEntry>
    {
      new RosterEntry { enemy = zombie,   minWave = 1, maxWave = 0, weight = 4f },
      new RosterEntry { enemy = bat,      minWave = 1, maxWave = 0, weight = 3f },
      new RosterEntry { enemy = drunk,    minWave = 3, maxWave = 0, weight = 1.5f },
      new RosterEntry { enemy = spider,   minWave = 7, maxWave = 0, weight = 2f },
      new RosterEntry { enemy = skeleton, minWave = 5, maxWave = 0, weight = 2f },
    };
    config.bossWaves = new List<BossWave>
    {
      new BossWave { wave = 10, boss = dj },
      new BossWave { wave = 20, boss = bouncer },
      new BossWave { wave = 30, boss = cleaner },
    };
    config.bossSpawnRateMultiplier = 0.3f;
    EditorUtility.SetDirty(config);
    AssetDatabase.SaveAssets();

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

    var spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
    var spo = new SerializedObject(spawner);
    spo.FindProperty("enemies").objectReferenceValue = manager;
    spo.FindProperty("obstacleMask").intValue = 1 << 0;   // walls and furniture are on the Default layer
    spo.ApplyModifiedPropertiesWithoutUndo();

    var waves = new GameObject("Wave Manager").AddComponent<WaveManager>();
    var wso = new SerializedObject(waves);
    wso.FindProperty("config").objectReferenceValue = Load<WaveConfigSO>(TestConfigPath);   // reload: the instance made above is stale after NewScene
    wso.FindProperty("enemies").objectReferenceValue = manager;
    wso.FindProperty("spawner").objectReferenceValue = spawner;
    wso.ApplyModifiedPropertiesWithoutUndo();
    foreach (string field in new[] { "config", "enemies", "spawner" })
      if (wso.FindProperty(field).objectReferenceValue == null)
        Debug.LogError($"WaveSystemSceneBuilder: Wave Manager '{field}' is empty after wiring.");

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

    EditorSceneManager.SaveScene(scene, ScenePath);
    AssetDatabase.SaveAssets();
    Debug.Log("WaveSystemSceneBuilder: built " + ScenePath);
  }

  static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);

  static Enemy MakeBossPrefab(Sprite sprite)
  {
    string path = $"{PrefabDir}/TestBoss.prefab";
    var go = new GameObject("TestBoss");
    go.layer = LayerMask.NameToLayer(Enemy.LayerName);
    go.transform.localScale = new Vector3(3f, 3f, 1f);   // bosses are 64 x 64 px, twice a regular enemy
    var sr = go.AddComponent<SpriteRenderer>();
    sr.sprite = sprite;
    sr.sharedMaterial = Load<Material>("Assets/Shaders/SpriteFlash.mat");   // white hit flash
    sr.color = new Color32(0xFF, 0xC9, 0x4D, 0xFF);      // gold marks a boss (GDD §5.3)
    sr.sortingOrder = 2;
    var col = go.AddComponent<CircleCollider2D>();
    col.isTrigger = true;
    col.radius = 0.32f;
    go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
    go.AddComponent<Enemy>();
    var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
    UnityEngine.Object.DestroyImmediate(go);
    var enemy = prefab.GetComponent<Enemy>();
    var so = new SerializedObject(enemy);
    so.FindProperty("bodyRadius").floatValue = 1.2f;
    so.ApplyModifiedPropertiesWithoutUndo();
    return enemy;
  }

  static EnemySO MakeBoss(string name, string display, Enemy prefab, float hp, float damage, float speedPx, float xp)
  {
    // A finished boss (BossSO, e.g. SBSkár #27) keeps its own data and prefab.
    var existing = Load<EnemySO>($"{EnemyDir}/{name}.asset");
    if (existing is BossSO) return existing;
    return MakeAsset(name, prefab, so =>
    {
      so.id = name.ToLowerInvariant(); so.displayName = display;
      so.hp = hp; so.damage = damage; so.speedPx = speedPx; so.xp = xp;
      so.isBoss = true; so.knockbackResistance = 0.95f;
      so.movement = EnemyMovement.Chase; so.attack = EnemyAttack.Contact; so.attackCooldown = 1f;
    });
  }

  static EnemySO MakeAsset(string name, Enemy prefab, Action<EnemySO> fill)
  {
    string path = $"{EnemyDir}/{name}.asset";
    var so = Load<EnemySO>(path);
    if (so == null)
    {
      so = ScriptableObject.CreateInstance<EnemySO>();
      AssetDatabase.CreateAsset(so, path);
    }
    so.prefab = prefab;
    fill(so);
    EditorUtility.SetDirty(so);
    return so;
  }
}
