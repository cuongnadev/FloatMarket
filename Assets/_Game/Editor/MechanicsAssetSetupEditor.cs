using System.IO;
using GheGame.Game.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GheGame.Editor
{
  /// <summary>
  /// One-click v0.3.0 setup tool: configures texture importers for generated mechanics assets,
  /// creates/updates Mat_Hyacinth, Mat_BellGate, Mat_Culvert, and Mat_WaterCurrent,
  /// bakes Hyacinth/Bell/Gate/Culvert prefabs with explicit named part Transforms
  /// (Cluster_Left/Right, Bell_Base/Body, Gate_Posts/LeafLeft/LeafRight),
  /// syncs AudioLibrary (15 SFX), and wires sprAlertCurrent &amp; sprAlertGate in Gameplay.unity.
  /// </summary>
  public static class MechanicsAssetSetupEditor
  {
    private const string HyacinthAtlasPath = "Assets/_Game/Art/Models/Hyacinth/tex_hyacinth_atlas.png";
    private const string HyacinthLeftObjPath = "Assets/_Game/Art/Models/Hyacinth/Hyacinth_Left.obj";
    private const string HyacinthRightObjPath = "Assets/_Game/Art/Models/Hyacinth/Hyacinth_Right.obj";
    private const string HyacinthMatPath = "Assets/_Game/Art/Materials/Mat_Hyacinth.mat";
    private const string HyacinthPrefabPath = "Assets/_Game/Resources/Prefabs/Hyacinth.prefab";

    private const string BellGateAtlasPath = "Assets/_Game/Art/Models/Bell/tex_bell_gate_atlas.png";
    private const string BellBaseObjPath = "Assets/_Game/Art/Models/Bell/Bell_Base.obj";
    private const string BellBodyObjPath = "Assets/_Game/Art/Models/Bell/Bell_Body.obj";
    private const string GatePostsObjPath = "Assets/_Game/Art/Models/Gate/Gate_Posts.obj";
    private const string GateLeafLeftObjPath = "Assets/_Game/Art/Models/Gate/Gate_LeafLeft.obj";
    private const string GateLeafRightObjPath = "Assets/_Game/Art/Models/Gate/Gate_LeafRight.obj";
    private const string BellGateMatPath = "Assets/_Game/Art/Materials/Mat_BellGate.mat";
    private const string BellPrefabPath = "Assets/_Game/Resources/Prefabs/Bell.prefab";
    private const string GatePrefabPath = "Assets/_Game/Resources/Prefabs/Gate.prefab";

    private const string CulvertAtlasPath = "Assets/_Game/Art/Models/Culvert/tex_culvert_atlas.png";
    private const string CulvertObjPath = "Assets/_Game/Art/Models/Culvert/Culvert.obj";
    private const string CulvertMatPath = "Assets/_Game/Art/Materials/Mat_Culvert.mat";
    private const string CulvertPrefabPath = "Assets/_Game/Resources/Prefabs/Culvert.prefab";

    private const string CurrentArrowTexPath = "Assets/_Game/Resources/Sprites/Board/tex_current_arrow.png";
    private const string WaterCurrentMatPath = "Assets/_Game/Art/Materials/Mat_WaterCurrent.mat";
    private const string AlertCurrentSpritePath = "Assets/_Game/Resources/Sprites/HUD/alert_current.png";
    private const string AlertGateSpritePath = "Assets/_Game/Resources/Sprites/HUD/alert_gate.png";
    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

    public static void ApplyV030AssetsAndSceneSetup()
    {
      ConfigureTextureImporters();
      AssetDatabase.Refresh();

      Material hyacinthMat = EnsureToonAtlasMaterial(HyacinthMatPath, HyacinthAtlasPath, 0.006f);
      Material bellGateMat = EnsureToonAtlasMaterial(BellGateMatPath, BellGateAtlasPath, 0.012f);
      Material culvertMat = EnsureToonAtlasMaterial(CulvertMatPath, CulvertAtlasPath, 0.012f);
      EnsureWaterCurrentMaterial();

      BakeTwoPartPrefab(
        "Hyacinth",
        HyacinthPrefabPath,
        "Cluster_Left", HyacinthLeftObjPath, Vector3.zero,
        "Cluster_Right", HyacinthRightObjPath, Vector3.zero,
        hyacinthMat);

      BakeTwoPartPrefab(
        "Bell",
        BellPrefabPath,
        "Bell_Base", BellBaseObjPath, Vector3.zero,
        "Bell_Body", BellBodyObjPath, new Vector3(0f, 0.48f, 0f),
        bellGateMat);

      BakeThreePartPrefab(
        "Gate",
        GatePrefabPath,
        "Gate_Posts", GatePostsObjPath, Vector3.zero,
        "Gate_LeafLeft", GateLeafLeftObjPath, new Vector3(-0.35f, 0.20f, 0f),
        "Gate_LeafRight", GateLeafRightObjPath, new Vector3(0.35f, 0.20f, 0f),
        bellGateMat);

      BakeSinglePartPrefab("Culvert", CulvertObjPath, CulvertPrefabPath, culvertMat);

      AudioAssetSetupEditor.SyncAudioLibrary(verbose: true);
      WireGameplayRunnerAlertSprites();

      AssetDatabase.SaveAssets();
      AssetDatabase.Refresh();

      Debug.Log("[MechanicsAssetSetupEditor] v0.3.0 Assets & Scene Setup complete.");
      ShopSceneBuilderEditor.VerifyPrefabAndSceneWiring();
    }

    private static void ConfigureTextureImporters()
    {
      ConfigureAtlasImporter(HyacinthAtlasPath);
      ConfigureAtlasImporter(BellGateAtlasPath);
      ConfigureAtlasImporter(CulvertAtlasPath);

      if (AssetImporter.GetAtPath(CurrentArrowTexPath) is TextureImporter arrowImp)
      {
        arrowImp.textureType = TextureImporterType.Default;
        arrowImp.maxTextureSize = 256;
        arrowImp.mipmapEnabled = false;
        arrowImp.filterMode = FilterMode.Bilinear;
        arrowImp.wrapMode = TextureWrapMode.Repeat;
        arrowImp.alphaIsTransparency = true;
        arrowImp.SaveAndReimport();
      }

      ConfigureAlertSpriteImporter(AlertCurrentSpritePath);
      ConfigureAlertSpriteImporter(AlertGateSpritePath);
    }

    private static void ConfigureAtlasImporter(string path)
    {
      if (!(AssetImporter.GetAtPath(path) is TextureImporter atlasImp)) return;

      atlasImp.textureType = TextureImporterType.Default;
      atlasImp.maxTextureSize = 512;
      atlasImp.mipmapEnabled = true;
      atlasImp.filterMode = FilterMode.Bilinear;
      atlasImp.wrapMode = TextureWrapMode.Clamp;
      atlasImp.textureCompression = TextureImporterCompression.Compressed;

      TextureImporterPlatformSettings android = atlasImp.GetPlatformTextureSettings("Android");
      android.overridden = true;
      android.maxTextureSize = 512;
      android.format = TextureImporterFormat.ASTC_8x8;
      atlasImp.SetPlatformTextureSettings(android);
      atlasImp.SaveAndReimport();
    }

    private static void ConfigureAlertSpriteImporter(string path)
    {
      if (!(AssetImporter.GetAtPath(path) is TextureImporter alertImp)) return;

      alertImp.textureType = TextureImporterType.Sprite;
      alertImp.spriteImportMode = SpriteImportMode.Single;
      alertImp.maxTextureSize = 256;
      alertImp.mipmapEnabled = false;
      alertImp.filterMode = FilterMode.Bilinear;
      alertImp.wrapMode = TextureWrapMode.Clamp;
      alertImp.alphaIsTransparency = true;
      alertImp.SaveAndReimport();
    }

    private static Material EnsureToonAtlasMaterial(string matPath, string atlasPath, float outlineWidth)
    {
      Shader toonShader = Shader.Find("FloatMarket/ToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit");
      Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
      if (mat == null)
      {
        mat = new Material(toonShader);
        EnsureParentFolder(matPath);
        AssetDatabase.CreateAsset(mat, matPath);
      }
      else
      {
        mat.shader = toonShader;
      }

      Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
      if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", atlas);
      if (mat.HasProperty("_UseTexture")) mat.SetFloat("_UseTexture", 1f);
      if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
      if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", outlineWidth);
      EditorUtility.SetDirty(mat);
      return mat;
    }

    private static void EnsureWaterCurrentMaterial()
    {
      Shader currentShader = Shader.Find("FloatMarket/WaterCurrent");
      if (currentShader == null)
      {
        Debug.LogWarning("[MechanicsAssetSetupEditor] Shader 'FloatMarket/WaterCurrent' not found.");
        return;
      }

      Material mat = AssetDatabase.LoadAssetAtPath<Material>(WaterCurrentMatPath);
      if (mat == null)
      {
        mat = new Material(currentShader);
        EnsureParentFolder(WaterCurrentMatPath);
        AssetDatabase.CreateAsset(mat, WaterCurrentMatPath);
      }
      else
      {
        mat.shader = currentShader;
      }

      Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CurrentArrowTexPath);
      if (tex != null && mat.HasProperty("_MainTex"))
      {
        mat.SetTexture("_MainTex", tex);
      }
      if (mat.HasProperty("_ScrollSpeed")) mat.SetFloat("_ScrollSpeed", 1.25f);
      if (mat.HasProperty("_PulseSpeed")) mat.SetFloat("_PulseSpeed", 2.4f);
      EditorUtility.SetDirty(mat);
    }

    private static void BakeTwoPartPrefab(
      string rootName,
      string prefabPath,
      string partAName,
      string partAObjPath,
      Vector3 partALocalPos,
      string partBName,
      string partBObjPath,
      Vector3 partBLocalPos,
      Material mat)
    {
      GameObject assetA = AssetDatabase.LoadAssetAtPath<GameObject>(partAObjPath);
      GameObject assetB = AssetDatabase.LoadAssetAtPath<GameObject>(partBObjPath);
      if (assetA == null || assetB == null)
      {
        Debug.LogWarning($"[MechanicsAssetSetupEditor] Missing part mesh(es) for {rootName}: {partAObjPath}, {partBObjPath}");
        return;
      }

      EnsureParentFolder(prefabPath);
      GameObject root = new GameObject(rootName);

      GameObject partA = Object.Instantiate(assetA, root.transform, false);
      partA.name = partAName;
      partA.transform.localPosition = partALocalPos;
      ApplyMaterial(partA, mat);

      GameObject partB = Object.Instantiate(assetB, root.transform, false);
      partB.name = partBName;
      partB.transform.localPosition = partBLocalPos;
      ApplyMaterial(partB, mat);

      PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
      Object.DestroyImmediate(root);
    }

    private static void BakeThreePartPrefab(
      string rootName,
      string prefabPath,
      string partAName,
      string partAObjPath,
      Vector3 partALocalPos,
      string partBName,
      string partBObjPath,
      Vector3 partBLocalPos,
      string partCName,
      string partCObjPath,
      Vector3 partCLocalPos,
      Material mat)
    {
      GameObject assetA = AssetDatabase.LoadAssetAtPath<GameObject>(partAObjPath);
      GameObject assetB = AssetDatabase.LoadAssetAtPath<GameObject>(partBObjPath);
      GameObject assetC = AssetDatabase.LoadAssetAtPath<GameObject>(partCObjPath);
      if (assetA == null || assetB == null || assetC == null)
      {
        Debug.LogWarning($"[MechanicsAssetSetupEditor] Missing part mesh(es) for {rootName}: {partAObjPath}, {partBObjPath}, {partCObjPath}");
        return;
      }

      EnsureParentFolder(prefabPath);
      GameObject root = new GameObject(rootName);

      GameObject partA = Object.Instantiate(assetA, root.transform, false);
      partA.name = partAName;
      partA.transform.localPosition = partALocalPos;
      ApplyMaterial(partA, mat);

      GameObject partB = Object.Instantiate(assetB, root.transform, false);
      partB.name = partBName;
      partB.transform.localPosition = partBLocalPos;
      ApplyMaterial(partB, mat);

      GameObject partC = Object.Instantiate(assetC, root.transform, false);
      partC.name = partCName;
      partC.transform.localPosition = partCLocalPos;
      ApplyMaterial(partC, mat);

      PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
      Object.DestroyImmediate(root);
    }

    private static void BakeSinglePartPrefab(string rootName, string objPath, string prefabPath, Material mat)
    {
      GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
      if (modelAsset == null)
      {
        Debug.LogWarning($"[MechanicsAssetSetupEditor] Missing model at {objPath}");
        return;
      }

      EnsureParentFolder(prefabPath);
      GameObject root = new GameObject(rootName);
      GameObject inst = Object.Instantiate(modelAsset, root.transform, false);
      inst.name = "Mesh";
      ApplyMaterial(inst, mat);

      PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
      Object.DestroyImmediate(root);
    }

    private static void ApplyMaterial(GameObject target, Material mat)
    {
      Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
      for (int i = 0; i < renderers.Length; i++)
      {
        renderers[i].sharedMaterial = mat;
      }
    }

    private static void WireGameplayRunnerAlertSprites()
    {
      Sprite alertCurrent = AssetDatabase.LoadAssetAtPath<Sprite>(AlertCurrentSpritePath);
      Sprite alertGate = AssetDatabase.LoadAssetAtPath<Sprite>(AlertGateSpritePath);
      if ((alertCurrent == null && alertGate == null) || !File.Exists(GameplayScenePath)) return;

      if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
      {
        return;
      }

      Scene prev = SceneManager.GetActiveScene();
      string prevPath = prev.path;

      Scene gameplay = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
      GameplayRunner runner = Object.FindObjectOfType<GameplayRunner>(true);
      if (runner != null)
      {
        SerializedObject so = new SerializedObject(runner);
        if (alertCurrent != null)
        {
          SerializedProperty propCur = so.FindProperty("sprAlertCurrent");
          if (propCur != null) propCur.objectReferenceValue = alertCurrent;
        }
        if (alertGate != null)
        {
          SerializedProperty propGate = so.FindProperty("sprAlertGate");
          if (propGate != null) propGate.objectReferenceValue = alertGate;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(runner);
      }
      EditorSceneManager.SaveScene(gameplay);

      if (!string.IsNullOrEmpty(prevPath) && prevPath != GameplayScenePath && File.Exists(prevPath))
      {
        EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
      }
    }

    private static void EnsureParentFolder(string assetPath)
    {
      string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
      if (string.IsNullOrEmpty(dir) || AssetDatabase.IsValidFolder(dir)) return;

      string[] parts = dir.Split('/');
      string cur = parts[0];
      for (int i = 1; i < parts.Length; i++)
      {
        string next = cur + "/" + parts[i];
        if (!AssetDatabase.IsValidFolder(next))
        {
          AssetDatabase.CreateFolder(cur, parts[i]);
        }
        cur = next;
      }
    }
  }
}
