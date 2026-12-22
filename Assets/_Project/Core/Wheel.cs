using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// A block of 3x3 cells that turns by a quarter as one piece. All nine cells are always connected to each other
    /// inside the block, so whichever way it is turned, every way in leads to every way out: a turn can lengthen
    /// the road, but never cut it.
    /// </summary>
    public sealed class Wheel
    {
        public readonly Vector2Int Center;
        public readonly bool Clockwise;   // seen from above
        /// <summary>The twelve edges inside the block: what turns.</summary>
        public readonly Edge[] Inner;

        public Wheel(Vector2Int center, bool clockwise)
        {
            Center = center; Clockwise = clockwise;
            var list = new List<Edge>(12);
            for (int j = -1; j <= 1; j++) for (int i = 0; i <= 1; i++) list.Add(new Edge(true, center.x + i, center.y + j));
            for (int i = -1; i <= 1; i++) for (int j = 0; j <= 1; j++) list.Add(new Edge(false, center.x + i, center.y + j));
            Inner = list.ToArray();
        }

        public bool Contains(Vector2Int c) => Mathf.Max(Mathf.Abs(c.x - Center.x), Mathf.Abs(c.y - Center.y)) <= 1;
        public bool Owns(Edge e) => Contains(e.CellA) && Contains(e.CellB);
        /// <summary>Border of the block: the doorways, which stand still.</summary>
        public bool Rim(Edge e) => Contains(e.CellA) != Contains(e.CellB);

        /// <summary>Where a cell of the block ends up after one turn.</summary>
        public Vector2Int Turned(Vector2Int c)
        {
            var d = c - Center;
            return Center + (Clockwise ? new Vector2Int(d.y, -d.x) : new Vector2Int(-d.y, d.x));
        }

        public Edge Turned(Edge e) => ShiftPlanner.EdgeBetween(Turned(e.CellA), Turned(e.CellB));

        /// <summary>Picks blocks clear of start and exit and of each other, and gives each an inside that is one piece.</summary>
        public static void Place(MazeData m, System.Random rng, int count)
        {
            var spots = new List<Vector2Int>();
            for (int x = 1; x < m.W - 1; x++) for (int y = 1; y < m.H - 1; y++)
            {
                var c = new Vector2Int(x, y);
                if (Cheb(c, m.Start) > 2 && Cheb(c, m.Exit) > 2) spots.Add(c);
            }
            // The first one sits on the way to the exit: nobody should miss what this world is about.
            var route = MazePath.Find(m, m.Start, m.Exit);
            for (int n = 0; n < count && spots.Count > 0; n++)
            {
                List<Vector2Int> from = spots;
                if (n == 0 && route != null) { var on = spots.FindAll(route.Contains); if (on.Count > 0) from = on; }
                var c = from[rng.Next(from.Count)];
                var w = new Wheel(c, rng.Next(2) == 0);
                w.Build(m, rng);
                m.Wheels.Add(w);
                spots.RemoveAll(s => Cheb(s, c) < 4);
            }
        }

        static int Cheb(Vector2Int a, Vector2Int b) => Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));

        void Build(MazeData m, System.Random rng)
        {
            // A random spanning tree of the nine cells: eight passages, four walls.
            foreach (var e in Inner) m.SetWall(e, true, notify: false);
            var group = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < 9; i++) group[Center + new Vector2Int(i % 3 - 1, i / 3 - 1)] = i;
            var order = new List<Edge>(Inner);
            for (int i = order.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (order[i], order[k]) = (order[k], order[i]); }
            foreach (var e in order)
            {
                int a = group[e.CellA], b = group[e.CellB];
                if (a == b) continue;
                m.SetWall(e, false, notify: false);
                foreach (var c in new List<Vector2Int>(group.Keys)) if (group[c] == b) group[c] = a;
            }
            // At least three doorways, or there is nothing to turn for.
            var shut = new List<Edge>(); int open = 0;
            m.ForEachEdge(e => { if (!Rim(e) || m.IsBorder(e)) return; if (m.HasWall(e)) shut.Add(e); else open++; });
            while (open < 3 && shut.Count > 0) { int k = rng.Next(shut.Count); m.SetWall(shut[k], false, notify: false); shut.RemoveAt(k); open++; }
        }
    }
}
