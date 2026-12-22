using System;
using System.Collections;
using System.IO;
using GheGame.Composition;
using GheGame.Game;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;

namespace GheGame.Tests.PlayMode
{
  /// <summary>
  /// Opt-in PlayMode benchmark and screenshot capture utility.
  /// Runs only when environment variable FLOATMARKET_BENCH_STAGE is set (e.g. "before" or "after").
  /// </summary>
  [TestFixture]
  [Category("Benchmark")]
  public class PolishBenchmarkTests
  {
    private const string ArtifactDir = @"C:\Users\cuong\.gemini\antigravity\brain\3ce6ff4a-6590-474d-af07-ccca43060e24";
    private const string ScratchDir = @"C:\Users\cuong\.gemini\antigravity\brain\3ce6ff4a-6590-474d-af07-ccca43060e24\scratch";

    [Serializable]
    private sealed class LevelBenchEntry
    {
      public string levelId;
      public int levelIndex;
      public float avgFps;
      public float minFps;
      public long avgDrawCalls;
      public long avgBatches;
      public long avgSetPassCalls;
      public long avgTriangles;
      public long avgVertices;
      public long totalUsedMemBytes;
      public long textureMemBytes;
      public int meshRendererCount;
      public int uniqueMaterialCount;
      public int instancedMaterialCount;
      public int shadowCasterCount;
      public string screenshotPath;
    }

    [Serializable]
    private sealed class BenchReport
    {
      public string stage;
      public string gpuName;
      public string unityVersion;
      public LevelBenchEntry w1_01;
      public LevelBenchEntry w1_06;
    }

    [UnityTest]
    public IEnumerator CaptureBenchmarkAndScreenshots()
    {
      string stage = Environment.GetEnvironmentVariable("FLOATMARKET_BENCH_STAGE");
      if (string.IsNullOrWhiteSpace(stage))
      {
        Assert.Ignore("Benchmark skipped unless FLOATMARKET_BENCH_STAGE is set.");
      }

      stage = stage.Trim().ToLowerInvariant();
      Directory.CreateDirectory(ArtifactDir);
      Directory.CreateDirectory(ScratchDir);

      var report = new BenchReport
      {
        stage = stage,
        gpuName = SystemInfo.graphicsDeviceName,
        unityVersion = Application.unityVersion
      };

      yield return MeasureLevel(0, "w1_01", stage, entry => report.w1_01 = entry);
      yield return MeasureLevel(5, "w1_06", stage, entry => report.w1_06 = entry);

      string jsonPath = Path.Combine(ScratchDir, $"bench_{stage}.json");
      File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true));
      Debug.Log($"[PolishBenchmarkTests] Saved benchmark report to {jsonPath}");
    }

    private static IEnumerator MeasureLevel(int levelIndex, string tag, string stage, Action<LevelBenchEntry> assign)
    {
      AppCompositionRoot.EnsureInitialized();
      AppCompositionRoot.LevelProgression.SelectLevel(levelIndex);

      AsyncOperation op = SceneManager.LoadSceneAsync(SceneNames.Gameplay, LoadSceneMode.Single);
      Assert.IsNotNull(op, "Failed to load Gameplay scene.");
      while (!op.isDone) yield return null;

      // Warmup frames so camera framing, level generation, and GPU shaders stabilize.
      for (int i = 0; i < 20; i++) yield return null;

      using var drawCallsRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
      using var batchesRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
      using var setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
      using var trisRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
      using var vertsRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
      using var totalMemRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
      using var texMemRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");

      const int sampleFrames = 60;
      double totalDt = 0.0;
      float maxDt = 0.0001f;
      long sumDraw = 0, sumBatch = 0, sumSetPass = 0, sumTris = 0, sumVerts = 0;
      int validSamples = 0;

      for (int i = 0; i < sampleFrames; i++)
      {
        yield return null;
        float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
        totalDt += dt;
        if (dt > maxDt) maxDt = dt;

        if (drawCallsRec.Valid) sumDraw += drawCallsRec.LastValue;
        if (batchesRec.Valid) sumBatch += batchesRec.LastValue;
        if (setPassRec.Valid) sumSetPass += setPassRec.LastValue;
        if (trisRec.Valid) sumTris += trisRec.LastValue;
        if (vertsRec.Valid) sumVerts += vertsRec.LastValue;
        validSamples++;
      }

      string shotPath = Path.Combine(ArtifactDir, $"{stage}_{tag}.png");
      CaptureCameraPng(Camera.main, shotPath, 540, 960);

      long avgDraw = validSamples > 0 ? sumDraw / validSamples : 0;
      long avgBatch = validSamples > 0 ? sumBatch / validSamples : 0;
      long avgSetPass = validSamples > 0 ? sumSetPass / validSamples : 0;
      long avgTris = validSamples > 0 ? sumTris / validSamples : 0;
      long avgVerts = validSamples > 0 ? sumVerts / validSamples : 0;

      MeshRenderer[] renderers = UnityEngine.Object.FindObjectsOfType<MeshRenderer>();
      var uniqueMats = new System.Collections.Generic.HashSet<Material>();
      int instancedMats = 0;
      int shadowCasters = 0;
      for (int i = 0; i < renderers.Length; i++)
      {
        MeshRenderer r = renderers[i];
        if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
        if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadowCasters++;
        Material[] mats = r.sharedMaterials;
        for (int j = 0; j < mats.Length; j++)
        {
          if (mats[j] != null && uniqueMats.Add(mats[j]) && mats[j].enableInstancing)
          {
            instancedMats++;
          }
        }
      }

      // Fallback scene mesh totals when running under batchmode where some render counters may read 0.
      // Guard against double-counting StaticBatchingUtility combined meshes shared across child MeshFilters.
      if (avgTris == 0)
      {
        MeshFilter[] filters = UnityEngine.Object.FindObjectsOfType<MeshFilter>();
        var countedCombined = new System.Collections.Generic.HashSet<Mesh>();
        long sceneTris = 0;
        long sceneVerts = 0;
        for (int i = 0; i < filters.Length; i++)
        {
          Mesh m = filters[i].sharedMesh;
          if (m == null) continue;
          if (m.name != null && m.name.StartsWith("Combined Mesh", StringComparison.Ordinal))
          {
            if (!countedCombined.Add(m)) continue;
          }
          for (int s = 0; s < m.subMeshCount; s++)
          {
            sceneTris += m.GetIndexCount(s) / 3;
          }
          sceneVerts += m.vertexCount;
        }
        avgTris = sceneTris;
        avgVerts = sceneVerts;
      }

      assign(new LevelBenchEntry
      {
        levelId = AppCompositionRoot.LevelProgression.CurrentLevelId,
        levelIndex = levelIndex,
        avgFps = totalDt > 0 ? (float)(sampleFrames / totalDt) : 0f,
        minFps = maxDt > 0 ? 1f / maxDt : 0f,
        avgDrawCalls = avgDraw,
        avgBatches = avgBatch,
        avgSetPassCalls = avgSetPass,
        avgTriangles = avgTris,
        avgVertices = avgVerts,
        totalUsedMemBytes = totalMemRec.Valid ? totalMemRec.LastValue : 0,
        textureMemBytes = texMemRec.Valid ? texMemRec.LastValue : 0,
        meshRendererCount = renderers.Length,
        uniqueMaterialCount = uniqueMats.Count,
        instancedMaterialCount = instancedMats,
        shadowCasterCount = shadowCasters,
        screenshotPath = shotPath
      });
    }

    private static void CaptureCameraPng(Camera cam, string path, int width, int height)
    {
      if (cam == null) return;
      var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
      RenderTexture prevTarget = cam.targetTexture;
      RenderTexture prevActive = RenderTexture.active;
      try
      {
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, mipChain: false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
      }
      finally
      {
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        UnityEngine.Object.Destroy(rt);
      }
    }
  }
}
