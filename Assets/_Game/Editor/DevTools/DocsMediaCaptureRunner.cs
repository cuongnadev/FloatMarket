#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GheGame.Composition;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Tutorial;
using GheGame.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GheGame.Game
{
    /// <summary>
    /// Play Mode driver spawned by DocsMediaCaptureEditor to record clean Portrait screenshots
    /// and raw 12 FPS PNG frame sequences for README/docs GIF encoding.
    /// Compiled only in UNITY_EDITOR so player builds (Android/PC) exclude it completely.
    /// </summary>
    public sealed class DocsMediaCaptureRunner : MonoBehaviour
    {
        private const string CaptureRootDir = "Temp/DocsCapture";
        private const string GameplayFramesDir = "Temp/DocsCapture/gameplay";
        private const string WinFramesDir = "Temp/DocsCapture/win";

        private const int TargetCaptureFps = 12;
        private const int MaxGameplayRunFrames = 90;
        private const int WinOverlapFrames = 10;
        private const int SharedDockFrames = 4;
        private const int MaxWinFrames = 46;

        private static readonly Cell[] W101Stroke =
        {
            new Cell(1, 5),
            new Cell(2, 5),
            new Cell(3, 5),
            new Cell(4, 5),
            new Cell(5, 5),
            new Cell(6, 5),
            new Cell(6, 4),
            new Cell(6, 3),
            new Cell(6, 2),
            new Cell(7, 2),
            new Cell(8, 2)
        };

        private static readonly string[] IntPrefKeys =
        {
            "FloatMarket_Cleared_w1-01",
            "FloatMarket_UnlockedCount",
            "FloatMarket_HintBoosters"
        };

        private static readonly string[] StringPrefKeys =
        {
            "FloatMarket_EconomySave_v1"
        };

        private readonly Dictionary<string, (bool exists, int value)> _savedIntPrefs =
            new Dictionary<string, (bool, int)>();
        private readonly Dictionary<string, (bool exists, string value)> _savedStringPrefs =
            new Dictionary<string, (bool, string)>();

        private bool _savedRunInBackground;
        private bool _stateCaptured;
        private bool _cleanedUp;
        private int _capturedWidth;
        private int _capturedHeight;
        private int _gameplayIdx;
        private int _winIdx;

        public void BeginCapture()
        {
            SnapshotState();
            Application.runInBackground = true;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            StartCoroutine(CaptureSequenceRoutine());
        }

        private void OnDestroy()
        {
            RestoreState();
        }

        private void SnapshotState()
        {
            if (_stateCaptured) return;
            _stateCaptured = true;
            _savedRunInBackground = Application.runInBackground;

            _savedIntPrefs.Clear();
            for (int i = 0; i < IntPrefKeys.Length; i++)
            {
                string key = IntPrefKeys[i];
                bool exists = PlayerPrefs.HasKey(key);
                _savedIntPrefs[key] = (exists, exists ? PlayerPrefs.GetInt(key) : 0);
            }

            _savedStringPrefs.Clear();
            for (int i = 0; i < StringPrefKeys.Length; i++)
            {
                string key = StringPrefKeys[i];
                bool exists = PlayerPrefs.HasKey(key);
                _savedStringPrefs[key] = (exists, exists ? PlayerPrefs.GetString(key) : string.Empty);
            }
        }

        private void RestoreState()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Time.captureFramerate = 0;

            if (!_stateCaptured) return;
            Application.runInBackground = _savedRunInBackground;

            foreach (var kv in _savedIntPrefs)
            {
                if (kv.Value.exists) PlayerPrefs.SetInt(kv.Key, kv.Value.value);
                else PlayerPrefs.DeleteKey(kv.Key);
            }

            foreach (var kv in _savedStringPrefs)
            {
                if (kv.Value.exists) PlayerPrefs.SetString(kv.Key, kv.Value.value);
                else PlayerPrefs.DeleteKey(kv.Key);
            }

            PlayerPrefs.Save();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneNames.Gameplay) return;

            // Disable TutorialManager before its Start() runs so spotlights/hands do not cover the board.
            TutorialManager[] managers = UnityEngine.Object.FindObjectsOfType<TutorialManager>(true);
            for (int i = 0; i < managers.Length; i++)
            {
                if (managers[i] != null)
                {
                    managers[i].StopAllCoroutines();
                    managers[i].enabled = false;
                }
            }
        }

        private IEnumerator CaptureSequenceRoutine()
        {
            // 1. Settle MainMenu and dismiss any auto-opened Daily Rewards popup.
            yield return WaitUnscaled(0.6f);
            while (CloudTransition.IsTransitioning)
            {
                yield return null;
            }

            MainMenuController menuCtrl = UnityEngine.Object.FindObjectOfType<MainMenuController>(true);
            if (menuCtrl == null)
            {
                Debug.LogError("[DocsMediaCapture] MainMenuController not found on MainMenu scene.");
                FinishAndExit(writeDoneMarker: false);
                yield break;
            }

            menuCtrl.EditorDismissDailyPopup();
            yield return WaitFrames(3);

            // 2. Capture clean MainMenu screenshot.
            yield return CapturePngRoutine(Path.Combine(CaptureRootDir, "main-menu.png"), warnIfLandscape: true);

            // 3. Open Chapter 1 level select and wait for all 18 buttons to pop in.
            menuCtrl.EditorOpenLevelSelectChapter(1);
            yield return WaitUnscaled(1.5f);
            yield return CapturePngRoutine(Path.Combine(CaptureRootDir, "level-select.png"), warnIfLandscape: false);

            // 4. Load Gameplay scene on w1-01 (index 0).
            AppCompositionRoot.EnsureInitialized();
            AppCompositionRoot.LevelProgression.SelectLevel(0);
            SceneManager.LoadScene(SceneNames.Gameplay);

            BoardBuilder3D board = null;
            GameplayRunner runner = null;
            PathDrawerInput pathDrawer = null;

            float waitTimeout = 10f;
            float waited = 0f;
            while (waited < waitTimeout)
            {
                if (board == null) board = UnityEngine.Object.FindObjectOfType<BoardBuilder3D>(true);
                if (runner == null) runner = UnityEngine.Object.FindObjectOfType<GameplayRunner>(true);
                if (pathDrawer == null) pathDrawer = UnityEngine.Object.FindObjectOfType<PathDrawerInput>(true);

                if (board != null && runner != null && pathDrawer != null && board.CurrentLevel != null && !CloudTransition.IsTransitioning)
                {
                    break;
                }

                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (board == null || runner == null || pathDrawer == null || board.CurrentLevel == null)
            {
                Debug.LogError("[DocsMediaCapture] Timed out waiting for Gameplay scene systems (BoardBuilder3D / GameplayRunner / PathDrawerInput).");
                FinishAndExit(writeDoneMarker: false);
                yield break;
            }

            yield return WaitUnscaled(0.45f);
            yield return CapturePngRoutine(Path.Combine(CaptureRootDir, "gameplay-level1.png"), warnIfLandscape: false);

            // 6. Switch to fixed 12 FPS capture step for stutter-free GIF frames.
            Time.captureFramerate = TargetCaptureFps;
            _gameplayIdx = 0;
            _winIdx = 0;
            var recentGameplayPaths = new Queue<string>(WinOverlapFrames);

            // Hold 6 idle frames on clean w1-01.
            for (int i = 0; i < 6; i++)
            {
                yield return CaptureSequenceFrame(saveGameplay: true, saveWin: false, recentGameplayPaths);
            }

            // Draw w1-01 solution stroke smoothly.
            Cell cur = W101Stroke[0];
            pathDrawer.EditorBeginStroke(cur);
            for (int i = 1; i < W101Stroke.Length; i++)
            {
                Cell next = W101Stroke[i];
                if (pathDrawer.EditorStepStroke(cur, next))
                {
                    cur = next;
                }
                yield return CaptureSequenceFrame(saveGameplay: true, saveWin: false, recentGameplayPaths);
                yield return CaptureSequenceFrame(saveGameplay: true, saveWin: false, recentGameplayPaths);
            }
            pathDrawer.EditorEndStroke();

            // Pause briefly after finishing the path before launching the boat.
            for (int i = 0; i < 5; i++)
            {
                yield return CaptureSequenceFrame(saveGameplay: true, saveWin: false, recentGameplayPaths);
            }

            RunResult check = Simulation.Run(board.CurrentLevel, pathDrawer.BuildPlacement());
            if (check.Outcome != Outcome.Won)
            {
                Debug.LogWarning($"[DocsMediaCapture] w1-01 verification run returned {check.Outcome} ({check.Reason}); continuing capture anyway.");
            }

            // 7. Run simulation and capture boat travel up to docking.
            runner.RunSimulation();
            int runFrames = 0;
            while (runner != null && runner.IsRunning && !runner.IsDeparting && runFrames < MaxGameplayRunFrames)
            {
                yield return CaptureSequenceFrame(saveGameplay: true, saveWin: false, recentGameplayPaths);
                runFrames++;
            }

            // Copy the last 10 approach/dock frames into win/ so win-state.gif opens smoothly on docking.
            while (recentGameplayPaths.Count > 0)
            {
                string srcPath = recentGameplayPaths.Dequeue();
                if (File.Exists(srcPath))
                {
                    string dstPath = Path.Combine(WinFramesDir, $"frame_{_winIdx:D4}.png");
                    File.Copy(srcPath, dstPath, overwrite: true);
                    _winIdx++;
                }
            }

            // Capture 4 shared dock celebration frames into both gameplay/ and win/.
            for (int i = 0; i < SharedDockFrames; i++)
            {
                yield return CaptureSequenceFrame(saveGameplay: true, saveWin: true, null);
            }

            // 8. Finish capturing departure and victory coin banner for win-state.gif.
            while (runner != null && runner.IsDeparting && !CloudTransition.IsTransitioning && _winIdx < MaxWinFrames)
            {
                yield return CaptureSequenceFrame(saveGameplay: false, saveWin: true, null);
            }

            FinishAndExit(writeDoneMarker: true);
        }

        private IEnumerator CaptureSequenceFrame(bool saveGameplay, bool saveWin, Queue<string> recentGameplayPaths)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null)
            {
                Debug.LogWarning("[DocsMediaCapture] ScreenCapture.CaptureScreenshotAsTexture returned null frame.");
                yield break;
            }

            _capturedWidth = tex.width;
            _capturedHeight = tex.height;
            byte[] png = tex.EncodeToPNG();
            Destroy(tex);

            if (saveGameplay)
            {
                string path = Path.Combine(GameplayFramesDir, $"frame_{_gameplayIdx:D4}.png");
                File.WriteAllBytes(path, png);
                _gameplayIdx++;

                if (recentGameplayPaths != null)
                {
                    if (recentGameplayPaths.Count >= WinOverlapFrames)
                    {
                        recentGameplayPaths.Dequeue();
                    }
                    recentGameplayPaths.Enqueue(path);
                }
            }

            if (saveWin)
            {
                string path = Path.Combine(WinFramesDir, $"frame_{_winIdx:D4}.png");
                File.WriteAllBytes(path, png);
                _winIdx++;
            }
        }

        private IEnumerator CapturePngRoutine(string outputPath, bool warnIfLandscape)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null)
            {
                Debug.LogWarning($"[DocsMediaCapture] Failed to capture {outputPath} (null texture).");
                yield break;
            }

            _capturedWidth = tex.width;
            _capturedHeight = tex.height;
            if (warnIfLandscape && tex.width > tex.height)
            {
                Debug.LogWarning($"[DocsMediaCapture] Game View is landscape ({tex.width}x{tex.height}). Switch Game View to Portrait (e.g. 1080x1920) for portrait docs media.");
            }

            byte[] png = tex.EncodeToPNG();
            Destroy(tex);
            File.WriteAllBytes(outputPath, png);
        }

        private static IEnumerator WaitUnscaled(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static IEnumerator WaitFrames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private void FinishAndExit(bool writeDoneMarker)
        {
            if (writeDoneMarker)
            {
                string markerPath = Path.Combine(CaptureRootDir, "capture_done.txt");
                string info =
                    $"width={_capturedWidth}\n" +
                    $"height={_capturedHeight}\n" +
                    $"gameplay_frames={_gameplayIdx}\n" +
                    $"win_frames={_winIdx}\n" +
                    $"timestamp={DateTime.Now:O}\n";
                File.WriteAllText(markerPath, info);
                Debug.Log($"[DocsMediaCapture] Done! Captured 3 PNGs + {_gameplayIdx} gameplay frames + {_winIdx} win frames in {CaptureRootDir}/");
            }

            RestoreState();
            EditorApplication.isPlaying = false;
        }
    }
}
#endif
