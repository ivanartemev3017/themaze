using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MazeRunner
{
    public struct CamPose
    {
        public Vector3 Pos; public Quaternion Rot; public float Fov;
        /// <summary>Distance to the subject: a blend keeps looking at it all the way.</summary>
        public float Dist;
        public CamPose(Vector3 pos, Quaternion rot, float fov) { Pos = pos; Rot = rot; Fov = fov; Dist = 4f; }
        public static CamPose LookAt(Vector3 pos, Vector3 target, float fov) => new(pos, Quaternion.LookRotation((target - pos).normalized, Vector3.up), fov) { Dist = Vector3.Distance(pos, target) };
        public static CamPose Lerp(CamPose a, CamPose b, float t) => new(Vector3.Lerp(a.Pos, b.Pos, t), Quaternion.Slerp(a.Rot, b.Rot, t), Mathf.Lerp(a.Fov, b.Fov, t));
    }

    /// <summary>
    /// Tilted top-down camera that follows the player. <see cref="Cinema"/> can take it over for a moment
    /// (SetShot): the camera then dives from the sky into the corridor and back.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public const float Pitch = 56f;
        const float BaseFov = 38f;
        public Camera Cam { get; private set; }

        /// <summary>0..1, pushes the camera towards the runner when things get dangerous.</summary>
        public float Tighten;
        public float ShotWeight { get; private set; }

        enum Mode { Idle, Follow, Intro, Chase }
        Mode _mode;
        Transform _target;
        PlayerController _player;
        Vector3 _focus, _focusVel;
        float _distance = 25f, _tight, _kick;
        float _trauma;
        CamPose _shot;

        /// <summary>The last sprint: the camera drops behind the runner while the player keeps control.</summary>
        public bool Running;
        /// <summary>Where the way out leads from here. Not the runner's heading: a camera that follows the stick would chase its own tail.</summary>
        public Vector3 RunDir = Vector3.forward;
        /// <summary>Sprint view stands high and wide; the shoulder view is low and close.</summary>
        public bool Close; float _close;
        float _run, _runYaw, _runYawVel, _runLift;
        /// <summary>Heading of the picture, degrees. 0 = the usual view from the south.</summary>
        public float Yaw => Mathf.LerpAngle(0f, _runYaw, Mathf.SmoothStep(0f, 1f, _run));
        AudioLowPassFilter _lowPass;

        Vector3 _introFrom; float _introFromDist, _introT, _introDur;
        CamPose _chase; bool _chaseSnap;
        Vector3 _boundsMin, _boundsMax; bool _hasBounds;

        public void SetBounds(Vector3 min, Vector3 max) { _boundsMin = min; _boundsMax = max; _hasBounds = true; }

        // Keeps the void outside the maze off screen.
        Vector3 Clamp(Vector3 f)
        {
            if (!_hasBounds) return f;
            float halfV = _distance * Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad);
            float halfX = halfV * Cam.aspect * 0.92f;
            float halfZ = halfV / Mathf.Sin(Pitch * Mathf.Deg2Rad) * 0.8f;
            f.x = ClampAxis(f.x, _boundsMin.x, _boundsMax.x, halfX);
            f.z = ClampAxis(f.z, _boundsMin.z, _boundsMax.z, halfZ);
            return f;
        }

        static float ClampAxis(float v, float min, float max, float half)
        {
            const float slack = 3f; // allow a little of the outside so the outer wall reads
            if (max - min < 2f * (half - slack)) return (min + max) * 0.5f;
            return Mathf.Clamp(v, min + half - slack, max - half + slack);
        }

        public static CameraRig Create(Color background)
        {
            var go = new GameObject("Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = BaseFov;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = false;
            go.AddComponent<AudioListener>();
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = cam;
            rig._lowPass = go.AddComponent<AudioLowPassFilter>();
            rig._lowPass.enabled = false;
            return rig;
        }

        float BaseDistance()
        {
            // Keep roughly the same visible maze area on tall and wide screens.
            float aspect = Mathf.Max(1f, Cam.aspect);
            return Mathf.Lerp(22.6f, 19.2f, Mathf.InverseLerp(1.5f, 2.3f, aspect));
        }

        public void Follow(PlayerController player)
        {
            _player = player;
            _target = player.transform;
            _distance = BaseDistance();
            _focus = Clamp(_target.position);
            _mode = Mode.Follow;
            Tighten = _tight = _kick = _trauma = 0f;
            Running = false; _run = _runYaw = _runYawVel = _runLift = 0f; _push = _pushVel = Vector3.zero;
            ShotWeight = 0f;
            Place();
        }

        /// <summary>Starts high above the whole maze and dives down to the player.</summary>
        public void Intro(PlayerController player, Vector3 mazeCenter, float mazeSpan, float duration)
        {
            Follow(player);
            _introFrom = mazeCenter;
            _introFromDist = Mathf.Max(30f, mazeSpan * 1.35f);
            _introT = 0f;
            _introDur = duration;
            _mode = Mode.Intro;
            Place();
        }

        /// <summary>Menu background: low chase camera behind a runner.</summary>
        public void Chase(PlayerController player)
        {
            Follow(player);
            _hasBounds = false;
            _chaseSnap = true;
            _mode = Mode.Chase;
        }

        /// <summary>Blends towards a cinematic pose. weight 0 = gameplay camera, 1 = the shot.</summary>
        public void SetShot(CamPose pose, float weight) { _shot = pose; ShotWeight = Mathf.Clamp01(weight); }
        public void ClearShot() => ShotWeight = 0f;
        public CamPose Shot => _shot;

        Vector3 _push, _pushVel;
        /// <summary>A blow to the camera: it is thrown aside and swings back like a heavy thing on a spring.</summary>
        public void Push(Vector3 metres) => _pushVel += metres * 14f;

        /// <summary>amplitude: 0.2 = tremor, 0.5 = heavy impact, 1 = end of the world.</summary>
        public void Shake(float amplitude) => _trauma = Mathf.Clamp01(Mathf.Max(_trauma, amplitude) + amplitude * 0.15f);

        /// <summary>Short field-of-view punch (dash).</summary>
        public void Kick(float degrees) => _kick = degrees;

        void LateUpdate()
        {
            float dt = Time.deltaTime, real = Flow.RealDelta;
            _tight = Mathf.Lerp(_tight, Tighten, 1f - Mathf.Exp(-5f * real));
            _kick = Mathf.Lerp(_kick, 0f, 1f - Mathf.Exp(-5f * real));
            _trauma = Mathf.Max(0f, _trauma - real * 1.35f);
            float wantYaw = Mathf.Atan2(RunDir.x, RunDir.z) * Mathf.Rad2Deg;
            if (Running && _run <= 0f) { _runYaw = wantYaw; _runYawVel = 0f; }
            _run = Mathf.MoveTowards(_run, Running ? 1f : 0f, real / 0.75f);
            if (Running) _runYaw = Mathf.SmoothDampAngle(_runYaw, wantYaw, ref _runYawVel, 0.3f, Mathf.Infinity, Mathf.Max(real, 1e-4f));
            switch (_mode)
            {
                case Mode.Follow:
                {
                    if (_target == null) return;
                    _distance = BaseDistance() * (1f - 0.42f * _tight);
                    var lead = _player.Velocity * (0.28f * (1f - _tight));
                    _focus = Vector3.SmoothDamp(_focus, Clamp(_target.position + lead), ref _focusVel, 0.18f, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
                    break;
                }
                case Mode.Intro:
                {
                    if (_target == null) return;
                    _introT += dt / _introDur;
                    if (_introT >= 1f) { _mode = Mode.Follow; break; }
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.SmoothStep(0f, 1f, _introT));
                    _distance = Mathf.Lerp(_introFromDist, BaseDistance(), k);
                    _focus = Vector3.Lerp(_introFrom, Clamp(_target.position), k);
                    break;
                }
                case Mode.Chase:
                {
                    if (_target == null) return;
                    var fwd = _target.forward;
                    // The runner stays right of centre: the menu text lives on the left.
                    var right = Vector3.Cross(Vector3.up, fwd);
                    var want = CamPose.LookAt(_target.position - fwd * 4.4f + Vector3.up * 3.7f, _target.position + fwd * 2.4f - right * 1.5f + Vector3.up * 0.7f, 52f);
                    _chase = _chaseSnap ? want : CamPose.Lerp(_chase, want, 1f - Mathf.Exp(-2.1f * dt));
                    _chaseSnap = false;
                    break;
                }
            }
            Place();
        }

        void Place()
        {
            CamPose pose;
            if (_mode == Mode.Chase) pose = _chase;
            else
            {
                var rot = Quaternion.Euler(Pitch - 7f * _tight, 0f, 0f);
                pose = new CamPose(_focus - rot * Vector3.forward * _distance, rot, BaseFov + _kick);
            }

            if (_run > 0f && _target != null)
            {
                var f = Quaternion.Euler(0f, _runYaw, 0f) * Vector3.forward;
                var at = _target.position; at.y = 0f;
                _close = Mathf.MoveTowards(_close, Close ? 1f : 0f, Flow.RealDelta * 1.4f);
                float back = Mathf.Lerp(4.2f, 3.0f, _close), high = Mathf.Lerp(3.9f, 2.45f, _close);
                Vector3 From(float lift) => at - f * Mathf.Lerp(back, 1.6f, lift) + Vector3.up * Mathf.Lerp(high, 7.4f, lift);
                bool Hidden(float lift) => Physics.Linecast(From(lift), at + Vector3.up * 1.3f, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(_target)
                    || Physics.CheckSphere(From(lift), 0.22f, ~0, QueryTriggerInteraction.Ignore);
                // Around corners a wall would hide the runner: rise just enough to look over it.
                float need = 0f;
                while (need < 1f && Hidden(need)) need += 0.1f;
                _runLift = Mathf.Lerp(_runLift, Mathf.Min(need, 1f), 1f - Mathf.Exp((need > _runLift ? -9f : -2.5f) * Flow.RealDelta));
                pose = CamPose.Lerp(pose, CamPose.LookAt(From(_runLift), at + f * Mathf.Lerp(Mathf.Lerp(2.9f, 5f, _close), 1.7f, _runLift) + Vector3.up * Mathf.Lerp(0.7f, 1.0f, _close), Mathf.Lerp(60f, 64f, _close) + _kick), Mathf.SmoothStep(0f, 1f, _run));
            }

            float w = ShotWeight;
            if (w > 0f)
            {
                // First slide over the target, then drop between the walls: the dive never cuts through stone.
                float kx = 1f - (1f - w) * (1f - w) * (1f - w), ky = w * w * (3f - 2f * w), kr = Mathf.SmoothStep(0f, 1f, w);
                var p = new Vector3(Mathf.Lerp(pose.Pos.x, _shot.Pos.x, kx), Mathf.Lerp(pose.Pos.y, _shot.Pos.y, ky), Mathf.Lerp(pose.Pos.z, _shot.Pos.z, kx));
                // On the way the lens stays on the subject instead of sweeping across the empty horizon.
                var subject = _shot.Pos + _shot.Rot * Vector3.forward * _shot.Dist;
                var to = subject - p;
                var look = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to, Vector3.up) : _shot.Rot;
                var rot = Quaternion.Slerp(Quaternion.Slerp(pose.Rot, look, Mathf.SmoothStep(0f, 1f, w * 1.6f)), _shot.Rot, w * w * w * w);
                pose = new CamPose(p, rot, Mathf.Lerp(pose.Fov, _shot.Fov, kr));
            }

            float step = Mathf.Min(Flow.RealDelta, 0.033f);
            _pushVel += (-120f * _push - 13f * _pushVel) * step; _push += _pushVel * step;
            pose.Pos += _push * (1f - w);

            float low = _mode == Mode.Chase ? 1f : Mathf.Max(w, _run);
            if (_trauma > 0f)
            {
                float s = _trauma * _trauma, t = Time.unscaledTime * 23f;
                float N(float seed) => Mathf.PerlinNoise(seed, t) * 2f - 1f;
                pose.Pos += pose.Rot * new Vector3(N(1f), N(2f), 0f) * (s * Mathf.Lerp(0.9f, 0.16f, low));
                pose.Rot *= Quaternion.Euler(N(3f) * s * 2.2f, N(4f) * s * 2.2f, N(5f) * s * 4f);
            }
            transform.SetPositionAndRotation(pose.Pos, pose.Rot);
            Cam.fieldOfView = pose.Fov;
            Cam.nearClipPlane = pose.Pos.y < 6f ? 0.06f : 1f;
            if (MazeLight.I != null) MazeLight.I.FogDensity = 0.052f * Mathf.InverseLerp(9f, 2.5f, pose.Pos.y);

            float slow = Flow.Slow;
            _lowPass.enabled = slow < 0.95f;
            if (_lowPass.enabled) _lowPass.cutoffFrequency = Mathf.Lerp(1500f, 16000f, slow * slow);
        }
    }
}
