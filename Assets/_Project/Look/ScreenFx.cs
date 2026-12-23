using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MazeRunner
{
    /// <summary>
    /// What the player's own body adds to the picture: red pulse of blood at the edges, the side danger comes from,
    /// cinema bars, blackouts, claw marks, and the lens (vignette, colour, distortion) through URP post-processing.
    /// Sits above the HUD and below menus.
    /// </summary>
    public sealed class ScreenFx : MonoBehaviour
    {
        public static ScreenFx I { get; private set; }

        /// <summary>0..1 fear; drives the red pulse and drains the colour.</summary>
        public float Fear;
        /// <summary>World-space direction of the threat relative to the runner, zero = none.</summary>
        public Vector3 DangerDir;
        /// <summary>0..1 cinema bars and lens.</summary>
        public float Bars;
        public float Black, Flash;
        public Color FlashColor = Color.white;
        public float Warp;          // lens punch, decays by itself

        Image _blood, _arc, _black, _flash, _claw;
        RectTransform _top, _bottom, _rt;
        Volume _vol;
        Vignette _vig; ChromaticAberration _chroma; LensDistortion _lens; ColorAdjustments _color;
        float _beat, _bars, _fear, _clawT;

        public static ScreenFx Create(RectTransform canvas)
        {
            var rt = UIKit.Node(canvas, "ScreenFx").Fill();
            var s = rt.gameObject.AddComponent<ScreenFx>();
            s._rt = rt; I = s;
            s._blood = UIKit.Image(rt, "Blood", EdgeSprite(), new Color(0.75f, 0.02f, 0.01f, 0f)); s._blood.rectTransform.Fill();
            s._arc = UIKit.Image(rt, "Arc", UIKit.Soft, new Color(1f, 0.08f, 0.03f, 0f)); s._arc.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1000f, 620f));
            s._claw = UIKit.Image(rt, "Claw", ClawSprite(), new Color(0.42f, 0f, 0f, 0f)); s._claw.rectTransform.Fill();
            s._top = Bar(rt, 1f); s._bottom = Bar(rt, 0f);
            s._flash = UIKit.Image(rt, "Flash", null, Color.clear); s._flash.rectTransform.Fill();
            s._black = UIKit.Image(rt, "Black", null, Color.clear); s._black.rectTransform.Fill();

            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            s._vig = p.Add<Vignette>(); s._chroma = p.Add<ChromaticAberration>(); s._lens = p.Add<LensDistortion>(); s._color = p.Add<ColorAdjustments>();
            s._vig.color.Override(new Color(0.02f, 0f, 0f)); s._vig.smoothness.Override(0.5f);
            s._vol = new GameObject("FxVolume").AddComponent<Volume>();
            s._vol.transform.SetParent(App.I.transform, false);
            s._vol.isGlobal = true; s._vol.priority = 50; s._vol.sharedProfile = p;
            return s;
        }

        static RectTransform Bar(RectTransform root, float y)
        {
            var i = UIKit.Image(root, "Bar", null, Color.black).rectTransform;
            i.anchorMin = new Vector2(0, y); i.anchorMax = new Vector2(1, y); i.pivot = new Vector2(0.5f, y);
            i.sizeDelta = Vector2.zero;
            return i;
        }

        static Sprite Make(int w, int h, System.Func<float, float, float> f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) px[j * w + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(f((i + .5f) / w * 2 - 1, (j + .5f) / h * 2 - 1)) * 255));
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f);
        }

        static Sprite EdgeSprite() => Make(128, 64, (x, y) => Mathf.Pow(Mathf.Clamp01(Mathf.Sqrt(x * x * x * x + y * y * y * y) - 0.28f), 1.7f) * 1.15f);

        /// <summary>Three ragged diagonal slashes.</summary>
        static Sprite ClawSprite() => Make(512, 256, (x, y) =>
        {
            float a = 0f;
            for (int i = 0; i < 4; i++)
            {
                // A deep cut that starts wide and runs out thin, with torn edges and a finer scratch beside it.
                float len = 0.92f - 0.10f * Mathf.Abs(i - 1.4f), t = (0.9f - y) / (1.8f * len); if (t < 0f || t > 1f) continue;
                float mid = (i - 1.5f) * 0.27f + (0.5f - t) * -0.62f + 0.05f * Mathf.Sin(t * 2.6f + i * 0.7f), off = x - mid;
                float tear = Mathf.PerlinNoise(t * 26f + i * 9f, off > 0f ? 3f : 7f) - 0.5f;
                float w = 0.030f * Mathf.Pow(Mathf.Clamp01(t * 9f), 0.6f) * Mathf.Pow(1f - t, 0.7f) + tear * 0.016f * (1f - t);
                a = Mathf.Max(a, Mathf.Clamp01((w - Mathf.Abs(off)) * 170f));
                float fine = 0.004f * Mathf.Clamp01(Mathf.PerlinNoise(t * 7f, i * 5f) * 3f - 1.1f);
                a = Mathf.Max(a, Mathf.Clamp01((fine - Mathf.Abs(off - 0.052f - tear * 0.006f)) * 400f) * 0.8f);
            }
            return a;
        });

        public void Claw() { _clawT = 1f; }

        RectTransform _card; float _cardT;
        /// <summary>Freeze-frame title: a name slammed onto the picture. null removes it.</summary>
        public void Card(string name, string line)
        {
            if (_card != null) { Destroy(_card.gameObject); _card = null; }
            if (name == null) return;
            _card = UIKit.Node(_rt, "Card").Fill(); _cardT = 0f;
            var bar = UIKit.Image(_card, "Bar", null, new Color(0.72f, 0.05f, 0.02f, 0.94f));
            bar.rectTransform.Place(new Vector2(0f, 0.27f), new Vector2(18f, 190f), new Vector2(120f, 0f), new Vector2(0f, 0.5f));
            var n = UIKit.Text(_card, name, 150, Color.white, title: true, TMPro.TextAlignmentOptions.Left);
            n.rectTransform.Place(new Vector2(0f, 0.27f), new Vector2(1600f, 170f), new Vector2(170f, 34f), new Vector2(0f, 0.5f));
            var l = UIKit.Text(_card, line, 46, new Color(1f, 0.72f, 0.4f), false, TMPro.TextAlignmentOptions.Left);
            l.rectTransform.Place(new Vector2(0f, 0.27f), new Vector2(1500f, 70f), new Vector2(178f, -74f), new Vector2(0f, 0.5f));
        }

        public void Clear()
        {
            Card(null, null);
            Fear = _fear = Bars = _bars = Black = Flash = Warp = _clawT = 0f; DangerDir = Vector3.zero;
            LateUpdate();
        }

        void LateUpdate()
        {
            float dt = Flow.RealDelta;
            if (_card != null)
            {
                _cardT += dt; float k = Mathf.Clamp01(_cardT / 0.13f);
                _card.localScale = Vector3.one * Mathf.Lerp(1.55f, 1f, 1f - (1f - k) * (1f - k));
                _card.anchoredPosition = new Vector2(14f * _cardT, 0f);
            }
            _fear = Mathf.Lerp(_fear, Fear, 1f - Mathf.Exp(-6f * dt));
            _bars = Mathf.MoveTowards(_bars, Bars, dt * 4.5f);
            _beat += dt * Mathf.Lerp(1.1f, 2.3f, _fear);
            float phase = _beat % 1f, beat = Mathf.Exp(-phase * 7f) + 0.65f * Mathf.Exp(-Mathf.Abs(phase - 0.27f) * 14f);

            _blood.color = new Color(0.72f, 0.02f, 0.01f, _fear * (0.14f + 0.40f * beat));
            var size = _rt.rect.size;
            float dm = DangerDir.magnitude;
            if (dm > 0.01f)
            {
                var turned = Quaternion.Euler(0f, -App.I.Rig.Yaw, 0f) * DangerDir;
                var d = new Vector2(turned.x, turned.z).normalized;
                _arc.rectTransform.anchoredPosition = new Vector2(d.x * size.x * 0.56f, d.y * size.y * 0.62f);
                _arc.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
            }
            var ac = _arc.color; ac.a = Mathf.Lerp(ac.a, dm > 0.01f ? Mathf.Clamp01(dm) * (0.35f + 0.35f * beat) * (1f - _bars) : 0f, 1f - Mathf.Exp(-9f * dt)); _arc.color = ac;

            float bar = size.y * 0.115f * Mathf.SmoothStep(0f, 1f, _bars);
            _top.sizeDelta = _bottom.sizeDelta = new Vector2(0f, bar);
            Flash = Mathf.MoveTowards(Flash, 0f, dt * 2.6f);
            _flash.color = new Color(FlashColor.r, FlashColor.g, FlashColor.b, Flash);
            _black.color = new Color(0f, 0f, 0f, Black);
            _clawT = Mathf.MoveTowards(_clawT, 0f, dt * 0.55f);
            _claw.color = new Color(0.5f, 0.01f, 0f, Mathf.Clamp01(_clawT * 2f) * 0.92f);
            Warp = Mathf.MoveTowards(Warp, 0f, dt * 1.6f);

            float slow = 1f - Flow.Slow;
            _vig.intensity.Override(Mathf.Clamp(0.32f + 0.12f * _fear + 0.10f * _bars + 0.04f * beat * _fear, 0f, 0.6f));
            _chroma.intensity.Override(Mathf.Clamp01(0.10f * _fear + 0.38f * slow + Warp * 0.8f));
            _lens.intensity.Override(Mathf.Clamp(-0.10f * slow - 0.42f * Warp, -0.7f, 0f));
            _lens.scale.Override(1f + 0.03f * slow + 0.09f * Warp);
            _color.postExposure.Override(0.7f);
            _color.contrast.Override(14f + 10f * _bars);
            _color.saturation.Override(8f - 34f * _fear);
        }
    }
}
