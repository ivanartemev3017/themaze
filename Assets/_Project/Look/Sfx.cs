using UnityEngine;

namespace MazeRunner
{
    /// <summary>All game audio. Recorded clips from the bank plus tiny synthesized blips for UI and pickups.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }

        AudioSource _ambience, _oneShot, _heart, _breath, _wind, _stage;
        AudioClip[] _steps; int _step;
        AudioClip _click, _pickup, _shard, _key, _win, _lose, _warn, _heartbeat, _freeze;

        public static Sfx Create(Transform parent)
        {
            var go = new GameObject("Sfx");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Sfx>();
        }

        void Awake()
        {
            I = this;
            _ambience = gameObject.AddComponent<AudioSource>();
            _ambience.loop = true; _ambience.volume = 0.28f; _ambience.playOnAwake = false;
            _oneShot = gameObject.AddComponent<AudioSource>();
            _oneShot.playOnAwake = false;
            _heart = gameObject.AddComponent<AudioSource>();
            _heart.loop = true; _heart.volume = 0f; _heart.playOnAwake = false;

            _click     = Synth("click", 0.05f, t => Tone(t, 900f, 0.05f) * 0.35f);
            _pickup    = Synth("pickup", 0.25f, t => (Tone(t, 660f + t * 1600f, 0.25f)) * 0.4f);
            _shard     = Synth("shard", 0.45f, t => (Tone(t, 1046f, 0.45f) + Tone(t, 1568f, 0.35f) * 0.6f) * 0.3f);
            _key       = Synth("key", 0.7f, t => (Tone(t, 523f, 0.7f) + Tone(t - 0.12f, 784f, 0.58f) + Tone(t - 0.24f, 1046f, 0.46f)) * 0.25f);
            _win       = Synth("win", 1.4f, t => (Tone(t, 392f, 1.4f) + Tone(t - 0.15f, 523f, 1.25f) + Tone(t - 0.3f, 659f, 1.1f) + Tone(t - 0.45f, 784f, 0.95f)) * 0.22f);
            _lose      = Synth("lose", 1.3f, t => (Tone(t, 220f - t * 60f, 1.3f) + Tone(t, 233f - t * 60f, 1.3f)) * 0.3f);
            _warn      = Synth("warn", 0.5f, t => Tone(t, 140f, 0.5f) * Mathf.Sin(t * 60f) * 0.5f);
            _freeze    = Synth("freeze", 0.9f, t => Noise(t) * Mathf.Exp(-t * 4f) * 0.25f + Tone(t, 1800f - t * 900f, 0.9f) * 0.15f);
            _heartbeat = Synth("heart", 0.8f, t => (Thump(t) + Thump(t - 0.22f) * 0.7f) * 0.8f);
            var bank = AssetBank.I;
            _heart.clip = bank.Sound("heart") != null ? bank.Sound("heart") : _heartbeat;
            _breath = Loop(bank.Sound("breath"));
            _wind = Loop(bank.Sound("wind"));
            _stage = gameObject.AddComponent<AudioSource>(); _stage.playOnAwake = false; // never pitched by slow motion
            _steps = new[] { bank.Sound("step1"), bank.Sound("step2"), bank.Sound("step3"), bank.Sound("step4") };
            Apply();
        }

        public void Apply()
        {
            AudioListener.volume = Save.D.Sound ? 1f : 0f;
            var bank = AssetBank.I;
            if (Save.D.Music && bank.Ambience != null)
            {
                if (_ambience.clip != bank.Ambience) _ambience.clip = bank.Ambience;
                if (!_ambience.isPlaying) _ambience.Play();
            }
            else _ambience.Stop();
            if (_wind.clip != null) { _wind.volume = Save.D.Music ? 0.3f : 0f; if (!_wind.isPlaying) _wind.Play(); }
        }

        AudioSource Loop(AudioClip clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.playOnAwake = false; s.volume = 0f;
            return s;
        }

        void Update()
        {
            // Slow motion is something you hear: the whole world drops in pitch.
            float k = Mathf.Lerp(0.5f, 1f, Flow.Slow);
            _oneShot.pitch = k; _ambience.pitch = Mathf.Lerp(0.7f, 1f, Flow.Slow); _wind.pitch = k;
        }

        void Stage(string name, float v) { var c = AssetBank.I.Sound(name); if (c != null) _stage.PlayOneShot(c, v); }
        public void Boom(float v = 1f) => Stage("boom", v);
        public void WhooshIn() => Stage("whoosh_in", 0.8f);
        public void WhooshOut() => Stage("whoosh_out", 0.7f);
        public void Sting() => Stage("sting", 0.9f);
        /// <summary>Dry mandibles, close by. Never a scream.</summary>
        public void Chitter(float v) => Stage("chitter", v);
        /// <summary>It has you: a dull blow, a crunch, a few clicks at the ear, nothing.</summary>
        public void Bite() => Stage("bite", 1f);
        public void Hiss() => Stage("hiss", 0.9f);
        public void Night() => Stage("night", 1f);
        public void Relief() => Stage("relief", 0.8f);
        public void Slip() => Stage("slip", 0.9f);
        public void Thunder() => Stage("thunder", Random.Range(0.35f, 0.7f));
        public void GateOpen() => Stage("gate", 0.8f);
        public void Crumble(float v) => Play(AssetBank.I.Sound("crumble"), v);

        /// <summary>A wall lands. Louder the closer it is to the camera's focus.</summary>
        public void Slam(Vector3 at, bool stage = false)
        {
            if (stage) { Stage("slam", 1f); return; }
            var lv = App.I.World != null ? App.I.World.Level : null;
            float d = lv != null && lv.Player != null ? Vector3.Distance(lv.Player.transform.position, at) : 24f;
            Play(AssetBank.I.Sound("slam"), Mathf.Lerp(1f, 0.18f, Mathf.InverseLerp(4f, 28f, d)));
        }

        /// <summary>Iron falls into its socket: the Clockwork.</summary>
        public void Clank(Vector3 at, float v)
        {
            var lv = App.I.World != null ? App.I.World.Level : null;
            float d = lv != null && lv.Player != null ? Vector3.Distance(lv.Player.transform.position, at) : 24f;
            Play(AssetBank.I.Sound("clank"), v * Mathf.Lerp(1f, 0.14f, Mathf.InverseLerp(4f, 30f, d)));
        }
        public void Ratchet(float v) => Play(AssetBank.I.Sound("ratchet"), v);

        public void Step()
        {
            var c = _steps[_step++ % _steps.Length];
            if (c != null) _oneShot.PlayOneShot(c, Random.Range(0.16f, 0.26f));
        }

        public void Click() => Play(_click, 1f);
        public void Pickup() => Play(_pickup, 1f);
        public void Shard() => Play(_shard, 1f);
        public void Key() => Play(_key, 1f);
        public void Win() => Play(_win, 1f);
        public void Lose() => Play(_lose, 1f);
        public void Warn() => Play(_warn, 0.8f);
        public void Freeze() => Play(_freeze, 1f);
        public void Shift() => Play(AssetBank.I.Shift, 0.9f);
        public void Growl() => Play(AssetBank.I.Growl, 0.8f);

        /// <summary>0 = silent, 1 = loud and fast — driven by danger (low time, spider chasing).</summary>
        public void SetTension(float t)
        {
            t = Mathf.Clamp01(t);
            if (t > 0.01f && !_heart.isPlaying) _heart.Play();
            _heart.volume = Mathf.MoveTowards(_heart.volume, t * 0.9f, Time.unscaledDeltaTime * 2f);
            _heart.pitch = Mathf.Lerp(0.9f, 1.5f, t);
            if (_heart.volume <= 0.001f && t <= 0.01f) _heart.Stop();
            if (_breath.clip != null)
            {
                float b = Mathf.InverseLerp(0.3f, 0.9f, t);
                if (b > 0.01f && !_breath.isPlaying) _breath.Play();
                _breath.volume = Mathf.MoveTowards(_breath.volume, b * 0.55f, Time.unscaledDeltaTime * 0.6f);
                _breath.pitch = Mathf.Lerp(0.95f, 1.25f, t);
                if (_breath.volume <= 0.001f && b <= 0.01f) _breath.Stop();
            }
        }

        public static void Vibrate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Save.D.Vibration) Handheld.Vibrate();
#endif
        }

        void Play(AudioClip clip, float volume)
        {
            if (clip != null) _oneShot.PlayOneShot(clip, volume);
        }

        // ── synthesis ───────────────────────────────────────────────────────────
        const int Rate = 22050;

        static AudioClip Synth(string name, float seconds, System.Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Tone(float t, float freq, float length)
        {
            if (t < 0f || t > length) return 0f;
            float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 5f / length);
            return Mathf.Sin(2f * Mathf.PI * freq * t) * env;
        }

        static float Thump(float t)
        {
            if (t < 0f || t > 0.18f) return 0f;
            return Mathf.Sin(2f * Mathf.PI * (60f - t * 120f) * t) * Mathf.Exp(-t * 22f);
        }

        static uint _seed = 1;
        static float Noise(float _)
        {
            _seed = _seed * 1664525u + 1013904223u;
            return (_seed >> 9) / (float)(1 << 23) * 2f - 1f;
        }
    }
}
