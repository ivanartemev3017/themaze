using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MazeRunner
{
    /// <summary>
    /// Set dressing: ivy (stone), pipes (sewer), drifts of sand (sands), gears that step with the metronome (clock) and
    /// fallen stones everywhere. Merged into a few meshes per part of the maze.
    /// It only ever grows on walls that never move — an attentive player learns to read that.
    /// </summary>
    public static class Decor
    {
        /// <summary>Collects geometry for the Stone and Leaf shaders.</summary>
        sealed class Batch
        {
            public readonly List<Vector3> V = new(), N = new(), P = new();
            public readonly List<Vector4> G = new();
            public readonly List<Color> C = new();
            public readonly List<Vector2> U = new();
            public readonly List<int> T = new();
            public Vector2 Pivot;

            public int Point(Vector3 p, Vector3 n, Vector3 tangent, Vector2 uv, Color c, float third = 1f)
            {
                V.Add(p); N.Add(n); G.Add(new Vector4(tangent.x, tangent.y, tangent.z, 1f)); U.Add(uv); C.Add(c); P.Add(new Vector3(Pivot.x, Pivot.y, third));
                return V.Count - 1;
            }

            public void Face(int a, int b, int c, int d) { T.Add(a); T.Add(b); T.Add(c); T.Add(a); T.Add(c); T.Add(d); }

            public GameObject Flush(string name, Transform parent, Material mat)
            {
                if (V.Count == 0) return null;
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V); m.SetNormals(N); m.SetTangents(G); m.SetColors(C); m.SetUVs(0, U); m.SetUVs(1, P); m.SetTriangles(T, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return go;
            }
        }

        public static void Build(Transform parent, MazeData m, ThemeAssets theme)
        {
            var root = new GameObject("Decor").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(m.W * 73 + m.H * 31 + m.Exit.x * 7 + m.Exit.y);
            var gears = theme.Id == "clock" ? root.gameObject.AddComponent<GearTrain>() : null;
            const int ch = MazeView.Chunk;
            for (int cx = 0; cx < m.W; cx += ch)
            for (int cy = 0; cy < m.H; cy += ch)
            {
                Batch leaves = new(), stones = new(), extra = new();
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
                        leaves.Pivot = stones.Pivot = extra.Pivot = new Vector2(c.x, c.z);
                        var face = c + inward * (MazeView.Thick * 0.5f);
                        switch (theme.Id)
                        {
                            case "sewer": if (rng.NextDouble() < 0.34) Pipe(extra, rng, face, along, inward); else if (rng.NextDouble() < 0.2) Ivy(leaves, rng, face, along, inward, new Color(0.42f, 0.50f, 0.36f), 0.6f); break;
                            case "clock": { double k = rng.NextDouble(); if (k < 0.16) Pipe(extra, rng, face, along, inward); else if (k < 0.40) gears.Hang(root, rng, face, along, inward, theme.Extra); break; }
                            case "sands": if (rng.NextDouble() < 0.5) Drift(extra, rng, face, along, inward); break;
                            default: if (rng.NextDouble() < 0.46) Ivy(leaves, rng, face, along, inward, new Color(0.72f, 0.80f, 0.62f), 1f); break;
                        }
                        if (rng.NextDouble() < 0.34) Rubble(stones, rng, face, along, inward, theme.Stone.Rubble);
                    }
                leaves.Flush($"Leaves {cx},{cy}", root, AssetBank.I.Leaf);
                stones.Flush($"Rubble {cx},{cy}", root, theme.WallSide);
                extra.Flush($"Extra {cx},{cy}", root, theme.Extra);
            }
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ── ivy ─────────────────────────────────────────────────────────────────
        /// <summary>Places of the six leaves in Ivy_Color.png: x0, y0, x1, y1. The stalk is at the bottom.</summary>
        static readonly Vector4[] Atlas =
        {
            new(0.051f, 0.672f, 0.383f, 0.980f), new(0.621f, 0.684f, 0.875f, 0.945f), new(0.066f, 0.320f, 0.406f, 0.629f),
            new(0.629f, 0.363f, 0.910f, 0.602f), new(0.594f, 0.020f, 0.898f, 0.309f), new(0.047f, 0.012f, 0.434f, 0.305f),
        };

        static void Ivy(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n, Color tint, float lush)
        {
            int strands = 2 + r.Next(3);
            float centre = R(r, -0.9f, 0.9f);
            for (int s = 0; s < strands; s++)
            {
                float u = Mathf.Clamp(centre + R(r, -0.8f, 0.8f), -1.4f, 1.4f), y = MazeView.WallH + 0.02f;
                float len = R(r, 0.7f, 2.3f) * lush, wander = R(r, -0.35f, 0.35f);
                Vine(b, face + along * u + Vector3.up * y, along * wander + Vector3.down * len, n, along, tint);
                // A mat of leaves on the wall top, then a strand that hangs down and thins out.
                for (int i = 0; i < 13; i++) Leaf(b, r, face + along * (u + R(r, -0.4f, 0.4f)) - n * R(r, 0.0f, 0.5f) + Vector3.up * (MazeView.WallH + R(r, 0.01f, 0.07f)), (Vector3.up + n * R(r, -0.2f, 0.7f) + along * R(r, -0.4f, 0.4f)).normalized, along, tint, 0.21f, 0.2f, 0.9f);
                int count = Mathf.RoundToInt(len * 26f);
                for (int i = 0; i < count; i++)
                {
                    float k = i / (float)count, deep = R(r, 0.02f, 0.15f);
                    var p = face + along * (u + wander * k + R(r, -0.19f, 0.19f) * (1f - k * 0.6f)) + n * deep + Vector3.up * (y - len * k);
                    Leaf(b, r, p, (n + Vector3.up * R(r, 0.2f, 0.8f) + along * R(r, -0.6f, 0.6f)).normalized, along, tint, Mathf.Lerp(0.21f, 0.10f, k), 0.3f + 0.7f * k, Mathf.InverseLerp(0f, 0.15f, deep));
                }
            }
        }

        /// <summary>One leaf: two halves folded along the vein, the tip hanging.</summary>
        static void Leaf(Batch b, System.Random r, Vector3 p, Vector3 n, Vector3 along, Color tint, float size, float swing, float light)
        {
            float s = size * R(r, 0.65f, 1.25f), a = R(r, -0.9f, 0.9f);
            var down = (Vector3.down - n * Vector3.Dot(Vector3.down, n)); if (down.sqrMagnitude < 0.05f) down = Quaternion.AngleAxis(R(r, 0f, 360f), n) * along;
            var dir = Quaternion.AngleAxis(a * 57f, n) * down.normalized; var side = Vector3.Cross(dir, n);
            var q = Atlas[r.Next(Atlas.Length)]; float w = s * 0.5f * (q.z - q.x) / (q.w - q.y), v = R(r, 0.55f, 1.2f), mid = (q.x + q.z) * 0.5f;
            var c = new Color(tint.r * v * R(r, 0.85f, 1.35f), tint.g * v, tint.b * v * R(r, 0.8f, 1.1f), Mathf.Lerp(0.45f, 1f, light));
            float fold = R(r, 0.1f, 0.4f);
            Vector3 nl = (n - side * fold).normalized, nr = (n + side * fold).normalized, tip = p + dir * s - n * s * R(r, 0.05f, 0.3f);
            int v0 = b.Point(p, n, side, new Vector2(mid, q.y), c, swing * 0.3f), v1 = b.Point(tip, n, side, new Vector2(mid, q.w), c, swing);
            int l0 = b.Point(p - side * w + n * w * fold, nl, side, new Vector2(q.x, q.y), c, swing * 0.3f), l1 = b.Point(tip - side * w + n * w * fold, nl, side, new Vector2(q.x, q.w), c, swing);
            int r0 = b.Point(p + side * w + n * w * fold, nr, side, new Vector2(q.z, q.y), c, swing * 0.3f), r1 = b.Point(tip + side * w + n * w * fold, nr, side, new Vector2(q.z, q.w), c, swing);
            b.Face(v0, v1, l1, l0); b.Face(v0, r0, r1, v1);
        }

        /// <summary>The bare stem under the leaves; drawn with a dark spot of a leaf.</summary>
        static void Vine(Batch b, Vector3 from, Vector3 run, Vector3 n, Vector3 along, Color tint)
        {
            const int parts = 6; var c = new Color(0.30f, 0.20f, 0.12f, 0.8f); int p0 = -1, p1 = -1; var uv = new Vector2(0.215f, 0.80f);
            for (int i = 0; i <= parts; i++)
            {
                float k = i / (float)parts, w = Mathf.Lerp(0.022f, 0.007f, k);
                var p = from + run * k + along * (0.06f * Mathf.Sin(k * 9f + from.x)) + n * 0.03f;
                int a = b.Point(p - along * w, n, along, uv, c, k * 0.6f), d = b.Point(p + along * w, n, along, uv, c, k * 0.6f);
                if (p0 >= 0) b.Face(p0, a, d, p1);
                p0 = a; p1 = d;
            }
        }

        // ── fallen stones ───────────────────────────────────────────────────────
        sealed class Shape { public Vector3[] V, N; public Vector4[] G; public Vector2[] U; public Color32[] C; public int[] T; }
        static readonly Dictionary<Mesh, Shape> Shapes = new();

        static Shape Of(Mesh m)
        {
            if (!Shapes.TryGetValue(m, out var s)) Shapes[m] = s = new Shape { V = m.vertices, N = m.normals, G = m.tangents, U = m.uv, C = m.colors32, T = m.triangles };
            return s;
        }

        static void Rubble(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n, Mesh[] kinds)
        {
            int count = 2 + r.Next(5);
            float u = R(r, -1.1f, 1.1f);
            for (int i = 0; i < count; i++)
            {
                float s = i == 0 ? R(r, 0.34f, 0.60f) : R(r, 0.10f, 0.30f), far = R(r, 0.02f, 0.34f);
                var c = face + along * (u + R(r, -0.55f, 0.55f)) + n * far + Vector3.up * s * R(r, 0.16f, 0.30f);
                var q = Quaternion.Euler(R(r, 0, 360), R(r, 0, 360), R(r, 0, 360)); var sh = Of(kinds[r.Next(kinds.Length)]);
                int at = b.V.Count; var shift = new Vector2(R(r, 0f, 1f), R(r, 0f, 1f));
                for (int k = 0; k < sh.V.Length; k++)
                {
                    var g = q * (Vector3)sh.G[k]; var p = c + q * (sh.V[k] * s);
                    b.V.Add(p); b.N.Add(q * sh.N[k]); b.G.Add(new Vector4(g.x, g.y, g.z, sh.G[k].w)); b.U.Add(sh.U[k] * s * 1.6f + shift);
                    b.C.Add(new Color(0f, Mathf.Clamp01(0.45f + p.y * 3f) * sh.C[k].g / 255f, 0f, 1f)); b.P.Add(new Vector3(b.Pivot.x, b.Pivot.y, 1f));
                }
                foreach (int t in sh.T) b.T.Add(at + t);
            }
        }

        // ── iron ────────────────────────────────────────────────────────────────
        static void Pipe(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n)
        {
            float y = R(r, 0.7f, 2.0f), rad = R(r, 0.08f, 0.15f);
            var axis = face + n * (rad + 0.09f) + Vector3.up * y;
            Tube(b, axis - along * 1.52f, along, 3.04f, rad, 0f);
            for (int i = -1; i <= 1; i++)
            {
                Tube(b, axis + along * (i * 1.05f - 0.075f), along, 0.055f, rad * 1.45f, 0f, true); Tube(b, axis + along * (i * 1.05f + 0.02f), along, 0.055f, rad * 1.45f, 0f, true);
                if (i == 0) continue;
                Tube(b, axis + along * (i * 0.62f) - n * (rad + 0.12f), n, rad + 0.12f, 0.03f, 0f);                 // brackets in the wall
                Tube(b, axis + along * (i * 0.62f - 0.03f), along, 0.06f, rad * 1.12f, 0f, true);
            }
        }

        static void Tube(Batch b, Vector3 from, Vector3 d, float length, float rad, float trim, bool caps = false)
        {
            var up = Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up; var side = Vector3.Cross(d, up).normalized; up = Vector3.Cross(side, d);
            const int n = 12; int at = b.V.Count; var c = new Color(trim, 1f, 0f, 1f);
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n; var o = up * Mathf.Cos(a) + side * Mathf.Sin(a); float v = i / (float)n * Mathf.Max(0.3f, rad * 5f);
                var shade = new Color(trim, 0.72f + 0.28f * o.y, 0f, 1f);
                b.Point(from + o * rad, o, d, new Vector2(from.x + from.z, v), shade); b.Point(from + d * length + o * rad, o, d, new Vector2(from.x + from.z + length * 0.8f, v), shade);
                if (i > 0) { int k = at + i * 2; b.Face(k - 2, k, k + 1, k - 1); }
            }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                var nn = e == 0 ? -d : d; var p = from + d * (e * length); int c0 = b.Point(p, nn, side, Vector2.zero, c);
                for (int i = 0; i <= n; i++)
                {
                    float a = i * Mathf.PI * 2f / n; var o = up * Mathf.Cos(a) + side * Mathf.Sin(a); int k = b.Point(p + o * rad, nn, side, new Vector2(o.x + o.z, o.y) * rad, c);
                    if (i > 0) { b.T.Add(c0); if (e == 0) { b.T.Add(k); b.T.Add(k - 1); } else { b.T.Add(k - 1); b.T.Add(k); } }
                }
            }
        }

        // ── sand ────────────────────────────────────────────────────────────────
        static void Drift(Batch b, System.Random r, Vector3 face, Vector3 along, Vector3 n)
        {
            // Wind-blown sand piled against the wall: a curved wedge, highest in the middle.
            float h = R(r, 0.20f, 0.55f), depth = R(r, 0.5f, 1.0f), len = R(r, 1.9f, 3.0f), u0 = -len * 0.5f + R(r, -0.3f, 0.3f), seed = R(r, 0f, 9f);
            const int nu = 14, nv = 7;
            Vector3 P(float i, float j)
            {
                float a = i / nu, k = j / nv, bump = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(a) * Mathf.PI), 1.4f) * (0.8f + 0.2f * Mathf.Sin(a * 9f + seed));
                return face + along * (u0 + len * a) + n * (depth * bump * k - 0.06f * (1f - k)) + Vector3.up * (h * bump * Mathf.Pow(1f - k, 1.7f) - 0.015f);
            }
            int at = b.V.Count;
            for (int i = 0; i <= nu; i++)
            for (int j = 0; j <= nv; j++)
            {
                Vector3 p = P(i, j), nn = Vector3.Cross(P(i, j + 0.1f) - P(i, j - 0.1f), P(i + 0.1f, j) - P(i - 0.1f, j)); if (nn.y < 0f) nn = -nn;
                nn = nn.sqrMagnitude < 1e-12f ? Vector3.up : nn.normalized;
                b.Point(p, (nn + Vector3.up * 0.25f).normalized, along, new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, n) + p.y) * 0.45f, new Color(0f, Mathf.Lerp(0.7f, 1f, j / (float)nv), 0f, 1f));
            }
            bool flip = Vector3.Dot(Vector3.Cross(P(0, 1) - P(1, 0), P(1, 1) - P(0, 0)), Vector3.up) < 0f;
            for (int i = 0; i < nu; i++)
            for (int j = 0; j < nv; j++)
            {
                int a = at + i * (nv + 1) + j, c = a + nv + 1;
                if (flip) b.Face(a, c, c + 1, a + 1); else b.Face(a, a + 1, c + 1, c);
            }
        }
    }

    /// <summary>Brass gears on the iron walls. They do not run: they step, one tooth per tick of the metronome.</summary>
    public sealed class GearTrain : MonoBehaviour
    {
        static readonly Dictionary<int, Mesh> Meshes = new();
        readonly List<(Transform t, Quaternion rest, float tooth)> _gears = new();
        float _step, _from, _to; float _k = 1f, _last;

        public void Hang(Transform root, System.Random r, Vector3 face, Vector3 along, Vector3 n, Material mat)
        {
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            // A pair (or three) that really mesh: the distance between axles is the sum of the radii.
            int big = 16 + 2 * r.Next(4), small = 8 + 2 * r.Next(2); const float module = 0.052f;
            var c0 = face + n * 0.10f + along * R(-0.55f, 0.55f) + Vector3.up * R(1.15f, 1.65f); float a0 = R(-0.6f, 0.6f) + (r.Next(2) == 0 ? 0f : Mathf.PI);
            Add(root, c0, n, big, mat, 1f, 0f);
            var d = along * Mathf.Cos(a0) + Vector3.up * Mathf.Sin(a0);
            Add(root, c0 + d * ((big + small) * module * 0.5f), n, small, mat, -(float)big / small, 0.5f);
        }

        void Add(Transform root, Vector3 at, Vector3 n, int teeth, Material mat, float ratio, float phase)
        {
            if (!Meshes.TryGetValue(teeth, out var mesh) || mesh == null) Meshes[teeth] = mesh = Make(teeth);
            var go = new GameObject("Gear"); go.transform.SetParent(root, false); go.transform.localPosition = at;
            var rest = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, phase * 360f / teeth); go.transform.localRotation = rest;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _gears.Add((go.transform, rest, ratio));
        }

        void Update()
        {
            float beat = Metronome.Beat;
            if (beat > _last + 0.3f) { _from = _to; _to += 360f / 16f; _k = 0f; }
            _last = beat;
            if (_k >= 1f) return;
            _k = Mathf.Min(1f, _k + Time.deltaTime / 0.22f);
            float e = 1f - Mathf.Pow(1f - _k, 3f); e += 0.12f * Mathf.Sin(_k * Mathf.PI * 3f) * (1f - _k); // jumps, overshoots, settles
            _step = Mathf.LerpUnclamped(_from, _to, e);
            foreach (var g in _gears) if (g.t != null) g.t.localRotation = g.rest * Quaternion.Euler(0f, 0f, _step * g.tooth);
        }

        /// <summary>Toothed rim, spokes and a hub, facing +Z.</summary>
        static Mesh Make(int teeth)
        {
            const float module = 0.052f; float pitch = teeth * module * 0.5f, outer = pitch + module * 0.85f, root = pitch - module * 1.0f, inner = root - 0.07f, hub = Mathf.Max(0.07f, pitch * 0.22f), half = 0.035f;
            List<Vector3> v = new(), n = new(), pv = new(); List<Vector4> g = new(); List<Vector2> u = new(); List<Color32> c = new(); List<int> t = new();
            void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nn, byte ao = 255)
            {
                int i = v.Count; var tan = Mathf.Abs(nn.z) > 0.5f ? Vector3.right : Vector3.forward;
                foreach (var p in new[] { a, b, d, e }) { v.Add(p); n.Add(nn); g.Add(new Vector4(tan.x, tan.y, tan.z, 1f)); u.Add(Mathf.Abs(nn.z) > 0.5f ? new Vector2(p.x, p.y) * 0.9f : new Vector2(p.z, p.x + p.y) * 0.9f); c.Add(new Color32(0, ao, 0, 255)); pv.Add(new Vector3(0, 0, 1)); }
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), nn) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }
            Vector3 D(float a, float r, float z) => new(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            void Ring(float a0, float a1, float r0, float r1, float h, float r1b = -1f)
            {
                if (r1b < 0f) r1b = r1; float am = (a0 + a1) * 0.5f; var o = new Vector3(Mathf.Cos(am), Mathf.Sin(am), 0f);
                Quad(D(a0, r0, h), D(a1, r0, h), D(a1, r1b, h), D(a0, r1, h), Vector3.forward);
                Quad(D(a0, r1, -h), D(a1, r1b, -h), D(a1, r1b, h), D(a0, r1, h), o, 190); if (r0 > 0.01f) Quad(D(a0, r0, -h), D(a1, r0, -h), D(a1, r0, h), D(a0, r0, h), -o, 120);
            }
            float s = Mathf.PI * 2f / teeth;
            for (int i = 0; i < teeth; i++)
            {
                float a = i * s;
                Ring(a - s * 0.5f, a - s * 0.25f, inner, root, half); Ring(a - s * 0.25f, a + s * 0.25f, inner, root, half); Ring(a + s * 0.25f, a + s * 0.5f, inner, root, half);
                // the tooth: narrower at the tip
                Vector3 b0 = D(a - s * 0.25f, root, half), b1 = D(a + s * 0.25f, root, half), t0 = D(a - s * 0.13f, outer, half), t1 = D(a + s * 0.13f, outer, half), z = Vector3.back * (half * 2f);
                Quad(b0, b1, t1, t0, Vector3.forward); Quad(t0, t1, t1 + z, t0 + z, D(a, 1f, 0f)); Quad(b1, t1, t1 + z, b1 + z, D(a + 1.5f, 1f, 0f), 170); Quad(b0, t0, t0 + z, b0 + z, D(a - 1.5f, 1f, 0f), 170);
            }
            for (int i = 0; i < 12; i++) Ring(i * Mathf.PI / 6f, (i + 1) * Mathf.PI / 6f, 0f, hub, half + 0.03f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 0.4f; Vector3 dir = D(a, 1f, 0f), w = D(a + Mathf.PI * 0.5f, 0.024f + pitch * 0.03f, 0f), f = Vector3.forward * (half * 0.6f), p0 = dir * hub * 0.9f, p1 = dir * (inner + 0.01f);
                Quad(p0 - w + f, p0 + w + f, p1 + w + f, p1 - w + f, Vector3.forward, 220); Quad(p0 + w + f, p1 + w + f, p1 + w - f, p0 + w - f, w.normalized, 150); Quad(p0 - w + f, p1 - w + f, p1 - w - f, p0 - w - f, -w.normalized, 150);
            }
            var m = new Mesh { name = $"Gear{teeth}" };
            m.SetVertices(v); m.SetNormals(n); m.SetTangents(g); m.SetUVs(0, u); m.SetUVs(1, pv); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); m.UploadMeshData(true);
            return m;
        }
    }
}
