using UnityEngine;

namespace MazeRunner
{
    /// <summary>Everything that defines one playable maze. Built deterministically from (chapter, level).</summary>
    public sealed class LevelConfig
    {
        public const int LevelsPerChapter = 30;
        public const int ChapterCount = 4;
        /// <summary>The Clockwork: whole blocks of the maze turn.</summary>
        public const int ClockChapter = 3;
        /// <summary>Daily and escape mazes are drawn from the first three worlds, exactly as before.</summary>
        const int ClassicChapters = 3;
        public const int DailyChapter = -1;
        public const int EscapeChapter = -2;

        public int Chapter;   // 0..ChapterCount-1, or DailyChapter
        public int Level;     // 0..LevelsPerChapter-1
        public int Seed;

        public int W, H;
        public float Braid;
        public float ShiftableFraction;
        public float ShiftInterval;      // seconds; 0 disables shifting
        public float FirstShiftDelay;
        public int SwapsPerShift;
        public int Wheels;               // turning blocks
        /// <summary>The Clockwork's finale: the Keeper hears every strike of the clock.</summary>
        public bool Boss;

        public int Enemies;
        public float EnemySpeed, EnemyChaseSpeed;
        public int EnemySight;           // cells of open corridor the enemy can "see" along

        public int Shards = 3;
        public bool NeedKey;
        public int Hourglasses, Crystals;
        public float LightRange;

        public float TimeLimit;          // filled in by LevelController from the actual maze
        public float ParTime;

        public int ThemeIndex => Chapter < 0 ? SpecialTheme : Chapter;
        int SpecialTheme;

        /// <summary>Escape mode: seconds carried over from the previous maze (0 for the first one).</summary>
        public float CarryTime;

        public static LevelConfig For(int chapter, int level)
        {
            float t = level / (float)(LevelsPerChapter - 1);
            var c = new LevelConfig { Chapter = chapter, Level = level, Seed = 7919 * (chapter + 1) + 104729 * (level + 1) };

            // Each chapter starts a little harder than the last one began.
            // The Clockwork has a rule of its own to learn, so it steps back a little.
            float start = chapter == ClockChapter ? 0.4f : chapter * 0.25f;
            float k = Mathf.Clamp01(start + t * (1f - start * 0.6f));

            int size = Mathf.RoundToInt(Mathf.Lerp(5, 16, k));
            c.W = size + size / 3;
            c.H = size;
            c.Braid = Mathf.Lerp(0.15f, 0.35f, k);
            c.ShiftableFraction = Mathf.Lerp(0.30f, 0.22f, k);
            c.ShiftInterval = Mathf.Lerp(12f, 7f, k);
            c.FirstShiftDelay = level == 0 && chapter == 0 ? 6f : Mathf.Min(8f, c.ShiftInterval);
            c.SwapsPerShift = 1 + size / 5;

            int lvl = chapter == ClockChapter ? level + 9 : level + chapter * 10;
            c.Enemies = lvl < 4 ? 0 : lvl < 12 ? 1 : lvl < 24 ? 2 : 3;
            c.EnemySpeed = Mathf.Lerp(2.0f, 2.8f, k);
            c.EnemyChaseSpeed = Mathf.Lerp(3.6f, 4.6f, k);
            c.EnemySight = Mathf.RoundToInt(Mathf.Lerp(3, 6, k));

            c.NeedKey = lvl >= 7 && level % 2 == 1;
            c.Hourglasses = level >= 2 ? 1 + size / 12 : 0;
            c.Crystals = c.Enemies > 0 ? 1 : 0;
            c.LightRange = Mathf.Lerp(11f, 8.5f, k);
            if (chapter == ClockChapter)
            {
                c.Wheels = level < 2 ? 1 : level < 8 ? 2 : level < 18 ? 3 : 4;
                c.SwapsPerShift = level < 2 ? 0 : 1 + size / 8;
                c.ShiftInterval = Mathf.Lerp(9f, 7f, t);
                // One new thing at a time: first the turning floor alone, then a sleepy spider on top of it.
                if (level == 0) c.Enemies = c.Crystals = 0;
                else if (level < 5) { float lazy = level < 3 ? 0.78f : 0.9f; c.EnemySpeed *= lazy; c.EnemyChaseSpeed *= lazy; }
                if (level == LevelsPerChapter - 1) { c.Boss = true; c.Wheels = 5; c.ShiftInterval = 6f; c.Enemies = 3; } // the last hour
            }
            return c;
        }

        /// <summary>Daily maze — same for every player on a given date.</summary>
        public static LevelConfig Daily(System.DateTime date)
        {
            int seed = date.Year * 10000 + date.Month * 100 + date.Day;
            var rng = new System.Random(seed);
            var c = For(rng.Next(ClassicChapters), 12 + rng.Next(14));
            c.SpecialTheme = c.Chapter;
            c.Chapter = DailyChapter;
            c.Seed = seed;
            return c;
        }

        /// <summary>
        /// Escape mode: maze <paramref name="index"/> of an endless run. Difficulty climbs through the
        /// stone chapter curve and then past it; owners of the full game get the other worlds' looks too.
        /// </summary>
        public static LevelConfig Escape(int runSeed, int index, float carryTime)
        {
            var c = For(0, Mathf.Min(LevelsPerChapter - 1, 2 + index * 2));
            int extra = Mathf.Max(0, index - 14);
            if (extra > 0)
            {
                // Past the end of the curve: faster shifts and spiders, slowly bigger mazes.
                c.ShiftInterval = Mathf.Max(5f, c.ShiftInterval - extra * 0.15f);
                c.EnemyChaseSpeed = Mathf.Min(5.2f, c.EnemyChaseSpeed + extra * 0.04f);
                int size = Mathf.Min(20, c.H + extra / 3);
                c.H = size; c.W = size + size / 3;
            }
            c.NeedKey = index >= 3 && index % 3 == 0;
            c.SpecialTheme = Save.FullUnlocked ? (index / 3) % ClassicChapters : 0;
            c.Chapter = EscapeChapter;
            c.Level = index;
            c.Seed = runSeed + index * 15485863;
            c.CarryTime = carryTime;
            return c;
        }

        public bool IsDaily => Chapter == DailyChapter;
        public bool IsEscape => Chapter == EscapeChapter;
        public bool IsSpecial => Chapter < 0;
    }
}
