using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the CameraInfiniteMapTest scene from the floor art in Assets/Sprites/World.
public static class CameraInfiniteMapSceneBuilder
{
    const string SpriteDir = "Assets/Sprites/World";
    const string ScenePath = "Assets/Scenes/CameraInfiniteMapTest.unity";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    const int PixelsPerUnit = 32;
    const int CellSize = 32;

    [MenuItem("Tools/Build Camera & Infinite Map Test Scene")]
    public static void Build()
    {
        var floor = SliceSheet("disco_floor_BW");
        var props = new List<Sprite>();
        props.AddRange(SliceSheet("table"));
        props.AddRange(SliceSheet("bar_stool"));

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0x12, 0x08, 0x1F, 0xFF);   // GDD 5.3 dark base
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<UniversalAdditionalCameraData>();
        var ppc = camGo.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = PixelsPerUnit;
        ppc.refResolutionX = 1920;
        ppc.refResolutionY = 1080;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;   // always show the 1920x1080 view, a bigger window must not reveal more world
        camGo.AddComponent<CameraFollow>();

        var lightGo = new GameObject("Global Light 2D");
        lightGo.AddComponent<Light2D>().lightType = Light2D.LightType.Global;

        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
        player.transform.position = Vector3.zero;
        // Needs the item-choice UI, which this camera scene does not have.
        player.GetComponent<PlayerStatsInventoryLink>().enabled = false;

        var floorGo = new GameObject("Infinite Floor");
        var so = new SerializedObject(floorGo.AddComponent<InfiniteFloor>());
        SetSprites(so.FindProperty("floorVariants"), floor);
        SetSprites(so.FindProperty("propSprites"), props);
        so.FindProperty("floorTint").colorValue = new Color(0.62f, 0.4f, 0.95f, 1f);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("CameraInfiniteMapSceneBuilder: built " + ScenePath);
    }

    static void SetSprites(SerializedProperty list, IReadOnlyList<Sprite> sprites)
    {
        list.arraySize = sprites.Count;
        for (int i = 0; i < sprites.Count; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    // Imports a horizontal strip of 32 px cells as pixel-art sprites and returns one sprite per cell.
    static List<Sprite> SliceSheet(string name)
    {
        string path = $"{SpriteDir}/{name}.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;   // required for Tiled draw mode
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        int cells = tex.width / CellSize;
        var rects = new SpriteRect[cells];
        for (int i = 0; i < cells; i++)
        {
            rects[i] = new SpriteRect
            {
                name = $"{name}_{i}",
                rect = new Rect(i * CellSize, 0, CellSize, CellSize),
                pivot = new Vector2(0.5f, 0.5f),
                alignment = SpriteAlignment.Center,
                spriteID = GUID.Generate()
            };
        }
        provider.SetSpriteRects(rects);
        provider.Apply();
        importer.SaveAndReimport();

        var sprites = new List<Sprite>();
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            if (obj is Sprite s) sprites.Add(s);
        sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return sprites;
    }
}
