using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MazeRunner
{
    /// <summary>
    /// A turning block: iron disc with a clock face, its walls and four pillars, moved as one piece. It turns in two
    /// blows, one per beat, and takes everyone standing on it along.
    /// </summary>
    public sealed class WheelRig : MonoBehaviour
    {
        const float Beat = 0.5f, Swing = 0.34f;                 // one blow: a swing, then the lock holds
        const float Radius = MazeView.Cell * 1.5f - MazeView.Thick * 0.5f - 0.06f;
        const float DiscY = 0.05f;
        public const float TurnTime = Beat + Swing;

        public Wheel Wheel { get; private set; }
        public bool Turning { get; private set; }
        /// <summary>0..1 through the current turn.</summary>
        public float Progress { get; private set; } = 1f;

        MazeData _m; Vector3 _centre;
        readonly Dictionary<Edge, bool> _was = new();
        readonly List<Collider> _doors = new();
        Material _dial, _hand; Transform _handT;
        float _t, _warn, _warnTotal, _yaw, _grit; int _blow;
        PlayerController _runner; Vector3 _runnerAt; float _runnerYaw; Vector3 _aside; bool _pushed;
        readonly List<(Transform t, Vector3 at)> _load = new();
        readonly List<Enemy> _beasts = new();

        float Sign => Wheel.Clockwise ? 1f : -1f;

        public static WheelRig Spawn(Transform parent, MazeData m, Wheel w, ThemeAssets theme)
        {
            var go = new GameObject($"Wheel {w.Center}");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<WheelRig>();
            r.Wheel = w; r._m = m; r._centre = MazeView.CellCenter(w.Center);
            go.transform.localPosition = r._centre;
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;

            var kit = new MeshKit { Block = true };
            foreach (var e in w.Inner)
            {
                if (!m.HasWall(e)) continue;
                var (min, max) = MazeView.WallBounds(e); var c = MazeView.EdgeCenter(e) - r._centre;
                kit.Pivot = new Vector2(c.x, c.z);
                kit.Box(min - r._centre, max - r._centre, 0.09f);
                r.Solid(go, (min + max) * 0.5f - r._centre, max - min);
            }
            for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
            {
                var p = new Vector3(i, 0, j) * (MazeView.Cell * 0.5f); float h = MazeView.PillarT * 0.5f;
                kit.Pivot = new Vector2(p.x, p.z);
                kit.Box(p - new Vector3(h, 0, h), p + new Vector3(h, MazeView.PillarH, h), 0.12f);
                r.Solid(go, p + Vector3.up * MazeView.PillarH * 0.5f, new Vector3(MazeView.PillarT, MazeView.PillarH, MazeView.PillarT));
            }
            MeshKit.Spawn("Walls", go.transform, kit.Build("WheelWalls"), theme.WallSide, theme.WallTop);

            var disc = new MeshKit { TopUV = 0.22f, SideUV = 0.5f };
            disc.Disc(Radius, DiscY, 48, 6);
            disc.Gear(Radius - 0.05f, Radius + 0.34f, DiscY + 0.05f, 36);
            MeshKit.Spawn("Disc", go.transform, disc.Build("Disc"), theme.Disc != null ? theme.Disc : theme.Floor, theme.Disc != null ? theme.Disc : theme.Floor);

            r.BuildDial(go.transform, theme.Accent);
            r.BuildDoors();
            return r;
        }

        void Solid(GameObject host, Vector3 centre, Vector3 size) { var b = host.AddComponent<BoxCollider>(); b.center = centre; b.size = size; }

        /// <summary>Twelve glowing marks and one hand: the hand shows which way the block is about to go.</summary>
        void BuildDial(Transform parent, Color c)
        {
            _dial = new Material(AssetBank.I.Glow); _dial.SetFloat("_Shape", 1); _dial.SetFloat("_Softness", 1.1f); _dial.SetColor("_Color", new Color(c.r, c.g, c.b, 0.5f));
            _hand = new Material(_dial);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Mark(float angle, float r0, float r1, float w)
            {
                var q = Quaternion.Euler(0, angle, 0); Vector3 f = q * Vector3.forward, s = q * Vector3.right * w, up = Vector3.up * (DiscY + 0.035f); int i = v.Count;
                v.Add(f * r0 - s + up); v.Add(f * r0 + s + up); v.Add(f * r1 + s + up); v.Add(f * r1 - s + up);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            GameObject Make(string name, Material mat)
            {
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
                var g = new GameObject(name); g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
                v.Clear(); uv.Clear(); t.Clear();
                return g;
            }
            for (int i = 0; i < 12; i++) Mark(i * 30f, i % 3 == 0 ? 4.35f : 4.75f, 5.35f, i % 3 == 0 ? 0.28f : 0.16f);
            Make("Dial", _dial);
            for (int i = 0; i < 5; i++) Mark(-i * 9f * Sign, 3.9f - i * 0.05f, 5.5f, 0.42f - i * 0.06f); // a comet: head first, tail behind
            _handT = Make("Hand", _hand).transform;
            _handT.gameObject.SetActive(false);
        }

        /// <summary>While the block turns nobody walks in or out: thin invisible doors in every open doorway.</summary>
        void BuildDoors()
        {
            var host = new GameObject("Doors"); host.transform.SetParent(transform.parent, false);
            _m.ForEachEdge(e =>
            {
                if (!Wheel.Rim(e) || _m.HasWall(e)) return;
                var b = host.AddComponent<BoxCollider>(); var (min, max) = MazeView.WallBounds(e);
                b.center = (min + max) * 0.5f; b.size = e.Vertical ? new Vector3(0.2f, max.y, max.z - min.z) : new Vector3(max.x - min.x, max.y, 0.2f);
                b.enabled = false; _doors.Add(b);
            });
        }

        public void Warn(float seconds)
        {
            _warn = _warnTotal = seconds;
            _handT.gameObject.SetActive(true);
        }

        /// <summary>The model turns at once; the stones, the runner and the spiders catch up over two beats.</summary>
        public void Turn(PlayerController runner, IReadOnlyList<Enemy> beasts, IEnumerable<Pickup> things)
        {
            if (Turning) Finish();
            _was.Clear();
            foreach (var e in Wheel.Inner) _was[e] = _m.HasWall(e);
            _load.Clear(); _beasts.Clear(); _runner = null; _pushed = false;

            if (runner != null)
            {
                var p = runner.transform.position; var local = p - _centre; local.y = 0f;
                if (Wheel.Contains(runner.Cell))
                {
                    _runner = runner; _runnerAt = local; _aside = Room(local); _runnerYaw = runner.transform.eulerAngles.y;
                    runner.Riding = true;
                }
                else
                {
                    // Standing right on the threshold: one step back.
                    float edge = MazeView.Cell * 1.5f + 0.5f, m = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z));
                    if (m < edge)
                    {
                        _runner = runner; _pushed = true; _runnerAt = local; _runnerYaw = runner.transform.eulerAngles.y;
                        _aside = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? new Vector3(Mathf.Sign(local.x) * edge, 0, local.z) : new Vector3(local.x, 0, Mathf.Sign(local.z) * edge);
                    }
                }
            }
            if (beasts != null) foreach (var b in beasts) if (b.Board(Wheel)) { _beasts.Add(b); _load.Add((b.transform, b.transform.position - _centre)); }
            if (things != null) foreach (var th in things) if (th != null && Wheel.Contains(MazeView.WorldToCell(th.transform.position))) _load.Add((th.transform, th.transform.position - _centre));

            _m.Turn(Wheel);
            foreach (var d in _doors) d.enabled = true;
            _yaw = transform.localEulerAngles.y; _t = 0f; _blow = 0; Progress = 0f; _warn = 0f; Turning = true;
            _handT.gameObject.SetActive(false);
        }

        /// <summary>Nearest spot in the same cell where the turning walls and the standing ones both miss you.</summary>
        static Vector3 Room(Vector3 p)
        {
            const float c = MazeView.Cell;
            float cx = Mathf.Round(p.x / c), cz = Mathf.Round(p.z / c);
            float Axis(float v, float cell, bool corner) => cell == 0f ? Mathf.Clamp(v, -1.2f, 1.2f) : Mathf.Sign(cell) * Mathf.Clamp(Mathf.Abs(v), 2.8f, corner ? 3.5f : 4.8f);
            bool k = cx != 0f && cz != 0f;
            return new Vector3(Axis(p.x, cx, k), 0f, Axis(p.z, cz, k));
        }

        /// <summary>How far a wall of this block stands, for light and shadow: the old picture melts into the new one.</summary>
        public float Raised(Edge e)
        {
            float now = _m.HasWall(e) ? 1f : 0f;
            return Turning && _was.TryGetValue(e, out bool was) ? Mathf.Lerp(was ? 1f : 0f, now, Progress) : now;
        }

        static float Ease(float k) { k = Mathf.Clamp01(k); return k < 0.86f ? 1.06f * Mathf.Pow(k / 0.86f, 2.2f) : Mathf.Lerp(1.06f, 1f, (k - 0.86f) / 0.14f); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_warn > 0f)
            {
                _warn -= dt;
                float k = 1f - Mathf.Clamp01(_warn / _warnTotal);
                _handT.localRotation = Quaternion.Euler(0f, Sign * 360f * (k * 0.6f + k * k * 1.4f), 0f);
                float a = 1.2f + 1.6f * k + 1.2f * Metronome.Beat;
                var c = _dial.GetColor("_Color"); c.a = a * 0.7f; _dial.SetColor("_Color", c); c.a = a * 1.3f; _hand.SetColor("_Color", c);
            }
            else if (!Turning)
            {
                var c = _dial.GetColor("_Color"); c.a = Mathf.MoveTowards(c.a, 0.45f + 0.35f * Metronome.Beat, dt * 3f); _dial.SetColor("_Color", c);
            }
            if (!Turning) return;

            _t += dt;
            int blow = _t < Beat ? 0 : 1;
            float turn = (blow + Ease((_t - blow * Beat) / Swing)) * 0.5f;
            Progress = Mathf.Clamp01(_t / TurnTime);
            if (blow != _blow || (_blow == 0 && _t >= Swing && _grit >= 0f)) { if (blow != _blow) { _blow = blow; _grit = 0f; } else { _grit = -1f; Lock(0.55f); } }
            Pose(turn);
            Grind(dt);
            MazeLight.I?.WallsMoved();
            if (_t >= TurnTime) Finish();
        }

        void Pose(float turn)
        {
            var q = Quaternion.Euler(0f, 90f * Sign * turn, 0f);
            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f) * q;
            for (int i = 0; i < _load.Count; i++) if (_load[i].t != null) _load[i].t.position = _centre + q * _load[i].at;
            foreach (var b in _beasts) if (b != null) b.Ride(q);
            if (_runner == null) return;
            var at = Vector3.Lerp(_runnerAt, _aside, Mathf.SmoothStep(0f, 1f, _t / 0.16f));
            if (_pushed) { if (_t < 0.2f) Place(at); return; }
            Place(q * at);
            _runner.transform.rotation = Quaternion.Euler(0f, _runnerYaw + 90f * Sign * turn, 0f);
        }

        void Place(Vector3 local) { local.y = _runner.transform.position.y; _runner.Teleport(_centre + new Vector3(local.x, 0f, local.z) + Vector3.up * local.y); }

        /// <summary>The bolt falls into its socket.</summary>
        void Lock(float power)
        {
            Sfx.I?.Clank(_centre, power);
            MazeLight.I?.Shock(_centre, 0.16f * power);
            var lv = App.I.World != null ? App.I.World.Level : null;
            if (lv != null && lv.Player != null) App.I.Rig.Shake(Mathf.Lerp(0.42f, 0.08f, Mathf.InverseLerp(5f, 26f, Vector3.Distance(lv.Player.transform.position, _centre))) * power);
        }

        /// <summary>Iron on stone where the walls pass the doorposts.</summary>
        void Grind(float dt)
        {
            if (_grit < 0f && _t < Beat) return;
            _grit += dt; if (_grit < 0.05f) return; _grit = 0f;
            float a = Random.Range(0, 4) * 90f + Random.Range(-22f, 22f);
            Fx.I?.Sparkle(_centre + Quaternion.Euler(0, a, 0) * Vector3.forward * (Radius + 0.1f) + Vector3.up * Random.Range(0.2f, 1.6f), new Color(1f, 0.62f, 0.22f));
        }

        void Finish()
        {
            _t = TurnTime; Pose(1f);
            transform.localRotation = Quaternion.Euler(0f, Mathf.Round((_yaw + 90f * Sign) / 90f) * 90f, 0f);
            Turning = false; Progress = 1f;
            foreach (var d in _doors) d.enabled = false;
            foreach (var b in _beasts) if (b != null) b.Alight();
#if UNITY_EDITOR
            Inspect();
#endif
            if (_runner != null) _runner.Riding = false;
            _runner = null; _load.Clear(); _beasts.Clear();
            Lock(1f);
            MazeLight.I?.WallsMoved();
        }

#if UNITY_EDITOR
        public static int Turns, Faults;
        /// <summary>Editor check after every turn: nobody inside a wall, spiders on their cells, walls where the model says.</summary>
        void Inspect()
        {
            Turns++;
            Physics.SyncTransforms();
            void Fault(string s) { Faults++; Debug.Log($"[MR] WHEEL FAULT {Wheel.Center}: {s}"); }
            foreach (var e in Wheel.Inner)
            {
                bool solid = false;
                foreach (var c in Physics.OverlapSphere(transform.parent.TransformPoint(MazeView.EdgeCenter(e)) + Vector3.up * 1.5f, 0.15f)) solid |= c.transform == transform;
                if (solid != _m.HasWall(e)) Fault($"wall {e} model {_m.HasWall(e)} stone {solid}");
            }
            if (_runner != null && !_pushed)
            {
                var p = _runner.transform.position;
                if (!Wheel.Contains(_runner.Cell)) Fault("runner thrown out");
                foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.4f, 0.33f)) if (c is BoxCollider) Fault($"runner inside {c.name} at {p - _centre}");
            }
            foreach (var b in _beasts)
            {
                if (b == null) continue;
                Vector3 a = MazeView.CellCenter(b.Cell), n = MazeView.CellCenter(b.Next), p = b.transform.position; p.y = 0f;
                if (Vector3.Distance(a, p) + Vector3.Distance(p, n) > Vector3.Distance(a, n) + 0.6f && Vector3.Distance(p, a) > 2.2f) Fault($"spider off its cells {b.Cell}>{b.Next} at {p}");
                if (b.Cell != b.Next && !_m.CanMove(b.Cell, System.Array.Find(DirExt.All, d => b.Cell + d.Delta() == b.Next))) Fault("spider heading into a wall");
            }
        }
#endif

        void OnDestroy() { if (_runner != null) _runner.Riding = false; Destroy(_dial); Destroy(_hand); }
    }
}
