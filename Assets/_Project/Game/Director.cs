using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    public enum Scene { Spotted, Shift, Slip, NearMiss, Gate, Caught, Night, Win }

    /// <summary>
    /// Decides whether a moment deserves a film shot. Remembers across levels and launches what the player has already
    /// seen: a shot is a rare event, and it gets rarer every time. Everything in between is played without the camera
    /// ever leaving the runner.
    /// </summary>
    public static class Director
    {
        public static bool Force; // editor automation

        // Seconds of actual play before the same kind of shot may return; grows with every showing.
        static readonly float[] Rest = { 170f, 300f, 130f, 45f, 300f, 200f, 240f, 0f };
        const float AnyRest = 80f;   // between two interruptions of any kind
        const float FirstRest = 25f; // …unless the second one is brand new
        const float Growth = 0.7f, MaxGrowth = 5f;

        static readonly int Kinds = Enum.GetValues(typeof(Scene)).Length;

        static void Fit()
        {
            var d = Save.D;
            if (d.SceneCount == null || d.SceneCount.Length < Kinds) Array.Resize(ref d.SceneCount, Kinds);
            if (d.SceneAt == null || d.SceneAt.Length < Kinds) Array.Resize(ref d.SceneAt, Kinds);
        }

        public static int Count(Scene s) { Fit(); return Save.D.SceneCount[(int)s]; }

        /// <summary>True when the shot may run now; counts it as shown.</summary>
        public static bool Allow(Scene s, bool interrupts = true)
        {
            Fit();
            var d = Save.D; int i = (int)s, n = d.SceneCount[i];
            if (!Force)
            {
                if (n > 0 && d.PlayTime - d.SceneAt[i] < Rest[i] * Mathf.Min(1f + Growth * (n - 1), MaxGrowth)) return false;
                if (interrupts && d.LastScene > 0f && d.PlayTime - d.LastScene < (n == 0 ? FirstRest : AnyRest)) return false;
            }
            d.SceneCount[i] = n + 1; d.SceneAt[i] = d.PlayTime;
            if (interrupts) d.LastScene = d.PlayTime;
            return true;
        }

        public static bool Seen(string id) => Save.D.Once != null && Save.D.Once.Contains(id);

        /// <summary>For things that happen once in a lifetime. The flag lives in the save.</summary>
        public static bool Once(string id)
        {
            var d = Save.D; d.Once ??= new List<string>();
            if (d.Once.Contains(id)) return Force;
            d.Once.Add(id);
            return true;
        }

        public static void Tick(float dt) => Save.D.PlayTime += dt;
    }
}
