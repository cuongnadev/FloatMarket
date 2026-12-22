using System.Collections.Generic;
using GheGame.Contracts.Assets;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Resolves 3D boat prop GameObjects by first attempting ICosmeticAssetProvider
  /// and cleanly falling back to statically-cached multi-part low-poly ToonOutline meshes.
  /// </summary>
  public static class ShopPropMeshFactory
  {
    private static ICosmeticAssetProvider _assetProvider;

    public static void BindAssetProvider(ICosmeticAssetProvider provider)
    {
      _assetProvider = provider;
    }
    private readonly struct PropPartSpec
    {
      public readonly Mesh Mesh;
      public readonly Material Material;

      public PropPartSpec(Mesh mesh, Material material)
      {
        Mesh = mesh;
        Material = material;
      }
    }

    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropShadowTint = Shader.PropertyToID("_ShadowTint");
    private static readonly int PropUseTexture = Shader.PropertyToID("_UseTexture");
    private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");
    private static readonly int PropOutlineColor = Shader.PropertyToID("_OutlineColor");

    private static readonly Dictionary<string, List<PropPartSpec>> CachedParts =
      new Dictionary<string, List<PropPartSpec>>(8);

    private static Material _matBambooGreen;
    private static Material _matLeafGreen;
    private static Material _matLotusPink;
    private static Material _matDarkWood;
    private static Material _matLanternRed;
    private static Material _matImperialGold;
    private static Material _matApricotYellow;
    private static Material _matDragonCrestRed;
    private static Material _matPearlCream;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticCache()
    {
      CachedParts.Clear();
      _matBambooGreen = null;
      _matLeafGreen = null;
      _matLotusPink = null;
      _matDarkWood = null;
      _matLanternRed = null;
      _matImperialGold = null;
      _matApricotYellow = null;
      _matDragonCrestRed = null;
      _matPearlCream = null;
    }

    /// <summary>Destroys cached procedural prop meshes and materials and clears static references.</summary>
    public static void ClearMaterialCache()
    {
      foreach (var kv in CachedParts)
      {
        List<PropPartSpec> list = kv.Value;
        if (list == null) continue;
        for (int i = 0; i < list.Count; i++)
        {
          if (list[i].Mesh != null) Object.Destroy(list[i].Mesh);
        }
      }
      CachedParts.Clear();

      DestroyMat(ref _matBambooGreen);
      DestroyMat(ref _matLeafGreen);
      DestroyMat(ref _matLotusPink);
      DestroyMat(ref _matDarkWood);
      DestroyMat(ref _matLanternRed);
      DestroyMat(ref _matImperialGold);
      DestroyMat(ref _matApricotYellow);
      DestroyMat(ref _matDragonCrestRed);
      DestroyMat(ref _matPearlCream);
    }

    private static void DestroyMat(ref Material mat)
    {
      if (mat != null)
      {
        Object.Destroy(mat);
        mat = null;
      }
    }

    /// <summary>Spawns the requested 3D prop under parent with zero per-frame allocations.</summary>
    public static GameObject SpawnProp(string propKey, Transform parent, string instanceName = "CosmeticProp")
    {
      if (string.IsNullOrEmpty(propKey) || parent == null) return null;

      _assetProvider ??= new ResourcesCosmeticAssetProvider();
      GameObject prefab = _assetProvider.LoadPropPrefab(propKey);
      if (prefab != null)
      {
        GameObject inst = Object.Instantiate(prefab, parent, false);
        inst.name = instanceName;
        return inst;
      }

      List<PropPartSpec> parts = GetOrBuildProceduralParts(propKey);
      if (parts == null || parts.Count == 0) return null;

      var root = new GameObject(instanceName);
      root.transform.SetParent(parent, false);

      for (int i = 0; i < parts.Count; i++)
      {
        var partGo = new GameObject($"Part_{i}");
        partGo.transform.SetParent(root.transform, false);
        var mf = partGo.AddComponent<MeshFilter>();
        mf.sharedMesh = parts[i].Mesh;
        var mr = partGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = parts[i].Material;
      }

      return root;
    }

    private static List<PropPartSpec> GetOrBuildProceduralParts(string propKey)
    {
      if (CachedParts.TryGetValue(propKey, out List<PropPartSpec> existing))
      {
        return existing;
      }

      EnsureToonMaterials();

      List<PropPartSpec> built = null;
      switch (propKey)
      {
        case "Pole_Lotus":
          built = BuildLotusParts();
          break;
        case "Pole_Lantern":
          built = BuildLanternParts();
          break;
        case "Pole_Apricot":
          built = BuildApricotParts();
          break;
        case "Prop_DragonProw":
          built = BuildDragonProwParts();
          break;
        case "Prop_DragonTrim":
          built = BuildSmallBoatDragonTrimParts();
          break;
      }

      if (built != null)
      {
        CachedParts[propKey] = built;
      }
      return built;
    }

    private static void EnsureToonMaterials()
    {
      Shader toon = GheGame.Core.Unity.ShaderRegistry.FindWithFallback("FloatMarket/ToonOutline", "Universal Render Pipeline/Lit");
      _matBambooGreen ??= CreateToonMat(toon, "#488C43", "#2B5928");
      _matLeafGreen ??= CreateToonMat(toon, "#57AD4D", "#336E2D");
      _matLotusPink ??= CreateToonMat(toon, "#F279A6", "#B84774");
      _matDarkWood ??= CreateToonMat(toon, "#6B4326", "#422714");
      _matLanternRed ??= CreateToonMat(toon, "#E03A2B", "#941E16");
      _matImperialGold ??= CreateToonMat(toon, "#F5BC38", "#A86914");
      _matApricotYellow ??= CreateToonMat(toon, "#FFD438", "#C78A16");
      _matDragonCrestRed ??= CreateToonMat(toon, "#D93226", "#8A1812");
      _matPearlCream ??= CreateToonMat(toon, "#FFF7D6", "#D6C48D");
    }

    private static Material CreateToonMat(Shader shader, string baseHex, string shadowHex)
    {
      var mat = new Material(shader);
      if (ColorUtility.TryParseHtmlString(baseHex, out Color baseCol)) mat.SetColor(PropBaseColor, baseCol);
      if (ColorUtility.TryParseHtmlString(shadowHex, out Color shadowCol)) mat.SetColor(PropShadowTint, shadowCol);
      if (mat.HasProperty(PropUseTexture)) mat.SetFloat(PropUseTexture, 0f);
      if (mat.HasProperty(PropOutlineWidth)) mat.SetFloat(PropOutlineWidth, 0.014f);
      if (mat.HasProperty(PropOutlineColor) && ColorUtility.TryParseHtmlString("#2D2118", out Color ink))
      {
        mat.SetColor(PropOutlineColor, ink);
      }
      return mat;
    }

    private static List<PropPartSpec> BuildLotusParts()
    {
      var list = new List<PropPartSpec>(3);

      var stalk = new MeshBuilder();
      stalk.AddFrustum(new Vector3(0f, 0f, 0f), 0.036f, new Vector3(0f, 0.72f, 0f), 0.028f, 8);
      stalk.AddFrustum(new Vector3(0f, 0.25f, 0f), 0.044f, new Vector3(0f, 0.28f, 0f), 0.042f, 8);
      stalk.AddFrustum(new Vector3(0f, 0.52f, 0f), 0.040f, new Vector3(0f, 0.55f, 0f), 0.038f, 8);
      list.Add(new PropPartSpec(stalk.ToMesh("Mesh_LotusStalk"), _matBambooGreen));

      var leaf = new MeshBuilder();
      leaf.AddFrustum(new Vector3(0f, 0.68f, 0f), 0.04f, new Vector3(0f, 0.73f, 0f), 0.19f, 10);
      list.Add(new PropPartSpec(leaf.ToMesh("Mesh_LotusLeaf"), _matLeafGreen));

      var flower = new MeshBuilder();
      for (int k = 0; k < 8; k++)
      {
        float ang = Mathf.PI * 2f * k / 8f;
        float ca = Mathf.Cos(ang);
        float sa = Mathf.Sin(ang);
        Vector3 tip = new Vector3(ca * 0.20f, 0.86f, sa * 0.20f);
        Vector3 bl = new Vector3(Mathf.Cos(ang - 0.34f) * 0.06f, 0.73f, Mathf.Sin(ang - 0.34f) * 0.06f);
        Vector3 br = new Vector3(Mathf.Cos(ang + 0.34f) * 0.06f, 0.73f, Mathf.Sin(ang + 0.34f) * 0.06f);
        Vector3 mid = new Vector3(ca * 0.13f, 0.77f, sa * 0.13f);
        flower.AddTri(bl, tip, mid);
        flower.AddTri(mid, tip, br);
        flower.AddTri(br, tip, bl);
      }
      flower.AddOctSphere(new Vector3(0f, 0.82f, 0f), new Vector3(0.095f, 0.13f, 0.095f));
      list.Add(new PropPartSpec(flower.ToMesh("Mesh_LotusPetals"), _matLotusPink));

      return list;
    }

    private static List<PropPartSpec> BuildLanternParts()
    {
      var list = new List<PropPartSpec>(3);

      var pole = new MeshBuilder();
      pole.AddFrustum(new Vector3(0f, 0f, 0f), 0.036f, new Vector3(0f, 0.94f, 0f), 0.026f, 8);
      pole.AddRod(new Vector3(0f, 0.90f, 0f), new Vector3(0.19f, 0.92f, 0f), 0.022f, 6);
      list.Add(new PropPartSpec(pole.ToMesh("Mesh_LanternPole"), _matDarkWood));

      var trim = new MeshBuilder();
      trim.AddRod(new Vector3(0.18f, 0.92f, 0f), new Vector3(0.18f, 0.80f, 0f), 0.012f, 6);
      trim.AddFrustum(new Vector3(0.18f, 0.78f, 0f), 0.068f, new Vector3(0.18f, 0.81f, 0f), 0.048f, 8);
      trim.AddFrustum(new Vector3(0.18f, 0.55f, 0f), 0.048f, new Vector3(0.18f, 0.58f, 0f), 0.068f, 8);
      trim.AddFrustum(new Vector3(0.18f, 0.42f, 0f), 0.016f, new Vector3(0.18f, 0.55f, 0f), 0.034f, 6);
      list.Add(new PropPartSpec(trim.ToMesh("Mesh_LanternGoldTrim"), _matImperialGold));

      var body = new MeshBuilder();
      body.AddOctSphere(new Vector3(0.18f, 0.68f, 0f), new Vector3(0.138f, 0.128f, 0.138f));
      list.Add(new PropPartSpec(body.ToMesh("Mesh_LanternBody"), _matLanternRed));

      return list;
    }

    private static List<PropPartSpec> BuildApricotParts()
    {
      var list = new List<PropPartSpec>(3);

      var branch = new MeshBuilder();
      branch.AddFrustum(new Vector3(0f, 0f, 0f), 0.038f, new Vector3(0f, 0.72f, 0f), 0.026f, 8);
      branch.AddRod(new Vector3(0f, 0.58f, 0f), new Vector3(0.15f, 0.84f, 0.04f), 0.022f, 6);
      branch.AddRod(new Vector3(0f, 0.64f, 0f), new Vector3(-0.12f, 0.91f, -0.05f), 0.020f, 6);
      list.Add(new PropPartSpec(branch.ToMesh("Mesh_ApricotBranch"), _matDarkWood));

      var petals = new MeshBuilder();
      var centers = new MeshBuilder();
      Vector3[] bloomCenters =
      {
        new Vector3(0f, 0.76f, 0f),
        new Vector3(0.15f, 0.85f, 0.05f),
        new Vector3(-0.12f, 0.92f, -0.05f),
        new Vector3(0.05f, 0.97f, -0.02f),
        new Vector3(0.11f, 0.67f, -0.07f)
      };
      float[] bloomRads = { 0.095f, 0.105f, 0.095f, 0.082f, 0.078f };

      for (int i = 0; i < bloomCenters.Length; i++)
      {
        Vector3 c = bloomCenters[i];
        float r = bloomRads[i];
        for (int p = 0; p < 5; p++)
        {
          float a = Mathf.PI * 2f * p / 5f;
          petals.AddOctSphere(
            c + new Vector3(Mathf.Cos(a) * r * 0.58f, 0.015f, Mathf.Sin(a) * r * 0.58f),
            new Vector3(r * 0.45f, r * 0.28f, r * 0.45f));
        }
        centers.AddOctSphere(c + new Vector3(0f, 0.028f, 0f), new Vector3(r * 0.28f, r * 0.24f, r * 0.28f));
      }

      list.Add(new PropPartSpec(petals.ToMesh("Mesh_ApricotPetals"), _matApricotYellow));
      list.Add(new PropPartSpec(centers.ToMesh("Mesh_ApricotCenters"), _matLanternRed));
      return list;
    }

    private static List<PropPartSpec> BuildDragonProwParts()
    {
      var list = new List<PropPartSpec>(3);

      var gold = new MeshBuilder();
      gold.AddRod(new Vector3(-0.04f, 0f, 0f), new Vector3(0.12f, 0.16f, 0f), 0.072f, 8);
      gold.AddRod(new Vector3(0.11f, 0.15f, 0f), new Vector3(0.20f, 0.29f, 0f), 0.058f, 8);
      gold.AddFrustum(new Vector3(0.23f, 0.24f, 0f), 0.068f, new Vector3(0.31f, 0.28f, 0f), 0.042f, 6);
      gold.AddOctSphere(new Vector3(0.24f, 0.30f, 0f), new Vector3(0.095f, 0.065f, 0.070f));
      list.Add(new PropPartSpec(gold.ToMesh("Mesh_DragonGold"), _matImperialGold));

      var crest = new MeshBuilder();
      crest.AddRod(new Vector3(0.19f, 0.34f, 0.045f), new Vector3(0.09f, 0.46f, 0.085f), 0.018f, 6);
      crest.AddRod(new Vector3(0.19f, 0.34f, -0.045f), new Vector3(0.09f, 0.46f, -0.085f), 0.018f, 6);
      crest.AddRod(new Vector3(0.14f, 0.25f, 0f), new Vector3(0.03f, 0.36f, 0f), 0.028f, 6);
      list.Add(new PropPartSpec(crest.ToMesh("Mesh_DragonCrest"), _matDragonCrestRed));

      var pearl = new MeshBuilder();
      pearl.AddOctSphere(new Vector3(0.36f, 0.32f, 0f), new Vector3(0.038f, 0.038f, 0.038f));
      list.Add(new PropPartSpec(pearl.ToMesh("Mesh_DragonPearl"), _matPearlCream));

      return list;
    }

    private static List<PropPartSpec> BuildSmallBoatDragonTrimParts()
    {
      var list = new List<PropPartSpec>(2);

      var gold = new MeshBuilder();
      gold.AddRod(new Vector3(0f, 0f, 0f), new Vector3(0.10f, 0.14f, 0f), 0.040f, 6);
      gold.AddOctSphere(new Vector3(0.12f, 0.17f, 0f), new Vector3(0.055f, 0.040f, 0.042f));
      list.Add(new PropPartSpec(gold.ToMesh("Mesh_SmallDragonFin"), _matImperialGold));

      var crest = new MeshBuilder();
      crest.AddRod(new Vector3(0.08f, 0.19f, 0f), new Vector3(0.01f, 0.27f, 0f), 0.015f, 6);
      list.Add(new PropPartSpec(crest.ToMesh("Mesh_SmallDragonCrest"), _matDragonCrestRed));
      return list;
    }

    private sealed class MeshBuilder
    {
      private readonly List<Vector3> _verts = new List<Vector3>(128);
      private readonly List<Vector3> _norms = new List<Vector3>(128);
      private readonly List<Vector2> _uvs = new List<Vector2>(128);
      private readonly List<int> _tris = new List<int>(256);

      public void AddTri(Vector3 p0, Vector3 p1, Vector3 p2)
      {
        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
        if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
        else n.Normalize();

        int idx = _verts.Count;
        _verts.Add(p0);
        _verts.Add(p1);
        _verts.Add(p2);
        _norms.Add(n);
        _norms.Add(n);
        _norms.Add(n);
        _uvs.Add(new Vector2(0.5f, 0.5f));
        _uvs.Add(new Vector2(0.5f, 0.5f));
        _uvs.Add(new Vector2(0.5f, 0.5f));
        _tris.Add(idx);
        _tris.Add(idx + 1);
        _tris.Add(idx + 2);
      }

      public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
      {
        AddTri(p0, p1, p2);
        AddTri(p0, p2, p3);
      }

      public void AddFrustum(Vector3 pBot, float rBot, Vector3 pTop, float rTop, int sides)
      {
        var ringB = new Vector3[sides];
        var ringT = new Vector3[sides];
        for (int s = 0; s < sides; s++)
        {
          float ang = Mathf.PI * 2f * s / sides;
          float ca = Mathf.Cos(ang);
          float sa = Mathf.Sin(ang);
          ringB[s] = new Vector3(pBot.x + ca * rBot, pBot.y, pBot.z + sa * rBot);
          ringT[s] = new Vector3(pTop.x + ca * rTop, pTop.y, pTop.z + sa * rTop);
        }

        for (int s = 0; s < sides; s++)
        {
          int sn = (s + 1) % sides;
          AddQuad(ringB[s], ringT[s], ringT[sn], ringB[sn]);
        }
        if (rTop > 1e-5f)
        {
          for (int s = 1; s < sides - 1; s++) AddTri(ringT[0], ringT[s + 1], ringT[s]);
        }
        if (rBot > 1e-5f)
        {
          for (int s = 1; s < sides - 1; s++) AddTri(ringB[0], ringB[s], ringB[s + 1]);
        }
      }

      public void AddRod(Vector3 a, Vector3 b, float radius, int sides)
      {
        Vector3 f = b - a;
        if (f.sqrMagnitude < 1e-8f) return;
        f.Normalize();
        Vector3 up = Mathf.Abs(f.y) < 0.9f ? Vector3.up : Vector3.right;
        Vector3 r = Vector3.Cross(f, up).normalized;
        Vector3 v = Vector3.Cross(r, f);

        var ringA = new Vector3[sides];
        var ringB = new Vector3[sides];
        for (int s = 0; s < sides; s++)
        {
          float ang = Mathf.PI * 2f * s / sides;
          Vector3 offset = r * (Mathf.Cos(ang) * radius) + v * (Mathf.Sin(ang) * radius);
          ringA[s] = a + offset;
          ringB[s] = b + offset;
        }

        for (int s = 0; s < sides; s++)
        {
          int sn = (s + 1) % sides;
          AddQuad(ringA[s], ringB[s], ringB[sn], ringA[sn]);
        }
        for (int s = 1; s < sides - 1; s++)
        {
          AddTri(ringB[0], ringB[s + 1], ringB[s]);
          AddTri(ringA[0], ringA[s], ringA[s + 1]);
        }
      }

      public void AddOctSphere(Vector3 center, Vector3 radii)
      {
        Vector3 top = center + Vector3.up * radii.y;
        Vector3 bot = center - Vector3.up * radii.y;
        float[] yFacs = { -0.45f, 0f, 0.45f };
        float[] rFacs = { 0.88f, 1.0f, 0.88f };
        var rings = new Vector3[3][];

        for (int r = 0; r < 3; r++)
        {
          rings[r] = new Vector3[8];
          for (int s = 0; s < 8; s++)
          {
            float ang = Mathf.PI * 2f * s / 8f;
            rings[r][s] = new Vector3(
              center.x + Mathf.Cos(ang) * radii.x * rFacs[r],
              center.y + radii.y * yFacs[r],
              center.z + Mathf.Sin(ang) * radii.z * rFacs[r]);
          }
        }

        for (int r = 0; r < 2; r++)
        {
          for (int s = 0; s < 8; s++)
          {
            int sn = (s + 1) % 8;
            AddQuad(rings[r][s], rings[r + 1][s], rings[r + 1][sn], rings[r][sn]);
          }
        }

        for (int s = 0; s < 8; s++)
        {
          int sn = (s + 1) % 8;
          AddTri(rings[2][s], top, rings[2][sn]);
          AddTri(bot, rings[0][s], rings[0][sn]);
        }
      }

      public Mesh ToMesh(string meshName)
      {
        var m = new Mesh { name = meshName };
        m.SetVertices(_verts);
        m.SetNormals(_norms);
        m.SetUVs(0, _uvs);
        m.SetTriangles(_tris, 0);
        m.RecalculateBounds();
        return m;
      }
    }
  }
}
