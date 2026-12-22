using System.Collections.Generic;
using GheGame.Core;
using UnityEngine;

namespace GheGame.Game.Board
{
  public sealed partial class BoardMechanicsVisuals : MonoBehaviour
  {
    // ==================== DUAL-CODED COLOR + SHAPE BADGES & LAMPS ====================

    private Renderer AttachStatusLamp(Transform parent, Vector3 localPos, bool initialOpen)
    {
      GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
      lamp.name = "Gate_StatusLamp";
      lamp.transform.SetParent(parent, false);
      lamp.transform.localPosition = localPos;
      lamp.transform.localScale = Vector3.one * 0.11f;
      Destroy(lamp.GetComponent<Collider>());
      Renderer rend = lamp.GetComponent<Renderer>();
      rend.sharedMaterial = initialOpen ? _lampOpenMat : _lampClosedMat;
      return rend;
    }

    private void AttachChannelBadge(Transform parent, int channelId, Vector3 localPos, float size)
    {
      EnsureBadgeMaterials();
      Material mat = channelId == 1 ? _badgeCh1Mat : _badgeCh0Mat;

      if (channelId == 1)
      {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Badge_Diamond";
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localRotation = Quaternion.Euler(0f, 45f, 45f);
        cube.transform.localScale = Vector3.one * (size * 0.85f);
        Destroy(cube.GetComponent<Collider>());
        cube.GetComponent<Renderer>().sharedMaterial = mat;
      }
      else
      {
        GameObject sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sph.name = "Badge_Circle";
        sph.transform.SetParent(parent, false);
        sph.transform.localPosition = localPos;
        sph.transform.localScale = Vector3.one * size;
        Destroy(sph.GetComponent<Collider>());
        sph.GetComponent<Renderer>().sharedMaterial = mat;
      }
    }

    private void AttachPairBadge(Transform parent, int pairId, Vector3 localPos, float size)
    {
      EnsureBadgeMaterials();
      Material mat = pairId == 1 ? _badgePair1Mat : _badgePair0Mat;

      if (pairId == 1)
      {
        var star = new GameObject("Badge_Star");
        star.transform.SetParent(parent, false);
        star.transform.localPosition = localPos;
        for (int k = 0; k < 2; k++)
        {
          GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
          bar.transform.SetParent(star.transform, false);
          bar.transform.localRotation = Quaternion.Euler(0f, k * 45f, 0f);
          bar.transform.localScale = new Vector3(size, size * 0.34f, size);
          Destroy(bar.GetComponent<Collider>());
          bar.GetComponent<Renderer>().sharedMaterial = mat;
        }
      }
      else
      {
        GameObject puck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        puck.name = "Badge_Circle";
        puck.transform.SetParent(parent, false);
        puck.transform.localPosition = localPos;
        puck.transform.localScale = new Vector3(size * 1.1f, size * 0.22f, size * 1.1f);
        Destroy(puck.GetComponent<Collider>());
        puck.GetComponent<Renderer>().sharedMaterial = mat;
      }
    }

    // ==================== PROCEDURAL FALLBACK PREFABS ====================

    private GameObject CreateFallbackHyacinth(Vector3 worldPos, Quaternion rot, Transform parent)
    {
      EnsureFallbackMaterials();
      var root = new GameObject("HyacinthFallback");
      root.transform.SetParent(parent, false);
      root.transform.position = worldPos;
      root.transform.rotation = rot;
      CreateClusterFallback("Cluster_Left", new Vector3(-0.22f, 0f, 0f), root.transform);
      CreateClusterFallback("Cluster_Right", new Vector3(0.22f, 0f, 0f), root.transform);
      return root;
    }

    private void CreateClusterFallback(string name, Vector3 localOffset, Transform parent)
    {
      var cluster = new GameObject(name);
      cluster.transform.SetParent(parent, false);
      cluster.transform.localPosition = localOffset;

      GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
      pad.transform.SetParent(cluster.transform, false);
      pad.transform.localPosition = new Vector3(0f, 0.015f, 0f);
      pad.transform.localScale = new Vector3(0.38f, 0.025f, 0.42f);
      Destroy(pad.GetComponent<Collider>());
      pad.GetComponent<Renderer>().sharedMaterial = _fallbackLeafMat;

      GameObject bud = GameObject.CreatePrimitive(PrimitiveType.Sphere);
      bud.transform.SetParent(cluster.transform, false);
      bud.transform.localPosition = new Vector3(0f, 0.09f, 0f);
      bud.transform.localScale = new Vector3(0.13f, 0.16f, 0.13f);
      Destroy(bud.GetComponent<Collider>());
      bud.GetComponent<Renderer>().sharedMaterial = _fallbackFlowerMat;
    }

    private GameObject CreateFallbackBell(Vector3 worldPos, Quaternion rot, Transform parent)
    {
      EnsureFallbackMaterials();
      var root = new GameObject("BellFallback");
      root.transform.SetParent(parent, false);
      root.transform.position = worldPos;
      root.transform.rotation = rot;

      GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
      bar.transform.SetParent(root.transform, false);
      bar.transform.localPosition = new Vector3(0f, 0.50f, 0f);
      bar.transform.localScale = new Vector3(0.80f, 0.09f, 0.10f);
      Destroy(bar.GetComponent<Collider>());
      bar.GetComponent<Renderer>().sharedMaterial = _fallbackWoodMat;

      var body = new GameObject("Bell_Body");
      body.transform.SetParent(root.transform, false);
      body.transform.localPosition = new Vector3(0f, 0.48f, 0f);
      GameObject bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
      bell.transform.SetParent(body.transform, false);
      bell.transform.localPosition = new Vector3(0f, -0.18f, 0f);
      bell.transform.localScale = new Vector3(0.24f, 0.14f, 0.24f);
      Destroy(bell.GetComponent<Collider>());
      bell.GetComponent<Renderer>().sharedMaterial = _fallbackBrassMat;
      return root;
    }

    private GameObject CreateFallbackGate(Vector3 worldPos, Quaternion rot, Transform parent)
    {
      EnsureFallbackMaterials();
      var root = new GameObject("GateFallback");
      root.transform.SetParent(parent, false);
      root.transform.position = worldPos;
      root.transform.rotation = rot;

      for (int s = -1; s <= 1; s += 2)
      {
        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.transform.SetParent(root.transform, false);
        post.transform.localPosition = new Vector3(s * 0.425f, 0.28f, 0f);
        post.transform.localScale = new Vector3(0.15f, 0.48f, 0.26f);
        Destroy(post.GetComponent<Collider>());
        post.GetComponent<Renderer>().sharedMaterial = _fallbackWoodMat;
      }

      GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
      lintel.transform.SetParent(root.transform, false);
      lintel.transform.localPosition = new Vector3(0f, 0.56f, 0f);
      lintel.transform.localScale = new Vector3(0.96f, 0.14f, 0.28f);
      Destroy(lintel.GetComponent<Collider>());
      lintel.GetComponent<Renderer>().sharedMaterial = _fallbackBrickMat;

      var leftPivot = new GameObject("Gate_LeafLeft");
      leftPivot.transform.SetParent(root.transform, false);
      leftPivot.transform.localPosition = new Vector3(-0.35f, 0.20f, 0f);
      GameObject leftLeaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
      leftLeaf.transform.SetParent(leftPivot.transform, false);
      leftLeaf.transform.localPosition = new Vector3(0.172f, 0.02f, 0f);
      leftLeaf.transform.localScale = new Vector3(0.344f, 0.34f, 0.06f);
      Destroy(leftLeaf.GetComponent<Collider>());
      leftLeaf.GetComponent<Renderer>().sharedMaterial = _fallbackBambooMat;

      var rightPivot = new GameObject("Gate_LeafRight");
      rightPivot.transform.SetParent(root.transform, false);
      rightPivot.transform.localPosition = new Vector3(0.35f, 0.20f, 0f);
      GameObject rightLeaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
      rightLeaf.transform.SetParent(rightPivot.transform, false);
      rightLeaf.transform.localPosition = new Vector3(-0.172f, 0.02f, 0f);
      rightLeaf.transform.localScale = new Vector3(0.344f, 0.34f, 0.06f);
      Destroy(rightLeaf.GetComponent<Collider>());
      rightLeaf.GetComponent<Renderer>().sharedMaterial = _fallbackBambooMat;
      return root;
    }

    private GameObject CreateFallbackCulvert(Vector3 worldPos, Quaternion rot, Transform parent)
    {
      EnsureFallbackMaterials();
      var root = new GameObject("CulvertFallback");
      root.transform.SetParent(parent, false);
      root.transform.position = worldPos;
      root.transform.rotation = rot;

      GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
      body.transform.SetParent(root.transform, false);
      body.transform.localPosition = new Vector3(0f, 0.26f, 0f);
      body.transform.localScale = new Vector3(0.92f, 0.48f, 0.88f);
      Destroy(body.GetComponent<Collider>());
      body.GetComponent<Renderer>().sharedMaterial = _fallbackBrickMat;

      GameObject mouth = GameObject.CreatePrimitive(PrimitiveType.Cube);
      mouth.transform.SetParent(root.transform, false);
      mouth.transform.localPosition = new Vector3(0f, 0.18f, 0.43f);
      mouth.transform.localScale = new Vector3(0.56f, 0.34f, 0.08f);
      Destroy(mouth.GetComponent<Collider>());
      mouth.GetComponent<Renderer>().sharedMaterial = _fallbackDarkMat;

      GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
      cap.transform.SetParent(root.transform, false);
      cap.transform.localPosition = new Vector3(0f, 0.52f, -0.04f);
      cap.transform.localScale = new Vector3(0.82f, 0.06f, 0.72f);
      Destroy(cap.GetComponent<Collider>());
      cap.GetComponent<Renderer>().sharedMaterial = _fallbackMossMat;
      return root;
    }

    // ==================== MATERIAL HELPERS ====================

    private static Material MakeToonColorMat(Shader shader, Color col)
    {
      var mat = new Material(shader);
      if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
      else if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
      return mat;
    }

    private void EnsureBadgeMaterials()
    {
      if (_badgeCh0Mat != null) return;
      Shader shader = GheGame.Core.Unity.ShaderRegistry.FindWithFallback("FloatMarket/ToonOutline", "Universal Render Pipeline/Lit");
      _badgeCh0Mat = MakeToonColorMat(shader, Channel0Color);
      _badgeCh1Mat = MakeToonColorMat(shader, Channel1Color);
      _badgePair0Mat = MakeToonColorMat(shader, Pair0Color);
      _badgePair1Mat = MakeToonColorMat(shader, Pair1Color);
      _lampClosedMat = MakeToonColorMat(shader, LampClosedColor);
      _lampOpenMat = MakeToonColorMat(shader, LampOpenColor);
    }

    private void EnsureLinkMaterials()
    {
      if (_linkMatCh0 != null) return;
      _dashTex = new Texture2D(16, 4, TextureFormat.RGBA32, mipChain: false);
      _dashTex.wrapMode = TextureWrapMode.Repeat;
      for (int y = 0; y < 4; y++)
      {
        for (int x = 0; x < 16; x++)
        {
          _dashTex.SetPixel(x, y, x < 9 ? Color.white : new Color(1f, 1f, 1f, 0f));
        }
      }
      _dashTex.Apply();

      Shader lineShader = GheGame.Core.Unity.ShaderRegistry.Find("Sprites/Default");
      _linkMatCh0 = new Material(lineShader) { mainTexture = _dashTex, color = new Color(Channel0Color.r, Channel0Color.g, Channel0Color.b, 0.72f) };
      _linkMatCh1 = new Material(lineShader) { mainTexture = _dashTex, color = new Color(Channel1Color.r, Channel1Color.g, Channel1Color.b, 0.72f) };
    }

    private void EnsureFallbackMaterials()
    {
      if (_fallbackLeafMat != null) return;
      Shader shader = GheGame.Core.Unity.ShaderRegistry.FindWithFallback("FloatMarket/ToonOutline", "Universal Render Pipeline/Lit");
      _fallbackLeafMat = MakeToonColorMat(shader, new Color(0.16f, 0.48f, 0.18f, 1f));
      _fallbackFlowerMat = MakeToonColorMat(shader, new Color(0.80f, 0.56f, 0.94f, 1f));
      _fallbackWoodMat = MakeToonColorMat(shader, new Color(0.60f, 0.40f, 0.22f, 1f));
      _fallbackBambooMat = MakeToonColorMat(shader, new Color(0.77f, 0.60f, 0.34f, 1f));
      _fallbackBrassMat = MakeToonColorMat(shader, new Color(0.84f, 0.66f, 0.25f, 1f));
      _fallbackBrickMat = MakeToonColorMat(shader, new Color(0.70f, 0.38f, 0.27f, 1f));
      _fallbackMossMat = MakeToonColorMat(shader, new Color(0.27f, 0.56f, 0.24f, 1f));
      _fallbackDarkMat = MakeToonColorMat(shader, new Color(0.11f, 0.10f, 0.12f, 1f));
    }

    private static Transform FindDescendant(Transform root, string targetName)
    {
      if (root == null) return null;
      for (int i = 0; i < root.childCount; i++)
      {
        Transform child = root.GetChild(i);
        if (child.name == targetName) return child;
        Transform nested = FindDescendant(child, targetName);
        if (nested != null) return nested;
      }
      return null;
    }

  }
}
