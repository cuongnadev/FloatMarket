// FloatMarketToolWindow.cs — Unified single-menu EditorWindow for Float Market.
// Top-level menu contains ONLY: "Float Market > Float Market Tool".
// Single-level left navigation sidebar: Level (primary), Mechanics, Shop, Portrait, UI, Audio.
// Hosts non-blocking async chapter generation/validation (EditorApplication.update),
// progress bar + Cancel, per-level Regenerate/Revalidate, grid preview overlay,
// safe save (passing levels only + confirmation dialog + timestamped backup), and log pane.

using System;
using System.Collections.Generic;
using System.IO;
using GheGame.Core;
using GheGame.Editor.LevelGen;
using UnityEditor;
using UnityEngine;

namespace GheGame.Editor
{
    public sealed class FloatMarketToolWindow : EditorWindow
    {
        private enum ToolSection { Level, Mechanics, Shop, Portrait, UI, Audio }

        private ToolSection _section = ToolSection.Level;
        private List<ChapterConfig> _configs = new List<ChapterConfig>();
        private int _selectedConfigIdx;
        private int _selectedLevelIdx;
        private bool _showSolutionOverlay = true;
        private bool _showConfigFoldout;
        private Vector2 _mainScroll;
        private Vector2 _levelsScroll;
        private Vector2 _logScroll;

        private readonly List<string> _logs = new List<string>(64);
        private bool _capturingLogs;

        // Async stepwise session
        private ChapterGenerationSession _session;
        private double _sessionStartTime;
        private bool _updatingAllChapter;
        private int _singleTargetIdx = -1;

        private static readonly string[] SectionLabels = { "Level", "Mechanics", "Shop", "Portrait", "UI", "Audio" };
        private const string LevelsFolderPath = "Assets/_Game/Resources/Levels";
        private const string BackupRootPath = "Backups";

        [MenuItem("Float Market/Float Market Tool", false, 0)]
        public static void OpenWindow()
        {
            var win = GetWindow<FloatMarketToolWindow>("Float Market Tool");
            win.minSize = new Vector2(980f, 660f);
            win.Show();
        }

        private void OnEnable()
        {
            _configs = ChapterConfig.EnsureDefaultChapterConfigs();
            _selectedConfigIdx = Mathf.Clamp(_selectedConfigIdx, 0, Mathf.Max(0, _configs.Count - 1));
            Application.logMessageReceived += HandleUnityLog;
            AddLog("Đã mở Float Market Tool.");
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleUnityLog;
            EditorApplication.update -= PumpSession;
            _session = null;
        }

        private void HandleUnityLog(string condition, string stackTrace, LogType type)
        {
            if (!_capturingLogs) return;
            string tag = type == LogType.Error || type == LogType.Exception ? "[LỖI] " : (type == LogType.Warning ? "[CẢNH BÁO] " : "");
            AddLog(tag + condition);
        }

        private void AddLog(string msg)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
            _logs.Add(line);
            if (_logs.Count > 200) _logs.RemoveAt(0);
            _logScroll.y = float.MaxValue;
            Repaint();
        }

        private void RunWithLogCapture(string label, Action action)
        {
            AddLog($"▶ {label}...");
            _capturingLogs = true;
            try
            {
                action();
                AddLog($"✓ Hoàn tất: {label}");
            }
            catch (Exception ex)
            {
                AddLog($"✗ Lỗi ({label}): {ex.Message}");
                Debug.LogException(ex);
            }
            finally
            {
                _capturingLogs = false;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawSidebar();

            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawActiveSection();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            DrawLogPane();
        }

        private void DrawSidebar()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(148f), GUILayout.ExpandHeight(true));
            GUILayout.Space(6f);
            var titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            GUILayout.Label("Float Market", titleStyle);
            GUILayout.Space(8f);

            for (int i = 0; i < SectionLabels.Length; i++)
            {
                bool active = (int)_section == i;
                GUI.backgroundColor = active ? new Color(0.28f, 0.72f, 0.65f) : Color.white;
                if (GUILayout.Button(SectionLabels[i], GUILayout.Height(34f)))
                {
                    _section = (ToolSection)i;
                }
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            EditorGUILayout.HelpBox("Menu duy nhất:\nFloat Market >\nFloat Market Tool", MessageType.None);
            EditorGUILayout.EndVertical();
        }

        private void DrawActiveSection()
        {
            switch (_section)
            {
                case ToolSection.Level:
                    DrawLevelSection();
                    break;
                case ToolSection.Mechanics:
                    DrawMechanicsSection();
                    break;
                case ToolSection.Shop:
                    DrawShopSection();
                    break;
                case ToolSection.Portrait:
                    DrawPortraitSection();
                    break;
                case ToolSection.UI:
                    DrawUiSection();
                    break;
                case ToolSection.Audio:
                    DrawAudioSection();
                    break;
            }
        }

        // ==================== LEVEL GENERATOR & VALIDATOR ====================

        private void DrawLevelSection()
        {
            if (_configs == null || _configs.Count == 0)
            {
                _configs = ChapterConfig.EnsureDefaultChapterConfigs();
            }

            // Chapter selector bar
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Chương:", GUILayout.Width(58f));
            string[] names = new string[_configs.Count];
            for (int i = 0; i < _configs.Count; i++)
                names[i] = $"Ch.{_configs[i].settings.chapterNumber}: {_configs[i].settings.chapterName} ({_configs[i].settings.levels.Count} màn)";
            int newIdx = EditorGUILayout.Popup(_selectedConfigIdx, names, GUILayout.Width(270f));
            if (newIdx != _selectedConfigIdx)
            {
                _selectedConfigIdx = newIdx;
                _selectedLevelIdx = 0;
            }

            GUILayout.Space(8f);
            ChapterConfig cfg = _configs[_selectedConfigIdx];
            GUILayout.Label("Seed gốc:", GUILayout.Width(64f));
            cfg.settings.baseSeed = EditorGUILayout.IntField(cfg.settings.baseSeed, GUILayout.Width(100f));
            if (GUILayout.Button("Random", EditorStyles.toolbarButton, GUILayout.Width(62f)))
            {
                cfg.settings.baseSeed = UnityEngine.Random.Range(100000, 999999999);
                cfg.Persist();
                AddLog($"Đổi seed gốc Ch.{cfg.settings.chapterNumber} -> {cfg.settings.baseSeed}");
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Khôi phục mặc định", EditorStyles.toolbarButton, GUILayout.Width(120f)))
            {
                if (EditorUtility.DisplayDialog("Khôi phục mặc định", $"Đặt lại cấu hình mặc định cho Chương {cfg.settings.chapterNumber}?", "Đồng ý", "Hủy"))
                {
                    cfg.ResetToDefaults();
                    AddLog($"Đã khôi phục mặc định ChapterConfig Ch.{cfg.settings.chapterNumber}.");
                }
            }
            EditorGUILayout.EndHorizontal();

            bool busy = _session != null && !_session.IsDone;

            // Primary action bar
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUI.enabled = !busy;
            if (GUILayout.Button("Generate chương", GUILayout.Height(30f), GUILayout.Width(140f)))
            {
                StartGenerateChapter(cfg);
            }
            if (GUILayout.Button("Nạp JSON & Validate", GUILayout.Height(30f), GUILayout.Width(155f)))
            {
                StartValidateExistingChapter(cfg);
            }
            if (GUILayout.Button("Lưu màn Đạt", GUILayout.Height(30f), GUILayout.Width(120f)))
            {
                SavePassingLevelsWithConfirm(cfg);
            }
            if (GUILayout.Button("Lưu cấu hình", GUILayout.Height(30f), GUILayout.Width(105f)))
            {
                cfg.Persist();
                AddLog($"Đã lưu cấu hình {cfg.name}.");
            }
            GUI.enabled = busy;
            if (GUILayout.Button("Hủy", GUILayout.Height(30f), GUILayout.Width(70f)))
            {
                _session?.Cancel();
                EditorApplication.update -= PumpSession;
                AddLog("Đã hủy tiến trình generate/validate.");
            }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            _showSolutionOverlay = GUILayout.Toggle(_showSolutionOverlay, "Overlay lời giải", GUILayout.Width(115f));
            EditorGUILayout.EndHorizontal();

            // Progress bar
            if (busy || (_session != null && !string.IsNullOrEmpty(_session.StatusText)))
            {
                Rect pbRect = EditorGUILayout.GetControlRect(false, 20f);
                float p = _session != null ? _session.Progress01 : 0f;
                string txt = _session != null ? _session.StatusText : "";
                EditorGUI.ProgressBar(pbRect, p, txt);
            }

            // Config foldout
            _showConfigFoldout = EditorGUILayout.Foldout(_showConfigFoldout, "Cấu hình ChapterConfig (SAW / SA / Timeout / Trọng số độ khó / Danh sách màn)", true);
            if (_showConfigFoldout)
            {
                DrawConfigEditor(cfg);
            }

            // Split pane: Left = results table, Right = Grid Preview + metrics
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));

            // Table
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(475f), GUILayout.ExpandHeight(true));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Màn", EditorStyles.boldLabel, GUILayout.Width(50f));
            GUILayout.Label("Trạng thái", EditorStyles.boldLabel, GUILayout.Width(78f));
            GUILayout.Label("Len", EditorStyles.boldLabel, GUILayout.Width(32f));
            GUILayout.Label("Vẽ%", EditorStyles.boldLabel, GUILayout.Width(44f));
            GUILayout.Label("Sol", EditorStyles.boldLabel, GUILayout.Width(30f));
            GUILayout.Label("State", EditorStyles.boldLabel, GUILayout.Width(44f));
            GUILayout.Label("Diff", EditorStyles.boldLabel, GUILayout.Width(40f));
            GUILayout.Label("Thao tác", EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();

            _levelsScroll = EditorGUILayout.BeginScrollView(_levelsScroll);
            for (int i = 0; i < cfg.settings.levels.Count; i++)
            {
                LevelSlotSpec spec = cfg.settings.levels[i];
                PersistedLevelResult res = cfg.GetOrCreateResult(spec.levelId, i);
                bool selected = i == _selectedLevelIdx;

                GUI.backgroundColor = selected ? new Color(0.75f, 0.90f, 1f) : Color.white;
                EditorGUILayout.BeginHorizontal(EditorStyles.toolbarButton);
                if (GUILayout.Button(spec.levelId, EditorStyles.label, GUILayout.Width(50f)))
                {
                    _selectedLevelIdx = i;
                }

                string status = !res.hasData ? "Chưa chạy" : (res.report.timedOut ? "TIMEOUT" : (res.report.passed ? "ĐẠT" : "LỖI"));
                GUIStyle stStyle = new GUIStyle(EditorStyles.miniBoldLabel);
                stStyle.normal.textColor = !res.hasData ? Color.gray : (res.report.passed ? new Color(0.15f, 0.72f, 0.25f) : (res.report.timedOut ? new Color(0.95f, 0.62f, 0.12f) : new Color(0.88f, 0.24f, 0.20f)));
                if (GUILayout.Button(status, stStyle, GUILayout.Width(78f))) _selectedLevelIdx = i;

                GUILayout.Label(res.hasData ? res.report.shortestLen.ToString() : "-", GUILayout.Width(32f));
                GUILayout.Label(res.hasData ? $"{res.report.drawnPct:F0}%" : "-", GUILayout.Width(44f));
                GUILayout.Label(res.hasData ? res.report.solutionsCounted.ToString() : "-", GUILayout.Width(30f));
                GUILayout.Label(res.hasData ? res.report.statesExplored.ToString() : "-", GUILayout.Width(44f));
                GUILayout.Label(res.hasData ? $"{res.report.difficultyScore:F1}" : "-", GUILayout.Width(40f));

                GUI.enabled = !busy;
                if (GUILayout.Button("Sinh lại", EditorStyles.miniButtonLeft, GUILayout.Width(58f)))
                {
                    _selectedLevelIdx = i;
                    StartRegenerateSingle(cfg, i);
                }
                if (GUILayout.Button("Validate", EditorStyles.miniButtonRight, GUILayout.Width(58f)))
                {
                    _selectedLevelIdx = i;
                    StartValidateSingle(cfg, i);
                }
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            // Preview + details
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawSelectedLevelPreview(cfg);
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawConfigEditor(ChapterConfig cfg)
        {
            _mainScroll = EditorGUILayout.BeginScrollView(_mainScroll, GUILayout.MaxHeight(165f));
            var s = cfg.settings;
            EditorGUILayout.BeginHorizontal();
            s.validationTimeoutMs = EditorGUILayout.IntField("Timeout/màn (ms)", s.validationTimeoutMs);
            s.maxSolutionCount = EditorGUILayout.IntField("Số lời giải tối đa (k)", s.maxSolutionCount);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            s.sawMinLength = EditorGUILayout.IntField("SAW min", s.sawMinLength);
            s.sawMaxLength = EditorGUILayout.IntField("SAW max", s.sawMaxLength);
            s.sawTurnProbability = EditorGUILayout.Slider("P(rẽ)", s.sawTurnProbability, 0.05f, 0.9f);
            s.sawMaxBacktracks = EditorGUILayout.IntField("Max backtrack", s.sawMaxBacktracks);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            s.saInitialTemp = EditorGUILayout.FloatField("SA T₀", s.saInitialTemp);
            s.saCoolingRate = EditorGUILayout.FloatField("SA cooling", s.saCoolingRate);
            s.saMaxSteps = EditorGUILayout.IntField("SA steps", s.saMaxSteps);
            s.saRestarts = EditorGUILayout.IntField("SA restarts", s.saRestarts);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            s.weights.w1 = EditorGUILayout.FloatField("w1 (len)", s.weights.w1);
            s.weights.w2 = EditorGUILayout.FloatField("w2 (mech)", s.weights.w2);
            s.weights.w3 = EditorGUILayout.FloatField("w3 (logSt)", s.weights.w3);
            s.weights.w4 = EditorGUILayout.FloatField("w4 (-sol)", s.weights.w4);
            EditorGUILayout.EndHorizontal();

            if (_selectedLevelIdx >= 0 && _selectedLevelIdx < s.levels.Count)
            {
                LevelSlotSpec lv = s.levels[_selectedLevelIdx];
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField($"Thông số màn đang chọn: {lv.levelId} — {lv.levelName}", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                lv.width = EditorGUILayout.IntField("Rộng (W)", lv.width);
                lv.height = EditorGUILayout.IntField("Cao (H)", lv.height);
                lv.boatCount = EditorGUILayout.IntSlider("Số ghe", lv.boatCount, 1, 3);
                lv.anchorBudget = EditorGUILayout.IntField("Neo", lv.anchorBudget);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                lv.minShortestLen = EditorGUILayout.IntField("Min len", lv.minShortestLen);
                lv.minDrawnPct = EditorGUILayout.FloatField("Min vẽ%", lv.minDrawnPct);
                lv.minStatesExplored = EditorGUILayout.IntField("Min state", lv.minStatesExplored);
                lv.maxSolutions = EditorGUILayout.IntField("Max sol", lv.maxSolutions);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                lv.minDifficulty = EditorGUILayout.FloatField("Diff min", lv.minDifficulty);
                lv.maxDifficulty = EditorGUILayout.FloatField("Diff max", lv.maxDifficulty);
                lv.allowedDropFromPrev = EditorGUILayout.FloatField("Cho giảm", lv.allowedDropFromPrev);
                EditorGUILayout.EndHorizontal();

                string allowedCsv = string.Join(", ", lv.allowedMechanics);
                string newAllowed = EditorGUILayout.TextField("Cơ chế cho phép", allowedCsv);
                if (newAllowed != allowedCsv) lv.allowedMechanics = ParseCsv(newAllowed);

                string introCsv = string.Join(", ", lv.introMechanics);
                string newIntro = EditorGUILayout.TextField("Cơ chế bắt buộc (intro)", introCsv);
                if (newIntro != introCsv) lv.introMechanics = ParseCsv(newIntro);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawSelectedLevelPreview(ChapterConfig cfg)
        {
            if (_selectedLevelIdx < 0 || _selectedLevelIdx >= cfg.settings.levels.Count) return;
            LevelSlotSpec spec = cfg.settings.levels[_selectedLevelIdx];
            PersistedLevelResult res = cfg.GetOrCreateResult(spec.levelId, _selectedLevelIdx);

            GUILayout.Label($"Preview: {spec.levelId} — {spec.levelName} (seed: {res.derivedSeed}, salt: {res.seedSalt})", EditorStyles.boldLabel);
            Rect previewRect = GUILayoutUtility.GetRect(240f, 240f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            Level parsed = null;
            if (res.hasData && !string.IsNullOrEmpty(res.levelJson))
            {
                try { parsed = LevelJsonDeserializer.FromJson(res.levelJson); } catch { parsed = null; }
            }
            else
            {
                string diskPath = Path.Combine(LevelsFolderPath, spec.levelId + ".json");
                if (File.Exists(diskPath))
                {
                    try { parsed = LevelJsonDeserializer.FromJson(File.ReadAllText(diskPath)); } catch { parsed = null; }
                }
            }

            LevelGridPreviewDrawer.DrawPreview(previewRect, parsed, _showSolutionOverlay);

            if (res.hasData && res.report != null)
            {
                var r = res.report;
                string mechStr = r.usedMechanics.Count > 0 ? string.Join(", ", r.usedMechanics) : "(cơ bản)";
                EditorGUILayout.HelpBox(
                    $"Cơ chế: {mechStr}\n" +
                    $"Greedy thất bại: {(r.greedyFailed ? "Có" : "Không (" + r.greedyBotThatWon + ")")} | " +
                    $"Không thừa: {(r.noRedundant ? "Có" : "Không")} | " +
                    $"Intro bắt buộc: {(r.introMechanicUsed ? "Có" : "Không")} | " +
                    $"Thời gian: {r.elapsedMs}ms",
                    r.passed ? MessageType.Info : MessageType.Warning);

                if (r.failReasons.Count > 0)
                {
                    EditorGUILayout.LabelField("Lý do chưa đạt:", EditorStyles.miniBoldLabel);
                    for (int i = 0; i < r.failReasons.Count; i++)
                        EditorGUILayout.LabelField("• " + r.failReasons[i], EditorStyles.wordWrappedMiniLabel);
                }
                if (r.redundantSuggestions.Count > 0)
                {
                    EditorGUILayout.LabelField("Đề xuất ablation:", EditorStyles.miniBoldLabel);
                    for (int i = 0; i < r.redundantSuggestions.Count; i++)
                        EditorGUILayout.LabelField("• " + r.redundantSuggestions[i], EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        // ==================== ASYNC SESSION MANAGEMENT ====================

        private void StartGenerateChapter(ChapterConfig cfg)
        {
            var targets = new List<(int, LevelSlotSpec, int)>();
            for (int i = 0; i < cfg.settings.levels.Count; i++)
            {
                LevelSlotSpec spec = cfg.settings.levels[i];
                PersistedLevelResult existing = cfg.GetOrCreateResult(spec.levelId, i);
                targets.Add((i, spec, existing.seedSalt));
            }
            _updatingAllChapter = true;
            _singleTargetIdx = -1;
            _session = new ChapterGenerationSession(cfg.settings, targets);
            _sessionStartTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= PumpSession;
            EditorApplication.update += PumpSession;
            AddLog($"Bắt đầu Generate Chương {cfg.settings.chapterNumber} (seed gốc {cfg.settings.baseSeed})...");
        }

        private void StartValidateExistingChapter(ChapterConfig cfg)
        {
            var targets = new List<(int, LevelSlotSpec, int)>();
            var levels = new List<Level>();
            for (int i = 0; i < cfg.settings.levels.Count; i++)
            {
                LevelSlotSpec spec = cfg.settings.levels[i];
                string diskPath = Path.Combine(LevelsFolderPath, spec.levelId + ".json");
                if (!File.Exists(diskPath))
                {
                    AddLog($"Bỏ qua {spec.levelId}: chưa có file {diskPath}");
                    continue;
                }
                targets.Add((i, spec, cfg.GetOrCreateResult(spec.levelId, i).seedSalt));
                levels.Add(LevelJsonDeserializer.FromJson(File.ReadAllText(diskPath)));
            }
            if (targets.Count == 0) return;

            _updatingAllChapter = true;
            _singleTargetIdx = -1;
            _session = new ChapterGenerationSession(cfg.settings, targets, levels);
            _sessionStartTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= PumpSession;
            EditorApplication.update += PumpSession;
            AddLog($"Bắt đầu nạp & Validate {targets.Count} màn JSON hiện tại của Chương {cfg.settings.chapterNumber}...");
        }

        private void StartRegenerateSingle(ChapterConfig cfg, int idx)
        {
            LevelSlotSpec spec = cfg.settings.levels[idx];
            PersistedLevelResult cur = cfg.GetOrCreateResult(spec.levelId, idx);
            cur.seedSalt += 1;
            double? prevDiff = idx > 0 ? GetPrevDifficulty(cfg, idx) : null;
            _updatingAllChapter = false;
            _singleTargetIdx = idx;
            _session = new ChapterGenerationSession(cfg.settings, new List<(int, LevelSlotSpec, int)> { (idx, spec, cur.seedSalt) }, prevDiff);
            _sessionStartTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= PumpSession;
            EditorApplication.update += PumpSession;
            AddLog($"Sinh lại {spec.levelId} (salt={cur.seedSalt})...");
        }

        private void StartValidateSingle(ChapterConfig cfg, int idx)
        {
            LevelSlotSpec spec = cfg.settings.levels[idx];
            PersistedLevelResult cur = cfg.GetOrCreateResult(spec.levelId, idx);
            string json = cur.hasData && !string.IsNullOrEmpty(cur.levelJson)
                ? cur.levelJson
                : (File.Exists(Path.Combine(LevelsFolderPath, spec.levelId + ".json")) ? File.ReadAllText(Path.Combine(LevelsFolderPath, spec.levelId + ".json")) : string.Empty);

            if (string.IsNullOrEmpty(json))
            {
                AddLog($"Chưa có dữ liệu để validate {spec.levelId}.");
                return;
            }
            Level lv = LevelJsonDeserializer.FromJson(json);
            double? prevDiff = idx > 0 ? GetPrevDifficulty(cfg, idx) : null;
            _updatingAllChapter = false;
            _singleTargetIdx = idx;
            _session = new ChapterGenerationSession(cfg.settings, new List<(int, LevelSlotSpec, int)> { (idx, spec, cur.seedSalt) }, new List<Level> { lv }, prevDiff);
            EditorApplication.update -= PumpSession;
            EditorApplication.update += PumpSession;
            AddLog($"Validate lại {spec.levelId}...");
        }

        private void PumpSession()
        {
            if (_session == null)
            {
                EditorApplication.update -= PumpSession;
                return;
            }

            // Spend up to ~15ms per Editor update tick so UI stays responsive
            double deadline = EditorApplication.timeSinceStartup + 0.015;
            while (!_session.IsDone && EditorApplication.timeSinceStartup < deadline)
            {
                _session.Step();
            }

            if (_session.IsDone)
            {
                EditorApplication.update -= PumpSession;
                ChapterConfig cfg = _configs[_selectedConfigIdx];
                if (!_session.IsCancelled)
                {
                    int passCnt = 0;
                    for (int i = 0; i < _session.Results.Count; i++)
                    {
                        cfg.SetResult(_session.Results[i]);
                        if (_session.Results[i].report != null && _session.Results[i].report.passed) passCnt++;
                    }
                    cfg.Persist();
                    double dt = EditorApplication.timeSinceStartup - _sessionStartTime;
                    AddLog($"Hoàn tất ({passCnt}/{_session.Results.Count} ĐẠT) trong {dt:F2}s — đã lưu vào {cfg.name}.");
                }
            }
            Repaint();
        }

        private void SavePassingLevelsWithConfirm(ChapterConfig cfg)
        {
            int passCount = 0;
            int skipCount = 0;
            var toSave = new List<PersistedLevelResult>();
            for (int i = 0; i < cfg.settings.levels.Count; i++)
            {
                PersistedLevelResult r = cfg.GetOrCreateResult(cfg.settings.levels[i].levelId, i);
                toSave.Add(r);
                if (r.hasData && r.report != null && r.report.passed) passCount++;
                else skipCount++;
            }

            if (passCount == 0)
            {
                EditorUtility.DisplayDialog("Không có màn Đạt", "Không có màn nào đạt toàn bộ tiêu chí để lưu.", "Đóng");
                return;
            }

            bool ok = EditorUtility.DisplayDialog(
                "Xác nhận ghi đè level data",
                $"Sẽ lưu {passCount} màn ĐẠT vào {LevelsFolderPath}/\n" +
                $"Bỏ qua {skipCount} màn chưa đạt (giữ nguyên dữ liệu đang chạy).\n" +
                $"Tự động tạo backup tại {BackupRootPath}/Levels_<timestamp>/ trước khi ghi đè.",
                "Lưu ngay",
                "Hủy");
            if (!ok) return;

            SaveSummary summary = SimulatedAnnealingLevelGenerator.SavePassingLevels(LevelsFolderPath, BackupRootPath, toSave);
            AssetDatabase.Refresh();
            AddLog($"Đã lưu {summary.WrittenIds.Count} màn ĐẠT, bỏ qua {summary.SkippedIds.Count} màn." +
                   (string.IsNullOrEmpty(summary.BackupDirectory) ? "" : $" Backup: {summary.BackupDirectory}"));
        }

        private static double? GetPrevDifficulty(ChapterConfig cfg, int idx)
        {
            if (idx <= 0) return null;
            PersistedLevelResult prev = cfg.GetOrCreateResult(cfg.settings.levels[idx - 1].levelId, idx - 1);
            return prev.hasData && prev.report != null && prev.report.solvable ? prev.report.difficultyScore : (double?)null;
        }

        private static List<string> ParseCsv(string raw)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return list;
            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string t = parts[i].Trim();
                if (!string.IsNullOrEmpty(t)) list.Add(t);
            }
            return list;
        }

        // ==================== OTHER KEPT GROUPS ====================

        private void DrawMechanicsSection()
        {
            GUILayout.Label("Mechanics Asset Setup", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Cấu hình texture importer, cập nhật Mat_Hyacinth / Mat_BellGate / Mat_Culvert / Mat_WaterCurrent, bake Hyacinth, Bell, Gate (2 cánh vòm đá), Culvert prefabs, đồng bộ AudioLibrary (15 SFX) và nối sprite cảnh báo trong Gameplay.unity.", MessageType.Info);
            if (GUILayout.Button("Apply v0.3.0 Assets & Scene Setup", GUILayout.Height(36f), GUILayout.Width(280f)))
            {
                RunWithLogCapture("Apply v0.3.0 Assets & Scene Setup", MechanicsAssetSetupEditor.ApplyV030AssetsAndSceneSetup);
            }
        }

        private void DrawShopSection()
        {
            GUILayout.Label("Shop & Daily Rewards", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Bake prefab 3D cho cây bẹo/mũi rồng từ OBJ, kiểm tra wiring prefab & scene (Shop, MainMenu, Gameplay), và xác nhận Shop.unity trong Build Settings.", MessageType.Info);
            if (GUILayout.Button("1. Bake 3D Prop Prefabs from OBJ", GUILayout.Height(34f), GUILayout.Width(300f)))
                RunWithLogCapture("Bake 3D Prop Prefabs", ShopSceneBuilderEditor.BakePropPrefabs);
            if (GUILayout.Button("2. Verify Shop & Daily Prefab/Scene Wiring", GUILayout.Height(34f), GUILayout.Width(300f)))
                RunWithLogCapture("Verify Shop & Daily Wiring", ShopSceneBuilderEditor.VerifyPrefabAndSceneWiring);
            if (GUILayout.Button("3. Verify Shop & MainMenu Build Setup", GUILayout.Height(34f), GUILayout.Width(300f)))
                RunWithLogCapture("Verify Build Settings", ShopSceneBuilderEditor.VerifyBuildSettings);
        }

        private void DrawPortraitSection()
        {
            GUILayout.Label("Portrait Layout & Build", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Đồng bộ bố cục dọc Portrait (1080×1920, SafeArea, CanvasScaler, HUD) cho các scene & prefab, hoặc build Windows PC & Android APK.", MessageType.Info);
            if (GUILayout.Button("1. Apply Portrait Layout (All Scenes & Prefabs)", GUILayout.Height(34f), GUILayout.Width(320f)))
                RunWithLogCapture("Apply Portrait Layout", PortraitMigrationEditor.ApplyPortraitMigrationMenu);
            if (GUILayout.Button("2. Build PC (Windows) & Android APK", GUILayout.Height(34f), GUILayout.Width(320f)))
                RunWithLogCapture("Build PC & Android APK", PortraitMigrationEditor.BuildPcAndAndroidMenu);
            if (GUILayout.Button("3. Capture Docs Media (PNG + GIF frames)", GUILayout.Height(34f), GUILayout.Width(320f)))
                RunWithLogCapture("Capture Docs Media", DocsMediaCaptureEditor.StartCapture);
        }

        private void DrawUiSection()
        {
            GUILayout.Label("Radio UI Prefabs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Tạo/cập nhật RadioSlot_Item.prefab & Radio_SystemUI.prefab và gắn vào MainMenu.unity + Gameplay.unity.", MessageType.Info);
            if (GUILayout.Button("Build Radio Prefabs & Attach To Scenes", GUILayout.Height(34f), GUILayout.Width(300f)))
                RunWithLogCapture("Build Radio Prefabs & Attach", RadioPrefabBuilderEditor.BuildPrefabsAndAttachMenu);
            if (GUILayout.Button("Rebuild Radio Prefabs Only", GUILayout.Height(34f), GUILayout.Width(300f)))
                RunWithLogCapture("Rebuild Radio Prefabs Only", RadioPrefabBuilderEditor.RebuildPrefabsOnlyMenu);
        }

        private void DrawAudioSection()
        {
            GUILayout.Label("Audio Library", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Đồng bộ 4 BGM mặc định và 15 SFX vào Assets/_Game/Resources/AudioLibrary.asset hoặc ép reimport toàn bộ audio theo chuẩn tối ưu Android (Streaming / Mono / Preload).", MessageType.Info);
            if (GUILayout.Button("Sync Audio Library", GUILayout.Height(34f), GUILayout.Width(240f)))
                RunWithLogCapture("Sync Audio Library", AudioAssetSetupEditor.SyncAudioLibraryMenu);
            if (GUILayout.Button("Reimport All Audio Optimal", GUILayout.Height(34f), GUILayout.Width(240f)))
                RunWithLogCapture("Reimport All Audio Optimal", AudioAssetSetupEditor.ReimportAllAudioMenu);
        }

        // ==================== LOG PANE ====================

        private void DrawLogPane()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Height(112f));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Log thực thi", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Xóa log", EditorStyles.miniButton, GUILayout.Width(64f)))
                _logs.Clear();
            EditorGUILayout.EndHorizontal();

            _logScroll = EditorGUILayout.BeginScrollView(_logScroll);
            for (int i = 0; i < _logs.Count; i++)
            {
                EditorGUILayout.LabelField(_logs[i], EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
    }
}
