using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// The very first shift of the game is staged: it closes the way right in front of the runner.
    /// Same rule as every other shift — a wall may only close on a loop that another wall has just opened.
    /// </summary>
    public static class OpeningPlan
    {
        /// <summary>
        /// Finds a swap that shuts the route to the exit 2–4 cells ahead of <paramref name="from"/>.
        /// Prefers a wall straight ahead, then the shortest new way out. Null when this spot offers none.
        /// </summary>
        public static ShiftPlanner.Swap? Find(MazeData m, Vector2Int from, bool straightOnly)
        {
            var route = MazePath.Find(m, from, m.Exit);
            if (route == null || route.Count < 5) return null;
            var closed = new List<Edge>();
            m.ForEachEdge(e => { if (m.IsShiftable(e) && m.HasWall(e) && !e.Touches(from)) closed.Add(e); });

            ShiftPlanner.Swap? best = null; float bestScore = float.MaxValue;
            for (int i = 1; i <= 3 && i + 1 < route.Count; i++)
            {
                var shut = ShiftPlanner.EdgeBetween(route[i], route[i + 1]);
                if (!m.IsShiftable(shut)) continue;
                var axis = route[1] - route[0];
                bool straight = true;
                for (int k = 1; k <= i; k++) if (route[k + 1] - route[k] != axis) straight = false;
                if (straightOnly && !straight) break;
                foreach (var open in closed)
                {
                    if (!Contains(MazePath.Find(m, open.CellA, open.CellB), shut)) continue;
                    m.SetWall(open, false, notify: false); m.SetWall(shut, true, notify: false);
                    var after = MazePath.Find(m, from, m.Exit);
                    m.SetWall(shut, false, notify: false); m.SetWall(open, true, notify: false);
                    if (after == null) continue;
                    float score = after.Count + (straight ? 0f : 100f);
                    if (score < bestScore) { bestScore = score; best = new ShiftPlanner.Swap(open, shut); }
                }
            }
            return best;
        }

        static bool Contains(List<Vector2Int> path, Edge e)
        {
            if (path == null) return false;
            for (int i = 0; i + 1 < path.Count; i++) if (ShiftPlanner.EdgeBetween(path[i], path[i + 1]).Equals(e)) return true;
            return false;
        }
    }
}
