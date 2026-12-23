using UnityEngine;
using UnityEngine.InputSystem;

namespace MazeRunner
{
    /// <summary>Top-down character movement. Input: floating joystick on touch, WASD/arrows in the editor.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public const float RunSpeed = 5.6f;
        public const float DashCooldown = 7f;
        const float DashTime = 0.42f, DashSpeed = 10.5f;

        public bool InputEnabled;
        /// <summary>Editor automation (bot playthroughs) overrides player input when set.</summary>
        public static Vector2? BotInput;
        /// <summary>Per-instance override: the menu runner is driven by code, not by the joystick.</summary>
        public Vector2? Drive;
        /// <summary>The camera is telling a story elsewhere: stand still, keep the momentum.</summary>
        public bool Hold;
        /// <summary>Standing on a turning block: it does the walking.</summary>
        public bool Riding;
        public Vector3 Velocity { get; private set; }
        public TorchRig Torch { get; private set; }
        /// <summary>0..1, 1 = the dash is ready.</summary>
        public float DashReady => Mathf.Clamp01(1f - _dashWait / DashCooldown);
        public bool Dashing => _dash > 0f;
        public Vector2Int Cell => MazeView.WorldToCell(transform.position);

        CharacterController _cc;
        Animator _anim;
        float _vy;
        float _animSpeed;
        float _dash, _dashWait;
        Vector3 _dashDir;
        Renderer[] _body;
        bool _bodyShown = true;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MotionId = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int FreeFallId = Animator.StringToHash("FreeFall");

        /// <summary>Instantiates the bank's character, strips the Starter Assets scripts and attaches this controller.</summary>
        public static PlayerController Spawn(Transform parent, Vector3 position, ThemeAssets theme, float lightRange)
        {
            // Instantiate under an inactive holder so the Starter Assets scripts never run Awake.
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            var go = Instantiate(AssetBank.I.Player, holder.transform);
            go.name = "Player";
            // PlayerInput is [RequireComponent]-ed by the Starter Assets controller, so it must go last.
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb is not PlayerInput) DestroyImmediate(mb);
            foreach (var mb in go.GetComponentsInChildren<PlayerInput>(true)) DestroyImmediate(mb);
            foreach (var cam in go.GetComponentsInChildren<Camera>(true)) DestroyImmediate(cam.gameObject);

            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            Destroy(holder);

            var pc = go.AddComponent<PlayerController>();
            var cc = go.GetComponent<CharacterController>();
            cc.radius = 0.35f;
            cc.height = 1.8f;
            cc.center = new Vector3(0, 0.93f, 0);
            cc.stepOffset = 0.25f;
            cc.skinWidth = 0.04f;

            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                // The model's textures are packed inside the FBX and never reached the material Unity made for it.
                if (AssetBank.I.PlayerMat != null && r is SkinnedMeshRenderer) r.sharedMaterial = AssetBank.I.PlayerMat;
            }

            var skin = Skins.Current;
            var light = skin.LightOr(theme.Torch);
            Skins.TintBody(go, skin.Body);

            // Warm ring under the feet: the player stays readable on any floor.
            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = Vector3.up * 0.06f;
            ring.AddComponent<MeshFilter>().sharedMesh = MeshKit.FlatQuad(1.9f, 1.9f);
            var rr = ring.AddComponent<MeshRenderer>();
            var rm = new Material(AssetBank.I.Glow);
            rm.SetFloat("_Shape", 0);
            rm.SetColor("_Color", new Color(light.r, light.g, light.b, 0.10f));
            rr.sharedMaterial = rm;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (skin.Trail) AddTrail(go.transform, light);

            pc._body = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            go.SetActive(true);
            pc.Torch = TorchRig.Add(go, light, lightRange);
            return pc;
        }

        /// <summary>Glowing streak along the floor behind the runner (earned looks only).</summary>
        static void AddTrail(Transform parent, Color color)
        {
            var t = new GameObject("Trail");
            t.transform.SetParent(parent, false);
            t.transform.localPosition = Vector3.up * 0.12f;
            var tr = t.AddComponent<TrailRenderer>();
            tr.time = 0.55f;
            tr.minVertexDistance = 0.15f;
            tr.widthCurve = AnimationCurve.Linear(0f, 1.1f, 1f, 0.1f);
            tr.alignment = LineAlignment.TransformZ;
            t.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // ribbon lies flat on the floor
            tr.textureMode = LineTextureMode.Stretch;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var m = new Material(AssetBank.I.Glow);
            m.SetFloat("_Shape", 1);
            m.SetFloat("_Softness", 1.2f);
            m.SetColor("_Color", new Color(color.r, color.g, color.b, 0.9f));
            tr.sharedMaterial = m;
        }

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _anim = GetComponent<Animator>();
            if (_anim != null) _anim.applyRootMotion = false;
        }

        void Update()
        {
            if (Hold) { if (_anim != null) _anim.speed = 0.25f; return; }
            if (_anim != null) _anim.speed = 1f;
            if (Riding)
            {
                Velocity = Vector3.zero; _dash = 0f; _dashWait -= Time.deltaTime; _stickHeld = false;
                _animSpeed = Mathf.Lerp(_animSpeed, 0f, 1f - Mathf.Exp(-12f * Time.deltaTime));
                if (_anim != null) { _anim.SetFloat(SpeedId, _animSpeed); _anim.SetBool(GroundedId, true); }
                return;
            }
            Vector2 input = Drive ?? (InputEnabled ? BotInput ?? ToWorld(ReadInput()) : Vector2.zero);
            float mag = Mathf.Clamp01(input.magnitude);
            var dir = new Vector3(input.x, 0, input.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            var target = dir * RunSpeed;
            Velocity = Vector3.MoveTowards(Velocity, target, RunSpeed * 12f * Time.deltaTime);
            _dashWait -= Time.deltaTime;
            if (_dash > 0f)
            {
                _dash -= Time.deltaTime;
                if (dir.sqrMagnitude > 0.1f) _dashDir = Vector3.Slerp(_dashDir, dir.normalized, 1f - Mathf.Exp(-14f * Time.deltaTime)).normalized;
                Velocity = _dashDir * Mathf.Lerp(RunSpeed, DashSpeed, Mathf.Clamp01(_dash / DashTime * 1.6f));
            }

            _vy = _cc.isGrounded ? -2f : _vy - 20f * Time.deltaTime;
            _cc.Move((Velocity + Vector3.up * _vy) * Time.deltaTime);

            var kbd = Keyboard.current;
            if (InputEnabled && kbd != null && kbd.spaceKey.wasPressedThisFrame) TryDash();

            if (dir.sqrMagnitude > 0.01f)
            {
                var rot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-16f * Time.deltaTime));
            }

            if (_anim != null)
            {
                // Starter Assets blend tree: 2 = walk, 5.3 = sprint.
                float planar = new Vector3(Velocity.x, 0, Velocity.z).magnitude;
                _animSpeed = Mathf.Lerp(_animSpeed, planar / RunSpeed * 5.335f, 1f - Mathf.Exp(-12f * Time.deltaTime));
                _anim.SetFloat(SpeedId, _animSpeed);
                _anim.SetFloat(MotionId, _dash > 0f ? 1.7f : mag > 0.05f ? Mathf.Max(0.6f, mag) : 1f);
                _anim.SetBool(GroundedId, true);
                _anim.SetBool(FreeFallId, false);
            }
        }

        /// <summary>A burst of adrenaline: about two metres won, then seven seconds to catch your breath.</summary>
        public bool TryDash()
        {
            if (!InputEnabled || Hold || Riding || _dashWait > 0f) return false;
            _dashWait = DashCooldown;
            _dash = DashTime;
            _dashDir = Velocity.sqrMagnitude > 0.5f ? Velocity.normalized : transform.forward;
            Fx.I?.Dash(transform.position, _dashDir);
            Sfx.I?.WhooshOut();
            App.I.Rig.Kick(7f);
            return true;
        }

        /// <summary>Hidden while the camera looks through the runner's eyes; the torch stays in view.</summary>
        public void ShowBody(bool on)
        {
            if (_bodyShown == on || _body == null) return;
            _bodyShown = on;
            foreach (var r in _body) if (r != null) r.enabled = on;
            if (MazeLight.I != null) MazeLight.I.RunnerSeen = on;
        }

        Vector2 _stick; float _stickYaw; bool _stickHeld;

        /// <summary>
        /// Screen direction to maze direction. The camera may turn while the thumb rests: the course holds until the
        /// thumb really moves, and only then is it read against the picture as it is now.
        /// </summary>
        Vector2 ToWorld(Vector2 v)
        {
            if (v.sqrMagnitude < 0.02f) { _stickHeld = false; return Vector2.zero; }
            if (!_stickHeld || Vector2.Angle(v, _stick) > 25f) { _stickHeld = true; _stick = v; _stickYaw = App.I.Rig.Yaw; }
            float a = _stickYaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c + v.y * s, v.y * c - v.x * s);
        }

        static Vector2 ReadInput()
        {
            var v = Joystick.Value;
            var kb = Keyboard.current;
            if (kb != null)
            {
                var k = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1;
                if (k != Vector2.zero) v = k.normalized;
            }
            return v;
        }

        /// <summary>Moves the player instantly (used when a rising wall would overlap them).</summary>
        public void Teleport(Vector3 p)
        {
            _cc.enabled = false;
            transform.position = p;
            _cc.enabled = true;
        }

        // Animation events baked into the Starter Assets clips — must have receivers or Unity logs errors.
        void OnFootstep(AnimationEvent e)
        {
            if (e.animatorClipInfo.weight < 0.5f || Hold) return;
            Sfx.I?.Step();
            Fx.I?.Step(transform.position);
        }
        void OnLand(AnimationEvent e) { }
    }
}
