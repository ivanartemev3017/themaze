using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// The torch in the runner's hand and the body language around it: the arm holds the fire up, the head turns
    /// to whatever is hunting them, and the flame itself is afraid — it gutters when a spider is close.
    /// Runs after the Animator, so it only adds to the running animation.
    /// </summary>
    public sealed class TorchRig : MonoBehaviour
    {
        public Vector3 FlamePos { get; private set; }
        /// <summary>0..1, set by LevelController: how much danger the runner is in.</summary>
        public float Fear;
        public Transform Threat;
        /// <summary>1 = burning, 0 = out (nightfall).</summary>
        public float Burn = 1f;

        float _gust;
        /// <summary>A blast of air: the flame lies down, almost dies and recovers.</summary>
        public void Gust(float k) => _gust = Mathf.Max(_gust, k);

        Animator _anim;
        Transform _upper, _lower, _hand, _head, _stick, _flameAt;
        ParticleSystem _flame;
        Light _key;
        Vector3 _smooth; bool _init;
        float _seed, _look, _emberT, _range;
        Color _color;

        public static TorchRig Add(GameObject player, Color color, float range)
        {
            var t = player.AddComponent<TorchRig>();
            t._color = color; t._range = range; t._seed = Random.value * 50f;
            t._anim = player.GetComponent<Animator>();
            if (t._anim != null && t._anim.isHuman)
            {
                t._upper = t._anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                t._lower = t._anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                t._hand = t._anim.GetBoneTransform(HumanBodyBones.RightHand);
                t._head = t._anim.GetBoneTransform(HumanBodyBones.Head);
            }

            var kit = new MeshKit { SideUV = 1f, TopUV = 1f };
            kit.Box(new Vector3(-0.025f, -0.22f, -0.025f), new Vector3(0.025f, 0.36f, 0.025f));
            kit.Box(new Vector3(-0.045f, 0.33f, -0.045f), new Vector3(0.045f, 0.46f, 0.045f), 0.02f);
            t._stick = MeshKit.Spawn("Torch", player.transform, kit.Build("Torch"), AssetBank.I.GateMat, AssetBank.I.GateMat).transform;
            t._flameAt = new GameObject("FlameAt").transform;
            t._flameAt.SetParent(t._stick, false);
            t._flameAt.localPosition = Vector3.up * 0.46f;
            if (Fx.I != null) t._flame = Fx.I.Flame(t._flameAt, color);

            // URP light for the character and pickups only; the maze itself is lit by MazeLight.
            t._key = new GameObject("KeyLight").AddComponent<Light>();
            t._key.transform.SetParent(player.transform, false);
            t._key.type = LightType.Point; t._key.color = color; t._key.range = 7f; t._key.shadows = LightShadows.None;
            if (MazeLight.I != null) { MazeLight.I.HasTorch = true; MazeLight.I.TorchColor = color; }
            t._stick.position = player.transform.position + Vector3.up * 1.6f;
            t.LateUpdate();
            return t;
        }

        static void Aim(Transform bone, Transform child, Vector3 dir, float w)
        {
            var cur = (child.position - bone.position).normalized;
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, dir), w) * bone.rotation;
        }

        void LateUpdate()
        {
            Vector3 f = transform.forward, r = transform.right, up = Vector3.up;
            if (_upper != null)
            {
                Aim(_upper, _lower, (r * 0.62f + f * 0.62f - up * 0.10f).normalized, 0.9f);
                Aim(_lower, _hand, (up * 0.9f + f * 0.42f + r * 0.05f).normalized, 0.9f);
                _stick.position = _hand.position + (_hand.position - _lower.position).normalized * 0.07f;
            }
            else _stick.position = transform.position + r * 0.45f + f * 0.35f + up * 1.45f;
            _stick.rotation = Quaternion.LookRotation(f, up) * Quaternion.Euler(16f, 0f, -8f);

            LookBack();

            float t = Time.time;
            float gust = Mathf.PerlinNoise(_seed, t * 3.4f), fast = Mathf.PerlinNoise(_seed + 9f, t * 11f);
            float flicker = 0.88f + 0.2f * gust + (fast - 0.5f) * (0.10f + 0.5f * Fear);
            _gust = Mathf.MoveTowards(_gust, 0f, Time.deltaTime * 1.4f);
            float power = Burn * flicker * (1f - 0.22f * Fear) * (1f - 0.62f * _gust * (0.75f + 0.5f * fast));

            var p = _flameAt.position + up * 0.18f;
            // Steady enough to read the floor, alive enough that every shadow breathes.
            if (!_init) { _init = true; _smooth = p - transform.position; }
            _smooth = Vector3.Lerp(_smooth, p - transform.position, 1f - Mathf.Exp(-9f * Time.deltaTime));
            FlamePos = transform.position + _smooth;
            if (MazeLight.I != null)
            {
                var j = new Vector3(fast - 0.5f, (gust - 0.5f) * 0.7f, Mathf.PerlinNoise(t * 9f, _seed) - 0.5f) * (0.07f + 0.16f * Fear);
                var lp = FlamePos + j; lp.y = Mathf.Clamp(lp.y, 1.6f, 2.25f);
                MazeLight.I.TorchPos = lp;
                MazeLight.I.TorchPower = power;
                MazeLight.I.TorchRange = _range * (0.35f + 0.65f * Burn);
            }
            _key.transform.position = transform.position + f * 1.3f + r * 0.9f + up * 2.7f;
            _key.intensity = 5.2f * power;

            if (_flame != null) { var e = _flame.emission; e.rateOverTime = 52f * Burn; }
            _emberT -= Time.deltaTime;
            if (_emberT <= 0f && Burn > 0.2f)
            {
                _emberT = Random.Range(0.05f, 0.22f);
                Fx.I?.Ember(p, up * Random.Range(0.4f, 1.3f) + Random.insideUnitSphere * 0.4f, Random.Range(0.03f, 0.07f), Random.Range(0.5f, 1.4f));
            }
        }

        void LookBack()
        {
            if (_head == null) return;
            float want = 0f;
            if (Threat != null)
            {
                var d = Threat.position - transform.position; d.y = 0f;
                want = Mathf.Clamp(Vector3.SignedAngle(transform.forward, d, Vector3.up), -78f, 78f) * Mathf.Clamp01(Fear * 1.4f);
            }
            _look = Mathf.Lerp(_look, want, 1f - Mathf.Exp(-7f * Time.deltaTime));
            _head.rotation = Quaternion.AngleAxis(_look, Vector3.up) * _head.rotation;
        }
    }
}
