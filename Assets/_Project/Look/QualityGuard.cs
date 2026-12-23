using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MazeRunner
{
    /// <summary>
    /// The picture starts sharp: full resolution (but never more than 1080 lines), smooth edges, every detail.
    /// When frames run long for a few seconds it gives up, step by step, what is missed least. If a step does not
    /// make frames shorter (30 Hz battery saver, busy CPU) it is taken back and nothing changes any more.
    /// </summary>
    public sealed class QualityGuard : MonoBehaviour
    {
        const float Window = 2.5f, Slow = 1f / 46f, Lines = 1080f;
        /// <summary>1 = parallax, bristles, far stones in full detail; 0 = without them.</summary>
        public static float Detail { get; private set; } = 1f;

        // detail, MSAA, share of the full resolution
        static readonly (float detail, int msaa, float scale)[] Steps =
        {
            (1f, 4, 1f), (1f, 2, 0.9f), (0f, 2, 0.85f), (0f, 2, 0.72f), (0f, 1, 0.62f), (0f, 1, 0.52f),
        };
        int _step; float _time, _before; int _frames; bool _trying, _off;

        void Awake() { if (!Application.isEditor) Set(0); }

        void Set(int step)
        {
            _step = step; var s = Steps[step]; Detail = s.detail;
            var rp = UniversalRenderPipeline.asset; if (rp == null) return;
            rp.msaaSampleCount = s.msaa;
            rp.renderScale = Mathf.Min(1f, Lines / Mathf.Max(1, Mathf.Min(Screen.width, Screen.height))) * s.scale;
        }

        void Update()
        {
            if (_off || Application.isEditor || Flow.Paused) return;
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.25f) { _time = 0f; _frames = 0; return; } // loading hitch, not a slow GPU
            _time += dt; _frames++;
            if (_time < Window) return;
            float avg = _time / _frames;
            _time = 0f; _frames = 0;
            if (_trying && avg > _before * 0.97f) { Set(_step - 1); _off = true; return; }
            _trying = false;
            if (avg <= Slow || _step >= Steps.Length - 1) return;
            _trying = true; _before = avg;
            Set(_step + 1);
        }
    }
}
