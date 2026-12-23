using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// Feeds MazeLighting.hlsl: moon, torch, small coloured lights, mist, and the two textures that make
    /// real-time shadows possible on any phone (see the shader header). Also owns the two full-maze
    /// deformations: the shock ring that runs through the stones and the maze growing out of the ground.
    /// </summary>
    public sealed class MazeLight : MonoBehaviour
    {
        public static MazeLight I { get; private set; }

        const int Bins = 512;
        const float Far = 999f;

        public sealed class Accent
        {
            public Transform At; public Vector3 Offset; public Color Color; public float Range = 6f, Power = 1f;
        }

        public sealed class LowOccluder { public Transform At; public float Radius, Height; }

        // ── knobs animated by gameplay ──────────────────────────────────────────
        public Vector3 TorchPos;
        public Color TorchColor = new(1f, 0.62f, 0.3f);
        public float TorchRange = 11f, TorchPower = 1f;
        public float Night = 0f;          // 0 = normal, 1 = moon gone
        public float FogDensity = 0f;     // set by the camera when it drops to eye level
        public bool HasTorch;
        /// <summary>The runner: throws a real shadow. Null while we look out of their eyes.</summary>
        public Transform Runner; public bool RunnerSeen = true;
        /// <summary>Extra ambient while the camera is at eye level: what reads from above is too dark from inside.</summary>
        public float Fill;
        /// <summary>Where the small lights matter when the camera is away from the runner.</summary>
        public Vector3? Focus;

        MazeData _m; MazeView _v; ThemeAssets _t;
        Texture2D _walls, _occ;
        static Texture2D _noise;
        Color[] _wallPx; readonly Color[] _occPx = new Color[Bins];
        static readonly Vector2[] Dirs = MakeDirs();
        readonly List<Accent> _accents = new();
        readonly List<LowOccluder> _low = new();
        readonly List<(Transform t, float r)> _bodies = new(); readonly Vector4[] _bp = new Vector4[4];
        readonly Vector4[] _lp = new Vector4[6], _lc = new Vector4[6];
        bool _wallsDirty = true;

        Vector2 _shockAt; float _shockR = -99f, _shockAmp, _shockT = 9f;
        Vector2 _riseAt; float _riseR = 1e5f, _riseSpeed; bool _rising;
        float _flash, _nextStorm = 9f, _flashT = 9f;
        bool _thundered = true;

        static Vector2[] MakeDirs()
        {
            var d = new Vector2[Bins];
            for (int i = 0; i < Bins; i++) { float a = ((i + 0.5f) / Bins - 0.5f) * 2f * Mathf.PI; d[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
            return d;
        }

        public static MazeLight Create(Transform parent, MazeData m, MazeView v, ThemeAssets t)
        {
            var l = new GameObject("MazeLight").AddComponent<MazeLight>();
            l.transform.SetParent(parent, false);
            l._m = m; l._v = v; l._t = t; I = l;
            l._walls = new Texture2D(m.W, m.H, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            l._wallPx = new Color[m.W * m.H];
            l._occ = new Texture2D(Bins, 1, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            Shader.SetGlobalTexture("_MR_Walls", l._walls);
            Shader.SetGlobalTexture("_MR_Occ", l._occ);
            Shader.SetGlobalTexture("_MR_Noise", Noise());
            Shader.SetGlobalVector("_MR_Size", new Vector4(m.W, m.H, MazeView.Cell, MazeView.WallH));
            l._nextStorm = Random.Range(6f, 14f);
            l.LateUpdate();
            return l;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            Destroy(_walls); Destroy(_occ);
        }

        /// <summary>Tiling value noise, two octave mixes in R and G.</summary>
        static Texture2D Noise()
        {
            if (_noise != null) return _noise;
            const int n = 128;
            var rng = new System.Random(5);
            float[] Layer(int grid)
            {
                var g = new float[grid * grid];
                for (int i = 0; i < g.Length; i++) g[i] = (float)rng.NextDouble();
                var o = new float[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x * grid / (float)n, fy = y * grid / (float)n;
                    int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy;
                    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                    float a = g[iy * grid + ix], b = g[iy * grid + (ix + 1) % grid];
                    float c = g[(iy + 1) % grid * grid + ix], d = g[(iy + 1) % grid * grid + (ix + 1) % grid];
                    o[y * n + x] = Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
                }
                return o;
            }
            float[] a4 = Layer(4), a8 = Layer(8), a16 = Layer(16), a32 = Layer(32), b4 = Layer(4), b8 = Layer(8), b16 = Layer(16), b32 = Layer(32);
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float r = a4[i] * 0.45f + a8[i] * 0.28f + a16[i] * 0.17f + a32[i] * 0.10f;
                float g = b4[i] * 0.45f + b8[i] * 0.28f + b16[i] * 0.17f + b32[i] * 0.10f;
                px[i] = new Color32((byte)(Mathf.Clamp01((r - 0.2f) / 0.6f) * 255), (byte)(Mathf.Clamp01((g - 0.2f) / 0.6f) * 255), 0, 255);
            }
            _noise = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "MazeNoise" };
            _noise.SetPixels32(px);
            _noise.Apply(true, true);
            return _noise;
        }

        // ── API ─────────────────────────────────────────────────────────────────
        public void WallsMoved() => _wallsDirty = true;

        public Accent AddAccent(Transform at, Vector3 offset, Color color, float range, float power = 1f)
        {
            var a = new Accent { At = at, Offset = offset, Color = color, Range = range, Power = power };
            _accents.Add(a);
            return a;
        }

        /// <summary>Something alive: darkens the ground it stands on.</summary>
        public void AddBody(Transform at, float radius) => _bodies.Add((at, radius));

        public void AddLow(Transform at, float radius, float height) => _low.Add(new LowOccluder { At = at, Radius = radius, Height = height });

        /// <summary>A ring of heaving stone that runs outwards through floor and walls.</summary>
        public void Shock(Vector3 at, float amplitude)
        {
            _shockAt = new Vector2(at.x, at.z); _shockAmp = amplitude; _shockT = 0f;
        }

        /// <summary>The whole maze grows out of the ground in a wave that starts at <paramref name="from"/>.</summary>
        public void Rise(Vector3 from, float seconds)
        {
            _riseAt = new Vector2(from.x, from.z);
            _riseR = -1f;
            _riseSpeed = (new Vector2(_m.W, _m.H).magnitude * MazeView.Cell + 10f) / Mathf.Max(0.1f, seconds);
            _rising = true;
            LateUpdate();
        }

        public void Lightning() { _flashT = 0f; _thundered = false; }

        // ── per frame ───────────────────────────────────────────────────────────
        void LateUpdate()
        {
            if (_m == null) return;
            float dt = Time.deltaTime;

            if (_shockT < 3f) { _shockT += dt; _shockR = 1f + _shockT * 17f; }
            float amp = _shockT < 3f ? _shockAmp * Mathf.Exp(-_shockT * 1.5f) : 0f;
            Shader.SetGlobalVector("_MR_Shock", new Vector4(_shockAt.x, _shockAt.y, _shockR, amp));

            if (_rising) { _riseR += dt * _riseSpeed; if (_riseR > new Vector2(_m.W, _m.H).magnitude * MazeView.Cell + 20f) { _rising = false; _riseR = 1e5f; } }
            Shader.SetGlobalVector("_MR_Rise", new Vector4(_riseAt.x, _riseAt.y, _riseR, 7f));

            Storm(dt);
            float moonK = (1f - Night) * _t.MoonIntensity;
            var dir = _t.MoonDir.normalized;
            Shader.SetGlobalVector("_MR_MoonDir", dir);
            var moon = Lin(_t.Moon) * (moonK * 1.35f) + new Vector4(0.75f, 0.85f, 1.1f) * _flash;
            Shader.SetGlobalVector("_MR_MoonCol", moon);
            Shader.SetGlobalVector("_MR_AmbSky", Lin(_t.AmbientSky) * (Mathf.Lerp(1.7f + Fill, 0.2f * (1f + Fill), Night)) + new Vector4(0.10f, 0.12f, 0.17f) * _flash);
            Shader.SetGlobalVector("_MR_AmbGround", Lin(_t.AmbientGround) * (Mathf.Lerp(1.7f + Fill, 0.2f * (1f + Fill), Night)));
            var mist = Lin(_t.Mist); mist.w = _t.MistAmount;
            Shader.SetGlobalVector("_MR_Mist", mist);
            var fog = Lin(_t.Fog); fog.w = FogDensity;
            Shader.SetGlobalVector("_MR_Fog", fog);

            float p = HasTorch ? TorchPower : 0f;
            Shader.SetGlobalVector("_MR_Torch", new Vector4(TorchPos.x, TorchPos.y, TorchPos.z, TorchRange));
            Shader.SetGlobalVector("_MR_TorchCol", Lin(TorchColor) * (4.6f * p));

            Shader.SetGlobalFloat("_MR_Haze", _t.Haze * 0.5f); Shader.SetGlobalFloat("_MR_Detail", QualityGuard.Detail);
            UploadBodies();
            UploadAccents();
            if (_wallsDirty) UploadWalls();
            UploadOcclusion();
        }

        static Vector4 Lin(Color c) { c = c.linear; return new Vector4(c.r, c.g, c.b, 0f); }

        /// <summary>Distant lightning: two quick flashes light the whole maze, thunder follows.</summary>
        void Storm(float dt)
        {
            if (_t.Storm)
            {
                _nextStorm -= dt;
                if (_nextStorm <= 0f) { _nextStorm = Random.Range(14f, 30f); Lightning(); }
            }
            _flashT += dt;
            float f = 0f;
            if (_flashT < 0.09f) f = 1f; else if (_flashT < 0.15f) f = 0.15f; else if (_flashT < 0.8f) f = 0.85f * Mathf.Exp(-(_flashT - 0.15f) * 6f);
            _flash = f * 1.5f;
            if (!_thundered && _flashT > 0.55f) { _thundered = true; Sfx.I?.Thunder(); }
        }

        void UploadBodies()
        {
            for (int i = 0; i < _bp.Length; i++) _bp[i] = new Vector4(0f, -99f, 0f, 0f);
            Vector3 c = Focus ?? (HasTorch ? TorchPos : _v.Center);
            if (Runner != null && RunnerSeen) { var p = Runner.position; _bp[0] = new Vector4(p.x, p.y, p.z, 0.40f); }
            _bodies.RemoveAll(b => b.t == null);
            _bodies.Sort((a, b) => (a.t.position - c).sqrMagnitude.CompareTo((b.t.position - c).sqrMagnitude));
            for (int i = 0; i < 3 && i < _bodies.Count; i++) { var p = _bodies[i].t.position; _bp[i + 1] = new Vector4(p.x, p.y, p.z, _bodies[i].r); }
            Shader.SetGlobalVectorArray("_MR_Body", _bp);
        }

        void UploadAccents()
        {
            // The six that matter most around the runner.
            var c = Focus ?? (HasTorch ? TorchPos : _v.Center);
            _accents.RemoveAll(a => a.At == null);
            _accents.Sort((a, b) => ((a.At.position - c).sqrMagnitude).CompareTo((b.At.position - c).sqrMagnitude));
            int n = Mathf.Min(6, _accents.Count);
            for (int i = 0; i < n; i++)
            {
                var a = _accents[i]; var p = a.At.TransformPoint(a.Offset);
                _lp[i] = new Vector4(p.x, p.y, p.z, a.Range);
                _lc[i] = Lin(a.Color) * a.Power;
            }
            Shader.SetGlobalVectorArray("_MR_LPos", _lp);
            Shader.SetGlobalVectorArray("_MR_LCol", _lc);
            Shader.SetGlobalFloat("_MR_LCount", n);
        }

        void UploadWalls()
        {
            _wallsDirty = false;
            for (int y = 0; y < _m.H; y++)
            for (int x = 0; x < _m.W; x++)
                _wallPx[y * _m.W + x] = new Color(_v.Raised(new Edge(true, x, y)), _v.Raised(new Edge(true, x + 1, y)), _v.Raised(new Edge(false, x, y)), _v.Raised(new Edge(false, x, y + 1)));
            _walls.SetPixels(_wallPx);
            _walls.Apply(false);
        }

        // ── torch occlusion ─────────────────────────────────────────────────────
        void UploadOcclusion()
        {
            for (int i = 0; i < Bins; i++) _occPx[i] = new Color(Far, Far, 0f, 0f);
            if (HasTorch)
            {
                var o = new Vector2(TorchPos.x, TorchPos.z);
                var cell = MazeView.WorldToCell(TorchPos);
                int r = Mathf.CeilToInt(TorchRange / MazeView.Cell);
                float hp = MazeView.PillarT * 0.5f - 0.04f;
                for (int i = Mathf.Max(0, cell.x - r); i <= Mathf.Min(_m.W, cell.x + r + 1); i++)
                for (int j = Mathf.Max(0, cell.y - r); j <= Mathf.Min(_m.H, cell.y + r + 1); j++)
                {
                    var p = new Vector2(i, j) * MazeView.Cell;
                    Box(o, p - Vector2.one * hp, p + Vector2.one * hp, MazeView.WallH);
                    if (j < _m.H) Wall(o, new Edge(true, i, j));
                    if (i < _m.W) Wall(o, new Edge(false, i, j));
                }
                foreach (var l in _low)
                {
                    if (l.At == null || !l.At.gameObject.activeInHierarchy) continue;
                    var p = new Vector2(l.At.position.x, l.At.position.z);
                    Box(o, p - Vector2.one * l.Radius, p + Vector2.one * l.Radius, l.Height);
                }
            }
            _occ.SetPixels(_occPx);
            _occ.Apply(false);
        }

        void Wall(Vector2 o, Edge e)
        {
            float h = _v.Raised(e) * MazeView.WallH;
            if (h < 0.1f) return;
            var (min, max) = MazeView.WallBounds(e);
            const float s = 0.04f;
            Box(o, new Vector2(min.x + s, min.z + s), new Vector2(max.x - s, max.z - s), h);
        }

        void Box(Vector2 o, Vector2 min, Vector2 max, float height)
        {
            if (o.x > min.x && o.x < max.x && o.y > min.y && o.y < max.y) return;
            var c = (min + max) * 0.5f - o;
            float mid = Mathf.Atan2(c.y, c.x), lo = 0f, hi = 0f;
            for (int k = 0; k < 4; k++)
            {
                var q = new Vector2((k & 1) == 0 ? min.x : max.x, (k & 2) == 0 ? min.y : max.y) - o;
                float d = Mathf.Atan2(q.y, q.x) - mid;
                if (d > Mathf.PI) d -= 2f * Mathf.PI; else if (d < -Mathf.PI) d += 2f * Mathf.PI;
                lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d);
            }
            int b0 = Mathf.FloorToInt(((mid + lo) / (2f * Mathf.PI) + 0.5f) * Bins), b1 = Mathf.CeilToInt(((mid + hi) / (2f * Mathf.PI) + 0.5f) * Bins);
            bool tall = height >= TorchPos.y;
            for (int b = b0; b <= b1; b++)
            {
                int i = ((b % Bins) + Bins) % Bins;
                var d = Dirs[i];
                float tx0 = (min.x - o.x) / d.x, tx1 = (max.x - o.x) / d.x, ty0 = (min.y - o.y) / d.y, ty1 = (max.y - o.y) / d.y;
                float tn = Mathf.Max(Mathf.Min(tx0, tx1), Mathf.Min(ty0, ty1)), tf = Mathf.Min(Mathf.Max(tx0, tx1), Mathf.Max(ty0, ty1));
                if (tn > tf || tn < 0f) continue;
                ref var px = ref _occPx[i];
                if (tall) { if (tn < px.r) px.r = tn; }
                else if (tn < px.g) { px.g = tn; px.b = height; }
            }
        }
    }
}
