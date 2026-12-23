using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// The only "score" of the game: a dry tick every 1.25 seconds of the runner's time. The step is nudged so that a
    /// whole number of ticks fits between two shifts, and every wall lands exactly on a tick. It lives in game time:
    /// slow motion stretches the pauses and lowers the voice, a freeze frame silences it, death cuts it off.
    /// </summary>
    public sealed class Metronome : MonoBehaviour
    {
        public static Metronome I { get; private set; }

        public const float Interval = 1.25f;
        const float Ahead = 0.12f;       // real seconds a tick is handed to the audio clock in advance

        AudioSource[] _s; int _next;
        AudioClip _tick, _tock, _deep;
        float _step = Interval, _left = Interval, _gain, _volume = 0.4f, _urgency, _brake = 1f, _sinceTick = 9f, _wasSlow = 1f;
        bool _on, _fresh, _odd, _armed, _half, _steady; double _at, _lastAt;
        AudioSource _armedSource;

        /// <summary>1 on the tick, fading to 0 before the next one. For everything that should breathe with it.</summary>
        public static float Beat { get; private set; }

#if UNITY_EDITOR
        public static bool Trace;
        public static int Ticks;
#endif

        public static Metronome Create(Transform parent)
        {
            var go = new GameObject("Metronome"); go.transform.SetParent(parent, false);
            return go.AddComponent<Metronome>();
        }

        void Awake()
        {
            I = this;
            _s = new AudioSource[4];
            for (int i = 0; i < _s.Length; i++) { _s[i] = gameObject.AddComponent<AudioSource>(); _s[i].playOnAwake = false; _s[i].priority = 5; }
            _tick = AssetBank.I.Sound("tick"); _tock = AssetBank.I.Sound("tock"); _deep = AssetBank.I.Sound("tick_deep");
        }

        /// <summary>Starts ticking. shiftInterval = how often the walls move (0 = never).</summary>
        public void Enter(float shiftInterval, float volume = 0.4f)
        {
            _step = Interval;
            if (shiftInterval > 0f && !float.IsInfinity(shiftInterval)) _step = shiftInterval / Mathf.Max(1, Mathf.RoundToInt(shiftInterval / Interval));
            _volume = volume; _brake = 1f; _urgency = 0f; _steady = false;
            if (!_on) { _left = _step; _gain = 0f; }
            _fresh = true;
            _on = true;
        }

        /// <summary>A wall lands in this many seconds of game time: the ticks slide, unnoticeably, until one of them meets it.</summary>
        public void Meet(float gameSeconds)
        {
            if (!_on || _armed || gameSeconds <= 0f) return;
            if (_fresh) { _fresh = false; _left = Mathf.Repeat(gameSeconds, _step); if (_left < 0.15f) _left += _step; _steady = false; return; } // a new maze starts in time
            float err = Mathf.Repeat(gameSeconds - _left, _step);
            if (err > _step * 0.5f) err -= _step;
            if (Mathf.Abs(err) < 0.02f) return;
            float most = Time.deltaTime * (gameSeconds < 2.5f ? 0.4f : 0.18f);
            _left += Mathf.Clamp(err, -most, most); _steady = false;
        }

        /// <summary>0..1: how little time there is. Louder, and in the last seconds a second, quieter hand joins in.</summary>
        public void Press(float urgency) => _urgency = Mathf.Clamp01(urgency);

        /// <summary>Cut off in the middle of a beat.</summary>
        public void Cut() { Disarm(); foreach (var s in _s) s.Stop(); _on = false; Beat = 0f; }

        /// <summary>The spring runs down: slower, slower, silence.</summary>
        public void RunDown() { if (_on) _brake = 0.999f; }

        void Disarm() { if (_armed && _armedSource != null) _armedSource.Stop(); _armed = false; }

        void Update()
        {
            if (!_on) { Beat = Mathf.MoveTowards(Beat, 0f, Time.unscaledDeltaTime * 3f); return; }
            float slow = Flow.Slow, real = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (Time.captureDeltaTime > 0f) real = Time.captureDeltaTime;
            _gain = Mathf.MoveTowards(_gain, Save.D.Music ? 1f : 0f, real * 1.5f);
            _sinceTick += real;
            if (_brake < 1f) { _brake -= real * 0.45f; if (_brake <= 0.12f) { Cut(); return; } }

            // Paused or frozen: silence, and nothing moves.
            if (Flow.Paused || slow <= 0.02f) { Disarm(); _steady = false; _wasSlow = slow; return; }

            // In slow motion the pauses stretch by less than time itself does: they must still be heard as a beat.
            float pace = Mathf.Pow(slow, 0.6f) * Flow.Dev * _brake;
            if (Mathf.Abs(slow - _wasSlow) > 0.001f || _brake < 1f) _steady = false;
            // The dive: time audibly hits the brakes.
            if (slow < 0.45f && _wasSlow >= 0.45f && _sinceTick > 0.5f && !_armed) _left = Mathf.Min(_left, 0.22f * pace);
            _wasSlow = slow;

            _left -= real * pace;
            float realLeft = _left / Mathf.Max(0.01f, pace);
            double now = AudioSettings.dspTime;
            if (!_armed && realLeft < Ahead)
            {
                _at = now + Mathf.Max(0.005f, realLeft);
                // Undisturbed ticks follow the audio clock itself, not the jitter of the frames.
                if (_steady && System.Math.Abs(_lastAt + _step / pace - _at) < 0.07) _at = _lastAt + _step / pace;
                Arm(slow);
            }
            if (!_half && _urgency > 0.75f && slow > 0.9f && _left < _step * 0.5f)
            {
                _half = true; Voice(_odd ? _tock : _tick, 1.35f, 0.22f).Play();
            }
            if (_left <= 0f)
            {
                _left += _step; if (_left <= 0f) _left = _step;
                _armed = false; _half = false; _steady = true; _lastAt = _at; _sinceTick = 0f; _odd = !_odd;
#if UNITY_EDITOR
                Ticks++;
                if (Trace) Debug.Log($"[MR] tick game {Time.time:F3} real {Time.realtimeSinceStartup:F3} dsp {_at:F3} slow {slow:F2} step {_step:F3}");
#endif
            }
            float phase = 1f - _left / _step;
            Beat = Mathf.Exp(-phase * 4.5f) * _gain;
        }

        AudioSource Voice(AudioClip c, float pitch, float share)
        {
            var s = _s[_next++ % _s.Length];
            s.Stop(); s.clip = c; s.pitch = pitch;
            s.volume = _gain * _volume * share * Mathf.Lerp(1f, 1.9f, _urgency);
            return s;
        }

        void Arm(float slow)
        {
            bool deep = slow < 0.7f && _deep != null;
            _armedSource = Voice(deep ? _deep : _odd ? _tock : _tick, deep ? Mathf.Lerp(0.72f, 1.05f, slow) : Mathf.Lerp(0.6f, 1f, slow) * Mathf.Lerp(1f, 0.8f, 1f - _brake), deep ? 1.5f : 1f);
            if (_armedSource.clip != null) _armedSource.PlayScheduled(_at);
            _armed = true;
        }

#if UNITY_EDITOR
        /// <summary>Editor check: how far (ms) the nearest tick is from this moment.</summary>
        public float OffBy() => Mathf.Min(_left, _step - _left) * 1000f;
#endif

        void OnApplicationPause(bool paused) { if (paused) Disarm(); _steady = false; }
    }
}
