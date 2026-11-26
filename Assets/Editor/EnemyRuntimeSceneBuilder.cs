using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the EnemyRuntimeTest scene: player, a CD weapon, the enemy manager and two
// placeholder enemies drawn with Unity's built-in circle sprite (real art is issue #45).
public static class EnemyRuntimeSceneBuilder
{
  const string ScenePath = "Assets/Scenes/EnemyRuntimeTest.unity";
  const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
  const string CdPath = "Assets/Data/Weapons/CD.asset";
  const string PrefabDir = "Assets/Prefabs/Enemies";
  const string DataDir = "Assets/Data/Enemies";
  const int PixelsPerUnit = 32;

  [MenuItem("Tools/Build Enemy Runtime Test Scene")]
  public static void Build()
  {
    Directory.CreateDirectory(PrefabDir);
    Directory.CreateDirectory(DataDir);

    var circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
    var zombiePrefab = MakeEnemyPrefab("TestEnemy", circle, new Color(0.45f, 0.85f, 0.4f), 1.4f);
    var shooterPrefab = MakeEnemyPrefab("TestShooter", circle, new Color(0.75f, 0.5f, 1f), 1.4f);
    var shotPrefab = MakeShotPrefab("TestEnemyShot", circle);
    var gemPrefab = MakeGemPrefab("XpGem", circle);

    var zombie = MakeEnemyAsset("TestEnemy", zombiePrefab, so =>
    {
      so.id = "test_enemy";
      so.displayName = "Test enemy";
      so.hp = 10f; so.damage = 5f; so.speedPx = 40f; so.xp = 1f;   // GDD §3.5 Dancing zombie
      so.movement = EnemyMovement.Chase;
      so.attack = EnemyAttack.Contact;
      so.attackCooldown = 1f;
    });
    var shooter = MakeEnemyAsset("TestShooter", shooterPrefab, so =>
    {
      so.id = "test_shooter";
      so.displayName = "Test shooter";
      so.hp = 14f; so.damage = 6f; so.speedPx = 45f; so.xp = 3f;   // GDD §3.5 Disco skeleton numbers
      so.movement = EnemyMovement.Kite;
      so.preferredRange = 6f;
      so.attack = EnemyAttack.Ranged;
      so.attackRange = 9f;
      so.attackCooldown = 1.5f;
      so.projectile = shotPrefab;
    });

    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
    var cam = camGo.AddComponent<Camera>();
    cam.orthographic = true;
    cam.clearFlags = CameraClearFlags.SolidColor;
    cam.backgroundColor = new Color32(0x24, 0x10, 0x3F, 0xFF);   // dark violet, GDD §5.3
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
    player.GetComponent<PlayerStatsInventoryLink>().enabled = false;   // needs the item-choice screen

    var managerGo = new GameObject("Enemy Manager");
    var manager = managerGo.AddComponent<EnemyManager>();
    var mso = new SerializedObject(manager);
    mso.FindProperty("gemPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<XpGem>($"{PrefabDir}/XpGem.prefab");
    mso.ApplyModifiedPropertiesWithoutUndo();
    if (manager.GetComponent<EnemyManager>() == null || mso.FindProperty("gemPrefab").objectReferenceValue == null)
      Debug.LogError("EnemyRuntimeSceneBuilder: the XP gem prefab did not reach the enemy manager.");

    var spawnerGo = new GameObject("Enemy Test Spawner");
    var spawner = spawnerGo.AddComponent<EnemyTestSpawner>();
    var sso = new SerializedObject(spawner);
    sso.FindProperty("manager").objectReferenceValue = manager;
    sso.FindProperty("playerStats").objectReferenceValue = player.GetComponent<PlayerStats>();
    sso.FindProperty("inventory").objectReferenceValue = player.GetComponent<PlayerInventory>();
    sso.FindProperty("startWeapon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(CdPath);
    sso.FindProperty("melee").objectReferenceValue = zombie;
    sso.FindProperty("shooter").objectReferenceValue = shooter;
    sso.ApplyModifiedPropertiesWithoutUndo();

    EditorSceneManager.SaveScene(scene, ScenePath);
    AssetDatabase.SaveAssets();
    Debug.Log("EnemyRuntimeSceneBuilder: built " + ScenePath);
  }

  static Enemy MakeEnemyPrefab(string name, Sprite sprite, Color color, float scale)
  {
    var go = new GameObject(name);
    go.layer = LayerMask.NameToLayer(Enemy.LayerName);
    go.transform.localScale = new Vector3(scale, scale, 1f);
    var sr = go.AddComponent<SpriteRenderer>();
    sr.sprite = sprite;
    sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Shaders/SpriteFlash.mat");   // white hit flash
    sr.color = color;
    sr.sortingOrder = 2;
    var col = go.AddComponent<CircleCollider2D>();
    col.isTrigger = true;
    col.radius = 0.32f;
    var rb = go.AddComponent<Rigidbody2D>();
    rb.bodyType = RigidbodyType2D.Kinematic;
    var enemy = go.AddComponent<Enemy>();
    var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
    Object.DestroyImmediate(go);
    return prefab.GetComponent<Enemy>();
  }

  static EnemyProjectile MakeShotPrefab(string name, Sprite sprite)
  {
    var go = new GameObject(name);
    go.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
    var sr = go.AddComponent<SpriteRenderer>();
    sr.sprite = sprite;
    sr.color = new Color32(0xFF, 0x2E, 0x93, 0xFF);   // GDD §5.3: enemy projectiles are neon pink
    sr.sortingOrder = 3;
    go.AddComponent<EnemyProjectile>();
    var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
    Object.DestroyImmediate(go);
    return prefab.GetComponent<EnemyProjectile>();
  }

  static XpGem MakeGemPrefab(string name, Sprite sprite)
  {
    var go = new GameObject(name);
    go.transform.localScale = new Vector3(0.3f, 0.3f, 1f);
    var sr = go.AddComponent<SpriteRenderer>();
    sr.sprite = sprite;
    sr.color = new Color32(0x19, 0xD3, 0xF3, 0xFF);   // GDD §5.3: XP is cyan
    sr.sortingOrder = 1;
    go.AddComponent<XpGem>();
    var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
    Object.DestroyImmediate(go);
    return prefab.GetComponent<XpGem>();
  }

  static EnemySO MakeEnemyAsset(string name, Enemy prefab, System.Action<EnemySO> fill)
  {
    string path = $"{DataDir}/{name}.asset";
    var so = AssetDatabase.LoadAssetAtPath<EnemySO>(path);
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
