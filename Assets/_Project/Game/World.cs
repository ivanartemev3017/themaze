using UnityEngine;
using UnityEngine.Rendering;

namespace MazeRunner
{
    /// <summary>Builds and owns everything in the 3D scene for one maze: geometry, lighting, actors.</summary>
    public sealed class World : MonoBehaviour
    {
        public MazeData Maze { get; private set; }
        public MazeView View { get; private set; }
        public LevelController Level { get; private set; }
        public ThemeAssets Theme { get; private set; }

        public static World Build(LevelConfig cfg, CameraRig rig, bool showcase)
        {
            var go = new GameObject(showcase ? "World (showcase)" : "World");
            var w = go.AddComponent<World>();
            w.Theme = AssetBank.I.Theme(cfg.ThemeIndex);
            w.Maze = MazeGen.Generate(cfg);

            var viewGo = new GameObject("Maze");
            viewGo.transform.SetParent(go.transform, false);
            w.View = viewGo.AddComponent<MazeView>();
            w.View.Build(w.Maze, w.Theme);
            MazeLight.Create(go.transform, w.Maze, w.View, w.Theme);
            Fx.Create(go.transform, w.Theme);

            ApplyLighting(go.transform, w.Theme);
            rig.Cam.backgroundColor = w.Theme.Background;

            if (showcase)
            {
                ExitGate.Spawn(go.transform, w.Maze, w.Theme, false);
                Metronome.I?.Enter(Showcase.Rhythm, 0.2f);
                go.AddComponent<Showcase>().Init(w.Maze, w.View, w.Theme, rig, cfg.Seed);
            }
            else
            {
                var levelGo = new GameObject("Level");
                levelGo.transform.SetParent(go.transform, false);
                w.Level = levelGo.AddComponent<LevelController>();
                Metronome.I?.Enter(cfg.ShiftInterval);
                w.Level.Setup(cfg, w.Maze, w.View, rig, w.Theme);
            }
            return w;
        }

        static void ApplyLighting(Transform parent, ThemeAssets theme)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = theme.Ambient;
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            // Only ever seen from between the walls: from above it is the colour of the fog.
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sky.GetComponent<Collider>());
            sky.name = "Sky"; sky.transform.SetParent(parent, false);
            var sr = sky.GetComponent<MeshRenderer>();
            sr.sharedMaterial = new Material(AssetBank.I.Sky); sr.sharedMaterial.SetFloat("_Cloud", theme.Clouds);
            sr.localBounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;

            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.transform.SetParent(parent, false);
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.LookRotation(-theme.MoonDir);
            moon.color = theme.Moon;
            moon.intensity = theme.MoonIntensity;
            moon.shadows = LightShadows.None;

            var bank = AssetBank.I;
            if (bank.Profile != null)
            {
                var vol = new GameObject("Volume").AddComponent<Volume>();
                vol.transform.SetParent(parent, false);
                vol.isGlobal = true;
                vol.priority = 10;
                vol.sharedProfile = bank.Profile;
            }
        }
    }

    /// <summary>
    /// Menu background: somebody is running through the maze with a torch, the walls keep closing around them,
    /// and the camera is right behind.
    /// </summary>
    public sealed class Showcase : MonoBehaviour
    {
        public const float Rhythm = Metronome.Interval * 4f;
        MazeData _m; MazeView _v; CameraRig _rig; System.Random _rng;
        PlayerController _runner;
        System.Collections.Generic.List<Vector2Int> _path; int _i;
        float _t = 3.5f;
        System.Collections.Generic.List<ShiftPlanner.Swap> _plan;

        public void Init(MazeData m, MazeView v, ThemeAssets theme, CameraRig rig, int seed)
        {
            _m = m; _v = v; _rig = rig; _rng = new System.Random(seed);
            _runner = PlayerController.Spawn(transform, MazeView.CellCenter(new Vector2Int(m.W / 2, m.H / 2)), theme, 12f);
            Fx.I.Follow(_runner.transform);
            Next();
            if (_path != null && _path.Count > 1) _runner.transform.rotation = Quaternion.LookRotation(MazeView.CellCenter(_path[1]) - MazeView.CellCenter(_path[0]));
            rig.Chase(_runner);
            m.WallChanged += OnWall;
        }

        void OnDestroy() { if (_m != null) _m.WallChanged -= OnWall; }
        void OnWall(Edge e, bool on) { if (_path != null) _path = MazePath.Find(_m, _runner.Cell, _path[^1]); _i = 1; }

        void Next()
        {
            for (int k = 0; k < 12; k++)
            {
                var goal = new Vector2Int(_rng.Next(_m.W), _rng.Next(_m.H));
                _path = MazePath.Find(_m, _runner.Cell, goal); _i = 1;
                if (_path != null && _path.Count > 6) return;
            }
        }

        void Update()
        {
            Steer();
            _t -= Time.deltaTime;
            if (_plan == null && _t < 1.6f)
            {
                _plan = ShiftPlanner.Plan(_m, _rng, 5, new[] { _runner.Cell });
                _v.ShowWarning(_plan, 1.6f);
            }
            Metronome.I?.Meet(_t);
            if (_t <= 0f)
            {
                _v.ClearWarnings();
                foreach (var s in _plan) { _m.SetWall(s.Open, false); _m.SetWall(s.Close, true); }
                if (_plan.Count > 0) MazeLight.I.Shock(MazeView.EdgeCenter(_plan[0].Close), 0.22f);
                _plan = null;
                _rig.Shake(0.22f);
                foreach (var w in _v.Wheels) w.Turn(_runner, null, null);
                _t = Rhythm;
            }
        }

        void Steer()
        {
            if (_runner.Riding) { _path = null; return; }
            if (_path == null || _i >= _path.Count) { Next(); return; }
            var to = MazeView.CellCenter(_path[_i]) - _runner.transform.position; to.y = 0f;
            if (to.magnitude < 0.8f) { _i++; return; }
            var d = to.normalized * 0.72f;
            _runner.Drive = new Vector2(d.x, d.z);
        }
    }
}
