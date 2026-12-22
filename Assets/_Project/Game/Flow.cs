using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// The only place that touches Time.timeScale: pause and slow motion would otherwise overwrite each other.
    /// </summary>
    public static class Flow
    {
        static float _slow = 1f, _dev = 1f;
        static bool _paused;

        /// <summary>Slow motion factor, 1 = normal speed.</summary>
        public static float Slow { get => _slow; set { _slow = Mathf.Clamp(value, 0.01f, 1f); Apply(); } }
        public static bool Paused { get => _paused; set { _paused = value; Apply(); } }
        /// <summary>Editor automation only: runs everything faster.</summary>
        public static float Dev { get => _dev; set { _dev = value; Apply(); } }

        /// <summary>Wall-clock delta for camera work: ignores slow motion, respects pause.</summary>
        public static float RealDelta => _paused ? 0f : Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.05f) * _dev;

        public static void Reset() { _slow = 1f; _paused = false; Apply(); }

        static void Apply() => Time.timeScale = _paused ? 0f : _slow * _dev;
    }
}
