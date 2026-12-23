#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MazeRunner.Dev
{
    /// <summary>
    /// Editor-only automation for verifying the game without a human: renders screenshots of any screen
    /// and lets a bot play levels. Driven by a command file written by EditorTools.Shots.
    /// Commands (one per line): menu | levels CH | play CH LV | daily | escape | botescape N | skins | escbest N | skin N | wait SEC | shot NAME | bot [TIMEOUT]
    ///                          | botall CH FROM TO | size W H | quit
    /// </summary>
    public sealed class ShotDirector : MonoBehaviour
    {
        public const string CommandFile = "Temp/mr_shots.txt";
        public static string OutDir = "Temp/mr_shots";

        RenderTexture _rt;
        float _deadline; System.Action _click;

        void Awake()
        {
            _deadline = Time.realtimeSinceStartup + 900f;
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type == LogType.Exception) Debug.Log("[MR] EXCEPTION " + msg + " | " + stack);
            };
        }

        void Update()
        {
            if (_click != null) { var c = _click; _click = null; c(); }
            if (Time.realtimeSinceStartup > _deadline) { Debug.LogWarning("[MR] director watchdog timeout"); Quit(); }
        }
        int _w = 2340, _h = 1080;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(CommandFile)) return;
            new GameObject("ShotDirector").AddComponent<ShotDirector>();
        }

        IEnumerator Start()
        {
            var lines = File.ReadAllLines(CommandFile);
            File.Delete(CommandFile);
            if (lines.Length > 0 && lines[0].StartsWith("out ")) { OutDir = lines[0].Substring(4).Trim(); }
            Directory.CreateDirectory(OutDir);
            yield return null;
            yield return null;
            Attach();

            foreach (var raw in lines)
            {
                var a = raw.Trim().Split(' ');
                if (a.Length == 0 || a[0].Length == 0 || a[0] == "out") continue;
                Debug.Log("[MR] shot cmd: " + raw);
                switch (a[0])
                {
                    case "size": _w = int.Parse(a[1]); _h = int.Parse(a[2]); Attach(); break;
                    case "menu": App.I.ShowMenu(); yield return Frames(3); break;
                    case "levels": App.I.ShowLevels(int.Parse(a[1])); yield return Frames(3); break;
                    case "play": App.I.Play(LevelConfig.For(int.Parse(a[1]), int.Parse(a[2]))); yield return Frames(2); Attach(); break;
                    case "daily": App.I.Play(LevelConfig.Daily(System.DateTime.Now)); yield return Frames(2); break;
                    case "wait": yield return new WaitForSecondsRealtime(float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)); break;
                    case "shot": Shot(a[1]); break;
                    case "bot": yield return Bot(a.Length > 1 ? float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 240f); break;
                    case "botall": yield return BotAll(int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3])); break;
                    case "unlock": Save.FullUnlocked = true; break;
                    case "pause": App.I.ShowPause(); yield return Frames(2); break;
                    case "unlockui": App.I.ShowUnlock(); yield return Frames(2); break;
                    case "settings": App.I.ShowSettings(); yield return Frames(2); break;
                    case "timescale": Flow.Dev = F(a[1]); break;
                    case "escape": App.I.StartEscape(); yield return Frames(2); Attach(); break;
                    case "botescape": yield return BotEscape(int.Parse(a[1])); break;
                    case "skins": App.I.ShowSkins(); yield return Frames(3); break;
                    case "escbest": Save.D.EscapeBest = int.Parse(a[1]); break;
                    case "skin": Save.D.Skin = int.Parse(a[1]); break;
                    case "force": Director.Force = true; break;
                    case "nocine": Save.D.Cinema = false; break;
                    case "cine": Save.D.Cinema = true; break;
                    case "hunt": Hunt(a.Length > 1 ? int.Parse(a[1]) : 3); break;
                    case "shiftin": App.I.World.Level.DevShiftIn(F(a[1])); break;
                    case "timeleft": App.I.World.Level.DevTimeLeft(F(a[1])); break;
                    case "tokey": App.I.World.Level.Player.Teleport(App.I.World.Level.Key.transform.position); break;
                    case "togate": App.I.World.Level.Player.Teleport(App.I.World.Level.Gate.Threshold - App.I.World.Level.Gate.Outward * 3.2f); App.I.World.Level.Player.Drive = new Vector2(App.I.World.Level.Gate.Outward.x, App.I.World.Level.Gate.Outward.z); break;
                    case "slip": yield return Slip(); break;
                    case "fresh": Save.D.SeenIntro = false; Save.D.Cinema = true; break;
                    case "lock": Save.FullUnlocked = false; break;
                    case "shoulder": Save.D.Shoulder = a[1] == "1"; break;
                    case "towheel": { var lv = App.I.World.Level; var w = lv.Maze.Wheels[int.Parse(a[1])]; lv.Player.Teleport(MazeView.CellCenter(w.Center + new Vector2Int(int.Parse(a[2]), int.Parse(a[3])))); break; }
                    case "wheels": Debug.Log($"[MR] wheel turns {WheelRig.Turns} faults {WheelRig.Faults}"); break;
                    case "shifts": { var lv = App.I.World.Level; int n = int.Parse(a[1]); var rng = new System.Random(3); for (int i = 0; i < n && lv != null; i++) { var w = lv.Maze.Wheels[rng.Next(lv.Maze.Wheels.Count)]; lv.Player.Teleport(MazeView.CellCenter(w.Center) + new Vector3((float)rng.NextDouble() * 13f - 6.5f, 0, (float)rng.NextDouble() * 13f - 6.5f)); lv.DevTimeLeft(99f); foreach (var en in lv.Enemies) en.Freeze(1.05f); lv.DevShiftIn(0.05f); yield return new WaitForSeconds(1.15f); } break; }
                    case "cam": Debug.Log($"[MR] cam shot weight {App.I.Rig.ShotWeight:F2} pos {App.I.Rig.transform.position} runner {(App.I.World.Level != null ? App.I.World.Level.Player.transform.position : Vector3.zero)}"); break;
                    case "retry": _click = App.I.Retry; yield return Frames(2); Attach(); break; // the way a button does it: from Update, before the coroutines
                    case "tidy": { int[] far = { 16, 7, 4, 5 }; for (int i = 0; i < Save.D.Stars.Length; i++) Save.D.Stars[i] = i % LevelConfig.LevelsPerChapter < far[i / LevelConfig.LevelsPerChapter] ? (i * 7 % 5 < 3 ? 3 : 2) : 0; break; } // a plausible player for the store pictures
                    case "wary": Wary = a[1] == "1"; break;
                    case "trace": Metronome.Trace = a.Length < 2 || a[1] == "1"; break;
                    case "real": { float until = Time.realtimeSinceStartup + F(a[1]); while (Time.realtimeSinceStartup < until) { PlayerController.BotInput = Steer(App.I.World.Level); yield return null; } PlayerController.BotInput = null; break; }
                    case "next": App.I.PlayNext(); break;
                    case "forget": Save.D.SceneCount = null; Save.D.SceneAt = null; Save.D.PlayTime = Save.D.LastScene = 0f; Save.D.Once.Clear(); Director.Force = false; break;
                    case "skipshot": App.I.World.Level.GetComponent<Cinema>().Skip(); break;
                    case "scenes": Debug.Log($"[MR] scenes play={Save.D.PlayTime:F0}s counts={string.Join(",", Save.D.SceneCount ?? new int[0])}"); break;
                    case "sprint": Sprint(int.Parse(a[1])); break;
                    case "lightning": MazeLight.I.Lightning(); break;
                    case "film": yield return Film(a[1], int.Parse(a[2]), int.Parse(a[3])); break;
                    case "botfilm": _botRun = StartCoroutine(Bot(400f)); break;
                    case "game": Time.captureDeltaTime = 1f / 30f; yield return GameTime(F(a[1])); Time.captureDeltaTime = 0f; break;
                    case "perf": yield return Perf(); break;
                    case "quit": Quit(); yield break;
                }
            }
            Quit();
        }

        Coroutine _botRun;
        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Advances the game by a fixed number of seconds at 30 fps, independent of how fast this machine renders.</summary>
        static IEnumerator GameTime(float seconds) { for (int i = 0; i < seconds * 30f; i++) yield return null; }

        /// <summary>count pictures, one every step frames of a steady 30 fps.</summary>
        IEnumerator Film(string name, int count, int step)
        {
            Time.captureDeltaTime = 1f / 30f;
            for (int i = 0; i < count; i++)
            {
                for (int s = 0; s < step; s++) yield return null;
                Shot($"{name}_{i:00}");
            }
            Time.captureDeltaTime = 0f;
        }

        /// <summary>Puts the runner in plain sight of the first spider, n cells down a straight corridor.</summary>
        static void Hunt(int n)
        {
            var lv = App.I.World.Level; var m = lv.Maze;
            for (int want = n; want >= 1; want--)
            foreach (var e in lv.Enemies)
                foreach (var d in DirExt.All)
                {
                    var c = e.Cell; int k = 0;
                    while (k < want && m.CanMove(c, d)) { c += d.Delta(); k++; }
                    if (k < want) continue;
                    lv.Player.Teleport(MazeView.CellCenter(c));
                    Debug.Log($"[MR] hunt: {k} cells {d}");
                    return;
                }
        }

        /// <summary>Puts the runner n cells from the open gate.</summary>
        static void Sprint(int n)
        {
            var lv = App.I.World.Level; var m = lv.Maze;
            if (!lv.Gate.Open) lv.Gate.SetOpen(true, instant: true);
            var dist = MazePath.Distances(m, m.Exit);
            for (int x = 0; x < m.W; x++) for (int y = 0; y < m.H; y++)
                if (dist[x, y] == n) { lv.Player.Teleport(MazeView.CellCenter(new Vector2Int(x, y))); return; }
        }

        IEnumerator Slip()
        {
            Time.captureDeltaTime = 1f / 30f;
            var lv = App.I.World.Level;
            lv.DevShiftIn(2.05f);
            while (lv.DevPending == null) yield return null;
            foreach (var s in lv.DevPending)
            {
                var c = MazeView.EdgeCenter(s.Close);
                var dir = s.Close.Vertical ? Vector3.right : Vector3.forward;
                while (lv.ShiftIn > 0.62f) yield return null;
                lv.Player.Teleport(c - dir * 1.2f);
                lv.Player.Drive = new Vector2(dir.x, dir.z);
                break;
            }
            for (int i = 0; i < 16; i++) yield return null;
            Time.captureDeltaTime = 0f;
        }

        static IEnumerator Perf()
        {
            float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
            yield return new WaitForSecondsRealtime(4f);
            Debug.Log($"[MR] perf {(Time.realtimeSinceStartup - t0) / (Time.frameCount - f0) * 1000f:F1} ms/frame tris {UnityEditor.UnityStats.triangles} setpass {UnityEditor.UnityStats.setPassCalls}");
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        void Attach()
        {
            if (_rt == null || _rt.width != _w || _rt.height != _h)
            {
                if (_rt != null) _rt.Release();
                _rt = new RenderTexture(_w, _h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            }
            var cam = App.I.Rig.Cam;
            cam.targetTexture = _rt;
            var canvas = App.I.Canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            // Same canvas scale at any lens: text meshes vanish when a long lens shrinks the plane to nothing.
            canvas.planeDistance = Mathf.Max(0.35f, cam.nearClipPlane * 1.2f) * Mathf.Max(1f, 0.577f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        }

        void Shot(string name)
        {
            Attach();
            var cam = App.I.Rig.Cam;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            var path = Path.Combine(OutDir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[MR] shot saved " + Path.GetFullPath(path));
        }

        // в”Ђв”Ђ bot в”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђв”Ђ
        LevelResult _last;

        IEnumerator Bot(float timeout)
        {
            var lv = App.I.World.Level;
            _last = null;
            lv.Finished += r => _last = r;
            float t = 0;
            while (_last == null && t < timeout)
            {
                PlayerController.BotInput = Steer(lv);
                t += Time.deltaTime;
                yield return null;
            }
            PlayerController.BotInput = null;
            if (_last == null) Debug.LogWarning($"[MR] bot TIMEOUT ch{lv.Cfg.Chapter} lv{lv.Cfg.Level} state={lv.State}");
            else Debug.Log($"[MR] bot ch{lv.Cfg.Chapter} lv{lv.Cfg.Level + 1}: {(_last.Won ? "WON" : "LOST " + _last.Reason)} in {_last.Time:F1}s (limit {lv.Cfg.TimeLimit}, par {lv.Cfg.ParTime}) stars={_last.Stars} size={lv.Cfg.W}x{lv.Cfg.H}");
        }

        IEnumerator BotAll(int ch, int from, int to)
        {
            int won = 0, total = 0;
            for (int i = from; i <= to; i++)
            {
                App.I.Play(LevelConfig.For(ch, i));
                yield return Frames(2);
                Attach();
                yield return Bot(400f);
                total++; if (_last != null && _last.Won) won++;
                App.I.CloseOverlay();
            }
            Debug.Log($"[MR] botall ch{ch} {from}..{to}: won {won}/{total}");
        }

        IEnumerator BotEscape(int mazes)
        {
            for (int i = 0; i < mazes; i++)
            {
                var lv = App.I.World.Level;
                Attach();
                yield return Bot(400f);
                if (_last == null || !_last.Won) break;
                while (App.I.World == null || App.I.World.Level == lv) yield return null;
                yield return Frames(2);
            }
            Debug.Log($"[MR] botescape done: best={Save.D.EscapeBest}");
        }

        public static bool Wary = true;
        static Vector2Int _stepFrom, _step; static float _stepAt = -9f;

        /// <summary>Plays like a person: goes round spiders, backs off when one is close. No dash, no crystal on purpose.</summary>
        static Vector2Int Careful(LevelController lv, Vector2Int cell, Vector2Int goal)
        {
            if (cell == _stepFrom && Mathf.Abs(Time.time - _stepAt) < 0.12f) return _step;
            var m = lv.Maze; _stepFrom = cell; _stepAt = Time.time;
            var near = new int[m.W, m.H];
            for (int x = 0; x < m.W; x++) for (int y = 0; y < m.H; y++) near[x, y] = 99;
            foreach (var e in lv.Enemies)
            {
                if (e.Frozen) continue;
                var d = MazePath.Distances(m, e.Cell);
                for (int x = 0; x < m.W; x++) for (int y = 0; y < m.H; y++) if (d[x, y] >= 0) near[x, y] = Mathf.Min(near[x, y], d[x, y]);
            }
            float Cost(Vector2Int c) { int n = near[c.x, c.y]; return 1f + (n <= 1 ? 80f : n == 2 ? 40f : n == 3 ? 16f : n == 4 ? 6f : n == 5 ? 2f : 0f); }
            var best = new float[m.W, m.H];
            for (int x = 0; x < m.W; x++) for (int y = 0; y < m.H; y++) best[x, y] = 1e9f;
            var q = new Queue<Vector2Int>(); best[goal.x, goal.y] = 0f; q.Enqueue(goal);
            while (q.Count > 0)
            {
                var c = q.Dequeue(); float b = best[c.x, c.y] + Cost(c);
                foreach (var d in DirExt.All) if (m.CanMove(c, d)) { var n = c + d.Delta(); if (b < best[n.x, n.y] - 0.01f) { best[n.x, n.y] = b; q.Enqueue(n); } }
            }
            _step = cell; float s = 1e9f; int here = near[cell.x, cell.y];
            foreach (var d in DirExt.All)
            {
                if (!m.CanMove(cell, d)) continue;
                var n = cell + d.Delta(); int k = near[n.x, n.y];
                float v = Cost(n) + best[n.x, n.y] + (here <= 3 && k < here ? 500f : 0f);
                if (v < s) { s = v; _step = n; }
            }
            if (here > 3 && near[_step.x, _step.y] <= 2) _step = cell; // let it pass
            return _step;
        }

        static Vector2 Steer(LevelController lv)
        {
            if (lv == null || lv.Player == null || lv.Player.Riding) return Vector2.zero;
            if (lv.State != LevelController.Phase.Playing) return Vector2.zero;
            var m = lv.Maze;
            var p = lv.Player.transform.position;
            var cell = lv.Player.Cell;
            Vector2Int goal = m.Exit;
            if (!lv.Gate.Open && lv.Key != null) goal = MazeView.WorldToCell(lv.Key.transform.position);

            Vector3 target;
            if (cell == goal)
                target = goal == m.Exit ? lv.Gate.Threshold + lv.Gate.Outward * 2f : MazeView.CellCenter(goal);
            else
            {
                Vector2Int step;
                if (Wary && lv.Enemies.Count > 0) step = Careful(lv, cell, goal);
                else { var path = MazePath.Find(m, cell, goal); if (path == null || path.Count < 2) return Vector2.zero; step = path[1]; }
                var next = MazeView.CellCenter(step);
                var here = MazeView.CellCenter(cell);
                // Stay near the corridor centre line while turning.
                var axis = next - here;
                var off = p - here;
                bool lateralOk = Mathf.Abs(axis.x) > 0.1f ? Mathf.Abs(off.z) < 0.6f : Mathf.Abs(off.x) < 0.6f;
                target = lateralOk ? next : here;
            }
            var d = target - p; d.y = 0;
            return d.sqrMagnitude < 0.01f ? Vector2.zero : new Vector2(d.x, d.z).normalized;
        }

        static void Quit()
        {
            Debug.Log("[MR] ShotDirector finished");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mrserver") >= 0) UnityEditor.EditorApplication.isPlaying = false;
            else UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
