using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace MazeRunner
{
    /// <summary>Sculpted stones of one world (Tools/build_stone.py).</summary>
    [Serializable]
    public sealed class StoneKit { public Mesh[] Walls, WallsFar, Pillars, PillarsFar, Rubble; }

    [Serializable]
    public sealed class ThemeAssets
    {
        public string Id;
        public StoneKit Stone;
        public Material WallSide, Floor, Ground;
        public Material Extra;       // pipes, gears, drifts of sand
        public float FloorScale = 0.3f;
        public float Haze = 0.03f, Clouds = 0.6f;
        public Material Disc;        // turning blocks (the Clockwork)
        public Color Ambient = new(0.08f, 0.09f, 0.12f);          // characters and pickups (URP Lit)
        public Color AmbientSky = new(0.3f, 0.34f, 0.45f), AmbientGround = new(0.16f, 0.16f, 0.18f);
        public Vector3 MoonDir = new(0.55f, 0.75f, 0.35f);
        public Color Mist = new(0.6f, 0.7f, 0.85f);
        public float MistAmount = 0.5f;
        public Color Fog = new(0.03f, 0.04f, 0.06f);
        public Color Dust = new(0.6f, 0.58f, 0.52f), Mote = Color.white, Rubble = new(0.3f, 0.3f, 0.28f);
        public Vector3 Wind;
        public bool Storm;
        public Color EnemyRim = new(0.1f, 0.14f, 0.22f);
        public Color Moon = new(0.45f, 0.55f, 0.85f);
        public float MoonIntensity = 0.35f;
        public Color Torch = new(1f, 0.62f, 0.3f);
        public Color Exit = new(0.35f, 1f, 0.75f);
        public Color Accent = new(0.95f, 0.75f, 0.35f);
        public Color EnemyTint = Color.black;
        public Texture2D EnemyTex;
        public Color Background = new(0.02f, 0.02f, 0.03f);
    }

    /// <summary>
    /// Every asset the runtime needs, wired by the editor ProjectBuilder. Loading through one bank
    /// (instead of Shader.Find / scattered Resources paths) guarantees everything ships in the build.
    /// </summary>
    [CreateAssetMenu(menuName = "MazeRunner/Asset Bank")]
    public sealed class AssetBank : ScriptableObject
    {
        public ThemeAssets[] Themes;

        [Header("Characters")]
        public GameObject Player;
        public GameObject Spider;
        public AnimationClip SpiderWalk, SpiderIdle, SpiderAttack;
        public Material EnemyMat;

        [Header("Pickups")]
        public GameObject Hourglass;
        public GameObject Crystal;
        public Material ShardMat, KeyMat, HourglassMat, HourglassGlass, CrystalMat, GateMat, PlayerMat;

        [Header("FX")]
        public Material Glow, Leaf, Gravel, Puff, WallShadow, Hair, Flame, Sky, Wood;
        public VolumeProfile Profile;

        [Header("Audio")]
        public AudioClip Ambience, Shift, Growl;
        public AudioClip[] Sounds;   // Tools/gen_audio.js, looked up by file name

        [Header("UI")]
        public TMP_FontAsset Font;
        public TMP_FontAsset TitleFont;

        public AudioClip Sound(string name)
        {
            if (Sounds != null) foreach (var c in Sounds) if (c != null && c.name == name) return c;
            return null;
        }

        static AssetBank _instance;
        public static AssetBank I => _instance != null ? _instance : _instance = Resources.Load<AssetBank>("AssetBank");

        public ThemeAssets Theme(int index) => Themes[Mathf.Clamp(index, 0, Themes.Length - 1)];
    }
}
