using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MazeRunner.EditorTools
{
    /// <summary>Batchmode-runnable checks of the maze model. Logs lines prefixed with [MR].</summary>
    public static class CoreSelfTest
    {
        [MenuItem("MazeRunner/Run Core Self Test")]
        public static void Run()
        {
            int failures = 0, shifts = 0, swaps = 0, openings = 0, turns = 0;
            for (int ch = 0; ch < LevelConfig.ChapterCount; ch++)
            for (int lv = 0; lv < LevelConfig.LevelsPerChapter; lv++)
            {
                var cfg = LevelConfig.For(ch, lv);
                var m = MazeGen.Generate(cfg);
                if (!MazePath.AllConnected(m)) { failures++; Debug.LogError($"[MR] FAIL disconnected after gen ch{ch} lv{lv}"); continue; }
                if (m.Start == m.Exit) { failures++; Debug.LogError($"[MR] FAIL start==exit ch{ch} lv{lv}"); }

                if (m.Wheels.Count < Mathf.Min(cfg.Wheels, 2)) { failures++; Debug.LogError($"[MR] FAIL only {m.Wheels.Count} wheels ch{ch} lv{lv}"); }
                foreach (var w in m.Wheels)
                {
                    if (w.Contains(m.Start) || w.Contains(m.Exit)) { failures++; Debug.LogError($"[MR] FAIL wheel on start/exit ch{ch} lv{lv}"); }
                    var was = System.Array.ConvertAll(w.Inner, m.HasWall);
                    for (int q = 0; q < 4; q++) { m.Turn(w); if (!MazePath.AllConnected(m)) { failures++; Debug.LogError($"[MR] FAIL wheel cuts the maze ch{ch} lv{lv}"); } }
                    for (int q = 0; q < was.Length; q++) if (was[q] != m.HasWall(w.Inner[q])) { failures++; Debug.LogError($"[MR] FAIL four turns are not a full circle ch{ch} lv{lv}"); break; }
                }

                var rng = new System.Random(cfg.Seed);
                var player = new List<Vector2Int> { m.Start };
                for (int i = 0; i < 300; i++)
                {
                    player[0] = new Vector2Int(rng.Next(m.W), rng.Next(m.H));
                    var plan = ShiftPlanner.Plan(m, rng, cfg.SwapsPerShift, player);
                    foreach (var s in plan)
                    {
                        if (!m.HasWall(s.Open) || m.HasWall(s.Close)) { failures++; Debug.LogError($"[MR] FAIL plan state ch{ch} lv{lv}"); }
                        m.SetWall(s.Open, false);
                        m.SetWall(s.Close, true);
                    }
                    foreach (var w in m.Wheels)
                    {
                        if (rng.Next(3) == 0) continue; // blocks may get out of step with each other
                        m.Turn(w); turns++;
                    }
                    shifts++; swaps += plan.Count;
                    if (!MazePath.AllConnected(m)) { failures++; Debug.LogError($"[MR] FAIL disconnected after shift ch{ch} lv{lv} i{i}"); break; }
                    if (i % 50 != 0) continue;
                    // The staged opening shift obeys the same law: nothing gets walled in.
                    var staged = OpeningPlan.Find(m, m.Start, straightOnly: i % 100 == 0);
                    if (staged == null) continue;
                    openings++;
                    var sw = staged.Value;
                    if (!m.HasWall(sw.Open) || m.HasWall(sw.Close)) { failures++; Debug.LogError($"[MR] FAIL opening state ch{ch} lv{lv}"); }
                    m.SetWall(sw.Open, false); m.SetWall(sw.Close, true);
                    if (!MazePath.AllConnected(m)) { failures++; Debug.LogError($"[MR] FAIL disconnected after opening ch{ch} lv{lv} i{i}"); break; }
                }
                if (lv % 10 == 0)
                    Debug.Log($"[MR] ch{ch} lv{lv} size {cfg.W}x{cfg.H} path {MazePath.Find(m, m.Start, m.Exit).Count} enemies {cfg.Enemies} key {cfg.NeedKey}");
            }
            Debug.Log($"[MR] CoreSelfTest done: {shifts} shifts, {swaps} swaps, {openings} staged openings, {turns} turns, failures={failures}");
        }
    }
}
