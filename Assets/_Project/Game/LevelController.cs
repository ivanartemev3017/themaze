using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    public sealed class LevelResult
    {
        public LevelConfig Cfg;
        public bool Won;
        public string Reason;         // "caught" | "timeout" when lost
        public float Time;
        public bool StarExit, StarPar, StarShards;
        public int Stars => (StarExit ? 1 : 0) + (StarPar ? 1 : 0) + (StarShards ? 1 : 0);
        public bool NewBest;
        public int EscapeMazes;       // escape mode: mazes cleared before the run ended
        public int Left;              // lost: metres that were left to the exit (or to the key)
        public bool LeftKey, Closer;  // the distance is to the key; shorter than on the previous try
        /// <summary>Close enough that the number is a promise, not an insult.</summary>
        public bool Near => Left > 0 && Left <= 60;
    }

    /// <summary>Rules of one level: timer, wall shifts, pickups, enemies, win/lose.</summary>
    public sealed class LevelController : MonoBehaviour
    {
        public enum Phase { Intro, Playing, Won, Lost }

        public const float WarnTime = 2.0f;
        const float FullIntro = 2.4f, OpeningIntro = 1.5f, RetryIntro = 1.1f;
        float IntroTime = FullIntro;
        const float HourglassBonus = 15f;
        const float FreezeTime = 6f;
        const float EscapeShardBonus = 3f;
        const float EscapeTimeShare = 0.5f;

        public LevelConfig Cfg { get; private set; }
        public MazeData Maze { get; private set; }
        public MazeView View { get; private set; }
        public PlayerController Player { get; private set; }
        public ExitGate Gate { get; private set; }
        public Phase State { get; private set; }
        public float TimeLeft { get; private set; }
        public float Elapsed { get; private set; }
        public int ShardsGot { get; private set; }
        public int ShardsTotal { get; private set; }
        public bool HasKey { get; private set; }
        public float ShiftIn => _shiftTimer;
        public Pickup Key { get; private set; }
        public bool Paused { get; set; }
        /// <summary>The camera is away: clock, runner and spiders stand still while stones and dust keep moving.</summary>
        public bool Hold { get => _hold; set { _hold = value; if (Player != null) Player.Hold = value; } }
        bool _hold;
        public IReadOnlyList<Enemy> Enemies => _enemies;
        Enemy _keeper; float _toll; bool _rush;
        const float RushInterval = 4f, RushWalk = 3.3f;
        public Color ExitColor { get; private set; }
        /// <summary>0..1 how much danger the runner is in right now.</summary>
        public float Fear { get; private set; }
        Cinema _cinema;
        public void Say(string text) => Toast?.Invoke(text);

        public event Action<string> Toast;
        public event Action<LevelResult> Finished;
        public event Action Changed;

        CameraRig _rig;
        readonly List<Enemy> _enemies = new();
        readonly List<Pickup> _pickups = new();
        System.Random _rng;
        float _shiftTimer, _introLeft;
        List<ShiftPlanner.Swap> _pending;
        bool _shiftHintShown;
        float _endTimer;

        public void Setup(LevelConfig cfg, MazeData maze, MazeView view, CameraRig rig, ThemeAssets theme)
        {
            Cfg = cfg; Maze = maze; View = view; _rig = rig;
            _rng = new System.Random(cfg.Seed ^ 0x5f3759df);
            ExitColor = theme.Exit;

            Player = PlayerController.Spawn(transform, MazeView.CellCenter(maze.Start), theme, cfg.LightRange);
            Player.transform.rotation = Quaternion.LookRotation(DirTowardOpen(maze.Start), Vector3.up);
            Gate = ExitGate.Spawn(transform, maze, theme, cfg.NeedKey);

            PlacePickupsAndEnemies(theme);
            // Escape: what is left on the clock carries over, plus part of this maze's own budget.
            TimeLeft = cfg.IsEscape && cfg.Level > 0 ? cfg.CarryTime + Round5(cfg.TimeLimit * EscapeTimeShare) : cfg.TimeLimit;
            _opening = cfg.Chapter == 0 && cfg.Level == 0 && !Save.D.SeenIntro && Save.D.Cinema;
            // "Once more" must be instant: the long fly-over is for mazes you have not seen.
            IntroTime = _opening ? OpeningIntro : _lastSeed == cfg.Seed ? RetryIntro : FullIntro;
            _lastSeed = cfg.Seed;
            _shiftTimer = cfg.ShiftInterval > 0 ? cfg.FirstShiftDelay + IntroTime : float.PositiveInfinity;
            _introLeft = IntroTime;
            State = Phase.Intro;

            float span = Mathf.Max(maze.W, maze.H) * MazeView.Cell;
            _cinema = Cinema.Add(this, rig);
            Fx.I.Follow(Player.transform);
            // The maze builds itself around the runner while the camera dives in.
            MazeLight.I.Rise(Player.transform.position, IntroTime * 0.8f);
            Sfx.I?.Crumble(0.8f);
            rig.Shake(0.3f);
            rig.SetBounds(Vector3.zero, view.Size);
            rig.Intro(Player, view.Center, span, IntroTime);
        }

        Vector3 DirTowardOpen(Vector2Int c)
        {
            foreach (var d in DirExt.All)
                if (Maze.CanMove(c, d)) { var v = d.Delta(); return new Vector3(v.x, 0, v.y); }
            return Vector3.forward;
        }

        // ── placement ───────────────────────────────────────────────────────────
        void PlacePickupsAndEnemies(ThemeAssets theme)
        {
            var fromStart = MazePath.Distances(Maze, Maze.Start);
            var fromExit = MazePath.Distances(Maze, Maze.Exit);
            var taken = new HashSet<Vector2Int> { Maze.Start, Maze.Exit };
            int maxD = 0;
            foreach (var d in fromStart) maxD = Mathf.Max(maxD, d);

            int pathCells = fromStart[Maze.Exit.x, Maze.Exit.y];
            if (Cfg.NeedKey)
            {
                // Key far from both start and exit — forces a real detour.
                var keyCell = Best(c => Mathf.Min(fromStart[c.x, c.y], fromExit[c.x, c.y] * 1.2f) + (float)_rng.NextDouble(), taken);
                taken.Add(keyCell);
                Key = Pickup.Spawn(transform, PickupKind.Key, keyCell);
                _pickups.Add(Key);
                pathCells = fromStart[keyCell.x, keyCell.y] + fromExit[keyCell.x, keyCell.y];
            }

            ShardsTotal = Cfg.Shards;
            var shardCells = new List<Vector2Int>();
            for (int i = 0; i < Cfg.Shards; i++)
            {
                var cell = Best(c =>
                {
                    float score = Mathf.Min(fromStart[c.x, c.y], 8) + (Maze.OpenNeighbours(c) == 1 ? 4f : 0f);
                    foreach (var s in shardCells) score = Mathf.Min(score, Manhattan(c, s) * 1.5f);
                    return score + (float)_rng.NextDouble() * 3f;
                }, taken);
                taken.Add(cell); shardCells.Add(cell);
                _pickups.Add(Pickup.Spawn(transform, PickupKind.Shard, cell));
            }

            for (int i = 0; i < Cfg.Hourglasses; i++)
            {
                var cell = Best(c => fromStart[c.x, c.y] >= 4 ? (float)_rng.NextDouble() : -1f, taken);
                taken.Add(cell);
                _pickups.Add(Pickup.Spawn(transform, PickupKind.Hourglass, cell));
            }
            for (int i = 0; i < Cfg.Crystals; i++)
            {
                var cell = Best(c => fromStart[c.x, c.y] >= 3 && fromStart[c.x, c.y] <= maxD * 0.6f ? (float)_rng.NextDouble() : -1f, taken);
                taken.Add(cell);
                _pickups.Add(Pickup.Spawn(transform, PickupKind.Crystal, cell));
            }

            var enemyCells = new List<Vector2Int>();
            for (int i = 0; i < Cfg.Enemies; i++)
            {
                int minD = Mathf.Max(5, Mathf.RoundToInt(maxD * 0.4f));
                var cell = Best(c =>
                {
                    if (fromStart[c.x, c.y] < minD || fromExit[c.x, c.y] < 2) return -1f;
                    float score = 10f;
                    foreach (var e in enemyCells) score = Mathf.Min(score, Manhattan(c, e));
                    return score + (float)_rng.NextDouble() * 2f;
                }, new HashSet<Vector2Int> { Maze.Start, Maze.Exit });
                enemyCells.Add(cell);
                var enemy = Enemy.Spawn(transform, cell, Maze, Player, Cfg, theme, Cfg.Seed + i * 31, Cfg.Boss && i == 0);
                enemy.Level = this;
                if (enemy.Boss) _keeper = enemy;
                enemy.StartedChase += OnSpotted;
                enemy.LostPlayer += OnLost;
                _enemies.Add(enemy);
            }

            // Generous time limit from the real route length; par rewards a confident run.
            Cfg.TimeLimit = Round5(22f + pathCells * 1.9f + (Cfg.Enemies > 0 ? 8f : 0f) + Maze.Wheels.Count * 5f + (Cfg.Boss ? 20f : 0f));
            Cfg.ParTime = Round5(8f + pathCells * 1.05f + Maze.Wheels.Count * 3f);
        }

        static float Round5(float v) => Mathf.Ceil(v / 5f) * 5f;
        static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        Vector2Int Best(Func<Vector2Int, float> score, HashSet<Vector2Int> exclude)
        {
            var best = new Vector2Int(Maze.W / 2, Maze.H / 2); float bestS = float.MinValue;
            for (int x = 0; x < Maze.W; x++)
            for (int y = 0; y < Maze.H; y++)
            {
                var c = new Vector2Int(x, y);
                if (exclude.Contains(c)) continue;
                float s = score(c);
                if (s > bestS) { bestS = s; best = c; }
            }
            return best;
        }

        // ── loop ────────────────────────────────────────────────────────────────
        void Update()
        {
            if (Paused) return;
            if (_hold && State is Phase.Playing or Phase.Intro)
            {
                // Only the stones move: a shift that was filmed must still land.
                if (_filmShift) TickShift();
                return;
            }
            switch (State)
            {
                case Phase.Intro:
                    _introLeft -= Time.deltaTime;
                    if (_introLeft <= 0f)
                    {
                        State = Phase.Playing;
                        Player.InputEnabled = true;
                        ShowLevelHint();
                    }
                    TickShift();
                    break;
                case Phase.Playing:
                    Elapsed += Time.deltaTime;
                    Director.Tick(Time.deltaTime);
                    TimeLeft -= Time.deltaTime;
                    Record();
                    TickShift();
                    Toll();
                    CheckSlip();
                    CheckPickups();
                    CheckEnemies();
                    CheckExit();
                    if (TimeLeft <= 0f && State == Phase.Playing) Lose("timeout");
                    if (State == Phase.Playing) UpdateTension();
                    break;
                case Phase.Won:
                    // Walk out through the gate.
                    Player.InputEnabled = false;
                    Player.Drive = new Vector2(Gate.Outward.x, Gate.Outward.z);
                    Tick();
                    break;
                case Phase.Lost:
                    Tick();
                    break;
            }
        }

        void Tick()
        {
            Sfx.I?.SetTension(0f);
            if (_endTimer > 0f) { _endTimer -= Flow.RealDelta; if (_endTimer <= 0f) Finished?.Invoke(_result); }
        }

        /// <summary>The ending was skipped.</summary>
        public void EndNow() { if (_endTimer > 0f) _endTimer = 0.001f; }

        void UpdateTension()
        {
            float t = 0f, danger = 0f;
            Enemy near = null;
            var p = Player.transform.position;
            foreach (var e in _enemies)
            {
                if (e.Frozen) continue;
                float d = Vector3.Distance(e.transform.position, p);
                float f = e.Chasing ? Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(2f, 12f, d)) : 0.42f * Mathf.InverseLerp(9f, 3f, d);
                if (f > danger) { danger = f; near = e; }
                if (e.Chasing && d < 2.3f && d > 1.1f) _cinema.NearMiss();
            }
            t = danger;
            if (TimeLeft < 15f) t = Mathf.Max(t, 0.35f + 0.65f * (1f - TimeLeft / 15f));
            Fear = Mathf.MoveTowards(Fear, t, Time.deltaTime * (t > Fear ? 2.5f : 0.7f));

            Player.Torch.Fear = danger;
            Player.Torch.Threat = near != null ? near.transform : null;
            Sfx.I?.SetTension(Fear);
            bool chased = false; foreach (var e in _enemies) chased |= e.Chasing && !e.Frozen;
            Music.I?.Mix(Fear, Mathf.Clamp01(Player.Velocity.magnitude / 4f), chased, TimeLeft < 12f || _rush);
            _rig.Tighten = Fear * 0.55f;
            var fx = ScreenFx.I;
            if (fx != null)
            {
                fx.Fear = Fear;
                fx.DangerDir = near != null ? (near.transform.position - p).normalized * danger : Vector3.zero;
            }
        }

        void OnSpotted(Enemy e)
        {
            Sfx.I?.Hiss();
            Sfx.I?.Growl();
            _cinema.Spotted(e);
        }

        /// <summary>Broke line of sight long enough — let the player feel it.</summary>
        void OnLost(Enemy e)
        {
            foreach (var o in _enemies) if (o.Hunting) return;
            if (State != Phase.Playing || _cinema.Sprinting) return; // no relief in the last sprint
            Sfx.I?.Relief();
            Toast?.Invoke(Loc.Get("lost_it"));
        }

        // ── slipping through a closing wall ─────────────────────────────────────
        const float SlipWindow = 0.85f, SlipBonus = 3f;
        readonly Dictionary<Edge, float> _crossed = new();
        Vector2Int _prevCell; bool _prevCellSet;

        /// <summary>Remembers when the runner last ran across a red strip.</summary>
        void CheckSlip()
        {
            var c = Player.Cell;
            if (_prevCellSet && c != _prevCell && _pending != null)
            {
                var d = c - _prevCell;
                if (Mathf.Abs(d.x) + Mathf.Abs(d.y) == 1)
                {
                    var e = ShiftPlanner.EdgeBetween(_prevCell, c);
                    foreach (var s in _pending) if (s.Close.Equals(e)) _crossed[e] = Time.time;
                }
            }
            _prevCell = c; _prevCellSet = true;
        }

        void TickShift()
        {
            if (float.IsInfinity(_shiftTimer)) return;
            _shiftTimer -= Time.deltaTime;
            if (_opening && StageOpening()) return;
            if (_pending == null && _shiftTimer <= WarnTime)
            {
                var protectedCells = new List<Vector2Int> { Player.Cell, Maze.Exit };
                foreach (var e in _enemies) { protectedCells.Add(e.Cell); protectedCells.Add(e.Next); }
                _pending = ShiftPlanner.Plan(Maze, _rng, Cfg.SwapsPerShift, protectedCells);
                if (_pending.Count > 0 || Maze.Wheels.Count > 0)
                {
                    if (Maze.Wheels.Count > 0) Sfx.I?.Ratchet(0.7f);
                    _crossed.Clear();
                    View.ShowWarning(_pending, WarnTime);
                    _rig.Shake(0.16f);
                    Sfx.I?.Crumble(0.55f);
                    Sfx.I?.Warn();
                    if (!_shiftHintShown && Cfg.Chapter == 0 && Cfg.Level <= 1) { _shiftHintShown = true; Toast?.Invoke(Loc.Get("hint_shift")); }
                }
            }
            if (Music.I != null)
            {
                bool ahead = _pending != null && (_pending.Count > 0 || Maze.Wheels.Count > 0) && _shiftTimer > 0f;
                // The slam lands on the first beat of a bar; just before it the music holds its breath.
                if (ahead) Music.I.SlamIn(_shiftTimer / Mathf.Max(0.05f, Time.timeScale));
                Music.I.Hold = ahead && State == Phase.Playing ? Mathf.InverseLerp(0.5f, 0.12f, _shiftTimer) * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(6f, 22f, PendingDistance())) : 0f;
            }
            if (!_filmShift && !_opening && _pending != null && _shiftTimer <= 0.35f && State == Phase.Playing && _crossed.Count == 0)
                _filmShift = _cinema.Shift(_pending);
            if (_shiftTimer <= 0f)
            {
                _filmShift = false; _opening = false;
                ApplyShift();
                _shiftTimer = Cfg.ShiftInterval;
            }
        }

        bool _filmShift;

        float PendingDistance()
        {
            float best = 99f;
            foreach (var s in _pending) best = Mathf.Min(best, Vector3.Distance(MazeView.EdgeCenter(s.Close), Player.transform.position));
            foreach (var w in Maze.Wheels) best = Mathf.Min(best, Vector3.Distance(MazeView.CellCenter(w.Center), Player.transform.position));
            return best;
        }

        // ── the first thirty seconds ────────────────────────────────────────────
        static int _lastSeed;
        bool _opening; float _openingWait;

        /// <summary>First level, first time: as soon as the runner is on their way, the way slams shut in their face.</summary>
        bool StageOpening()
        {
            if (State != Phase.Playing) { _shiftTimer = Mathf.Max(_shiftTimer, WarnTime + 1f); return true; }
            if (_pending != null)
            {
                if (!_filmShift && _shiftTimer <= 0.35f)
                {
                    _filmShift = _cinema.Opening(_pending[0]);
                    Save.D.SeenIntro = true; Save.Flush();
                }
                return false;
            }
            _openingWait += Time.deltaTime;
            if (_openingWait > 9f) { _opening = false; return false; } // stood still or no wall fits: an ordinary shift will do
            _shiftTimer = WarnTime + 1f;
            if (_trail.Count < 4) return true;                          // about three metres of running
            var swap = OpeningPlan.Find(Maze, Player.Cell, straightOnly: _openingWait < 6f); // straight ahead if the maze allows it
            if (swap == null || Vector3.Distance(MazeView.EdgeCenter(swap.Value.Close), Player.transform.position) < 5.5f) return true;
            _pending = new List<ShiftPlanner.Swap> { swap.Value };
            _shiftTimer = 0.7f;
            View.ShowWarning(_pending, _shiftTimer);
            Sfx.I?.Crumble(0.8f); Sfx.I?.Warn();
            return false;
        }

        // ── the run, as seen from above afterwards ──────────────────────────────
        readonly List<Vector3> _trail = new();
        static int _nearSeed, _nearLeft;
        public IReadOnlyList<Vector3> Trail => _trail;

        void Record()
        {
            var p = Player.transform.position; p.y = 0f;
            if (_trail.Count == 0 || (_trail[^1] - p).sqrMagnitude > 0.9f * 0.9f) _trail.Add(p);
        }

        /// <summary>Lost: measures how close it was and shows the whole run on the map.</summary>
        public void ShowAftermath(LevelResult r)
        {
            var goal = Gate.Open || Key == null ? Maze.Exit : MazeView.WorldToCell(Key.transform.position);
            r.LeftKey = goal != Maze.Exit;
            var route = MazePath.Find(Maze, Player.Cell, goal);
            if (route != null) r.Left = Mathf.Max(2, Mathf.RoundToInt((route.Count - 1) * MazeView.Cell) + (r.LeftKey ? 0 : 2));
            if (!r.LeftKey)
            {
                r.Closer = _nearSeed == Cfg.Seed && r.Left < _nearLeft;
                _nearSeed = Cfg.Seed; _nearLeft = r.Left;
            }
            _cinema.Aftermath(r.Near ? route : null, r.LeftKey ? Key.transform.position : Gate.Threshold, r.LeftKey);
        }

        void ApplyShift()
        {
            View.ClearWarnings();
            if (_pending == null) return;
            int applied = 0;
            Edge? slipped = null;
            Vector3 heart = default; float nearest = float.MaxValue;
            foreach (var s in _pending)
            {
                if (Blocked(s.Close)) continue; // skipping a whole swap keeps the maze connected
                Maze.SetWall(s.Open, false);
                Maze.SetWall(s.Close, true);
                applied++;
                var c = MazeView.EdgeCenter(s.Close);
                float d = (c - Player.transform.position).sqrMagnitude;
                if (d < nearest) { nearest = d; heart = c; }
                if (_crossed.TryGetValue(s.Close, out float at) && Time.time - at < SlipWindow) slipped = s.Close;
            }
            _crossed.Clear();
            _pending = null;
            foreach (var w in View.Wheels)
            {
                w.Turn(Player, _enemies, _pickups);
                var c = MazeView.CellCenter(w.Wheel.Center);
                float d = (c - Player.transform.position).sqrMagnitude;
                if (d < nearest) { nearest = d; heart = c; }
                applied++;
            }
            if (_keeper != null) _toll = WheelRig.TurnTime + 0.12f; // she answers when the last bolt has fallen
            if (applied > 0)
            {
                Sfx.I?.Shift();
                Music.I?.Slam(1f - Mathf.InverseLerp(4f, 26f, Mathf.Sqrt(nearest)));
                float power = Mathf.Lerp(0.62f, 0.32f, Mathf.InverseLerp(6f, 30f, Mathf.Sqrt(nearest)));
                _rig.Shake(power);
                MazeLight.I.Shock(heart, 0.34f);
                Sfx.Vibrate();
                Changed?.Invoke();
                if (State == Phase.Playing) _cinema.Blast(heart);
                if (slipped.HasValue && State == Phase.Playing)
                {
                    TimeLeft += SlipBonus;
                    Toast?.Invoke(Loc.F("slipped", (int)SlipBonus));
                    _cinema.Slip(MazeView.EdgeCenter(slipped.Value));
                }
            }
        }

        // ── the Keeper of Hours ─────────────────────────────────────────────────
        /// <summary>Every strike tells her where you are; where you go afterwards is up to you.</summary>
        void Toll()
        {
            if (_toll <= 0f) return;
            _toll -= Time.deltaTime;
            if (_toll > 0f || _keeper == null) return;
            _keeper.Hear(Player.Cell);
            if (Vector3.Distance(_keeper.transform.position, Player.transform.position) < 14f) Sfx.I?.Hiss();
        }

        /// <summary>The winding key is out: the clock runs wild and the way back is a race.</summary>
        void Rush()
        {
            _rush = true;
            Cfg.ShiftInterval = RushInterval; Cfg.EnemySpeed = Mathf.Max(Cfg.EnemySpeed, RushWalk);
            if (_pending == null) _shiftTimer = Mathf.Min(_shiftTimer, RushInterval);
            Music.I?.Enter(Cfg.ThemeIndex, RushInterval, Cfg.Level % 2);
            Music.I?.Slam(1f);
            Sfx.I?.Growl(); Sfx.I?.Boom();
            _rig.Shake(0.45f); MazeLight.I.Shock(Player.transform.position, 0.3f);
            foreach (var e in _enemies) e.Hear(Player.Cell);
        }

        bool Blocked(Edge e)
        {
            var (min, max) = MazeView.WallBounds(e);
            var p = Player.transform.position;
            const float pad = 0.5f;
            if (p.x > min.x - pad && p.x < max.x + pad && p.z > min.z - pad && p.z < max.z + pad) return true;
            foreach (var en in _enemies) if (e.Touches(en.Cell) && e.Touches(en.Next)) return true;
            return false;
        }

        void CheckPickups()
        {
            var p = Player.transform.position;
            for (int i = _pickups.Count - 1; i >= 0; i--)
            {
                var pk = _pickups[i];
                var d = pk.transform.position - p; d.y = 0;
                if (d.sqrMagnitude > 1.3f * 1.3f) continue;
                _pickups.RemoveAt(i);
                Fx.I?.Sparkle(pk.transform.position + Vector3.up * 1.2f, pk.Glow);
                Collect(pk);
                Destroy(pk.gameObject);
            }
        }

        void Collect(Pickup pk)
        {
            switch (pk.Kind)
            {
                case PickupKind.Shard:
                    ShardsGot++;
                    Sfx.I?.Shard();
                    if (Cfg.IsEscape)
                    {
                        TimeLeft += EscapeShardBonus;
                        Toast?.Invoke(Loc.F("time_bonus", (int)EscapeShardBonus));
                    }
                    else Toast?.Invoke(Loc.F("shard", ShardsGot, ShardsTotal));
                    break;
                case PickupKind.Key:
                    HasKey = true;
                    Sfx.I?.Key();
                    if (!_cinema.GateOpens(Gate)) Gate.SetOpen(true);
                    if (Cfg.Boss) Rush();
                    Toast?.Invoke(Loc.Get(Cfg.Boss ? "boss_rush" : "got_key"));
                    break;
                case PickupKind.Hourglass:
                    TimeLeft += HourglassBonus;
                    Sfx.I?.Pickup();
                    Toast?.Invoke(Loc.F("time_bonus", (int)HourglassBonus));
                    break;
                case PickupKind.Crystal:
                    foreach (var e in _enemies) e.Freeze(FreezeTime);
                    MazeLight.I.Shock(pk.transform.position, 0.12f);
                    if (ScreenFx.I != null) { ScreenFx.I.FlashColor = new Color(0.55f, 0.8f, 1f); ScreenFx.I.Flash = 0.45f; }
                    Sfx.I?.Freeze();
                    Toast?.Invoke(Loc.Get("freeze"));
                    break;
            }
            Changed?.Invoke();
        }

        void CheckEnemies()
        {
            var p = Player.transform.position;
            foreach (var e in _enemies)
            {
                if (e.Frozen) continue;
                var d = e.transform.position - p; d.y = 0;
                if (d.sqrMagnitude < 0.95f * 0.95f) { _killer = e; Lose("caught"); return; }
            }
        }

        Enemy _killer;
        bool _lockedToastShown;
        void CheckExit()
        {
            var d = Player.transform.position - Gate.Threshold; d.y = 0;
            if (d.magnitude > 1.9f) { _lockedToastShown = false; return; }
            if (!Gate.Open)
            {
                if (!_lockedToastShown) { _lockedToastShown = true; Toast?.Invoke(Loc.Get("need_key")); }
                return;
            }
            Win();
        }

        void ShowLevelHint()
        {
            if (Cfg.IsEscape)
            {
                if (Cfg.Level == 0) Toast?.Invoke(Loc.Get("hint_escape"));
                else if (Cfg.NeedKey && Cfg.Level == 3) Toast?.Invoke(Loc.Get("hint_key"));
                return;
            }
            if (Cfg.IsSpecial) return;
            var prev = Cfg.Level > 0 ? LevelConfig.For(Cfg.Chapter, Cfg.Level - 1) : null;
            string key = null;
            if (Cfg.Boss) { Toast?.Invoke(Loc.Get("hint_boss")); return; }
            if (Cfg.Chapter == LevelConfig.ClockChapter && Cfg.Level == 0) { Toast?.Invoke(Loc.Get("hint_wheel")); return; }
            if (Cfg.Chapter == 0 && Cfg.Level == 0) key = "hint_move";
            else if (Cfg.NeedKey && (prev == null || !AnyKeyBefore())) key = "hint_key";
            else if (Cfg.Enemies > 0 && (prev == null || prev.Enemies == 0) && Cfg.Chapter == 0) key = "hint_enemy";
            else if (Cfg.Chapter == 0 && Cfg.Level == 1) key = "hint_dash";
            else if (Cfg.Chapter == 0 && Cfg.Level == 2) key = "hint_slip";
            else if (Cfg.Chapter == 0 && Cfg.Level == 3) key = "hint_eye";
            else if (Cfg.Chapter == 0 && Cfg.Level == 5) key = "hint_ivy";
            else if (Cfg.Hourglasses > 0 && prev != null && prev.Hourglasses == 0 && Cfg.Chapter == 0) key = "hint_items";
            if (key != null) Toast?.Invoke(Loc.Get(key));
        }

        bool AnyKeyBefore()
        {
            for (int i = 0; i < Cfg.Level; i++) if (LevelConfig.For(Cfg.Chapter, i).NeedKey) return true;
            return Cfg.Chapter > 0;
        }

        // ── end states ──────────────────────────────────────────────────────────
        LevelResult _result;

        void Win()
        {
            State = Phase.Won;
            Player.InputEnabled = false;
            Sfx.I?.Win();
            _result = new LevelResult
            {
                Cfg = Cfg, Won = true, Time = Elapsed,
                StarExit = true, StarPar = Elapsed <= Cfg.ParTime, StarShards = ShardsGot >= ShardsTotal,
            };
            _result.NewBest = Save.Record(Cfg, _result.Stars, Elapsed);
            if (Music.I != null) { Music.I.Calm(1f, Cfg.Boss ? 0f : 0.6f); Music.I.Hold = 0f; Music.I.Slam(Cfg.Boss ? 1f : 0.5f); }
            if (Cfg.Boss) foreach (var e in _enemies) e.Freeze(99f); // the clock has stopped, and so has everyone who lived by it
            CalmDown();
            _endTimer = _cinema.Escaped(Gate);
            Changed?.Invoke();
        }

        void Lose(string reason)
        {
            State = Phase.Lost;
            if (Music.I != null) { Music.I.Hold = 0f; Music.I.Cut(); }
            Player.InputEnabled = false;
            CalmDown();
            _result = new LevelResult { Cfg = Cfg, Won = false, Reason = reason, Time = Elapsed };
            Save.Flush();
            _endTimer = _killer != null ? _cinema.Caught(_killer) : _cinema.NightFalls();
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        /// <summary>Editor automation (ShotDirector): jump straight to a moment.</summary>
        public void DevShiftIn(float s) => _shiftTimer = s;
        public void DevTimeLeft(float s) => TimeLeft = s;
        public IReadOnlyList<ShiftPlanner.Swap> DevPending => _pending;
#endif

        void CalmDown()
        {
            Fear = 0f; _rig.Tighten = 0f;
            Player.Torch.Fear = 0f; Player.Torch.Threat = null;
            if (ScreenFx.I != null) { ScreenFx.I.Fear = 0f; ScreenFx.I.DangerDir = Vector3.zero; }
        }

        /// <summary>Where the HUD arrow should point: the key while the gate is locked, the gate otherwise.</summary>
        public Vector2Int ObjectiveCell => !Gate.Open && Key != null ? MazeView.WorldToCell(Key.transform.position) : Maze.Exit;
        public Vector3 Objective => !Gate.Open && Key != null ? Key.transform.position : Gate.Threshold;
    }
}
