using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MazeRunner
{
    /// <summary>
    /// Entry point (the only object in the scene). Owns the camera, UI canvas, audio, store and the current world,
    /// and switches between menu, level select and gameplay without loading scenes.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public static App I { get; private set; }

        public CameraRig Rig { get; private set; }
        public RectTransform Canvas { get; private set; }
        public World World { get; private set; }

        RectTransform _screen, _overlay;
        System.Action _back;
        Hud _hud;
        LevelConfig _current;
        int _levelsChapter;
        int _runSeed;          // escape run in progress
        int _skinsBefore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (I == null && Object.FindAnyObjectByType<App>() == null) new GameObject("App").AddComponent<App>();
        }

        void Awake()
        {
            if (I != null) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
            DOTween.SetTweensCapacity(500, 100);
            Save.Load();

            Rig = CameraRig.Create(Color.black);
            Canvas = UIKit.CreateCanvas("UI", 0);
            ScreenFx.Create(Canvas);
            gameObject.AddComponent<QualityGuard>();
            Sfx.Create(transform);
            Metronome.Create(transform);
            Store.Create(transform);
            Store.Unlocked += () => { Toast(Loc.Get("thanks")); Refresh(); };
            Store.Failed += msg => Toast(msg);
        }

        void Start() => ShowMenu();

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Back();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && World != null && World.Level != null && World.Level.State == LevelController.Phase.Playing && _overlay == null)
                ShowPause();
        }

        public void Back()
        {
            if (_overlay != null) { CloseOverlay(); return; }
            _back?.Invoke();
        }

        // ── world ───────────────────────────────────────────────────────────────
        void BuildWorld(LevelConfig cfg, bool showcase)
        {
            if (World != null)
            {
                // Destroy waits for the end of the frame, and until then a scene of the old world still runs and would
                // take the camera away from the new one. Switching it off stops its coroutines at once.
                World.gameObject.SetActive(false);
                Destroy(World.gameObject);
            }
            DOTween.KillAll();
            Flow.Reset();
            ScreenFx.I.Clear();
            World = World.Build(cfg, Rig, showcase);
        }

        // ── screens ─────────────────────────────────────────────────────────────
        RectTransform NewScreen(string name, System.Action onBack)
        {
            CloseOverlay();
            if (_screen != null) Destroy(_screen.gameObject);
            _hud = null;
            _screen = UIKit.Node(Canvas, name).Fill();
            _screen.SetAsFirstSibling(); // screen effects draw over the HUD, overlays over both
            _back = onBack;
            UIKit.FadeIn(_screen, 0.3f);
            return _screen;
        }

        public RectTransform NewOverlay(string name, bool dim = true)
        {
            CloseOverlay();
            _overlay = UIKit.Node(Canvas, name).Fill();
            if (dim)
            {
                var d = UIKit.Image(_overlay, "Dim", null, new Color(0, 0, 0, 0.62f), true);
                d.rectTransform.Fill();
            }
            UIKit.FadeIn(_overlay, 0.2f);
            return _overlay;
        }

        public void CloseOverlay()
        {
            if (_overlay == null) return;
            Destroy(_overlay.gameObject);
            _overlay = null;
            if (World != null && World.Level != null && World.Level.State is LevelController.Phase.Playing or LevelController.Phase.Intro)
            {
                World.Level.Paused = false;
                Flow.Paused = false;
            }
        }

        public void ShowMenu()
        {
            Flow.Reset();
            int ch = Mathf.Clamp(Save.D.LastChapter, 0, LevelConfig.ChapterCount - 1);
            if (World == null || World.Level != null) BuildWorld(LevelConfig.For(ch, 14), showcase: true);
            Screens.Menu(NewScreen("Menu", () => Application.Quit()));
        }

        public void ShowLevels(int chapter)
        {
            _levelsChapter = chapter;
            if (World == null || World.Level != null) BuildWorld(LevelConfig.For(chapter, 14), showcase: true);
            Screens.Levels(NewScreen("Levels", ShowMenu), chapter);
        }

        public void ShowSkins()
        {
            if (World == null || World.Level != null) BuildWorld(LevelConfig.For(Mathf.Clamp(Save.D.LastChapter, 0, LevelConfig.ChapterCount - 1), 14), showcase: true);
            Screens.Skins(NewScreen("Skins", ShowMenu));
        }

        public void ShowSettings() => Screens.Settings(NewOverlay("Settings"));
        public void ShowUnlock() => Screens.Unlock(NewOverlay("Unlock"));

        public void Play(LevelConfig cfg)
        {
            _current = cfg;
            _skinsBefore = Skins.UnlockedMask();
            BuildWorld(cfg, showcase: false);
            var root = NewScreen("Game", ShowPause);
            _hud = Hud.Create(root, World.Level);
            World.Level.Finished += ShowResult;
            World.Level.Toast += Toast;
        }

        public void PlayNext()
        {
            if (_current.IsDaily) { ShowMenu(); return; }
            int ch = _current.Chapter, lv = _current.Level + 1;
            if (lv >= LevelConfig.LevelsPerChapter) { ch++; lv = 0; }
            if (ch >= LevelConfig.ChapterCount) { ShowLevels(_current.Chapter); return; }
            if (Save.Paywalled(ch, lv)) { ShowLevels(ch); ShowUnlock(); return; }
            // Five levels in, the player knows whether they like the game: show them what lies below.
            if (_current.Chapter == 0 && lv >= 5 && !Save.FullUnlocked && Save.StarsOf(1, 0) == 0 && Director.Once("world1")) { ShowNewWorld(LevelConfig.For(ch, lv)); return; }
            Play(LevelConfig.For(ch, lv));
        }

        /// <summary>The offer stands in the world itself: the Sewers are already around the runner.</summary>
        void ShowNewWorld(LevelConfig later)
        {
            BuildWorld(LevelConfig.For(1, 14), showcase: true);
            Screens.NewWorld(NewScreen("NewWorld", () => Play(later)), () => Play(LevelConfig.For(1, 0)), () => Play(later));
        }

        public void Retry()
        {
            if (_current.IsEscape) StartEscape();
            else Play(_current.IsDaily ? LevelConfig.Daily(System.DateTime.Now) : LevelConfig.For(_current.Chapter, _current.Level));
        }

        /// <summary>Escape mode: a fresh endless run from maze 1.</summary>
        public void StartEscape()
        {
            _runSeed = System.Environment.TickCount & 0x3fffffff;
            Play(LevelConfig.Escape(_runSeed, 0, 0f));
        }

        public void ShowPause()
        {
            if (World?.Level == null || World.Level.State is LevelController.Phase.Won or LevelController.Phase.Lost) return;
            World.Level.Paused = true;
            Flow.Paused = true;
            Screens.Pause(NewOverlay("Pause"));
        }

        void ShowResult(LevelResult r)
        {
            if (r.Cfg.IsEscape)
            {
                if (r.Won)
                {
                    // No result card between mazes: the run keeps going with the time that is left.
                    var next = LevelConfig.Escape(_runSeed, r.Cfg.Level + 1, World.Level.TimeLeft);
                    int before = _skinsBefore;
                    Play(next);
                    _skinsBefore = before;
                    Toast(Loc.F("maze_n", next.Level + 1));
                    return;
                }
                r.EscapeMazes = r.Cfg.Level;
                r.NewBest = Save.RecordEscape(r.EscapeMazes);
            }
            if (!r.Won) World.Level.ShowAftermath(r);
            Screens.Result(NewOverlay("Result", dim: r.Won), r);
            AnnounceNewSkins();
            // A taste of the next world for those who like this one.
            if (r.Won && r.Cfg.Chapter == 0 && r.Cfg.Level is 11 or 19 && !Save.FullUnlocked && Save.StarsOf(1, 0) == 0)
                Screens.FloatingToast(Canvas, Loc.F("trial_hint", Save.TrialLevels), top: true);
        }

        void AnnounceNewSkins()
        {
            int now = Skins.UnlockedMask(), fresh = now & ~_skinsBefore;
            _skinsBefore = now;
            for (int i = 0; i < Skins.All.Length; i++)
            {
                if ((fresh & (1 << i)) == 0) continue;
                Sfx.I?.Key();
                Screens.FloatingToast(Canvas, Loc.F("skin_new", Skins.All[i].Name), top: true);
                return;
            }
        }

        public void Toast(string text)
        {
            if (_hud != null) _hud.Toast(text);
            else Screens.FloatingToast(Canvas, text);
        }

        void Refresh()
        {
            if (_screen == null) return;
            if (_screen.name == "Levels") ShowLevels(_levelsChapter);
            if (_overlay != null && _overlay.name == "Unlock") CloseOverlay();
        }
    }
}
