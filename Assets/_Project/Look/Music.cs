using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// The score. Four layers of one loop (bed, pulse, drums, peak) are mixed by danger, and the maze itself keeps
    /// time: the tempo is nudged so that a whole number of beats fits between two shifts, and every slam of stone
    /// falls exactly on the first beat of a bar.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        public static Music I { get; private set; }

        const int Layers = 4;
        static readonly string[] Part = { "bed", "pulse", "drums", "peak" };
        static readonly string[] Worlds = { "stone", "sewer", "sands", "clock" };
        static readonly float[] Tempo = { 96f, 84f, 104f, 120f };
        const float Volume = 0.62f, CrossFade = 0.05f;

        sealed class Deck
        {
            public readonly AudioSource[] S = new AudioSource[Layers];
            public int World = -1; public float Gain; public double Start;
            public void Stop() { foreach (var s in S) s.Stop(); Gain = 0f; }
        }

        readonly Deck[] _deck = { new(), new() };
        int _live;                       // deck being heard
        double _handover = -1;           // dsp time when the other deck takes over
        AudioSource _hit;
        readonly float[] _mix = new float[Layers], _want = new float[Layers];
        int _world = -1, _piece; float _pitch = 1f, _hush, _master = 1f, _fadeIn;

        /// <summary>1 on the beat, fading to 0 before the next one. For everything that should breathe with the music.</summary>
        public static float Beat { get; private set; }

#if UNITY_EDITOR
        public static bool Trace;
#endif

        public static float Level { get; private set; }

        public static Music Create(Transform parent)
        {
            var go = new GameObject("Music"); go.transform.SetParent(parent, false);
            return go.AddComponent<Music>();
        }

        void Awake()
        {
            I = this;
            foreach (var d in _deck)
                for (int i = 0; i < Layers; i++)
                {
                    var s = gameObject.AddComponent<AudioSource>();
                    s.playOnAwake = false; s.loop = true; s.volume = 0f; s.priority = 10; d.S[i] = s;
                }
            _hit = gameObject.AddComponent<AudioSource>(); _hit.playOnAwake = false; _hit.priority = 5;
        }

        /// <summary>Every world has two pieces over the same war drums; neighbouring levels alternate between them.</summary>
        static AudioClip Clip(int world, string part, int piece = 0)
        {
            var c = piece > 0 ? AssetBank.I.Sound($"mus_{Worlds[world]}_b_{part}") : null;
            return c != null ? c : AssetBank.I.Sound($"mus_{Worlds[world]}_{part}");
        }
        float Bpm => Tempo[_world] * _pitch;

        /// <summary>Which world we are in and how often its walls move (0 = never).</summary>
        public void Enter(int world, float shiftInterval, int piece = 0)
        {
            world = Mathf.Clamp(world, 0, Worlds.Length - 1);
            if (Clip(world, "bed") == null) world = 0;
            _pitch = 1f;
            if (shiftInterval > 0f && !float.IsInfinity(shiftInterval))
            {
                float beats = shiftInterval * Tempo[world] / 60f, even = Mathf.Round(beats * 0.5f) * 2f, any = Mathf.Round(beats);
                float n = Mathf.Abs(even / beats - 1f) < 0.055f ? even : any;
                _pitch = Mathf.Clamp(n / beats, 0.94f, 1.07f);
            }
            _hush = 0f;
            if (world == _world && piece == _piece && _deck[_live].World == world) { foreach (var d in _deck) foreach (var s in d.S) s.pitch = _pitch; return; }
            _world = world; _piece = piece; _fadeIn = 0f;
            Cue(AudioSettings.dspTime + 0.12, 0);
        }

        /// <summary>Loads the silent deck so that <paramref name="bar"/> starts exactly at the given moment.</summary>
        void Cue(double at, int bar)
        {
            var d = _deck[1 - _live]; d.Stop(); d.World = _world;
            for (int i = 0; i < Layers; i++)
            {
                var c = Clip(_world, Part[i], _piece); var s = d.S[i];
                if (c == null) continue;
                s.clip = c; s.pitch = _pitch; s.volume = 0f;
                int perBar = Mathf.RoundToInt(c.frequency * 240f / Tempo[_world]);
                s.timeSamples = Mathf.Clamp(bar * perBar % c.samples, 0, c.samples - 1);
                s.PlayScheduled(at);
            }
            _handover = at;
        }

        float PositionInBars()
        {
            var s = _deck[_live].S[0];
            return s.clip == null ? 0f : s.timeSamples / (float)s.clip.frequency * Tempo[_world] / 240f;
        }

        int BarCount => _deck[_live].S[0].clip == null ? 1 : Mathf.Max(1, Mathf.RoundToInt(_deck[_live].S[0].clip.length * Tempo[_world] / 240f));

        /// <summary>A wall lands in <paramref name="seconds"/> of real time (call again if slow motion moves the moment).</summary>
        public void SlamIn(float seconds)
        {
            if (_world < 0 || !Save.D.Music) return;
            double at = AudioSettings.dspTime + Mathf.Max(0.02f, seconds);
            if (_handover > 0 && AudioSettings.dspTime < _handover)
            {
                if (System.Math.Abs(at - _handover) > 0.012) { foreach (var s in _deck[1 - _live].S) s.SetScheduledStartTime(at); _handover = at; }
                return;
            }
            float landing = PositionInBars() + seconds * Bpm / 240f;
            Cue(at, Mathf.RoundToInt(landing) % BarCount);
        }

        /// <summary>The blow itself: one massive chord on top of everything. nearness 0..1.</summary>
        public void Slam(float nearness)
        {
            if (_world < 0 || !Save.D.Music) return;
#if UNITY_EDITOR
            if (Trace) { float b = PositionInBars() % 1f; Debug.Log($"[MR] slam at bar {PositionInBars():F3} (off {(b > 0.5f ? b - 1f : b) * 240f / Bpm * 1000f:F0} ms) pitch {_pitch:F3} mix {string.Join(" ", System.Array.ConvertAll(_mix, m => m.ToString("F1")))} live {_live} pending {_handover > 0}"); }
#endif
            var c = Clip(_world, "hit");
            // Loading hitches can leave the audio clock behind: the wall is here, so the bar starts now.
            if (_handover > AudioSettings.dspTime + 0.02) { _handover = AudioSettings.dspTime + 0.01; foreach (var s in _deck[1 - _live].S) s.SetScheduledStartTime(_handover); }
            if (c != null) _hit.PlayOneShot(c, Mathf.Lerp(0.22f, 0.85f, nearness));
        }

        /// <summary>danger 0..1; moving 0..1; last = seconds running out.</summary>
        public void Mix(float danger, float moving, bool chased, bool last)
        {
            _want[0] = Mathf.Lerp(1f, 0.7f, danger);
            _want[1] = Mathf.Max(0.18f + 0.42f * moving, Mathf.InverseLerp(0.15f, 0.5f, danger));
            _want[2] = Mathf.Max(chased ? 1f : 0f, Mathf.InverseLerp(0.4f, 0.75f, danger));
            _want[3] = Mathf.Max(last ? 1f : 0f, chased ? Mathf.InverseLerp(0.6f, 0.92f, danger) : 0f);
        }

        public void Calm(float bed = 0.8f, float pulse = 0f) { _want[0] = bed; _want[1] = pulse; _want[2] = _want[3] = 0f; }
        /// <summary>Silence falls at once; the bed creeps back after a while.</summary>
        public void Cut() { for (int i = 0; i < Layers; i++) { _mix[i] = 0f; _want[i] = i == 0 ? 0.7f : 0f; } _hush = 1f; }
        /// <summary>0..1: the held breath right before the blow.</summary>
        public float Hold;

        void Update()
        {
            if (_world < 0) return;
            bool on = Save.D.Music;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _master = Mathf.MoveTowards(_master, !on ? 0f : Flow.Paused ? 0.3f : 1f, dt * 3f); // a pause is a pause
            _fadeIn = Mathf.MoveTowards(_fadeIn, 1f, dt * 0.8f);
            _hush = Mathf.MoveTowards(_hush, 0f, dt * 0.35f);
            for (int i = 0; i < Layers; i++) _mix[i] = Mathf.MoveTowards(_mix[i], _want[i], dt * (_want[i] > _mix[i] ? 1.1f : 0.32f));

            double now = AudioSettings.dspTime;
            if (_handover > 0 && now >= _handover - 0.004) { _live = 1 - _live; _handover = -1; }
            for (int k = 0; k < 2; k++)
            {
                var d = _deck[k];
                bool cued = k != _live && _handover > 0;
                d.Gain = cued ? 1f : Mathf.MoveTowards(d.Gain, k == _live ? 1f : 0f, dt / CrossFade); // a cued deck is silent until it starts
                if (k != _live && !cued && d.Gain <= 0f) { if (d.S[0].isPlaying) d.Stop(); continue; }
                for (int i = 0; i < Layers; i++)
                    d.S[i].volume = Volume * _master * _fadeIn * d.Gain * _mix[i] * (1f - _hush) * (1f - (i == 0 ? 0.35f : 0.85f) * Hold);
            }
            Level = _master;
            _hit.volume = Volume * _master * 1.3f;

            float beat = PositionInBars() * 4f; beat -= Mathf.Floor(beat);
            Beat = on ? Mathf.Exp(-beat * 4.5f) : 0f;
        }

        void OnApplicationPause(bool paused)
        {
            // dspTime stops with the app: a cue from before the pause would never line up.
            if (!paused && _handover > 0) { _deck[1 - _live].Stop(); _handover = -1; }
        }
    }
}
