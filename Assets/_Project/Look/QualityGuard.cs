using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MazeRunner
{
    /// <summary>
    /// Keeps weak phones smooth: when frames run long for a few seconds, renders at a lower resolution (UI stays sharp).
    /// If that does not make frames shorter (30 Hz battery saver, busy CPU), the resolution comes back and stays.
    /// </summary>
    public sealed class QualityGuard : MonoBehaviour
    {
        const float Window = 2.5f, Slow = 1f / 46f, Min = 0.5f, Step = 0.1f;
        float _time, _before; int _frames; bool _trying, _off;

        void Update()
        {
            if (_off || Application.isEditor || Flow.Paused) return;
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.25f) { _time = 0f; _frames = 0; return; } // loading hitch, not a slow GPU
            _time += dt; _frames++;
            if (_time < Window) return;
            float avg = _time / _frames;
            _time = 0f; _frames = 0;
            var rp = UniversalRenderPipeline.asset;
            if (rp == null) return;
            if (_trying && avg > _before * 0.96f) { rp.renderScale += Step; _off = true; return; }
            _trying = false;
            if (avg <= Slow || rp.renderScale <= Min + 0.01f) return;
            _trying = true; _before = avg;
            rp.renderScale = Mathf.Max(Min, rp.renderScale - Step);
        }
    }
}
