using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MazeRunner
{
    /// <summary>
    /// Set dressing merged into a few meshes: ivy and rubble (stone), pipes (sewer), drifts of sand (sands).
    /// It only ever grows on walls that never move — an attentive player learns to read that.
    /// </summary>
    public static class Decor
    {
        sealed class Batch
        {
            public readonly List<Vector3> V = new(), N = new(), P = new();
            public readonly List<Color> C = new();
            public readonly List<Vector2> U = new();
            public readonly List<int> T = new();
            public Vector2 Pivot;

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col, float swing, float phase, float aoA = 1f, float aoC = 1f)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                var p = new Vector3(Pivot.x, Pivot.y, 1f);
                for (int k = 0; k < 4; k++) { N.Add(n); P.Add(p); }
                C.Add(new Color(col.r, col.g, col.b, aoA)); C.Add(new Color(col.r, col.g, col.b, aoA));
                C.Add(new Color(col.r, col.g, col.b, aoC)); C.Add(new Color(col.r, col.g, col.b, aoC));
                U.Add(new Vector2(swing * 0.3f, phase)); U.Add(new Vector2(swing, phase)); U.Add(new Vector2(swing, phase)); U.Add(new Vector2(swing * 0.3f, phase));
                T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3);
            }

            public void Flush(string name, Transform parent)
            {
                if (V.Count == 0) return;
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, U); m.SetUVs(1, P); m.SetTriangles(T, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = AssetBank.I.Leaf;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        public static void Build(Transform parent, MazeData m, ThemeAssets theme)
        {
            var root = new GameObject("Decor").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(m.W * 73 + m.H * 31 + m.Exit.x * 7 + m.Exit.y);
            const int ch = MazeView.Chunk;
            for (int cx = 0; cx < m.W; cx += ch)
            for (int cy = 0; cy < m.H; cy += ch)
            {
                var b = new Batch();
                for (int x = cx; x < Mathf.Min(cx + ch, m.W); x++)
                for (int y = cy; y < Mathf.Min(cy + ch, m.H); y++)
                    foreach (var d in DirExt.All)
                    {
                        var cell = new Vector2Int(x, y);
                        var e = Edge.Between(cell, d);
                        if (!m.HasWall(e) || m.IsShiftable(e) || m.WheelOf(e) != null) continue;
                        var dl = d.Delta();
                        var inward = -new Vector3(dl.x, 0, dl.y);
                        var along = new Vector3(-inward.z, 0, inward.x);
                        var c = MazeView.EdgeCenter(e);
                        b.Pivot = new Vector2(c.x, c.z);
                        var face = c + inward * (MazeView.Thick * 0.5f);
                        switch (theme.Id)
                        {
                            case "sewer": if (rng.NextDouble() < 0.34) Pipe(b, rng, face, along, inward); else if (rng.NextDouble() < 0.2) Ivy(b, rng, face, along, inward, new Color(0.10f, 0.17f, 0.11f), 0.6f); break;
                            case "clock": if (rng.NextDouble() < 0.22) Pipe(b, rng, face, along, inward, new Color(0.42f, 0.24f, 0.08f)); break;
                            case "sands": if (rng.NextDouble() < 0.5) Drift(b, rng, face, along, inward); break;
                            default: if (rng.NextDouble() < 0.42) Ivy(b, rng, face, along, inward, new Color(0.10f, 0.24f, 0.07f), 1f); break;
                        }
                        if (rng.NextDouble() < 0.3) Rubble(b, rng, face, along, inward, theme.Rubble);
                    }
                b.Flush($"Decor {cx},{cy}", root);
            }
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static void Ivy(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n, Color green, float lush)
        {
            int strands = 2 + r.Next(3);
            float centre = R(r, -0.9f, 0.9f);
            for (int s = 0; s < strands; s++)
            {
                float u = Mathf.Clamp(centre + R(r, -0.8f, 0.8f), -1.45f, 1.45f), y = MazeView.WallH + 0.05f;
                float len = R(r, 0.7f, 2.4f) * lush, wander = R(r, -0.25f, 0.25f);
                // A mat of leaves on the wall top, then a strand that hangs down and thins out.
                for (int i = 0; i < 9; i++) Leaf(b, r, face + along * (u + R(r, -0.4f, 0.4f)) - n * R(r, 0.0f, 0.45f) + Vector3.up * (MazeView.WallH + 0.04f), (Vector3.up + n * 0.3f).normalized, along, green, 0.14f, 0.3f);
                int count = Mathf.RoundToInt(len * 24f);
                for (int i = 0; i < count; i++)
                {
                    float k = i / (float)count;
                    var p = face + along * (u + wander * k + R(r, -0.2f, 0.2f) * (1f - k * 0.6f)) + n * R(r, 0.03f, 0.13f) + Vector3.up * (y - len * k);
                    Leaf(b, r, p, (n + Vector3.up * 0.45f + along * R(r, -0.5f, 0.5f)).normalized, along, green, Mathf.Lerp(0.15f, 0.08f, k), 0.4f + k);
                }
            }
        }

        static void Leaf(Batch b, System.Random r, Vector3 p, Vector3 n, Vector3 along, Color green, float size, float swing)
        {
            float a = R(r, 0f, 6.28f), s = size * R(r, 0.7f, 1.25f);
            var t = Vector3.Cross(n, along).normalized; var side = Vector3.Cross(t, n);
            var dir = t * Mathf.Cos(a) + side * Mathf.Sin(a); var w = Vector3.Cross(dir, n) * 0.55f;
            float v = R(r, 0.55f, 1.5f);
            var col = new Color(green.r * v * R(r, 0.8f, 1.7f), green.g * v, green.b * v);
            b.Quad(p - dir * s * 0.55f, p - dir * s * 0.08f + w * s, p + dir * s * 0.85f, p - dir * s * 0.08f - w * s, n, col, swing, (float)r.NextDouble(), 0.75f, 1f);
        }

        static void Rubble(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n, Color stone)
        {
            int count = 1 + r.Next(4);
            float u = R(r, -1.2f, 1.2f);
            for (int i = 0; i < count; i++)
            {
                float s = R(r, 0.07f, 0.24f), v = R(r, 0.6f, 1.15f);
                var c = face + along * (u + R(r, -0.45f, 0.45f)) + n * R(r, 0.05f, 0.35f) + Vector3.up * s * 0.35f;
                var q = Quaternion.Euler(R(r, -25, 25), R(r, 0, 90), R(r, -25, 25));
                Block(b, c, q, new Vector3(s, s * R(r, 0.5f, 0.9f), s * R(r, 0.7f, 1.2f)), stone * v);
            }
        }

        static void Block(Batch b, Vector3 c, Quaternion q, Vector3 h, Color col)
        {
            Vector3 x = q * Vector3.right * h.x, y = q * Vector3.up * h.y, z = q * Vector3.forward * h.z;
            void F(Vector3 n, Vector3 u, Vector3 v) => b.Quad(c + n - u - v, c + n + u - v, c + n + u + v, c + n - u + v, n.normalized, col, 0f, 0f, 0.6f, 1f);
            F(y, x, z); F(x, y, z); F(-x, y, z); F(z, x, y); F(-z, x, y);
        }

        static void Pipe(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n, Color? metal = null)
        {
            float y = R(r, 0.7f, 2.0f), rad = R(r, 0.08f, 0.15f);
            var rust = Color.Lerp(new Color(0.23f, 0.12f, 0.07f), new Color(0.13f, 0.17f, 0.17f), (float)r.NextDouble());
            if (metal.HasValue) rust = metal.Value * R(r, 0.75f, 1.15f);
            Tube(b, face + n * (rad + 0.05f) + Vector3.up * y - along * 1.52f, along * 3.04f, rad, rust);
            for (int i = -1; i <= 1; i++) Tube(b, face + n * (rad + 0.05f) + Vector3.up * y + along * (i * 1.05f - 0.06f), along * 0.12f, rad * 1.5f, rust * 0.7f);
        }

        static void Tube(Batch b, Vector3 from, Vector3 axis, float rad, Color col)
        {
            var d = axis.normalized; var up = Vector3.up; var side = Vector3.Cross(d, up);
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 r0 = up * Mathf.Cos(a0) + side * Mathf.Sin(a0), r1 = up * Mathf.Cos(a1) + side * Mathf.Sin(a1);
                b.Quad(from + r0 * rad, from + axis + r0 * rad, from + axis + r1 * rad, from + r1 * rad, (r0 + r1).normalized, col, 0f, 0f, 0.9f, 0.9f);
            }
        }

        static void Drift(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n)
        {
            // Wind-blown sand piled against the wall: a curved wedge, highest in the middle.
            float h = R(r, 0.18f, 0.42f), depth = R(r, 0.45f, 0.95f), len = R(r, 1.8f, 2.9f), u0 = -len * 0.5f + R(r, -0.3f, 0.3f);
            var sand = new Color(0.27f, 0.155f, 0.075f) * R(r, 0.9f, 1.1f);
            const int nu = 10, nv = 5;
            Vector3 P(int i, int j)
            {
                float a = i / (float)nu, k = j / (float)nv, bump = Mathf.Pow(Mathf.Sin(a * Mathf.PI), 1.6f) * (0.82f + 0.18f * Mathf.Sin(a * 9f + u0 * 7f));
                float reach = depth * bump * k;
                return face + along * (u0 + len * a) + n * reach + Vector3.up * (h * bump * (1f - k) * (1f - k) - (j == nv ? 0.02f : 0f));
            }
            for (int i = 0; i < nu; i++)
            for (int j = 0; j < nv; j++)
            {
                Vector3 p0 = P(i, j), p1 = P(i + 1, j), p2 = P(i + 1, j + 1), p3 = P(i, j + 1);
                var nn = Vector3.Cross(p2 - p0, p3 - p1); if (nn.y < 0) nn = -nn;
                if (nn.sqrMagnitude < 1e-8f) nn = Vector3.up;
                b.Quad(p0, p1, p2, p3, (nn.normalized + Vector3.up * 1.1f).normalized, sand, 0f, 0f, 1f, 1f);
            }
        }
    }
}
