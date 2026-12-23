using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// The director. Watches the level and, at the moments that matter, bends time and drops the camera from the sky
    /// into the corridor — often into the runner's own eyes.
    ///
    /// Rules that keep it from getting in the way:
    ///  * while the camera is away the world holds still (LevelController.Hold): no time, no distance is lost;
    ///  * the Director rations shots across levels and launches; without its blessing the moment is played live;
    ///  * a tap skips any shot;
    ///  * everything except the endings can be switched off in the settings.
    /// </summary>
    public sealed class Cinema : MonoBehaviour
    {
        LevelController _lv;
        CameraRig _rig;
        Coroutine _run;
        float _nearWait, _slipWait;
        /// <summary>A take-over shot (camera away from the runner) is playing.</summary>
        public bool Busy { get; private set; }


        public static Cinema Add(LevelController lv, CameraRig rig)
        {
            var c = lv.gameObject.AddComponent<Cinema>();
            c._lv = lv; c._rig = rig;
            return c;
        }

        bool Enabled => Save.D.Cinema;

        static float Ease(float t) => t * t * (3f - 2f * t);

        void Update()
        {
            _nearWait -= Flow.RealDelta;
            _slipWait -= Flow.RealDelta;
            UpdateRun();
            if (Busy) { _shotT += Flow.RealDelta; if (_shotT > 0.3f && Tapped()) { Skip(); return; } }
            if (_hunter == null) return;
            if (!_hunter.Chasing || _hunter.Frozen || _lv.State != LevelController.Phase.Playing) { _hunter = null; return; }
            if (EntranceOf(_hunter, out var cell)) { var e = _hunter; _hunter = null; Meet(e, cell); }
        }

        float _shotT; System.Action _onSkip; bool _ending;
        readonly List<GameObject> _props = new();

        static bool Tapped()
        {
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null) foreach (var t in ts.touches) if (t.press.wasPressedThisFrame) return true;
            var m = UnityEngine.InputSystem.Mouse.current;
            return m != null && m.leftButton.wasPressedThisFrame;
        }

        /// <summary>The player has seen enough: back to the game at once, with everything the shot was going to do done.</summary>
        public void Skip()
        {
            if (!Busy || _run == null || _aftermath) return;
            StopCoroutine(_run); _run = null;
            _onSkip?.Invoke(); _onSkip = null;
            if (_ending) { Busy = false; ScreenFx.I.Black = _lv.State == LevelController.Phase.Lost ? 1f : 0f; _lv.EndNow(); return; }
            _run = StartCoroutine(FlyBack());
        }

        IEnumerator FlyBack()
        {
            var pose = _rig.Shot; float w = _rig.ShotWeight; float slow = Flow.Slow;
            _lv.Player.ShowBody(true); ScreenFx.I.Bars = 0f; ScreenFx.I.Card(null, null);
            for (float t = 0; t < 0.25f; t += Flow.RealDelta) { float k = t / 0.25f; _rig.SetShot(pose, w * Ease(1f - k)); Flow.Slow = Mathf.Lerp(slow, 0.8f, k); yield return null; }
            Release();
        }

        Transform Prop(string name, Vector3 at)
        {
            var go = new GameObject(name); go.transform.SetParent(_lv.transform, false); go.transform.position = at;
            _props.Add(go); return go.transform;
        }

        Enemy _hunter;

        /// <summary>The cell next to the spider that the runner can look straight into: it will crawl out there.</summary>
        bool EntranceOf(Enemy e, out Vector2Int cell)
        {
            cell = e.Cell; float best = 2.9f;
            for (int i = 0; i < 2; i++)
            {
                var c = i == 0 ? e.Cell : e.Next; var p = MazeView.CellCenter(c);
                float d = Vector3.Distance(p, _lv.Player.transform.position), step = Vector3.Distance(p, e.transform.position);
                if (d < 4.8f || d > 21f || step >= best) continue;
                if (Physics.Linecast(Eye, p + Vector3.up * 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                best = step; cell = c;
            }
            return best < 2.9f;
        }

        void Play(IEnumerator shot, bool takeOver, System.Action onSkip = null, bool ending = false)
        {
            if (_run != null) StopCoroutine(_run);
            Busy = takeOver; _shotT = 0f; _onSkip = onSkip; _ending = ending;
            _run = StartCoroutine(Wrap(shot));
        }

        IEnumerator Wrap(IEnumerator shot)
        {
            yield return shot;
            Release();
        }

        void Release()
        {
            Busy = false; _run = null;
            _lv.Hold = false; _onSkip = null;
            foreach (var p in _props) if (p != null) Destroy(p);
            _props.Clear();
            _lv.Player.ShowBody(true);
            _rig.ClearShot();
            Flow.Slow = 1f;
            if (MazeLight.I != null) { MazeLight.I.Fill = 0f; MazeLight.I.Focus = null; }
            if (ScreenFx.I != null) ScreenFx.I.Bars = 0f;
        }

        void OnDestroy() { Flow.Slow = 1f; }

        Vector3 Eye => _lv.Player.transform.position + Vector3.up * 1.62f;

        // ── the last sprint: the gate is close and time (or a spider) is closer ──
        float _runCheck, _runDark, _tremor; List<Vector2Int> _runPath;

        bool _sprint; Vector3 _walkAt; Vector3 _walkDir; float _walkT;
        public bool Sprinting => _sprint;

        /// <summary>Shoulder view: the camera turns only after the runner has clearly taken a new corridor.</summary>
        void Walk()
        {
            var p = _lv.Player.transform.position; p.y = 0f;
            if (_walkDir == Vector3.zero) { _walkDir = AxisOf(_lv.Player.transform.forward); _walkAt = p; }
            var go = p - _walkAt; go.y = 0f;
            _walkT += Flow.RealDelta;
            if (go.magnitude > 1.7f || _walkT > 0.9f)
            {
                var axis = AxisOf(go);
                bool back = Vector3.Dot(axis, _walkDir) < -0.5f;
                if (go.magnitude > (back ? 2.6f : 1.5f)) _walkDir = axis;
                if (!back || go.magnitude > 2.6f || _walkT > 1.6f) { _walkAt = p; _walkT = 0f; }
            }
            _rig.RunDir = _walkDir;
        }

        static Vector3 AxisOf(Vector3 d) => Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));

        void UpdateRun()
        {
            if (_lv.State != LevelController.Phase.Playing) return; // the endings start from whatever view there is
            bool want = false;
            if (Enabled && _lv.Gate.Open)
            {
                _runCheck -= Flow.RealDelta;
                if (_runCheck <= 0f) { _runCheck = 0.15f; _runPath = MazePath.Find(_lv.Maze, _lv.Player.Cell, _lv.Maze.Exit); }
                int cells = _runPath?.Count ?? 99;
                bool chased = false;
                foreach (var e in _lv.Enemies) chased |= e.Chasing && !e.Frozen;
                want = _sprint ? cells <= 11 : (_lv.TimeLeft <= 10f && cells <= 8) || (chased && cells <= 5 && cells >= 2);
                if (want)
                {
                    Vector3 C(int i) => i < cells ? MazeView.CellCenter(_runPath[i]) : _lv.Gate.Threshold + _lv.Gate.Outward * (2f + 4f * (i - cells));
                    var d = Vector3.Lerp(C(1), C(2), 0.45f) - _lv.Player.transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.2f) _rig.RunDir = d.normalized;
                }
            }
            if (want && !_sprint)
            {
                Sfx.I?.WhooshIn(); Sfx.I?.Boom(0.8f); Sfx.Vibrate();
                _rig.Kick(9f); _lv.Say(Loc.Get("run"));
            }
            _sprint = want;
            if (!want && Save.D.Shoulder) { Walk(); _rig.Running = true; _rig.Close = true; }
            else { _rig.Running = want; if (want) _rig.Close = false; }
            // The sky goes out with the clock and the stones start to shiver.
            float dark = want ? 0.62f * Mathf.InverseLerp(10f, 1f, _lv.TimeLeft) : 0f;
            _runDark = Mathf.MoveTowards(_runDark, dark, Flow.RealDelta * 0.5f);
            if (MazeLight.I != null) { MazeLight.I.Night = _runDark; if (!Busy) MazeLight.I.Fill = want ? 0.5f : Save.D.Shoulder ? 0.35f : 0f; }
            _tremor -= Flow.RealDelta;
            if (want && _tremor <= 0f)
            {
                _tremor = 0.55f;
                _rig.Shake(0.13f); _lv.View.Tremor(_lv.Player.transform.position, 14f); Sfx.I?.Crumble(0.25f);
            }
        }

        // ── the spider notices you: look it in the eyes ─────────────────────────
        public void Spotted(Enemy e)
        {
            e.Rear(0.4f, 0.5f);
            if (Enabled) _hunter = e;
        }

        void Meet(Enemy e, Vector2Int cell)
        {
            if (Busy) return;
            int n = Director.Count(Scene.Spotted);
            bool debut = e.Boss && !Director.Seen("card4"); // she is introduced no matter how recent the last shot was
            if (Director.Allow(Scene.Spotted) || debut) Play(!debut && n % 2 == 1 && StalkClear(e) ? StalkShot(e) : SpottedShot(e, cell), true);
            else if (_run == null) { Sfx.I?.Sting(); Play(Breath(0.45f, 0.55f), false); }
        }

        /// <summary>The view over her back works only down one straight corridor with room behind her.</summary>
        bool StalkClear(Enemy e)
        {
            Vector3 you = _lv.Player.transform.position, her = e.transform.position, d = you - her; d.y = 0f;
            if (Mathf.Min(Mathf.Abs(d.x), Mathf.Abs(d.z)) > 1.1f || d.magnitude < 5f) return false;
            var dir = AxisOf(d);
            return Clear(her + Vector3.up * 1.2f, -dir, 3.4f) > 1.6f && !Physics.Linecast(her - dir * 1.2f + Vector3.up * 1.6f, you + Vector3.up * 1.6f - dir * 0.6f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>From behind her: the legs unfold, and far down the corridor there is a small light. That is you.</summary>
        IEnumerator StalkShot(Enemy e)
        {
            _lv.Hold = true; ScreenFx.I.Bars = 1f;
            Sfx.I?.WhooshIn(); Sfx.I?.Sting();
            var you = _lv.Player.transform.position; var dir = you - e.transform.position; dir.y = 0f;
            dir = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z));
            float room = Clear(e.transform.position + Vector3.up * 1.2f, -dir, 3.4f); var side = Vector3.Cross(Vector3.up, dir);
            CamPose P(float k) => CamPose.LookAt(e.transform.position - dir * (Mathf.Max(0.5f, room - 0.3f) - 0.5f * k) + side * (0.55f - 0.25f * k) + Vector3.up * (1.75f - 0.35f * k), you + Vector3.up * 0.9f, 60f - 14f * k);
            MazeLight.I.Focus = you;
            const float dive = 0.45f, hold = 0.85f, back = 0.4f;
            for (float t = 0; t < dive + hold; t += Flow.RealDelta)
            {
                float k = Mathf.Clamp01(t / dive);
                Flow.Slow = Mathf.Lerp(1f, 0.2f, k); MazeLight.I.Fill = 1.1f * k;
                if (t > dive && t - Flow.RealDelta <= dive) { e.Rear(hold, 0.8f); Sfx.I?.Hiss(); _rig.Shake(0.2f); }
                _rig.SetShot(P(Ease(Mathf.Clamp01((t - dive * 0.6f) / hold))), Ease(k));
                yield return null;
            }
            Sfx.I?.WhooshOut();
            for (float t = 0; t < back; t += Flow.RealDelta) { MazeLight.I.Fill = 1.1f * (1f - t / back); _rig.SetShot(P(1f), Ease(1f - t / back)); yield return null; }
        }

        IEnumerator SpottedShot(Enemy e, Vector2Int cell)
        {
            _lv.Hold = true;
            Sfx.I?.WhooshIn(); Sfx.I?.Sting();
            ScreenFx.I.Bars = 1f;
            const float dive = 0.42f, stare = 0.95f, back = 0.45f;
            var spot = MazeView.CellCenter(cell);
            var face = _lv.Player.transform.position - spot;
            float fov = 62f;
            Vector3 aim = Vector3.Lerp(e.HeadPos, spot + Vector3.up * 0.8f, 0.6f);
            // Leans out from behind a corner instead of staring at the stones in front of the nose.
            Vector3 lean = Vector3.zero;
            CamPose P()
            {
                if (LeanOut(Eye, aim, out var want)) lean = Vector3.Lerp(lean, want, 1f - Mathf.Exp(-7f * Flow.RealDelta));
                var eye = Eye + lean;
                return CamPose.LookAt(eye + (aim - eye).normalized * 0.32f, aim, fov);
            }
            // The world narrows down to one thing.
            float Close() => Mathf.Clamp(2f * Mathf.Atan(1.25f / Mathf.Max(3f, Vector3.Distance(Eye, aim))) * Mathf.Rad2Deg, 12f, 44f);

            // The wall behind that corner, if there is one, shows the shadow before the beast itself.
            var axis = Mathf.Abs(face.x) > Mathf.Abs(face.z) ? new Vector3(-Mathf.Sign(face.x), 0, 0) : new Vector3(0, 0, -Mathf.Sign(face.z));
            var step = new Vector2Int((int)axis.x, (int)axis.z);
            bool screen = _lv.Maze.InBounds(cell) && _lv.Maze.HasWall(ShiftPlanner.EdgeBetween(cell, cell + step));
            var wall = spot + axis * (MazeView.Cell * 0.5f - MazeView.Thick * 0.5f);
            float tease = screen && Vector3.Distance(e.transform.position, spot) > 1.6f ? 0.75f : 0f;
            var lamp = Prop("ShadowLight", spot + Vector3.up);
            var glow = MazeLight.I.AddAccent(lamp, Vector3.zero, new Color(1f, 0.42f, 0.24f), 6f, 0f);
            void Shade()
            {
                if (!screen) return;
                var off = e.transform.position - spot; off -= axis * Vector3.Dot(off, axis); off.y = 0f;
                // The light stands behind the beast, so its shadow reaches the middle of the wall while it is still out of sight.
                var at = e.transform.position + off * 0.75f - axis * 1.9f + Vector3.up * 0.25f;
                e.FilmShadow(wall, -axis, at);
                lamp.position = wall - axis * 1.5f + off * 0.3f + Vector3.up * 1.2f;
            }

            // Shadow first, then the legs around the corner…
            bool there = false;
            for (float t = 0; t < dive || (!there && t < 1.7f + tease); t += Flow.RealDelta)
            {
                float k = Mathf.Clamp01(t / dive);
                Flow.Slow = Mathf.Lerp(1f, 0.22f, k);
                if (MazeLight.I != null) MazeLight.I.Fill = 1.2f * k;
                float pace = t < dive * 0.5f + tease && tease > 0f ? 0.14f : 1f;
                if (screen) glow.Power = 2.4f * k;
                there = e.Stage(cell, face, Flow.RealDelta * pace, pace);
                if (tease > 0f && t < dive)
                {
                    // Out of sight first: back towards the middle of the cell it is coming from.
                    var away = e.transform.position - spot; away.y = 0f;
                    e.transform.position = Vector3.MoveTowards(e.transform.position, spot + away.normalized * 3.7f, 5f * Flow.RealDelta);
                }
                Shade();
                aim = Vector3.Lerp(aim, e.HeadPos + Vector3.down * 0.1f, 1f - Mathf.Exp(-5f * Flow.RealDelta));
                fov = Mathf.Lerp(62f, Mathf.Lerp(Close(), 62f, 0.45f), Ease(Mathf.Clamp01((t - dive - tease) / 0.8f)));
                _rig.SetShot(P(), Ease(k));
                if (k > 0.7f) _lv.Player.ShowBody(false);
                yield return null;
            }
            // …then it sees you.
            _lv.Player.ShowBody(false);
            e.Rear(stare + 0.25f);
            Sfx.I?.Chitter(0.8f); Sfx.I?.Boom();
            _rig.Shake(0.35f); ScreenFx.I.Warp = 0.45f;
            Sfx.Vibrate();
            float from = fov;
            // The first time in each world the film stops and introduces her properly.
            int who = e.Boss ? 4 : Mathf.Clamp(_lv.Cfg.ThemeIndex, 0, 3); bool introduce = Director.Once("card" + who);
            if (introduce)
            {
                for (float t = 0; t < 0.42f; t += Flow.RealDelta)
                {
                    e.Stage(cell, face, Flow.RealDelta); Shade();
                    aim = Vector3.Lerp(aim, e.HeadPos + Vector3.down * 0.15f, 1f - Mathf.Exp(-9f * Flow.RealDelta));
                    fov = Mathf.Lerp(from, Close(), Ease(t / 0.42f)); _rig.SetShot(P(), 1f);
                    yield return null;
                }
                Flow.Slow = 0.01f; Sfx.I?.Slam(aim, true); Sfx.I?.Boom(); Sfx.Vibrate();
                ScreenFx.I.FlashColor = new Color(1f, 0.9f, 0.8f); ScreenFx.I.Flash = 0.7f;
                ScreenFx.I.Card(Loc.Get("card" + who), Loc.Get("card_sub" + who));
                float still = fov;
                for (float t = 0; t < 1.7f; t += Flow.RealDelta) { fov = still - 1.2f * t; Shade(); _rig.SetShot(P(), 1f); yield return null; }
                ScreenFx.I.Card(null, null); Flow.Slow = 0.22f; from = fov; Sfx.I?.Chitter(0.7f);
            }
            for (float t = 0; t < stare; t += Flow.RealDelta)
            {
                e.Stage(cell, face, Flow.RealDelta); Shade();
                aim = Vector3.Lerp(aim, e.HeadPos + Vector3.down * 0.15f, 1f - Mathf.Exp(-9f * Flow.RealDelta));
                fov = Mathf.Lerp(from, Close(), Ease(Mathf.Clamp01(t / (stare * 0.55f))));
                _rig.SetShot(P(), 1f);
                yield return null;
            }
            Sfx.I?.WhooshOut();
            for (float t = 0; t < back; t += Flow.RealDelta)
            {
                float k = t / back;
                _rig.SetShot(P(), Ease(1f - k));
                if (MazeLight.I != null) MazeLight.I.Fill = 1.2f * (1f - k);
                glow.Power = Mathf.Min(glow.Power, 2.4f * (1f - k));
                if (k > 0.25f) _lv.Player.ShowBody(true);
                yield return null;
            }
            Destroy(lamp.gameObject);
            _lv.Hold = false; ScreenFx.I.Bars = 0f; _rig.ClearShot(); Busy = false;
            // A breath of slow motion to find the way out.
            for (float t = 0; t < 0.6f; t += Flow.RealDelta) { Flow.Slow = Mathf.Lerp(0.35f, 1f, t / 0.6f); yield return null; }
        }

        // ── tonnes of stone burst through the floor in front of the lens ────────
        /// <summary>Called shortly before a shift. Returns true when the shot was started.</summary>
        public bool Shift(IReadOnlyList<ShiftPlanner.Swap> plan)
        {
            if (!Enabled || Busy || plan.Count == 0) return false;
            foreach (var e in _lv.Enemies) if (e.Chasing) return false;
            // Never steal the moment when the runner may be racing the wall: that one belongs to the player.
            foreach (var s in plan) if ((MazeView.EdgeCenter(s.Close) - _lv.Player.transform.position).sqrMagnitude < 6f * 6f) return false;
            // The rising wall nearest to the runner that has room for a camera in front of it.
            float best = float.MaxValue; CamPose pose = default; bool ok = false; Edge wall = default;
            // …and only when the stone cuts the runner's own way out. Any other wall is scenery.
            var way = MazePath.Find(_lv.Maze, _lv.Player.Cell, _lv.ObjectiveCell);
            foreach (var s in plan)
            {
                if (!Director.Force && !OnWay(way, s.Close, 9)) continue;
                var c = MazeView.EdgeCenter(s.Close);
                float d = (c - _lv.Player.transform.position).sqrMagnitude;
                if (d < best && WallPose(s.Close, out var p)) { best = d; pose = p; ok = true; wall = s.Close; }
            }
            if (!ok || !Director.Allow(Scene.Shift)) return false;
            Play(ShiftShot(pose, wall), true);
            _lv.Say(Loc.Get("way_closed"));
            return true;
        }

        static bool OnWay(List<Vector2Int> way, Edge e, int cells)
        {
            if (way == null) return false;
            for (int i = 0; i + 1 < way.Count && i < cells; i++) if (ShiftPlanner.EdgeBetween(way[i], way[i + 1]).Equals(e)) return true;
            return false;
        }

        bool WallPose(Edge e, out CamPose pose)
        {
            var c = MazeView.EdgeCenter(e);
            var n = e.Vertical ? Vector3.right : Vector3.forward;
            var along = e.Vertical ? Vector3.forward : Vector3.right;
            // Prefer the side facing the runner and stand low, slightly off axis.
            float side = Vector3.Dot(_lv.Player.transform.position - c, n) >= 0f ? 1f : -1f;
            pose = default;
            for (int i = 0; i < 2; i++, side = -side)
            {
                var cell = MazeView.WorldToCell(c + n * (side * 1.5f));
                if (!_lv.Maze.InBounds(cell)) continue;
                float room = Clear(c + n * (side * 0.8f) + Vector3.up, n * side, 5.2f);
                if (room < 2.0f) continue;
                var pos = c + n * (side * (0.8f + Mathf.Min(room - 0.45f, 2.6f))) + along * 0.8f + Vector3.up * 0.5f;
                pose = CamPose.LookAt(pos, c + Vector3.up * 0.55f - along * 0.2f, 64f);
                return true;
            }
            return false;
        }

        /// <summary>The smallest step aside from which nothing stands between the lens and the target.</summary>
        static bool LeanOut(Vector3 eye, Vector3 at, out Vector3 lean)
        {
            lean = Vector3.zero;
            var to = at - eye; to.y = 0f; if (to.sqrMagnitude < 1f) return false;
            var side = Vector3.Cross(Vector3.up, to.normalized);
            for (int i = 0; i <= 8; i++)
            {
                float s = (i + 1) / 2 * 0.3f * (i % 2 == 0 ? 1f : -1f);
                if (i > 0 && Clear(eye, side * Mathf.Sign(s), Mathf.Abs(s) + 0.1f) < Mathf.Abs(s)) continue;
                var p = eye + side * s; var d = at - p; float far = d.magnitude - 1f;
                if (far > 0f && Physics.SphereCast(p, 0.32f, d.normalized, out _, far, ~0, QueryTriggerInteraction.Ignore)) continue;
                lean = side * s; return true;
            }
            return false;
        }

        static float Clear(Vector3 from, Vector3 dir, float max)
            => Physics.SphereCast(from, 0.25f, dir, out var hit, max, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : max;

        IEnumerator ShiftShot(CamPose pose, Edge wall)
        {
            _lv.Hold = true;
            ScreenFx.I.Bars = 1f;
            Sfx.I?.WhooshIn();
            var foot = MazeView.EdgeCenter(wall);
            var toCam = pose.Pos - foot; toCam.y = 0f; toCam = toCam.normalized;
            // Heat escaping from the crack: a low light that throws the relief of the stones upwards.
            var lamp = Prop("CrackLight", foot + toCam * 1.25f + Vector3.up * 0.35f);
            var glow = MazeLight.I.AddAccent(lamp, Vector3.zero, new Color(1f, 0.62f, 0.34f), 7.5f, 0f);
            MazeLight.I.Focus = foot;
            CamPose Look(float height, float push) { var p = pose.Pos + toCam * push; return CamPose.LookAt(p, foot + Vector3.up * height, 64f); }

            const float dive = 0.5f, back = 0.45f;
            for (float t = 0; t < dive; t += Flow.RealDelta)
            {
                float k = t / dive;
                Flow.Slow = Mathf.Lerp(1f, 0.42f, k);
                MazeLight.I.Fill = 1.6f * k; glow.Power = 1.1f * k;
                _rig.SetShot(Look(0.55f, 0f), Ease(k));
                yield return null;
            }
            for (float t = 0; t < 0.6f && _lv.View.Raised(wall) < 0.13f; t += Flow.RealDelta) { _rig.SetShot(Look(0.55f, 0f), 1f); yield return null; }

            // The stone tears through the floor at a sixth of the speed, lightning freezes every fragment…
            MazeLight.I.Lightning();
            Sfx.I?.Boom(0.8f);
            const float burst = 0.95f, slam = 0.40f, after = 0.5f;
            float look = 0.55f;
            for (float t = 0; t < burst + slam + after; t += Flow.RealDelta)
            {
                Flow.Slow = t < burst ? 0.15f : t < burst + slam ? Mathf.Lerp(0.15f, 1f, (t - burst) / 0.12f) : 0.4f;
                glow.Power = Mathf.Lerp(2.6f, 0.9f, t / (burst + slam));
                look = Mathf.Lerp(look, 0.45f + 1.15f * _lv.View.Raised(wall), 1f - Mathf.Exp(-7f * Flow.RealDelta));
                if (t < burst) _rig.Shake(0.2f);
                var p = Look(look, 0.25f * Ease(Mathf.Clamp01(t / (burst + slam + after)))); p.Rot *= Quaternion.Euler(0f, 0f, 2.5f * t);
                _rig.SetShot(p, 1f);
                yield return null;
            }
            Sfx.I?.WhooshOut();
            var last = Look(look, 0.25f);
            for (float t = 0; t < back; t += Flow.RealDelta)
            {
                float k = t / back;
                Flow.Slow = Mathf.Lerp(0.42f, 0.8f, k);
                MazeLight.I.Fill = 1.6f * (1f - k); glow.Power = 0.9f * (1f - k);
                _rig.SetShot(last, Ease(1f - k));
                yield return null;
            }
            Destroy(lamp.gameObject);
        }

        // ── you ran across the red line and the wall slammed shut behind you ────
        public void Slip(Vector3 wall)
        {
            Sfx.I?.Slip();
            if (!Enabled || Busy || _slipWait > 0f) return;
            _slipWait = 6f;
            if (Director.Allow(Scene.Slip)) Play(SlipShot(wall), true);
            else Play(Breath(0.35f, 0.5f), false);
        }

        IEnumerator SlipShot(Vector3 wall)
        {
            var pl = _lv.Player.transform;
            var dir = pl.position - wall; dir.y = 0f; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : pl.forward;
            dir = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z));
            ScreenFx.I.Bars = 1f; ScreenFx.I.Warp = 0.35f;
            float room = Clear(pl.position + Vector3.up, dir, 4.2f);
            var side = Vector3.Cross(Vector3.up, dir);
            const float inT = 0.28f, hold = 0.75f, back = 0.4f;
            for (float t = 0; t < inT + hold + back; t += Flow.RealDelta)
            {
                // Almost frozen while the camera flies in: the stone must shoot up on screen, not before.
                Flow.Slow = t < inT ? 0.10f : t < inT + hold ? 0.30f : Mathf.Lerp(0.30f, 1f, (t - inT - hold) / back);
                if (MazeLight.I != null) MazeLight.I.Fill = 0.8f * Mathf.Clamp01(t / inT) * Mathf.Clamp01((inT + hold + back - t) / back);
                // In front of the runner, low, looking back past them at the stone.
                if (room > 2.2f)
                {
                    var pose = CamPose.LookAt(pl.position + dir * Mathf.Min(room - 0.4f, 3.3f) + side * 0.85f + Vector3.up * 0.75f, pl.position - dir * 1.2f + Vector3.up * 1.45f, 62f);
                    float w = t < inT ? t / inT : t < inT + hold ? 1f : 1f - (t - inT - hold) / back;
                    _rig.SetShot(pose, Ease(Mathf.Clamp01(w)));
                }
                else _rig.Tighten = 1f;
                yield return null;
            }
        }

        // ── its legs almost touched you ─────────────────────────────────────────
        public void NearMiss()
        {
            if (!Enabled || Busy || _run != null || _nearWait > 0f) return;
            _nearWait = 9f;
            if (Director.Allow(Scene.NearMiss, interrupts: false)) Play(NearShot(), false);
            else { _rig.Shake(0.2f); Sfx.I?.Boom(0.35f); }
        }

        /// <summary>A held breath: time thickens for a moment, the camera leans in, control never leaves the player.</summary>
        IEnumerator Breath(float slow, float length)
        {
            for (float t = 0; t < length; t += Flow.RealDelta)
            {
                Flow.Slow = Mathf.Lerp(slow, 1f, Ease(Mathf.Clamp01((t / length - 0.35f) / 0.65f)));
                _rig.Tighten = 0.9f;
                yield return null;
            }
        }

        // ── a wall has just landed next to the runner ───────────────────────────
        /// <summary>Live reaction: the blow pushes the camera, blows on the torch and stops time for a blink.</summary>
        public void Blast(Vector3 at)
        {
            var away = _lv.Player.transform.position - at; away.y = 0f;
            float k = 1f - Mathf.Clamp01((away.magnitude - 1.5f) / 9.5f);
            if (k <= 0f || Busy) return;
            _lv.Player.Torch.Gust(k);
            if (!Enabled) return;
            _rig.Push(away.normalized * (1.1f * k) + Vector3.down * (0.5f * k));
            _rig.Kick(5f * k);
            ScreenFx.I.Warp = Mathf.Max(ScreenFx.I.Warp, 0.22f * k);
            if (k > 0.45f && _run == null) Play(Breath(Mathf.Lerp(0.75f, 0.35f, k), 0.3f), false);
        }

        IEnumerator NearShot()
        {
            Sfx.I?.Boom(0.6f); Sfx.I?.Chitter(0.6f);
            ScreenFx.I.Warp = 0.4f;
            _rig.Shake(0.22f);
            for (float t = 0; t < 0.95f; t += Flow.RealDelta)
            {
                Flow.Slow = t < 0.12f ? Mathf.Lerp(1f, 0.32f, t / 0.12f) : t < 0.6f ? 0.32f : Mathf.Lerp(0.32f, 1f, (t - 0.6f) / 0.35f);
                _rig.Tighten = 1f;
                yield return null;
            }
        }

        // ── the key turns somewhere far away ────────────────────────────────────
        public bool GateOpens(ExitGate gate)
        {
            if (!Enabled || Busy) return false;
            foreach (var e in _lv.Enemies) if (e.Chasing) return false;
            if (!Director.Allow(Scene.Gate)) return false;
            Play(GateShot(gate), true, () => { if (!gate.Open) gate.SetOpen(true); });
            return true;
        }

        IEnumerator GateShot(ExitGate gate)
        {
            _lv.Hold = true;
            ScreenFx.I.Bars = 1f;
            Sfx.I?.WhooshIn();
            var inward = -gate.Outward; var side = Vector3.Cross(Vector3.up, inward);
            float room = Clear(gate.Threshold + inward * 0.9f + Vector3.up, inward, 5f);
            var pose = CamPose.LookAt(gate.Threshold + inward * (0.9f + room - 0.5f) + side * 0.6f + Vector3.up * 0.8f, gate.Threshold + Vector3.up * 1.2f, 58f);
            MazeLight.I.Focus = gate.Threshold;
            for (float t = 0; t < 0.55f; t += Flow.RealDelta) { MazeLight.I.Fill = 3f * t; _rig.SetShot(pose, Ease(t / 0.55f)); yield return null; }
            gate.SetOpen(true);
            _rig.Shake(0.3f); ScreenFx.I.Warp = 0.25f;
            for (float t = 0; t < 1.25f; t += Flow.RealDelta)
            {
                var p = pose; p.Pos += inward * (-0.7f * Ease(t / 1.25f));
                _rig.SetShot(p, 1f);
                yield return null;
            }
            Sfx.I?.WhooshOut();
            for (float t = 0; t < 0.5f; t += Flow.RealDelta) { MazeLight.I.Fill = 1.6f * (1f - t / 0.5f); _rig.SetShot(pose, Ease(1f - t / 0.5f)); yield return null; }
        }

        // ── endings (always on: they are the end of the level, not an interruption) ─
        /// <summary>Caught: the last thing the runner sees. Returns the length in real seconds.</summary>
        public float Caught(Enemy e)
        {
            // The full nightmare is rare; most of the time death is a blink, and never the same one twice in a row.
            if (Director.Allow(Scene.Caught)) { Play(CaughtShot(e), true, null, true); return 2.35f; }
            _alt = !_alt;
            Play(_alt ? HunterEyesShot(e) : SnatchShot(e), true, null, true);
            return _alt ? 1.25f : 1.0f;
        }

        static bool _alt;

        /// <summary>Through her eyes: the runner turns around too late.</summary>
        IEnumerator HunterEyesShot(Enemy e)
        {
            _lv.Hold = true;
            var pl = _lv.Player.transform; var dir = AxisTo(e.transform.position);
            float room = Mathf.Clamp(Clear(pl.position + Vector3.up, dir, 4.4f), 1.5f, 3.8f);
            pl.rotation = Quaternion.LookRotation(dir, Vector3.up);
            e.Puppet(pl.position + dir * (room + 3f), -dir, 0f); // out of the picture: we are looking out of her head
            ScreenFx.I.Bars = 1f; ScreenFx.I.Fear = 1f; ScreenFx.I.Black = 0f; ScreenFx.I.Warp = 0.8f;
            MazeLight.I.Fill = 1.1f; MazeLight.I.Focus = pl.position;
            Sfx.I?.Boom(); Sfx.Vibrate();
            const float rush = 0.62f;
            for (float t = 0; t < rush; t += Flow.RealDelta)
            {
                float k = t / rush; k *= k;
                Flow.Slow = 0.25f;
                var p = pl.position + dir * Mathf.Lerp(room - 0.2f, 0.75f, k) + Vector3.up * (Mathf.Lerp(0.55f, 1.45f, k) + 0.07f * Mathf.Abs(Mathf.Sin(t * 34f)));
                var pose = CamPose.LookAt(p, pl.position + Vector3.up * Mathf.Lerp(1.05f, 1.5f, k), Mathf.Lerp(72f, 92f, k));
                pose.Rot *= Quaternion.Euler(0f, 0f, Mathf.Sin(t * 17f) * 5f);
                _rig.SetShot(pose, 1f);
                yield return null;
            }
            yield return Lights(0.62f);
        }

        /// <summary>No warning at all: a blow, the floor, the dark.</summary>
        IEnumerator SnatchShot(Enemy e)
        {
            _lv.Hold = true;
            var pl = _lv.Player.transform; var dir = AxisTo(e.transform.position);
            float room = Mathf.Clamp(Clear(pl.position + Vector3.up, dir, 4.4f), 1.5f, 2.6f);
            var g = pl.position; g.y = 0f; var eye = g + Vector3.up * 1.4f;
            _lv.Player.ShowBody(false);
            ScreenFx.I.Bars = 1f; ScreenFx.I.Fear = 1f; ScreenFx.I.Warp = 1f;
            Sfx.Vibrate();
            const float leap = 0.36f;
            for (float t = 0; t < leap; t += Flow.RealDelta)
            {
                float k = t / leap; Flow.Slow = 0.3f;
                e.Puppet(g + dir * Mathf.Lerp(room, 0.8f, k * k) + Vector3.up * (0.7f * k), -dir, Mathf.Lerp(1f, 0.6f, k));
                _rig.Shake(0.55f);
                _rig.SetShot(CamPose.LookAt(eye, e.HeadPos, Mathf.Lerp(58f, 80f, k)), 1f);
                yield return null;
            }
            yield return Lights(0.62f);
        }

        IEnumerator Lights(float length)
        {
            ScreenFx.I.FlashColor = new Color(0.55f, 0f, 0f); ScreenFx.I.Flash = 0.8f; ScreenFx.I.Claw(); ScreenFx.I.Warp = 1f;
            Sfx.I?.Bite(); Sfx.Vibrate();
            for (float t = 0; t < length; t += Flow.RealDelta) { ScreenFx.I.Black = Ease(Mathf.Clamp01((t - 0.05f) / 0.3f)); yield return null; }
            yield return Hang();
        }

        Vector3 AxisTo(Vector3 at)
        {
            var d = at - _lv.Player.transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.02f) d = -_lv.Player.transform.forward;
            return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
        }

        IEnumerator CaughtShot(Enemy e)
        {
            _lv.Hold = true;
            var pl = _lv.Player.transform;
            var dir = e.transform.position - pl.position; dir.y = 0f;
            dir = dir.sqrMagnitude > 0.02f ? dir.normalized : -pl.forward;
            dir = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z));
            float room = Mathf.Clamp(Clear(pl.position + Vector3.up, dir, 4.4f), 1.5f, 3.6f);
            var ground = pl.position; ground.y = 0f;
            Vector3 eye = ground + Vector3.up * 1.45f, start = e.transform.position;
            start.y = 0f;

            ScreenFx.I.Bars = 1f; ScreenFx.I.Fear = 1f; ScreenFx.I.Warp = 0.5f;
            Sfx.I?.Boom(); Sfx.I?.WhooshIn();
            Sfx.Vibrate();
            const float turn = 0.45f, loom = 0.62f, leap = 0.2f;
            // Whip around — it backs off to gather for the leap.
            for (float t = 0; t < turn; t += Flow.RealDelta)
            {
                float k = Ease(t / turn);
                Flow.Slow = Mathf.Lerp(0.6f, 0.18f, k);
                e.Puppet(Vector3.Lerp(start, ground + dir * room, k), -dir, k * 0.5f);
                _rig.SetShot(CamPose.LookAt(eye, Vector3.Lerp(ground, e.HeadPos, k), 64f), k);
                if (k > 0.55f) _lv.Player.ShowBody(false);
                yield return null;
            }
            _lv.Player.ShowBody(false);
            for (float t = 0; t < loom; t += Flow.RealDelta)
            {
                float k = t / loom;
                e.Puppet(ground + dir * Mathf.Lerp(room, room * 0.82f, k), -dir, Mathf.Lerp(0.5f, 1f, Ease(Mathf.Clamp01(k * 1.6f))));
                _rig.Shake(0.28f);
                _rig.SetShot(CamPose.LookAt(eye + Vector3.down * (0.25f * k), e.HeadPos, Mathf.Lerp(64f, 52f, k)), 1f);
                yield return null;
            }
            for (float t = 0; t < leap; t += Flow.RealDelta)
            {
                float k = t / leap; k *= k;
                e.Puppet(ground + dir * Mathf.Lerp(room * 0.82f, 0.75f, k) + Vector3.up * (0.75f * k), -dir, Mathf.Lerp(1f, 0.55f, k));
                _rig.Shake(0.7f);
                _rig.SetShot(CamPose.LookAt(eye + Vector3.down * 0.25f, e.HeadPos, Mathf.Lerp(52f, 78f, k)), 1f);
                yield return null;
            }
            ScreenFx.I.FlashColor = new Color(0.55f, 0f, 0f); ScreenFx.I.Flash = 0.85f; ScreenFx.I.Claw(); ScreenFx.I.Warp = 1f;
            Sfx.I?.Bite(); Sfx.Vibrate();
            for (float t = 0; t < 0.95f; t += Flow.RealDelta)
            {
                ScreenFx.I.Black = Ease(Mathf.Clamp01((t - 0.08f) / 0.4f)) * 0.96f;
                _rig.SetShot(CamPose.LookAt(eye + Vector3.down * Mathf.Lerp(0.25f, 1.1f, Ease(Mathf.Clamp01(t * 2f))), eye + dir * 1.5f + Vector3.up * t * 2f, 74f), 1f);
                yield return null;
            }
            yield return Hang();
        }

        /// <summary>Time is up: the torch dies and the dark opens its eyes.</summary>
        public float NightFalls()
        {
            bool full = Director.Allow(Scene.Night);
            Play(NightShot(full ? 1f : 0.5f), true, null, true);
            return full ? 4.0f : 2.2f;
        }

        IEnumerator NightShot(float length)
        {
            _lv.Hold = true;
            var pl = _lv.Player.transform;
            ScreenFx.I.Bars = 1f;
            Sfx.I?.Night();
            var f = pl.forward;
            float room = Clear(pl.position + Vector3.up, -f, 2.6f);
            var from = CamPose.LookAt(pl.position - f * Mathf.Max(0.8f, room - 0.3f) + Vector3.up * 2.5f, pl.position + f * 2f + Vector3.up * 0.9f, 58f);
            var eyes = new List<(Transform t, float at)>();
            var mat = new Material(AssetBank.I.Glow); mat.SetFloat("_Shape", 0); mat.SetFloat("_Softness", 1.4f); mat.SetColor("_Color", new Color(1f, 0.05f, 0.015f, 3.2f));
            var quad = MeshKit.UprightQuad(0.17f, 0.17f);
            var rng = new System.Random(_lv.Cfg.Seed);
            for (int i = 0; i < 18; i++)
            {
                float a = ((float)rng.NextDouble() - 0.5f) * 95f, d = 3.4f + (float)rng.NextDouble() * 5.5f;
                var pair = new GameObject("Eyes").transform; pair.SetParent(_lv.transform, false);
                pair.position = pl.position + Quaternion.Euler(0, a, 0) * f * d + Vector3.up * (0.3f + (float)rng.NextDouble() * 2.9f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var q = new GameObject("E"); q.transform.SetParent(pair, false); q.transform.localPosition = Vector3.right * (0.12f * s);
                    q.AddComponent<MeshFilter>().sharedMesh = quad; q.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
                pair.gameObject.SetActive(false);
                eyes.Add((pair, 1.35f + i * 0.075f + (float)rng.NextDouble() * 0.3f));
            }
            for (float t = 0; t < 3.35f; t += Flow.RealDelta / length)
            {
                Flow.Slow = Mathf.Lerp(0.8f, 0.3f, Mathf.Clamp01(t));
                float sputter = t < 0.9f ? 1f - 0.75f * Mathf.PerlinNoise(t * 14f, 3f) * Mathf.Clamp01(t * 2f) : Mathf.Clamp01(1.25f - t) * 0.6f;
                _lv.Player.Torch.Burn = sputter;
                if (MazeLight.I != null) MazeLight.I.Night = Mathf.Clamp01(t / 1.3f) * 0.94f;
                var pose = from; pose.Pos += f * (0.45f * Ease(t / 3.35f)) + Vector3.down * (0.55f * Ease(t / 3.35f));
                _rig.SetShot(pose, Ease(Mathf.Clamp01(t / 0.8f)));
                foreach (var (tr, at) in eyes)
                {
                    if (t < at) continue;
                    if (!tr.gameObject.activeSelf) tr.gameObject.SetActive(true);
                    float open = Mathf.Clamp01((t - at) * 6f) * (Mathf.PerlinNoise(at * 31f, t * 2.5f) < 0.2f ? 0.1f : 1f);
                    tr.localScale = new Vector3(1f, open, 1f);
                    tr.rotation = _rig.transform.rotation;
                    var gap = _rig.transform.position - tr.position;
                    if (t > 2.6f && gap.magnitude > 1.9f) tr.position += gap.normalized * (Flow.RealDelta / length * 4.5f);
                }
                yield return null;
            }
            Sfx.I?.Bite(); Sfx.Vibrate();
            for (float t = 0; t < 0.3f; t += Flow.RealDelta) { ScreenFx.I.Black = Mathf.Clamp01(t / 0.1f); yield return null; }
            foreach (var (tr, _) in eyes) tr.gameObject.SetActive(false);
            yield return Hang();
        }

        /// <summary>Out! Low behind the runner, into the light.</summary>
        public float Escaped(ExitGate gate)
        {
            int v = Director.Count(Scene.Win); Director.Allow(Scene.Win, interrupts: false);
            Play(EscapeShot(gate, v % 3, v % 2 == 0 ? 1f : -1f), true, null, true);
            return 1.75f;
        }

        IEnumerator EscapeShot(ExitGate gate, int variant, float flip)
        {
            var pl = _lv.Player.transform; var o = gate.Outward; var side = Vector3.Cross(Vector3.up, o) * flip;
            ScreenFx.I.Bars = 1f; ScreenFx.I.Fear = 0f;
            for (float t = 0; t < 1.75f; t += Flow.RealDelta)
            {
                Flow.Slow = Mathf.Lerp(1f, 0.38f, Mathf.Clamp01(t / 0.3f));
                // Low behind the runner / rising above the gate and leaving the maze below / racing along at the shoulder.
                var pose = variant == 0 ? CamPose.LookAt(gate.Threshold - o * 2.6f + side * 0.5f + Vector3.up * 0.75f, pl.position + o * 1.5f + Vector3.up * 1.5f, 60f)
                    : variant == 1 ? CamPose.LookAt(gate.Threshold - o * (2.2f + 1.6f * t) + side * 0.4f + Vector3.up * (3.4f + 1.5f * t), pl.position + o * 1.2f + Vector3.up * 0.8f, 58f)
                    : CamPose.LookAt(pl.position - o * 1.9f + side * 0.62f + Vector3.up * 1.75f, pl.position + o * 6f + Vector3.up * 1.4f, 66f);
                _rig.SetShot(pose, Ease(Mathf.Clamp01(t / 0.5f)));
                if (t > 1.0f) { ScreenFx.I.FlashColor = Color.Lerp(_lv.ExitColor, Color.white, 0.6f); ScreenFx.I.Flash = Mathf.Clamp01((t - 1.0f) / 0.6f) * 0.92f; }
                yield return null;
            }
        }

        // ── afterwards: the whole run from above, and how little was missing ────
        public void Aftermath(List<Vector2Int> route, Vector3 goal, bool key) { _aftermath = true; Play(AftermathShot(route, goal, key), true); }
        bool _aftermath;

        IEnumerator AftermathShot(List<Vector2Int> route, Vector3 goal, bool key)
        {
            _lv.Hold = true; Flow.Slow = 1f;
            _lv.Player.ShowBody(true); _lv.Player.Torch.Burn = 0.8f;
            ScreenFx.I.Bars = 0f; ScreenFx.I.Fear = 0f; ScreenFx.I.Black = 1f;
            var here = _lv.Player.transform.position; here.y = 0f;
            MazeLight.I.Night = 0.25f; MazeLight.I.Fill = 0.9f; MazeLight.I.Focus = here;

            // Frame everything that matters in the left part of the screen; the card sits on the right.
            Vector3 min = Vector3.Min(here, goal), max = Vector3.Max(here, goal);
            foreach (var p in _lv.Trail) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            if (route != null) foreach (var c in route) { var p = MazeView.CellCenter(c); min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            const float pitch = 64f, fov = 40f, share = 0.58f;
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), aspect = _rig.Cam.aspect;
            var half = (max - min) * 0.5f + new Vector3(4f, 0f, 4f);
            float dist = Mathf.Clamp(Mathf.Max(half.x / (tan * aspect * share), half.z * Mathf.Sin(pitch * Mathf.Deg2Rad) / (tan * 0.88f)), 20f, 95f);
            var rot = Quaternion.Euler(pitch, 0f, 0f);
            var centre = (min + max) * 0.5f + Vector3.right * (dist * tan * aspect * (1f - share));
            CamPose Pose(float back) => new(centre - rot * Vector3.forward * (dist * back), rot, fov);

            // One material per colour, thick enough to read from any height.
            float width = Mathf.Clamp(dist * 0.02f, 0.5f, 1.3f);
            var line = MakeTrail(new Color(1f, 0.55f, 0.16f, 1.5f), width);
            var mark = Dot(here, new Color(1f, 0.08f, 0.03f, 1.6f), width * 5f);
            var dots = new List<GameObject>();
            if (route != null) dots = DotLine(route, goal, key ? new Color(1f, 0.75f, 0.2f, 2.2f) : new Color(0.25f, 1f, 0.78f, 2.2f), width * 1.15f);

            var pts = _lv.Trail; float time = 0f;
            const float draw = 1.0f, ahead = 0.55f;
            while (true)
            {
                time += Flow.RealDelta;
                ScreenFx.I.Black = 1f - Ease(Mathf.Clamp01(time / 0.35f));
                _rig.SetShot(Pose(1.12f - 0.12f * Ease(Mathf.Clamp01(time / 2f))), 1f);
                int n = Mathf.RoundToInt(pts.Count * Mathf.Clamp01((time - 0.1f) / draw));
                if (n != line.positionCount) { line.positionCount = n; for (int i = 0; i < n; i++) line.SetPosition(i, pts[i] + Vector3.up * 1.2f); }
                int m = Mathf.RoundToInt(dots.Count * Mathf.Clamp01((time - 0.1f - draw) / ahead));
                for (int i = 0; i < dots.Count; i++)
                {
                    if (dots[i].activeSelf != i < m) dots[i].SetActive(i < m);
                    dots[i].transform.localScale = Vector3.one * (0.8f + 0.45f * Mathf.Max(0f, Mathf.Sin(time * 5f - i * 0.55f))); // a pulse that runs to the exit
                }
                mark.transform.localScale = Vector3.one * (0.85f + 0.2f * Mathf.Sin(time * 4f));
                yield return null;
            }
        }

        static Material Paint(Color c, int shape)
        {
            var m = new Material(AssetBank.I.Glow);
            m.SetFloat("_Shape", shape); m.SetFloat("_Softness", 1.2f); m.SetColor("_Color", c);
            return m;
        }

        LineRenderer MakeTrail(Color c, float width)
        {
            var go = new GameObject("RunLine"); go.transform.SetParent(_lv.transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.alignment = LineAlignment.TransformZ; l.positionCount = 0;
            l.widthMultiplier = width; l.numCornerVertices = 3; l.numCapVertices = 2;
            l.sharedMaterial = Paint(c, 1); l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        GameObject Dot(Vector3 at, Color c, float size, Material shared = null)
        {
            var go = new GameObject("Dot"); go.transform.SetParent(_lv.transform, false);
            go.transform.position = at + Vector3.up * 1.2f;
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.FlatQuad(size, size);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = shared != null ? shared : Paint(c, 0);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Glowing dots along a route, hidden at first, about two per cell.</summary>
        List<GameObject> DotLine(List<Vector2Int> route, Vector3 goal, Color c, float size)
        {
            var list = new List<GameObject>(); var mat = Paint(c, 0);
            goal.y = 0f;
            var from = _lv.Player.transform.position; from.y = 0f;
            for (int i = 1; i <= route.Count; i++)
            {
                var to = i < route.Count ? MazeView.CellCenter(route[i]) : goal;
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(from, to) / 1.9f));
                for (int k = 1; k <= n; k++) { var d = Dot(Vector3.Lerp(from, to, k / (float)n), c, size, mat); d.SetActive(false); list.Add(d); }
                from = to;
            }
            return list;
        }

        // ── the first shift of the game ─────────────────────────────────────────
        public bool Opening(ShiftPlanner.Swap swap)
        {
            if (!Enabled) return false;
            Play(OpeningShot(swap), true);
            return true;
        }

        IEnumerator OpeningShot(ShiftPlanner.Swap swap)
        {
            _lv.Hold = true;
            ScreenFx.I.Bars = 1f;
            Sfx.I?.WhooshIn();
            var foot = MazeView.EdgeCenter(swap.Close); var gap = MazeView.EdgeCenter(swap.Open);
            var me = _lv.Player.transform.position; me.y = 0f;
            var dir = foot - me; dir.y = 0f;
            dir = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z));
            var side = Vector3.Cross(Vector3.up, dir);
            CamPose pose;
            // Over the runner's shoulder when the wall is in sight, otherwise from the spot right in front of it.
            if (!Physics.Linecast(me + Vector3.up * 1.4f, foot - dir * 0.6f + Vector3.up * 1.4f, ~0, QueryTriggerInteraction.Ignore) || !WallPose(swap.Close, out pose))
                pose = CamPose.LookAt(me - dir * Mathf.Min(2.3f, Clear(me + Vector3.up * 1.7f, -dir, 2.6f) - 0.2f) - side * 0.75f + Vector3.up * 1.95f, foot + Vector3.up * 1.0f, 56f);

            var lamp = Prop("CrackLight", foot - dir * 1.2f + Vector3.up * 0.4f);
            var glow = MazeLight.I.AddAccent(lamp, Vector3.zero, new Color(1f, 0.62f, 0.34f), 8f, 0f);
            MazeLight.I.Focus = foot;

            const float dive = 0.45f, burst = 0.8f, slam = 0.45f;
            for (float t = 0; t < dive; t += Flow.RealDelta)
            {
                float k = t / dive;
                Flow.Slow = Mathf.Lerp(1f, 0.45f, k); MazeLight.I.Fill = 1.3f * k; glow.Power = 1.2f * k;
                _rig.SetShot(pose, Ease(k));
                yield return null;
            }
            for (float t = 0; t < 0.6f && _lv.View.Raised(swap.Close) < 0.13f; t += Flow.RealDelta) { _rig.SetShot(pose, 1f); yield return null; }
            MazeLight.I.Lightning(); Sfx.I?.Boom(); Sfx.Vibrate();
            for (float t = 0; t < burst + slam; t += Flow.RealDelta)
            {
                Flow.Slow = t < burst ? 0.18f : Mathf.Lerp(0.18f, 1f, (t - burst) / 0.12f);
                glow.Power = Mathf.Lerp(2.6f, 1f, t / (burst + slam));
                if (t < burst) _rig.Shake(0.22f);
                pose.Fov = Mathf.Lerp(pose.Fov, 38f, 1f - Mathf.Exp(-2.2f * Flow.RealDelta)); // the eye locks onto the stone
                _rig.SetShot(pose, 1f);
                yield return null;
            }

            // …and somewhere else the stone gives way.
            var from = foot - gap; from.y = 0f; from = from.sqrMagnitude > 0.1f ? from.normalized : -dir;
            var second = CamPose.LookAt(gap + from * 3.4f + Vector3.up * 6.2f, gap + Vector3.up * 0.4f, 52f);
            var route = MazePath.Find(_lv.Maze, _lv.Player.Cell, _lv.Maze.Exit);
            var dots = route != null ? DotLine(route, _lv.Gate.Threshold, new Color(0.25f, 1f, 0.78f, 1.5f), 0.45f) : new List<GameObject>();
            const float fly = 0.65f, look = 0.75f, back = 0.55f;
            MazeLight.I.Focus = gap; Sfx.I?.WhooshOut();
            for (float t = 0; t < fly + look; t += Flow.RealDelta)
            {
                float k = Ease(Mathf.Clamp01(t / fly));
                var p = CamPose.Lerp(pose, second, k); p.Pos.y += Mathf.Sin(k * Mathf.PI) * 3f;
                _rig.SetShot(p, 1f);
                for (int i = 0; i < dots.Count; i++) dots[i].SetActive(i < dots.Count * k);
                yield return null;
            }
            for (float t = 0; t < back; t += Flow.RealDelta)
            {
                float k = t / back;
                MazeLight.I.Fill = 1.3f * (1f - k); glow.Power = 1f - k;
                _rig.SetShot(second, Ease(1f - k));
                yield return null;
            }
            Destroy(lamp.gameObject);
            foreach (var d in dots) Destroy(d, 3.5f);
            _lv.Say(Loc.Get("way_closed"));
        }

        /// <summary>Holds the final frame until the result card replaces the level.</summary>
        IEnumerator Hang() { Flow.Slow = 1f; while (true) yield return null; }
    }
}
