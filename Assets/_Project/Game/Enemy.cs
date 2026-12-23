using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// Spider. The logic moves cell-to-cell on the maze graph (no physics): sees along straight open corridors,
    /// chases what it sees, searches the last seen spot, otherwise patrols.
    /// The body is towed by that logical point like a trailer: it always walks where its head points,
    /// swings through corners in an arc and never slides sideways.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        enum State { Patrol, Chase, Search }

        /// <summary>Widest leg-to-leg size. The clear corridor is 3.05 m between pillars.</summary>
        const float BodySpan = 2.0f, BossSpan = 2.5f;
        const float Tow = 0.42f;          // distance from the head point back to the body centre
        const float TurnSpeed = 460f;

        public Vector2Int Cell { get; private set; }
        public Vector2Int Next { get; private set; }
        public bool Chasing => _state == State.Chase;
        /// <summary>Chasing, or still searching the place where it last saw the runner.</summary>
        public bool Hunting => _state == State.Chase || (_state == State.Search && !_heard);
        /// <summary>The Keeper of Hours: knows where the runner stood at the last strike of the clock.</summary>
        public bool Boss { get; private set; }
        bool _heard;
        public bool Frozen => _frozen > 0f;
        public Vector3 HeadPos => _body.position + _facing * 0.55f + Vector3.up * (0.62f + _rear * 0.55f);
        public Vector3 Facing => _facing;

        MazeData _m;
        PlayerController _player;
        LevelConfig _cfg;
        System.Random _rng;
        State _state;
        List<Vector2Int> _path;
        int _pathIdx;
        Vector2Int _goal, _lastSeen;
        float _lost, _frozen, _sightTimer, _lunge, _lungeWait;

        // body
        Transform _body, _tilt;
        Animation _anim;
        Material _skin, _halo, _eyes, _shadow;
        const int Shells = 5;
        readonly Material[] _hair = new Material[Shells];
        readonly List<(Renderer r, Material[] bare, Material[] furry)> _coats = new(); bool _furry;
        Vector3 _facing = Vector3.forward;
        float _rear, _rearTarget, _rearUntil, _bob, _speed;
        bool _puppet;
        MazeLight.Accent _glow;
        AudioSource _legs;
        readonly List<Transform> _eyeQuads = new();

        static readonly Color HaloIdle = new(1f, 0.16f, 0.04f, 0.16f), HaloChase = new(1f, 0.08f, 0.02f, 0.75f), HaloFrozen = new(0.3f, 0.75f, 1f, 0.9f), HaloHeard = new(1f, 0.55f, 0.10f, 0.6f);

        public event System.Action<Enemy> StartedChase;
        public event System.Action<Enemy> LostPlayer;

        public static Enemy Spawn(Transform parent, Vector2Int cell, MazeData m, PlayerController player, LevelConfig cfg, ThemeAssets theme, int seed, bool boss = false)
        {
            var bank = AssetBank.I;
            var go = new GameObject("Spider");
            go.transform.SetParent(parent, false);
            go.transform.position = MazeView.CellCenter(cell);
            var e = go.AddComponent<Enemy>();
            e._m = m; e._player = player; e._cfg = cfg; e._rng = new System.Random(seed); e.Boss = boss;
            e.Cell = e.Next = cell;

            e._body = new GameObject("Body").transform;
            e._body.SetParent(go.transform, false);
            e._tilt = new GameObject("Tilt").transform;
            e._tilt.SetParent(e._body, false);
            if (bank.Spider != null) e.BuildModel(bank, theme);
            e.BuildEyes(bank);

            // Floor halo — signals its mood from above.
            var halo = new GameObject("Halo");
            halo.transform.SetParent(e._body, false);
            halo.transform.localPosition = Vector3.up * 0.05f;
            halo.AddComponent<MeshFilter>().sharedMesh = MeshKit.FlatQuad(boss ? 3.9f : 3.0f, boss ? 3.9f : 3.0f);
            var hr = halo.AddComponent<MeshRenderer>();
            e._halo = new Material(bank.Glow);
            e._halo.SetFloat("_Shape", 0);
            e._halo.SetColor("_Color", HaloIdle);
            hr.sharedMaterial = e._halo;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (MazeLight.I != null)
            {
                e._glow = MazeLight.I.AddAccent(e._body, new Vector3(0, 0.7f, 0.9f), new Color(1f, 0.1f, 0.03f), 5f, 0.5f);
                MazeLight.I.AddLow(e._body, 0.5f, 0.85f);
                MazeLight.I.AddBody(e._body, boss ? 0.95f : 0.72f);
            }
            e._legs = go.AddComponent<AudioSource>();
            e._legs.clip = bank.Sound("skitter"); e._legs.loop = true; e._legs.playOnAwake = false; e._legs.volume = 0f;
            if (e._legs.clip != null) e._legs.Play();

            m.WallChanged += e.OnWallChanged;
            return e;
        }

        void BuildModel(AssetBank bank, ThemeAssets theme)
        {
            var model = Instantiate(bank.Spider, _tilt);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var a in model.GetComponentsInChildren<Animator>()) DestroyImmediate(a);
            // The asset ships with built-in-pipeline materials (pink in URP) — replace with the bank's material.
            _skin = new Material(bank.EnemyMat);
            _skin.SetColor("_BaseColor", theme.EnemyTint);
            _skin.SetColor("_Rim", theme.EnemyRim);
            if (theme.EnemyTex != null) _skin.SetTexture("_BaseMap", theme.EnemyTex);
            if (Boss) { _skin.SetColor("_BaseColor", new Color(1.5f, 1.02f, 0.42f)); _skin.SetColor("_Rim", new Color(1.5f, 0.92f, 0.26f)); } // black iron edged with gold
            for (int i = 0; i < Shells && bank.Hair != null; i++)
            {
                var h = _hair[i] = new Material(bank.Hair); var c = _skin.GetColor("_BaseColor");
                h.SetFloat("_Shell", (i + 1f) / (Shells + 1f)); h.SetTexture("_BaseMap", _skin.GetTexture("_BaseMap")); h.SetColor("_BaseColor", c); h.SetColor("_Rim", _skin.GetColor("_Rim"));
                h.SetColor("_HairColor", new Color(c.r * 0.30f, c.g * 0.25f, c.b * 0.21f));
            }
            if (bank.WallShadow != null) _shadow = new Material(bank.WallShadow);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // A second material on the last submesh draws the body once more — as its own shadow on the wall.
                bool casts = _shadow != null && r is SkinnedMeshRenderer { sharedMesh: { vertexCount: > 1000 } };
                int slots = r.sharedMaterials.Length;
                var mats = new Material[slots + (casts ? 1 : 0)];
                for (int i = 0; i < mats.Length; i++) mats[i] = i < slots ? _skin : _shadow;
                r.sharedMaterials = mats;
                if (casts && _hair[0] != null)
                {
                    var furry = new List<Material>(mats); furry.AddRange(_hair);
                    _coats.Add((r, mats, furry.ToArray()));
                }
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            }
            _anim = model.GetOrAdd<Animation>();
            _anim.playAutomatically = false;
            _anim.cullingType = AnimationCullingType.AlwaysAnimate;
            if (bank.SpiderIdle != null) _anim.AddClip(bank.SpiderIdle, "Idle");
            if (bank.SpiderAttack != null) _anim.AddClip(bank.SpiderAttack, "Attack");
            if (bank.SpiderWalk != null)
            {
                _anim.AddClip(bank.SpiderWalk, "Walk");
                _anim.wrapMode = WrapMode.Loop;
                _anim.Play("Walk");
                _anim.Sample();
            }
            Fit(model.transform);
        }

        /// <summary>
        /// Measures the posed skeleton: which way the head points (the FBX faces sideways) and how wide the legs reach,
        /// then turns the model to +Z and scales it to the corridor.
        /// </summary>
        void Fit(Transform model)
        {
            Transform head = null, tail = null;
            foreach (var t in model.GetComponentsInChildren<Transform>()) { if (t.name == "Bone.002") head = t; else if (t.name == "Ass") tail = t; }
            if (head != null && tail != null)
            {
                var f = _tilt.InverseTransformVector(TipOf(head) - TipOf(tail)); f.y = 0f;
                if (f.sqrMagnitude > 1e-6f) model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, Vector3.up)) * model.localRotation;
            }
            Vector3 min = Vector3.one * 1e9f, max = -min;
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                s.BakeMesh(baked, true);
                var mtx = _tilt.worldToLocalMatrix * s.transform.localToWorldMatrix;
                foreach (var v in baked.vertices) { var p = mtx.MultiplyPoint3x4(v); min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                Destroy(baked);
            }
            var size = max - min;
            if (size.x <= 0f || size.x > 1e8f) { model.localScale = Vector3.one * 0.5f; return; }
            float k = (Boss ? BossSpan : BodySpan) / Mathf.Max(size.x, size.z);
            model.localScale *= k;
            var centre = (min + max) * 0.5f;
            model.localPosition = new Vector3(-centre.x * k, -min.y * k, -centre.z * k);
            if (Application.isEditor) Debug.Log($"[MR] spider raw size {size} scale {k:F3} head {head != null} tail {tail != null}");
        }

        static Vector3 TipOf(Transform bone) => bone.childCount > 0 ? bone.GetChild(bone.childCount - 1).position : bone.position;

        /// <summary>Glow on the model's own eyes, so it follows the head bone. Visible long before the torch reaches the body.</summary>
        void BuildEyes(AssetBank bank)
        {
            _eyes = new Material(bank.Glow);
            _eyes.SetFloat("_Shape", 0); _eyes.SetFloat("_Softness", 1.3f);
            _eyes.SetColor("_Color", new Color(1f, 0.12f, 0.03f, 4f));
            var quad = MeshKit.UprightQuad(1f, 1f);
            foreach (var src in GetComponentsInChildren<Renderer>())
            {
                if (!src.name.Contains(".Eye")) continue;
                var t = new GameObject("EyeGlow").transform;
                t.position = src.bounds.center + _tilt.forward * 0.03f;
                t.localScale = Vector3.one * 0.075f;
                t.SetParent(src is SkinnedMeshRenderer s && s.rootBone != null ? s.rootBone : src.transform, true);
                var q = new GameObject("Q"); q.transform.SetParent(t, false); q.transform.localPosition = Vector3.down * 0.5f;
                q.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = _eyes; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _eyeQuads.Add(t);
            }
        }

        void OnDestroy()
        {
            if (_m != null) _m.WallChanged -= OnWallChanged;
            foreach (var h in _hair) if (h != null) Destroy(h);
        }

        public void Freeze(float seconds) => _frozen = seconds;

        /// <summary>The clock has struck: she goes to where the runner stands right now, at a walk. Walls and turning floors can still stop her.</summary>
        public void Hear(Vector2Int at)
        {
            if (_state == State.Chase || (_state == State.Search && !_heard)) return; // eyes before ears
            _state = State.Search; _heard = true; _lastSeen = at; _path = null;
            if (_frozen <= 0f) Rear(0.45f, 0.6f);
        }

        /// <summary>Threat pose: front legs up, for <paramref name="seconds"/> of wall-clock time.</summary>
        public void Rear(float seconds, float amount = 1f) { _rearTarget = amount; _rearUntil = Time.unscaledTime + seconds; }

        /// <summary>Hands the body over to <see cref="Cinema"/> for the kill shot.</summary>
        public void Puppet(Vector3 pos, Vector3 facing, float rear)
        {
            _puppet = true;
            _facing = facing; _rear = rear;
            _body.position = pos;
            Pose(Flow.RealDelta);
            if (_anim != null && _anim.GetClip("Attack") != null && !_anim.IsPlaying("Attack")) _anim.CrossFade("Attack", 0.1f);
        }

        float _stagedAt = -9f;
        bool Staged => Time.unscaledTime - _stagedAt < 0.1f;

        /// <summary>Film entrance: crawls out to the middle of <paramref name="cell"/>, then turns to face the lens. True when done.</summary>
        public bool Stage(Vector2Int cell, Vector3 face, float dt, float pace = 1f)
        {
            _stagedAt = Time.unscaledTime;
            var to = MazeView.CellCenter(cell) - transform.position; to.y = 0f;
            if (to.magnitude > 0.03f)
            {
                _speed = 3.4f * pace;
                transform.position += to.normalized * Mathf.Min(to.magnitude, _speed * dt);
                Tow_(dt);
                if (to.magnitude > 0.9f) return false;
            }
            else { Cell = Next = cell; _path = null; }
            face.y = 0f;
            _facing = Vector3.RotateTowards(_facing, face.normalized, 260f * Mathf.Deg2Rad * dt, 0f).normalized;
            _bodyPos = transform.position - _facing * Tow;
            _body.position = _bodyPos;
            bool done = Cell == cell && Next == cell && Vector3.Angle(_facing, face) < 4f;
            if (done) _speed = 0f;
            return done;
        }

        // ── riding a turning block ──────────────────────────────────────────────
        Wheel _ride; Vector3 _rideFacing;

        /// <summary>The block starts to turn. True if this spider goes with it.</summary>
        public bool Board(Wheel w)
        {
            bool here = w.Contains(Cell), there = w.Contains(Next);
            if (!here && !there) return false;
            if (here != there)
            {
                // Halfway through a doorway: whichever side is nearer.
                bool back = (MazeView.CellCenter(Cell) - transform.position).sqrMagnitude < (MazeView.CellCenter(Next) - transform.position).sqrMagnitude;
                if (back) Next = Cell; else Cell = Next;
                here = w.Contains(Cell);
            }
            _path = null;
            if (!here) return false;
            Cell = w.Turned(Cell); Next = w.Turned(Next);
            if (_state == State.Search && w.Contains(_lastSeen)) _lastSeen = w.Turned(_lastSeen);
            _ride = w; _rideFacing = _facing;
            return true;
        }

        public void Ride(Quaternion q) { _facing = q * _rideFacing; _bodyPos = transform.position - _facing * Tow; if (_body != null) _body.position = _bodyPos; }
        public void Alight() { _ride = null; _path = null; }

        void OnWallChanged(Edge e, bool on)
        {
            _path = null;
            if (_ride == null && on && Cell != Next && e.Touches(Cell) && e.Touches(Next)) Next = Cell; // turn back
        }

        void Update()
        {
            if (_player == null || _puppet) return;
            bool hold = Level != null && Level.Hold;
            if (_ride != null) { _speed = 0f; Pose(Time.deltaTime); Sound(); return; }
            if (_frozen > 0f) { if (!hold) _frozen -= Time.deltaTime; _speed = 0f; }
            else if (!hold) Think();
            Tow_(Time.deltaTime);
            Pose(Time.deltaTime);
            Sound();
        }

        public LevelController Level;

        void Think()
        {
            _sightTimer -= Time.deltaTime;
            if (_sightTimer <= 0f) { _sightTimer = 0.12f; Look(); }

            _speed = _state == State.Chase ? _cfg.EnemyChaseSpeed : _cfg.EnemySpeed;
            // Lunge: a short sprint when you are right in front of it.
            _lungeWait -= Time.deltaTime; _lunge -= Time.deltaTime;
            if (_state == State.Chase && _lungeWait <= 0f && (_player.transform.position - transform.position).sqrMagnitude < 5f * 5f) { _lunge = 0.55f; _lungeWait = 3.6f; }
            if (_lunge > 0f) _speed *= 1.3f;

            if (Cell != Next && Level != null && Level.View.Locked(Cell, Next)) { _speed = 0f; return; } // the block ahead is turning
            var target = MazeView.CellCenter(Next);
            var pos = transform.position;
            var to = target - pos; to.y = 0;
            if (to.magnitude < 0.05f)
            {
                transform.position = target;
                Cell = Next;
                Next = Decide();
                if (Next == Cell) _speed = 0f;
            }
            else transform.position = pos + to.normalized * Mathf.Min(to.magnitude, _speed * Time.deltaTime);
        }

        // ── body ────────────────────────────────────────────────────────────────
        Vector3 _bodyPos; bool _bodyInit;

        void Tow_(float dt)
        {
            var head = transform.position;
            if (!_bodyInit)
            {
                _bodyInit = true;
                foreach (var d in DirExt.All) if (_m.CanMove(Cell, d)) { var v = d.Delta(); _facing = new Vector3(v.x, 0, v.y); }
                _bodyPos = head - _facing * Tow;
            }
            var want = head - _bodyPos; want.y = 0f;
            if (want.sqrMagnitude > 1e-4f)
                _facing = Vector3.RotateTowards(_facing, want.normalized, TurnSpeed * Mathf.Deg2Rad * dt, 0f).normalized;
            _bodyPos = head - _facing * Tow;
            _body.position = _bodyPos;
        }

        void Pose(float dt)
        {
            if (!_puppet)
            {
                float t = Time.unscaledTime < _rearUntil ? _rearTarget : 0f;
                _rear = Mathf.Lerp(_rear, t, 1f - Mathf.Exp(-(t > _rear ? 14f : 6f) * Flow.RealDelta));
            }
            _bob += dt * (4f + _speed * 3.5f);
            _body.rotation = Quaternion.LookRotation(_facing, Vector3.up);
            _tilt.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_bob)) * 0.03f * Mathf.Min(1f, _speed) + _rear * 0.10f, -_rear * 0.12f);
            _tilt.localRotation = Quaternion.Euler(-24f * _rear, 0f, Mathf.Sin(_bob * 0.5f) * 1.6f);

            bool ice = _frozen > 0f, chase = _state == State.Chase;
            if (_anim != null && !_puppet)
            {
                float k = ice ? 0f : _rear > 0.4f ? 2.2f : _speed < 0.1f ? 0.5f : _speed * 0.62f;
                if (Staged) k /= Mathf.Max(0.1f, Flow.Slow); // its legs keep real time while the world crawls
                foreach (AnimationState s in _anim) s.speed = k;
            }
            float b = 1f - Mathf.Exp(-6f * dt);
            if (_skin != null) _skin.SetFloat("_Freeze", Mathf.Lerp(_skin.GetFloat("_Freeze"), ice ? 1f : 0f, b));
            foreach (var h in _hair) if (h != null) h.SetFloat("_Freeze", _skin.GetFloat("_Freeze"));
            // Bristles are worth drawing only when the lens is near enough to count them.
            bool furry = QualityGuard.Detail > 0.5f && (App.I.Rig.Cam.transform.position - _body.position).sqrMagnitude < 81f;
            if (furry != _furry) { _furry = furry; foreach (var c in _coats) c.r.sharedMaterials = furry ? c.furry : c.bare; }
            _halo.SetColor("_Color", Color.Lerp(_halo.GetColor("_Color"), ice ? HaloFrozen : chase ? HaloChase : _heard && _state == State.Search ? HaloHeard : HaloIdle, b));
            float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 9f);
            float eye = ice ? 0.4f : _puppet || chase ? 6.5f * pulse : 3.2f;
            _eyes.SetColor("_Color", ice ? new Color(0.3f, 0.7f, 1f, eye) : new Color(1f, 0.07f, 0.02f, eye * 0.6f));
            if (_glow != null) { _glow.Power = ice ? 0.6f : chase || _puppet ? 1.6f + _rear : 0.55f; _glow.Color = ice ? new Color(0.25f, 0.6f, 1f) : new Color(1f, 0.1f, 0.03f); }

            CastShadow(dt, ice);

            var cam = App.I.Rig.Cam.transform;
            foreach (var q in _eyeQuads) q.rotation = Quaternion.LookRotation(cam.forward, cam.up);
        }

        // ── shadow on the wall ──────────────────────────────────────────────────
        float _shadowK; Vector3 _shadowFrom; bool _shadowInit;
        float _filmShadow = -9f; Vector3 _filmWall, _filmNormal, _filmLight;
        static readonly int LightAt = Shader.PropertyToID("_LightAt"), WallAt = Shader.PropertyToID("_WallAt"), WallN = Shader.PropertyToID("_WallN"), Side = Shader.PropertyToID("_Side"), Strength = Shader.PropertyToID("_Strength");

        /// <summary>Film: throws the shadow onto a chosen wall this frame. Call every frame.</summary>
        public void FilmShadow(Vector3 wall, Vector3 normal, Vector3 light) { _filmShadow = Time.unscaledTime; _filmWall = wall; _filmNormal = normal; _filmLight = light; }

        /// <summary>
        /// From above, the wall north of the spider is the one the player sees: the shadow walks along it, larger than
        /// the beast itself. In a chase the runner's torch throws it, otherwise the spider's own glow.
        /// </summary>
        void CastShadow(float dt, bool ice)
        {
            if (_shadow == null) return;
            Vector3 wall, normal, light; float k;
            if (Time.unscaledTime - _filmShadow < 0.1f) { wall = _filmWall; normal = _filmNormal; light = _filmLight; k = 0.92f; }
            else
            {
                var p = _body.position; int row = MazeView.WorldToCell(p).y;
                wall = new Vector3(p.x, 0f, (row + 1) * MazeView.Cell - MazeView.Thick * 0.5f);
                normal = Vector3.back;
                light = p + new Vector3(0f, 0.45f, -1.45f);
                var torch = MazeLight.I != null && MazeLight.I.HasTorch ? MazeLight.I.TorchPos : light;
                if (_state == State.Chase && torch.z < p.z - 1.5f && (torch - p).sqrMagnitude < 64f) light = new Vector3(torch.x, 0.55f, torch.z);
                k = ice ? 0.4f : 0.85f;
            }
            float b = _shadowInit ? 1f - Mathf.Exp(-9f * Mathf.Max(dt, Flow.RealDelta)) : 1f; _shadowInit = true;
            _shadowFrom = Vector3.Lerp(_shadowFrom, light, b);
            _shadowK = Mathf.Lerp(_shadowK, k, b);
            _shadow.SetVector(LightAt, _shadowFrom); _shadow.SetVector(WallAt, wall); _shadow.SetVector(WallN, normal);
            _shadow.SetVector(Side, normal.x > 0.5f ? new Vector4(1, 0, 0, 0) : normal.x < -0.5f ? new Vector4(0, 1, 0, 0) : normal.z > 0.5f ? new Vector4(0, 0, 1, 0) : new Vector4(0, 0, 0, 1));
            _shadow.SetFloat(Strength, _shadowK);
        }

        void Sound()
        {
            if (_legs == null) return;
            var d = transform.position - _player.transform.position; d.y = 0f;
            float near = Mathf.Clamp01(1f - d.magnitude / 13f);
            bool silent = _frozen > 0f || _speed < 0.1f || Flow.Paused;
            _legs.volume = Mathf.MoveTowards(_legs.volume, silent ? 0f : near * near * (_state == State.Chase ? 0.95f : 0.6f), Flow.RealDelta * 3f);
            _legs.panStereo = Mathf.Clamp(d.x / 9f, -0.9f, 0.9f);
            _legs.pitch = Mathf.Clamp(_speed / 3f, 0.7f, 1.5f) * Mathf.Lerp(0.55f, 1f, Flow.Slow);
        }

        // ── brain ───────────────────────────────────────────────────────────────
        void Look()
        {
            var pc = _player.Cell;
            if (CanSee(pc))
            {
                bool fresh = _state != State.Chase;
                _state = State.Chase; _heard = false;
                _lastSeen = pc;
                _lost = 0f;
                _path = null;
                if (fresh) StartedChase?.Invoke(this);
            }
            else if (_state == State.Chase)
            {
                _lost += 0.12f;
                if (_lost > 0.6f) { _state = State.Search; _path = null; }
            }
        }

        bool CanSee(Vector2Int pc)
        {
            if (pc == Cell || pc == Next) return true;
            foreach (var d in DirExt.All)
            {
                var c = Cell;
                for (int i = 0; i < _cfg.EnemySight; i++)
                {
                    if (!_m.CanMove(c, d)) break;
                    c += d.Delta();
                    if (c == pc) return true;
                }
            }
            return false;
        }

        Vector2Int Decide()
        {
            switch (_state)
            {
                case State.Chase:
                    return StepToward(_player.Cell, replan: true);
                case State.Search:
                    if (Cell == _lastSeen) { bool saw = !_heard; _state = State.Patrol; _heard = false; _path = null; if (saw) LostPlayer?.Invoke(this); break; }
                    return StepToward(_lastSeen, replan: false);
            }

            if (_path == null || _pathIdx >= _path.Count || Cell == _goal)
            {
                _goal = RandomGoal();
                _path = MazePath.Find(_m, Cell, _goal);
                _pathIdx = 1;
            }
            if (_path == null || _pathIdx >= _path.Count) return Cell;
            var n = _path[_pathIdx];
            if (!Adjacent(Cell, n)) { _path = null; return Cell; }
            _pathIdx++;
            return n;
        }

        Vector2Int StepToward(Vector2Int goal, bool replan)
        {
            if (replan || _path == null || _pathIdx >= _path.Count || _path[^1] != goal)
            {
                _path = MazePath.Find(_m, Cell, goal);
                _pathIdx = 1;
            }
            if (_path == null || _pathIdx >= _path.Count) return Cell;
            var n = _path[_pathIdx];
            if (!Adjacent(Cell, n)) { _path = null; return Cell; }
            _pathIdx++;
            return n;
        }

        bool Adjacent(Vector2Int a, Vector2Int b)
        {
            foreach (var d in DirExt.All) if (a + d.Delta() == b && _m.CanMove(a, d)) return true;
            return false;
        }

        Vector2Int RandomGoal()
        {
            for (int i = 0; i < 20; i++)
            {
                var c = new Vector2Int(_rng.Next(_m.W), _rng.Next(_m.H));
                int manhattan = Mathf.Abs(c.x - Cell.x) + Mathf.Abs(c.y - Cell.y);
                if (manhattan >= 4 && c != _m.Exit) return c;
            }
            return new Vector2Int(_rng.Next(_m.W), _rng.Next(_m.H));
        }
    }
}
