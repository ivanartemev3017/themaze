using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// A wall that can move. Rising: the top row of stones pushes through the floor as a warning, then tonnes of
    /// rock burst out, overshoot and slam into place. Sinking: it shudders, sheds gravel and drops.
    /// </summary>
    public sealed class WallSlab : MonoBehaviour
    {
        const float Hidden = MazeView.WallH + 0.1f;
        const float RiseTime = 0.42f, SettleTime = 0.12f, SinkTime = 0.8f;
        const float PeekHeight = 0.24f, Overshoot = 0.3f;

        enum Move { Still, Peek, Rise, Settle, Sink }

        public Edge Edge { get; private set; }
        public bool Up { get; private set; }
        /// <summary>0 = under the floor, 1 = full height.</summary>
        public float Raised => Mathf.Clamp01((_y + MazeView.WallH) / MazeView.WallH);

        BoxCollider _col;
        MeshRenderer _renderer;
        Vector3 _base;
        Move _move;
        float _t, _from, _y, _tremble, _dust;

        public void Init(Edge e, bool up)
        {
            Edge = e;
            Up = up;
            _base = transform.localPosition;
            _renderer = GetComponentInChildren<MeshRenderer>();
            var (min, max) = MazeView.WallBounds(new Edge(e.Vertical, 0, 0));
            var c = MazeView.EdgeCenter(new Edge(e.Vertical, 0, 0));
            _col = gameObject.AddComponent<BoxCollider>();
            _col.center = (min + max) * 0.5f - c;
            _col.size = max - min;
            _y = up ? 0f : -Hidden;
            _col.enabled = up;
            _renderer.enabled = up;
            Apply(Vector3.zero);
            enabled = false;
        }

        public void Set(bool up)
        {
            if (Up == up) return;
            Up = up;
            _tremble = 0f;
            _renderer.enabled = true;
            if (up) _col.enabled = true; // solid immediately; LevelController keeps actors out of the way
            Begin(up ? Move.Rise : Move.Sink);
            if (up) Fx.I?.WallBurst(this, 0.6f);
        }

        /// <summary>Warning for a wall that is about to rise: the first stones break through the floor.</summary>
        public void Peek(float duration)
        {
            if (Up) return;
            _renderer.enabled = true;
            _tremble = duration;
            Begin(Move.Peek);
        }

        /// <summary>Warning for a wall that is about to sink.</summary>
        public void Tremble(float duration)
        {
            if (!Up) return;
            _tremble = duration;
            enabled = true;
        }

        /// <summary>Warning over. If the swap was skipped, the peeking stones slide back.</summary>
        public void Calm()
        {
            _tremble = 0f;
            if (!Up && _move == Move.Peek) Begin(Move.Sink);
        }

        void Begin(Move m) { _move = m; _t = 0f; _from = _y; enabled = true; }

        void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            float before = _y;
            switch (_move)
            {
                case Move.Peek:
                    _y = Mathf.Lerp(_from, -MazeView.WallH + PeekHeight, Mathf.SmoothStep(0f, 1f, _t / 0.5f));
                    break;
                case Move.Rise:
                {
                    float k = Mathf.Clamp01(_t / RiseTime);
                    _y = Mathf.Lerp(_from, Overshoot, 1f - Mathf.Pow(1f - k, 2.4f));
                    if (k >= 1f) Begin(Move.Settle);
                    break;
                }
                case Move.Settle:
                {
                    float k = Mathf.Clamp01(_t / SettleTime);
                    _y = Mathf.Lerp(_from, 0f, k * k);
                    if (k >= 1f) { Stop(); Fx.I?.WallBurst(this, 1f); Sfx.I?.Slam(transform.position); }
                    break;
                }
                case Move.Sink:
                {
                    float k = Mathf.Clamp01(_t / SinkTime);
                    _y = Mathf.Lerp(_from, -Hidden, k * k * (1.6f - 0.6f * k));
                    if (_y < -MazeView.WallH * 0.5f) _col.enabled = false;
                    _tremble = Mathf.Max(_tremble, 0.01f);
                    if (k >= 1f) { Stop(); _tremble = 0f; _col.enabled = false; _renderer.enabled = false; }
                    break;
                }
            }

            var jitter = Vector3.zero;
            if (_tremble > 0f)
            {
                _tremble -= dt;
                float s = Time.time * 38f, a = Up || _move == Move.Sink ? 0.05f : 0.03f;
                jitter = new Vector3(Mathf.PerlinNoise(s, Edge.I) - 0.5f, 0f, Mathf.PerlinNoise(Edge.J, s) - 0.5f) * (2f * a);
                _dust -= dt;
                if (_dust <= 0f) { _dust = 0.09f; Fx.I?.WallDrizzle(this); }
            }
            else if (_move == Move.Still) enabled = false;

            Apply(jitter);
            if (!Mathf.Approximately(before, _y)) MazeLight.I?.WallsMoved();
        }

        void Stop() { _move = Move.Still; _t = 0f; MazeLight.I?.WallsMoved(); }

        void Apply(Vector3 jitter) => transform.localPosition = _base + new Vector3(jitter.x, _y, jitter.z);
    }
}
