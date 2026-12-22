using System.IO;
using UnityEditor;
using UnityEngine;

namespace GheGame.Editor
{
  /// <summary>
  /// Automates 3D polish asset setup: rebinding decimated OBJ meshes onto existing prefabs
  /// (preserving root GUIDs & materials), building Bank_RiverDecor.prefab, enabling GPU Instancing,
  /// and optimizing texture importer sizes for mobile.
  /// </summary>
  public static class PolishAssetSetupEditor
  {
    private const string OptimizedDir = "Assets/_Game/Art/Models/Optimized";
    private const string DecorModelPath = "Assets/_Game/Art/Models/Bank_RiverDecor/Bank_RiverDecor.obj";
    private const string DecorTexPath = "Assets/_Game/Art/Models/Bank_RiverDecor/tex_river_decor.png";
    private const string DecorMatPath = "Assets/_Game/Art/Materials/Mat_Bank_RiverDecor.mat";
    private const string DecorPrefabPath = "Assets/_Game/Resources/Prefabs/Bank_RiverDecor.prefab";

    [MenuItem("Float Market/Polish/Apply Optimized Models & New Decor")]
    public static void ApplyAll()
    {
      ApplyOptimizedModels();
      CreateRiverDecorPrefab();
      OptimizeMaterialsAndTextures();
    }

    public static void ApplyOptimizedModels()
    {
      (string prefabPath, string objName)[] bindings =
      {
        ("Assets/_Game/Resources/Prefabs/Bank_Palm.prefab", "Bank_Palm.obj"),
        ("Assets/_Game/Resources/Prefabs/Anchor.prefab", "Anchor.obj"),
        ("Assets/_Game/Resources/Prefabs/Pole_Pineapple.prefab", "Pole_Pineapple.obj"),
        ("Assets/_Game/Resources/Prefabs/Pole_Watermelon.prefab", "Pole_Watermelon.obj"),
        ("Assets/_Game/Resources/Prefabs/Props/Pole_Apricot.prefab", "Pole_Apricot.obj"),
      };

      AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

      foreach ((string prefabPath, string objName) in bindings)
      {
        string objPath = $"{OptimizedDir}/{objName}";
        ConfigureModelImporter(objPath);

        Mesh optMesh = LoadFirstMesh(objPath);
        if (optMesh == null)
        {
          Debug.LogError($"[PolishAssetSetupEditor] Could not load mesh from {objPath}");
          continue;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
          MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
          if (filters.Length == 0)
          {
            Debug.LogWarning($"[PolishAssetSetupEditor] No MeshFilter found in {prefabPath}");
          }
          for (int i = 0; i < filters.Length; i++)
          {
            filters[i].sharedMesh = optMesh;
          }
          PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
          Debug.Log($"[PolishAssetSetupEditor] Rebound {prefabPath} -> {objPath} ({optMesh.vertexCount} verts, {GetMeshTriCount(optMesh)} tris)");
        }
        finally
        {
          PrefabUtility.UnloadPrefabContents(root);
        }
      }

      AssetDatabase.SaveAssets();
    }

    public static void CreateRiverDecorPrefab()
    {
      AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
      ConfigureModelImporter(DecorModelPath);
      ConfigurePaletteTextureImporter(DecorTexPath, 256);

      Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(DecorTexPath);
      Shader toonShader = Shader.Find("FloatMarket/ToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit");
      Material mat = AssetDatabase.LoadAssetAtPath<Material>(DecorMatPath);
      if (mat == null)
      {
        mat = new Material(toonShader);
        AssetDatabase.CreateAsset(mat, DecorMatPath);
      }
      else
      {
        mat.shader = toonShader;
      }

      mat.SetColor("_BaseColor", Color.white);
      mat.SetColor("_ShadowTint", new Color(0.68f, 0.62f, 0.56f, 1f));
      if (tex != null)
      {
        mat.SetTexture("_MainTex", tex);
        mat.SetFloat("_UseTexture", 1f);
      }
      mat.SetFloat("_OutlineWidth", 0.004f);
      mat.SetFloat("_ShadowThreshold", 0.45f);
      mat.SetFloat("_ShadowSmoothness", 0.03f);
      mat.SetFloat("_CastShadowStrength", 0.65f);
      mat.SetFloat("_CastShadowSoftness", 0.46f);
      mat.enableInstancing = true;
      EditorUtility.SetDirty(mat);

      GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DecorModelPath);
      if (modelPrefab == null)
      {
        Debug.LogError($"[PolishAssetSetupEditor] Missing model at {DecorModelPath}");
        return;
      }

      string prefabDir = Path.GetDirectoryName(DecorPrefabPath);
      if (!string.IsNullOrEmpty(prefabDir) && !Directory.Exists(prefabDir))
      {
        Directory.CreateDirectory(prefabDir);
      }

      var tempRoot = new GameObject("Bank_RiverDecor");
      try
      {
        var child = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, tempRoot.transform);
        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;

        Renderer[] rends = child.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
          rends[i].sharedMaterial = mat;
          rends[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        PrefabUtility.SaveAsPrefabAsset(tempRoot, DecorPrefabPath);
        Debug.Log($"[PolishAssetSetupEditor] Created/updated {DecorPrefabPath}");
      }
      finally
      {
        Object.DestroyImmediate(tempRoot);
      }

      AssetDatabase.SaveAssets();
    }

    public static void OptimizeMaterialsAndTextures()
    {
      string[] instancedMats =
      {
        "Assets/_Game/Art/Materials/Mat_Bank_Palm.mat",
        "Assets/_Game/Art/Materials/Mat_Bank_RiverDecor.mat",
        "Assets/_Game/Art/Materials/Mat_Anchor.mat",
        "Assets/_Game/Art/Materials/Mat_Pole_Pineapple.mat",
        "Assets/_Game/Art/Materials/Mat_Pole_Watermelon.mat",
        "Assets/_Game/Art/Materials/Mat_Pole_Apricot.mat",
        "Assets/_Game/Art/Materials/Mat_Pole_Lantern.mat",
        "Assets/_Game/Art/Materials/Mat_Pole_Lotus.mat",
        "Assets/_Game/Art/Materials/Mat_Hyacinth.mat",
        "Assets/_Game/Art/Materials/Mat_BellGate.mat",
        "Assets/_Game/Art/Materials/Mat_Culvert.mat",
        "Assets/_Game/Art/Materials/Mat_Boat_Red.mat",
        "Assets/_Game/Art/Materials/Mat_Boat_Yellow.mat",
        "Assets/_Game/Art/Materials/Mat_Boat_Blue.mat",
        "Assets/_Game/Art/Materials/Mat_Mother_Boat.mat",
        "Assets/_Game/Art/Materials/Mat_Prop_DragonProw.mat",
      };

      int matCount = 0;
      foreach (string matPath in instancedMats)
      {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) continue;
        if (!mat.enableInstancing)
        {
          mat.enableInstancing = true;
          EditorUtility.SetDirty(mat);
          matCount++;
        }
      }

      string[] smallPropTextures =
      {
        "Assets/_Game/Art/Models/Anchor/tripo_material_4ed6df6e-5d69-4341-a26b-eac317241423.png",
        "Assets/_Game/Art/Models/Pole_Pineapple/tripo_material_b962a1a3-5255-4cb0-a4c3-2d96935fcf24.png",
        "Assets/_Game/Art/Models/Pole_Watermelon/tripo_material_52e126bb-b16a-4e6b-85ec-01f229e01587.png",
        "Assets/_Game/Art/Models/Bank_Palm/tripo_material_bd554391-1ef5-4407-9a0b-4cc317251276.png",
      };

      int texCount = 0;
      foreach (string texPath in smallPropTextures)
      {
        TextureImporter imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (imp == null) continue;
        imp.maxTextureSize = 512;
        imp.mipmapEnabled = true;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.isReadable = false;

        TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = 512;
        android.format = TextureImporterFormat.ASTC_6x6;
        imp.SetPlatformTextureSettings(android);

        imp.SaveAndReimport();
        texCount++;
      }

      AssetDatabase.SaveAssets();
      Debug.Log($"[PolishAssetSetupEditor] Enabled GPU Instancing on {matCount} materials, optimized {texCount} prop textures (1024->512, mipmap, ASTC_6x6 Android).");
    }

    private static void ConfigureModelImporter(string objPath)
    {
      ModelImporter imp = AssetImporter.GetAtPath(objPath) as ModelImporter;
      if (imp == null) return;
      bool changed = false;
      if (imp.isReadable) { imp.isReadable = false; changed = true; }
      if (imp.materialImportMode != ModelImporterMaterialImportMode.None)
      {
        imp.materialImportMode = ModelImporterMaterialImportMode.None;
        changed = true;
      }
      if (changed) imp.SaveAndReimport();
    }

    private static void ConfigurePaletteTextureImporter(string texPath, int maxSize)
    {
      TextureImporter imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
      if (imp == null) return;
      imp.maxTextureSize = maxSize;
      imp.mipmapEnabled = true;
      imp.textureCompression = TextureImporterCompression.Compressed;
      imp.wrapMode = TextureWrapMode.Clamp;
      imp.isReadable = false;

      TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
      android.overridden = true;
      android.maxTextureSize = maxSize;
      android.format = TextureImporterFormat.ASTC_6x6;
      imp.SetPlatformTextureSettings(android);
      imp.SaveAndReimport();
    }

    private static Mesh LoadFirstMesh(string objPath)
    {
      Object[] assets = AssetDatabase.LoadAllAssetsAtPath(objPath);
      for (int i = 0; i < assets.Length; i++)
      {
        if (assets[i] is Mesh mesh) return mesh;
      }
      return null;
    }

    private static long GetMeshTriCount(Mesh m)
    {
      long tris = 0;
      for (int s = 0; s < m.subMeshCount; s++)
      {
        tris += m.GetIndexCount(s) / 3;
      }
      return tris;
    }
  }
}
