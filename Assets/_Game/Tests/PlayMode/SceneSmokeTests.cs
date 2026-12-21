using System.Collections;
using System.Collections.Generic;
using GheGame.Composition;
using GheGame.Game;
using GheGame.Game.Gameplay;
using GheGame.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GheGame.Tests.PlayMode
{
  /// <summary>
  /// Verifies all 4 build scenes load sequentially without Unity Error/Exception/Assert logs.
  /// </summary>
  public class SceneSmokeTests
  {
    private readonly List<string> _errorLogs = new List<string>();

    [SetUp]
    public void SetUp()
    {
      _errorLogs.Clear();
      Application.logMessageReceived += HandleLogMessage;
    }

    [TearDown]
    public void TearDown()
    {
      Application.logMessageReceived -= HandleLogMessage;

      BootFadeController bootCtrl = Object.FindObjectOfType<BootFadeController>();
      if (bootCtrl != null)
      {
        Object.Destroy(bootCtrl.transform.root.gameObject);
      }
    }

    [UnityTest]
    public IEnumerator LoadAllScenesSequentially_LogsNoErrors()
    {
      yield return LoadSceneAndSettle(SceneNames.Boot, settleFrames: 2);
      string afterBoot = SceneManager.GetActiveScene().name;
      Assert.IsTrue(
        afterBoot == SceneNames.Boot || afterBoot == SceneNames.MainMenu,
        $"Expected active scene Boot or MainMenu after loading Boot, got '{afterBoot}'.");

      // Wait for BootFadeController to finish its splash transition and clean up DontDestroyOnLoad overlay
      float bootTimeout = 8f;
      while (Object.FindObjectOfType<BootFadeController>() != null && bootTimeout > 0f)
      {
        bootTimeout -= Time.unscaledDeltaTime;
        yield return null;
      }

      BootFadeController leftoverBoot = Object.FindObjectOfType<BootFadeController>();
      if (leftoverBoot != null)
      {
        Object.Destroy(leftoverBoot.transform.root.gameObject);
        yield return null;
      }

      yield return LoadSceneAndSettle(SceneNames.MainMenu, settleFrames: 3);
      Assert.AreEqual(SceneNames.MainMenu, SceneManager.GetActiveScene().name);

      yield return LoadSceneAndSettle(SceneNames.Shop, settleFrames: 3);
      Assert.AreEqual(SceneNames.Shop, SceneManager.GetActiveScene().name);

      AppCompositionRoot.EnsureInitialized();
      AppCompositionRoot.LevelProgression.SelectLevel(0);
      yield return LoadSceneAndSettle(SceneNames.Gameplay, settleFrames: 3);
      Assert.AreEqual(SceneNames.Gameplay, SceneManager.GetActiveScene().name);

      Assert.IsEmpty(_errorLogs, "Unexpected error logs captured during scene smoke test:\n" + string.Join("\n", _errorLogs));
    }

    private static IEnumerator LoadSceneAndSettle(string sceneName, int settleFrames)
    {
      AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
      Assert.IsNotNull(op, $"LoadSceneAsync failed for scene '{sceneName}'. Ensure it is enabled in Build Settings.");
      while (!op.isDone)
      {
        yield return null;
      }

      for (int i = 0; i < settleFrames; i++)
      {
        yield return null;
      }
    }

    private void HandleLogMessage(string condition, string stackTrace, LogType type)
    {
      if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
      {
        _errorLogs.Add($"[{type}] {condition}");
      }
    }
  }
}
