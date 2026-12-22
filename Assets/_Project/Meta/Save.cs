using System;
using UnityEngine;

namespace MazeRunner
{
    [Serializable]
    public sealed class SaveData
    {
        public int Version = 2;
        public int[] Stars = new int[LevelConfig.ChapterCount * LevelConfig.LevelsPerChapter];
        public float[] Best = new float[LevelConfig.ChapterCount * LevelConfig.LevelsPerChapter];
        public bool Sound = true;
        public bool Music = true;
        public bool Vibration = true;
        public bool Cinema = true;
        public int LastChapter;
        public string DailyDate = "";
        public float DailyBest;
        public int DailyStreak;
        public string DailyStreakDate = "";
        public bool SeenIntro;
        public int EscapeBest;
        public int EscapeRuns;
        public int Skin;
        public bool Shoulder;        // camera behind the runner for the whole level
        // The director's memory: what has been shown, and when (in seconds of play).
        public int[] SceneCount;
        public float[] SceneAt;
        public float PlayTime, LastScene;
        public System.Collections.Generic.List<string> Once = new();
    }

    /// <summary>Single JSON blob in PlayerPrefs. Small, versioned, survives app updates.</summary>
    public static class Save
    {
        const string Key = "mr2_save";
        const string LegacyUnlockKey = "FullUnlocked"; // set by the v0.2 IAP flow — owned purchases stay owned

        public static SaveData D { get; private set; }

        public static void Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            try { D = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json); }
            catch (Exception e) { Debug.LogWarning("[Save] corrupt save, resetting: " + e.Message); D = new SaveData(); }

            int n = LevelConfig.ChapterCount * LevelConfig.LevelsPerChapter;
            if (D.Stars == null || D.Stars.Length != n) Array.Resize(ref D.Stars, n);
            if (D.Best == null || D.Best.Length != n) Array.Resize(ref D.Best, n);
        }

        public static void Flush()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
        }

        public static bool FullUnlocked
        {
            get => PlayerPrefs.GetInt(LegacyUnlockKey, 0) == 1;
            set { PlayerPrefs.SetInt(LegacyUnlockKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        static int Idx(int chapter, int level) => chapter * LevelConfig.LevelsPerChapter + level;

        public static int StarsOf(int chapter, int level) => D.Stars[Idx(chapter, level)];
        public static float BestOf(int chapter, int level) => D.Best[Idx(chapter, level)];

        /// <summary>Records a finished escape run; returns true when it beats the best.</summary>
        public static bool RecordEscape(int mazes)
        {
            D.EscapeRuns++;
            bool better = mazes > D.EscapeBest;
            if (better) D.EscapeBest = mazes;
            Flush();
            return better;
        }

        public static int TotalStars()
        {
            int s = 0;
            for (int c = 0; c < LevelConfig.ChapterCount; c++) s += ChapterStars(c);
            return s;
        }

        public static int ChapterStars(int chapter)
        {
            int s = 0;
            for (int i = 0; i < LevelConfig.LevelsPerChapter; i++) s += StarsOf(chapter, i);
            return s;
        }

        /// <summary>The first levels of every paid chapter are free: nobody buys a world they have not seen.</summary>
        public const int TrialLevels = 3;

        /// <summary>The whole chapter is available (free chapter or full game bought).</summary>
        public static bool ChapterOwned(int chapter) => chapter == 0 || FullUnlocked;
        public static bool Paywalled(int chapter, int level) => !ChapterOwned(chapter) && level >= TrialLevels;

        public static bool LevelOpen(int chapter, int level)
        {
            if (Paywalled(chapter, level)) return false;
            return level == 0 || StarsOf(chapter, level - 1) > 0;
        }

        /// <summary>First level of the chapter that is open but not yet beaten (or the last one).</summary>
        public static int NextLevel(int chapter)
        {
            for (int i = 0; i < LevelConfig.LevelsPerChapter; i++)
                if (StarsOf(chapter, i) == 0) return i;
            return LevelConfig.LevelsPerChapter - 1;
        }

        /// <summary>Records a result; returns true when it is a new best time.</summary>
        public static bool Record(LevelConfig cfg, int stars, float time)
        {
            if (cfg.IsEscape) return false; // a run is recorded once, when it ends (RecordEscape)
            if (cfg.IsDaily)
            {
                string today = DateTime.Now.ToString("yyyy-MM-dd");
                bool better = D.DailyDate != today || time < D.DailyBest;
                if (D.DailyStreakDate != today)
                {
                    string yesterday = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
                    D.DailyStreak = D.DailyStreakDate == yesterday ? D.DailyStreak + 1 : 1;
                    D.DailyStreakDate = today;
                }
                if (better) { D.DailyDate = today; D.DailyBest = time; }
                Flush();
                return better;
            }

            int i = Idx(cfg.Chapter, cfg.Level);
            bool newBest = D.Best[i] <= 0f || time < D.Best[i];
            D.Stars[i] = Mathf.Max(D.Stars[i], stars);
            if (newBest) D.Best[i] = time;
            D.LastChapter = cfg.Chapter;
            Flush();
            return newBest;
        }
    }
}
