using System;
using System.IO;
using GheGame.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GheGame.Editor
{
    /// <summary>
    /// Entry point for the 1-click documentation media capture workflow triggered from FloatMarketToolWindow.
    /// Captures Portrait screenshots and raw PNG frame sequences into Temp/DocsCapture/.
    /// Intentionally defines NO [MenuItem] so Float Market keeps a single top-level menu entry.
    /// </summary>
    [InitializeOnLoad]
    public static class DocsMediaCaptureEditor
    {
        private const string PendingKey = "FloatMarket_DocsCapturePending";
        private const string PrevSceneKey = "FloatMarket_DocsCapturePrevScene";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        public const string CaptureRootDir = "Temp/DocsCapture";
        public const string GameplayFramesDir = "Temp/DocsCapture/gameplay";
        public const string WinFramesDir = "Temp/DocsCapture/win";

        static DocsMediaCaptureEditor()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        public static void StartCapture()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DocsMediaCapture] Cannot start capture while already in Play Mode.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string prevScene = SceneManager.GetActiveScene().path ?? string.Empty;
            SessionState.SetString(PrevSceneKey, prevScene);

            if (!File.Exists(MainMenuScenePath))
            {
                Debug.LogError($"[DocsMediaCapture] Scene not found: {MainMenuScenePath}");
                return;
            }

            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            FocusGameView();
            PrepareOutputDirectories();

            SessionState.SetBool(PendingKey, true);
            Debug.Log("[DocsMediaCapture] Starting automated Portrait capture into Temp/DocsCapture/...");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (!SessionState.GetBool(PendingKey, false))
                {
                    return;
                }

                SessionState.SetBool(PendingKey, false);
                var go = new GameObject("__DocsMediaCaptureRunner");
                UnityEngine.Object.DontDestroyOnLoad(go);
                var runner = go.AddComponent<DocsMediaCaptureRunner>();
                if (runner == null)
                {
                    Debug.LogError("[DocsMediaCapture] Failed to attach DocsMediaCaptureRunner component.");
                    UnityEngine.Object.Destroy(go);
                    EditorApplication.isPlaying = false;
                    return;
                }
                runner.BeginCapture();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                Time.captureFramerate = 0;
                string prevScene = SessionState.GetString(PrevSceneKey, string.Empty);
                if (!string.IsNullOrEmpty(prevScene))
                {
                    SessionState.SetString(PrevSceneKey, string.Empty);
                    if (File.Exists(prevScene))
                    {
                        EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
                    }
                }
            }
        }

        private static void FocusGameView()
        {
            Type gameViewType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType != null)
            {
                EditorWindow.GetWindow(gameViewType);
            }
        }

        private static void PrepareOutputDirectories()
        {
            if (Directory.Exists(CaptureRootDir))
            {
                Directory.Delete(CaptureRootDir, recursive: true);
            }
            Directory.CreateDirectory(CaptureRootDir);
            Directory.CreateDirectory(GameplayFramesDir);
            Directory.CreateDirectory(WinFramesDir);
        }
    }
}
