using UnityEngine;

namespace MazeRunner
{
    /// <summary>One runner look: torch/ring colour, body tint and an optional light trail.</summary>
    public sealed class Skin
    {
        public string Id;
        public Color? Light;      // null = the chapter's own torch colour
        public Color Body = Color.white;
        public bool Trail;
        public int Stars;         // total stars needed (0 = free)
        public int Escape;        // best escape run needed (0 = not an escape reward)

        public string Name => Loc.Get("skin_" + Id);
        public bool Unlocked => Save.TotalStars() >= Stars && Save.D.EscapeBest >= Escape;
        public Color LightOr(Color fallback) => Light ?? fallback;
    }

    /// <summary>
    /// Runner looks earned in play — never sold. Thresholds above 90 stars need the paid chapters,
    /// so they quietly add value to the purchase; two looks reward long escape runs.
    /// </summary>
    public static class Skins
    {
        public static readonly Skin[] All =
        {
            new() { Id = "runner" },
            new() { Id = "moon",    Light = new Color(0.55f, 0.75f, 1f),  Body = new Color(0.85f, 0.9f, 1f),   Stars = 10 },
            new() { Id = "emerald", Light = new Color(0.35f, 1f, 0.55f),  Body = new Color(0.8f, 1f, 0.85f),   Stars = 25 },
            new() { Id = "ember",   Light = new Color(1f, 0.38f, 0.15f),  Body = new Color(1f, 0.8f, 0.7f),    Stars = 45, Trail = true },
            new() { Id = "violet",  Light = new Color(0.78f, 0.5f, 1f),   Body = new Color(0.9f, 0.8f, 1f),    Stars = 70, Trail = true },
            new() { Id = "frost",   Light = new Color(0.6f, 1f, 1f),      Body = new Color(0.75f, 0.95f, 1f),  Stars = 100, Trail = true },
            new() { Id = "gold",    Light = new Color(1f, 0.82f, 0.35f),  Body = new Color(1f, 0.86f, 0.5f),   Stars = 150, Trail = true },
            new() { Id = "fugitive", Light = new Color(1f, 0.25f, 0.3f),  Body = new Color(1f, 0.75f, 0.75f),  Escape = 10, Trail = true },
            new() { Id = "shadow",  Light = new Color(0.4f, 0.9f, 1f),    Body = new Color(0.35f, 0.36f, 0.42f), Escape = 20, Trail = true },
        };

        public static Skin Current
        {
            get
            {
                int i = Mathf.Clamp(Save.D.Skin, 0, All.Length - 1);
                return All[i].Unlocked ? All[i] : All[0];
            }
        }

        /// <summary>Bit i set = look i is unlocked. Compared before/after a level to announce new looks.</summary>
        public static int UnlockedMask()
        {
            int m = 0;
            for (int i = 0; i < All.Length; i++) if (All[i].Unlocked) m |= 1 << i;
            return m;
        }

        public static void Select(int index)
        {
            if (index < 0 || index >= All.Length || !All[index].Unlocked) return;
            Save.D.Skin = index;
            Save.Flush();
        }

        /// <summary>Applies the body tint to every renderer of a freshly spawned character (instanced materials).</summary>
        public static void TintBody(GameObject character, Color tint)
        {
            if (tint == Color.white) return;
            foreach (var r in character.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * tint);
                    else if (m.HasProperty("_Color")) m.SetColor("_Color", m.GetColor("_Color") * tint);
                }
                r.materials = mats;
            }
        }
    }
}
