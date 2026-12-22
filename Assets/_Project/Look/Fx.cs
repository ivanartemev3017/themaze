using UnityEngine;

namespace MazeRunner
{
    /// <summary>
    /// All particles. A handful of long-lived systems that everything emits into, so effects cost no allocations.
    /// They run on scaled time: slow motion slows every grain of dust.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }

        ParticleSystem _dust, _debris, _embers, _motes, _splinters;
        ThemeAssets _t;
        Transform _follow;

        public static Fx Create(Transform parent, ThemeAssets theme)
        {
            var fx = new GameObject("Fx").AddComponent<Fx>();
            fx.transform.SetParent(parent, false);
            fx._t = theme; I = fx;
            fx.BuildSystems();
            return fx;
        }

        void OnDestroy() { if (I == this) I = null; }

        public void Follow(Transform t)
        {
            _follow = t;
            _motes.transform.position = t.position + Vector3.up * 2f;
            _motes.Play();
        }

        static Material Mat(Color c, float add, float lit, float erode)
        {
            var m = new Material(AssetBank.I.Puff);
            m.SetColor("_Color", c); m.SetFloat("_Add", add); m.SetFloat("_Lit", lit); m.SetFloat("_Erode", erode);
            return m;
        }

        ParticleSystem Make(string name, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static AnimationCurve Curve(params (float t, float v)[] keys)
        {
            var c = new AnimationCurve();
            foreach (var (t, v) in keys) c.AddKey(t, v);
            return c;
        }

        static Gradient Alpha(params (float t, float a)[] keys)
        {
            var g = new Gradient();
            var a = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < a.Length; i++) a[i] = new GradientAlphaKey(keys[i].a, keys[i].t);
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, a);
            return g;
        }

        void BuildSystems()
        {
            var dust = _t.Dust * 0.62f; dust.a = _t.Dust.a;
            _dust = Make("Dust", Mat(dust, 0f, 1f, 0.8f), 420);
            var size = _dust.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, Curve((0f, 0.5f), (0.25f, 0.9f), (1f, 1.4f)));
            var col = _dust.colorOverLifetime; col.enabled = true; col.color = Alpha((0f, 0f), (0.06f, 1f), (0.4f, 0.55f), (1f, 0f));
            var rot = _dust.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var lim = _dust.limitVelocityOverLifetime; lim.enabled = true; lim.dampen = 0.12f; lim.limit = 0.5f;
            _dust.Play();

            _debris = Make("Debris", new Material(AssetBank.I.Leaf), 160);
            var dm = _debris.main; dm.gravityModifier = 1.7f; dm.startRotation3D = true;
            var dr = _debris.GetComponent<ParticleSystemRenderer>();
            dr.renderMode = ParticleSystemRenderMode.Mesh; dr.mesh = MeshKit.Gem(0.5f, 0.7f, 5); dr.alignment = ParticleSystemRenderSpace.World;
            var drot = _debris.rotationOverLifetime; drot.enabled = true; drot.separateAxes = true;
            drot.x = new ParticleSystem.MinMaxCurve(-7f, 7f); drot.y = new ParticleSystem.MinMaxCurve(-7f, 7f); drot.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var ground = new GameObject("Ground").transform; ground.SetParent(transform, false);
            var dc = _debris.collision; dc.enabled = true; dc.type = ParticleSystemCollisionType.Planes; dc.AddPlane(ground);
            dc.bounce = 0.32f; dc.dampen = 0.45f; dc.radiusScale = 0.4f;
            var ds = _debris.sizeOverLifetime; ds.enabled = true; ds.size = new ParticleSystem.MinMaxCurve(1f, Curve((0f, 1f), (0.8f, 1f), (1f, 0f)));
            _debris.Play();

            _embers = Make("Embers", Mat(new Color(3.2f, 1.25f, 0.35f), 1f, 0f, 0f), 160);
            var en = _embers.noise; en.enabled = true; en.strength = 0.9f; en.frequency = 0.8f;
            var ec = _embers.colorOverLifetime; ec.enabled = true; ec.color = Alpha((0f, 1f), (0.6f, 0.8f), (1f, 0f));
            var egm = _embers.main; egm.gravityModifier = -0.06f;
            _embers.Play();

            _splinters = Make("Sparks", Mat(new Color(2.4f, 1.7f, 0.9f), 1f, 0f, 0f), 120);
            var sg = _splinters.main; sg.gravityModifier = 1.2f;
            var sr = _splinters.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.05f; sr.lengthScale = 1.5f;
            var sc = _splinters.colorOverLifetime; sc.enabled = true; sc.color = Alpha((0f, 1f), (1f, 0f));
            _splinters.Play();

            // Air around the runner: drifting motes, drips or driven sand depending on the world.
            _motes = Make("Air", Mat(_t.Mote, 0.6f, 1f, 0.2f), 150);
            var mm = _motes.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f); mm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.1f); mm.startColor = Color.white; mm.prewarm = true;
            _motes.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.012f; // never a white ball in front of the lens
            var me = _motes.emission; me.enabled = true; me.rateOverTime = 32f;
            var ms = _motes.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(26f, 5f, 18f);
            var mv = _motes.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.World;
            var w = _t.Wind;
            mv.x = new ParticleSystem.MinMaxCurve(w.x * 0.6f - 0.15f, w.x + 0.15f); mv.y = new ParticleSystem.MinMaxCurve(w.y * 0.6f - 0.1f, w.y + 0.1f); mv.z = new ParticleSystem.MinMaxCurve(w.z * 0.6f - 0.15f, w.z + 0.15f);
            var mn = _motes.noise; mn.enabled = true; mn.strength = 0.25f; mn.frequency = 0.4f;
            var mc = _motes.colorOverLifetime; mc.enabled = true; mc.color = Alpha((0f, 0f), (0.2f, 1f), (0.8f, 1f), (1f, 0f));
            if (w.magnitude > 1.5f)
            {
                var mr = _motes.GetComponent<ParticleSystemRenderer>(); mr.renderMode = ParticleSystemRenderMode.Stretch; mr.velocityScale = 0.09f; mr.lengthScale = 1f;
                me.rateOverTime = 55f; mm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            }
        }

        void Update()
        {
            if (_follow != null) _motes.transform.position = _follow.position + Vector3.up * 2f;
        }

        // ── emitters ────────────────────────────────────────────────────────────
        void Puff(Vector3 p, Vector3 v, float size, float life, float alpha)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, rotation = Random.Range(0f, 360f), startColor = new Color(1f, 1f, 1f, alpha) };
            _dust.Emit(e, 1);
        }

        void Chunk(Vector3 p, Vector3 v, float size)
        {
            float g = Random.Range(0.6f, 1.1f);
            var c = _t.Rubble * (g * 1.5f); c.a = 1f;
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = Random.Range(0.9f, 1.9f), rotation3D = Random.insideUnitSphere * 180f, startColor = c };
            _debris.Emit(e, 1);
        }

        static (Vector3 along, Vector3 across) Axes(WallSlab s) => s.Edge.Vertical ? (Vector3.forward, Vector3.right) : (Vector3.right, Vector3.forward);

        static Vector3 Foot(WallSlab s) { var p = s.transform.position; p.y = 0f; return p; }

        /// <summary>Dust and stones thrown out along both sides of a wall that bursts through the floor or lands.</summary>
        public void WallBurst(WallSlab s, float power)
        {
            var (along, across) = Axes(s);
            var c = Foot(s);
            int n = Mathf.RoundToInt(34 * power);
            for (int i = 0; i < n; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var p = c + along * Random.Range(-1.6f, 1.6f) + across * (side * 0.45f) + Vector3.up * Random.Range(0.05f, 0.35f);
                Puff(p, across * (side * Random.Range(1.2f, 4.2f) * power) + Vector3.up * Random.Range(0.3f, 1.9f) + along * Random.Range(-0.8f, 0.8f), Random.Range(1.3f, 3.0f), Random.Range(0.9f, 2.2f), Random.Range(0.10f, 0.26f));
            }
            for (int i = 0; i < 26 * power; i++)
            {
                float side = Random.value < 0.5f ? 1f : -1f;
                Chunk(c + along * Random.Range(-1.6f, 1.6f) + across * (side * 0.4f) + Vector3.up * 0.15f,
                    across * (side * Random.Range(0.8f, 4f)) + Vector3.up * Random.Range(2.2f, 6.2f) * power + along * Random.Range(-1.2f, 1.2f), Random.Range(0.08f, 0.26f));
            }
        }

        /// <summary>Gravel trickling off a wall that is about to move.</summary>
        public void WallDrizzle(WallSlab s)
        {
            var (along, across) = Axes(s);
            float side = Random.value < 0.5f ? 1f : -1f;
            float top = Mathf.Max(0.1f, s.transform.position.y + MazeView.WallH);
            var p = Foot(s) + along * Random.Range(-1.6f, 1.6f) + across * (side * 0.4f);
            Chunk(p + Vector3.up * top, across * (side * Random.Range(0.3f, 1f)) + Vector3.up * Random.Range(0.2f, 1f), Random.Range(0.05f, 0.12f));
            Puff(p + Vector3.up * Random.Range(0.1f, top), across * (side * 0.5f) + Vector3.down * 0.4f, Random.Range(0.5f, 1.1f), Random.Range(0.6f, 1.1f), 0.38f);
        }

        public void Step(Vector3 p, float power = 1f)
        {
            for (int i = 0; i < 2; i++) Puff(p + Vector3.up * 0.08f + Random.insideUnitSphere * 0.12f, new Vector3(Random.Range(-0.4f, 0.4f), 0.35f, Random.Range(-0.4f, 0.4f)), 0.45f * power, 0.6f, 0.26f);
        }

        public void Dash(Vector3 p, Vector3 dir)
        {
            for (int i = 0; i < 14; i++) Puff(p + Vector3.up * Random.Range(0.1f, 0.9f) + Random.insideUnitSphere * 0.3f, -dir * Random.Range(0.5f, 3f) + Random.insideUnitSphere * 0.7f, Random.Range(0.5f, 1.2f), Random.Range(0.4f, 0.9f), 0.4f);
            for (int i = 0; i < 12; i++) Ember(p + Vector3.up * 1.6f, -dir * Random.Range(1f, 3f) + Random.insideUnitSphere * 1.4f, 0.09f, Random.Range(0.5f, 1.1f));
        }

        public void Ember(Vector3 p, Vector3 v, float size, float life)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = Color.white };
            _embers.Emit(e, 1);
        }

        /// <summary>Bright burst when something valuable is picked up.</summary>
        public void Sparkle(Vector3 p, Color c, int count = 22)
        {
            for (int i = 0; i < count; i++)
            {
                var v = Random.onUnitSphere * Random.Range(2f, 6f); v.y = Mathf.Abs(v.y);
                var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = Random.Range(0.06f, 0.14f), startLifetime = Random.Range(0.35f, 0.8f), startColor = c };
                _splinters.Emit(e, 1);
            }
        }

        /// <summary>Continuous fire for the torch; the caller positions it.</summary>
        public ParticleSystem Flame(Transform at, Color tint)
        {
            var hot = new Color(tint.r * 1.5f, tint.g * 1.0f, tint.b * 0.7f, 1f);
            var ps = Make("Flame", Mat(hot, 1f, 0f, 0.55f), 60);
            ps.transform.SetParent(at, false);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.55f); m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var e = ps.emission; e.enabled = true; e.rateOverTime = 52f;
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.05f;
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = 0f; v.z = 0f; v.y = 1.7f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, Curve((0f, 0.7f), (0.2f, 1f), (1f, 0.1f)));
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(Color.white, 0.25f), new GradientColorKey(new Color(1f, 0.45f, 0.3f), 1f) }, new[] { new GradientAlphaKey(0.30f, 0f), new GradientAlphaKey(0.26f, 0.5f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            ps.Play();
            return ps;
        }
    }
}
