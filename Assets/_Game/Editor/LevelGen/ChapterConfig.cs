// ChapterConfig.cs — ScriptableObject storing chapter generation settings,
// deterministic base seed, difficulty weights, and last validation/generation results.
// Lives inside Assets/_Game/Editor/ (excluded from Android/PC builds and Resources/).

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GheGame.Editor.LevelGen
{
    public sealed class ChapterConfig : ScriptableObject
    {
        public ChapterGenSettings settings = new ChapterGenSettings();
        public List<PersistedLevelResult> lastResults = new List<PersistedLevelResult>();

        public const string ConfigFolder = "Assets/_Game/Editor/LevelGen/Configs";
        public const string Chapter1AssetPath = ConfigFolder + "/Chapter1_Config.asset";
        public const string Chapter2AssetPath = ConfigFolder + "/Chapter2_Config.asset";

        public PersistedLevelResult GetOrCreateResult(string levelId, int levelIndex)
        {
            for (int i = 0; i < lastResults.Count; i++)
            {
                if (lastResults[i] != null && lastResults[i].levelId == levelId)
                    return lastResults[i];
            }

            var entry = new PersistedLevelResult
            {
                levelId = levelId,
                derivedSeed = DeterministicSeed.DeriveLevelSeed(settings.baseSeed, levelIndex, 0),
                seedSalt = 0,
                levelJson = string.Empty,
                report = new LevelValidationReport(),
                hasData = false
            };
            lastResults.Add(entry);
            return entry;
        }

        public void SetResult(PersistedLevelResult incoming)
        {
            if (incoming == null || string.IsNullOrEmpty(incoming.levelId)) return;
            for (int i = 0; i < lastResults.Count; i++)
            {
                if (lastResults[i] != null && lastResults[i].levelId == incoming.levelId)
                {
                    lastResults[i] = incoming;
                    return;
                }
            }
            lastResults.Add(incoming);
        }

        public void Persist()
        {
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }

        public static List<ChapterConfig> EnsureDefaultChapterConfigs()
        {
            EnsureFolder(ConfigFolder);

            ChapterConfig ch1 = AssetDatabase.LoadAssetAtPath<ChapterConfig>(Chapter1AssetPath);
            if (ch1 == null)
            {
                ch1 = CreateInstance<ChapterConfig>();
                ch1.settings = ChapterDefaultsFactory.CreateChapter1Defaults();
                AssetDatabase.CreateAsset(ch1, Chapter1AssetPath);
            }

            ChapterConfig ch2 = AssetDatabase.LoadAssetAtPath<ChapterConfig>(Chapter2AssetPath);
            if (ch2 == null)
            {
                ch2 = CreateInstance<ChapterConfig>();
                ch2.settings = ChapterDefaultsFactory.CreateChapter2Defaults();
                AssetDatabase.CreateAsset(ch2, Chapter2AssetPath);
            }

            AssetDatabase.SaveAssets();
            return FindAllConfigs();
        }

        public static List<ChapterConfig> FindAllConfigs()
        {
            var list = new List<ChapterConfig>();
            string[] guids = AssetDatabase.FindAssets("t:ChapterConfig");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ChapterConfig cfg = AssetDatabase.LoadAssetAtPath<ChapterConfig>(path);
                if (cfg != null) list.Add(cfg);
            }
            list.Sort((a, b) => a.settings.chapterNumber.CompareTo(b.settings.chapterNumber));
            return list;
        }

        public void ResetToDefaults()
        {
            if (settings.chapterNumber == 2)
                settings = ChapterDefaultsFactory.CreateChapter2Defaults();
            else
                settings = ChapterDefaultsFactory.CreateChapter1Defaults();
            Persist();
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Replace('\\', '/').Split('/');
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
