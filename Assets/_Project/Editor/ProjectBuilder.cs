using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace MazeRunner.EditorTools
{
    /// <summary>
    /// Creates every generated asset of v2 (materials, fonts, post profile, AssetBank, Main scene, build settings).
    /// Idempotent: safe to run again after changing anything here.
    /// Batch: Unity -batchmode -quit -executeMethod MazeRunner.EditorTools.ProjectBuilder.BuildAll
    /// </summary>
    public static class ProjectBuilder
    {
        const string Root = "Assets/_Project";
        const string Tex = Root + "/Art/Textures/";
        const string Mats = Root + "/Art/Materials/";
        const string Fonts = Root + "/Art/Fonts/";
        const string ScenePath = Root + "/Scenes/Main.unity";
        const string BankPath = Root + "/Resources/AssetBank.asset";

        [MenuItem("MazeRunner/Build All Generated Assets")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(Mats);
            Directory.CreateDirectory(Root + "/Resources");
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Art/Post");

            ConfigureTextures();
            ConfigureSizeBudget();
            var bank = AssetDatabase.LoadAssetAtPath<AssetBank>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<AssetBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            _stone = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Stone.shader");
            var creature = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Creature.shader");
            bank.Leaf = Mat("Leaf", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Leaf.shader"), m => { });
            bank.WallShadow = Mat("WallShadow", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/WallShadow.shader"), m => { });
            bank.Puff = Mat("Puff", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Puff.shader"), m => { });
            bank.Themes = new[]
            {
                new ThemeAssets
                {
                    Id = "stone",
                    WallSide = StoneMat("Stone_WallSide", "Bricks076C", new Color(0.86f, 0.87f, 0.84f), 0.30f, 0.15f, 0f, 1.2f, 0.7f),
                    WallTop  = StoneMat("Stone_WallTop", "Moss002", new Color(0.60f, 0.74f, 0.50f), 0.12f, 0.08f, 0f, 1f, 0.9f),
                    Floor    = StoneMat("Stone_Floor", "PavingStones138", new Color(0.84f, 0.83f, 0.80f), 0.36f, 0.24f, 0.75f, 1.2f, 0.8f),
                    Ground   = StoneMat("Stone_Ground", "Moss002", new Color(0.20f, 0.25f, 0.18f), 0.1f, 0.05f, 0f, 1f, 1f),
                    Ambient = new Color(0.20f, 0.22f, 0.28f),
                    AmbientSky = new Color(0.38f, 0.43f, 0.54f), AmbientGround = new Color(0.22f, 0.23f, 0.25f),
                    Moon = new Color(0.60f, 0.69f, 0.92f), MoonIntensity = 0.52f, MoonDir = new Vector3(0.62f, 0.80f, 0.36f),
                    Torch = new Color(1f, 0.70f, 0.40f),
                    Exit = new Color(0.35f, 1f, 0.72f),
                    Mist = new Color(0.72f, 0.77f, 0.84f), MistAmount = 0.42f, Fog = new Color(0.10f, 0.13f, 0.19f),
                    Dust = new Color(0.62f, 0.60f, 0.55f), Mote = new Color(0.75f, 0.85f, 1f), Rubble = new Color(0.27f, 0.28f, 0.26f),
                    Wind = new Vector3(0.25f, -0.05f, 0.1f), Storm = true,
                    EnemyTint = new Color(0.75f, 0.70f, 0.70f), EnemyTex = SpiderTex("BlackWidow Color"), EnemyRim = new Color(0.16f, 0.22f, 0.36f),
                    Background = new Color(0.10f, 0.13f, 0.19f),
                },
                new ThemeAssets
                {
                    Id = "sewer",
                    WallSide = StoneMat("Sewer_WallSide", "Bricks097", new Color(0.66f, 0.64f, 0.60f), 0.5f, 0.5f, 0f, 1.1f, 0.9f),
                    WallTop  = StoneMat("Sewer_WallTop", "Concrete042A", new Color(0.62f, 0.66f, 0.64f), 0.35f, 0.2f, 0f, 0.6f, 0.9f),
                    Floor    = StoneMat("Sewer_Floor", "Concrete031", new Color(0.46f, 0.54f, 0.58f), 0.55f, 0.6f, 1f, 1f, 0.8f),
                    Ground   = StoneMat("Sewer_Ground", "Concrete042A", new Color(0.12f, 0.15f, 0.16f), 0.3f, 0.2f, 0f, 1f, 1f),
                    Ambient = new Color(0.17f, 0.21f, 0.22f),
                    AmbientSky = new Color(0.32f, 0.42f, 0.42f), AmbientGround = new Color(0.18f, 0.24f, 0.23f),
                    Moon = new Color(0.50f, 0.82f, 0.74f), MoonIntensity = 0.42f, MoonDir = new Vector3(-0.45f, 0.85f, 0.42f),
                    Torch = new Color(1f, 0.68f, 0.34f),
                    Exit = new Color(0.45f, 0.82f, 1f),
                    Mist = new Color(0.52f, 0.72f, 0.60f), MistAmount = 0.85f, Fog = new Color(0.06f, 0.11f, 0.10f),
                    Dust = new Color(0.50f, 0.54f, 0.50f), Mote = new Color(0.7f, 1f, 0.9f), Rubble = new Color(0.22f, 0.20f, 0.18f),
                    Wind = new Vector3(0f, -2.6f, 0f),
                    EnemyTint = new Color(0.42f, 0.50f, 0.36f), EnemyTex = SpiderTex("SandSpiser Color"), EnemyRim = new Color(0.10f, 0.26f, 0.22f),
                    Background = new Color(0.06f, 0.11f, 0.10f),
                },
                new ThemeAssets
                {
                    Id = "sands",
                    WallSide = StoneMat("Sands_WallSide", "Bricks084", new Color(0.95f, 0.82f, 0.64f), 0.2f, 0.12f, 0f, 1.2f, 0.6f),
                    WallTop  = StoneMat("Sands_WallTop", "Ground080", new Color(0.92f, 0.80f, 0.60f), 0.1f, 0.05f, 0f, 0.35f, 0.7f),
                    Floor    = StoneMat("Sands_Floor", "Tiles139", new Color(0.86f, 0.72f, 0.52f), 0.28f, 0.2f, 0f, 1.1f, 0.8f),
                    Ground   = StoneMat("Sands_Ground", "Ground080", new Color(0.42f, 0.32f, 0.22f), 0.1f, 0.05f, 0f, 0.35f, 0.8f),
                    Ambient = new Color(0.25f, 0.20f, 0.16f),
                    AmbientSky = new Color(0.38f, 0.38f, 0.50f), AmbientGround = new Color(0.29f, 0.22f, 0.18f),
                    Moon = new Color(1f, 0.78f, 0.56f), MoonIntensity = 0.5f, MoonDir = new Vector3(0.75f, 0.70f, -0.28f),
                    Torch = new Color(1f, 0.58f, 0.24f),
                    Exit = new Color(0.40f, 1f, 0.88f),
                    Mist = new Color(0.86f, 0.66f, 0.44f), MistAmount = 0.6f, Fog = new Color(0.17f, 0.12f, 0.09f),
                    Dust = new Color(0.78f, 0.62f, 0.42f), Mote = new Color(1f, 0.8f, 0.55f), Rubble = new Color(0.42f, 0.32f, 0.21f),
                    Wind = new Vector3(4.2f, -0.1f, 1.1f),
                    EnemyTint = new Color(0.85f, 0.70f, 0.52f), EnemyTex = SpiderTex("SandSpiser Color"), EnemyRim = new Color(0.26f, 0.17f, 0.10f),
                    Background = new Color(0.17f, 0.12f, 0.09f),
                },
                new ThemeAssets
                {
                    Id = "clock",
                    WallSide = StoneMat("Clock_WallSide", "MetalPlates006", new Color(1.25f, 1.12f, 0.96f), 0.55f, 0.55f, 0f, 1.1f, 0.8f),
                    WallTop  = StoneMat("Clock_WallTop", "Concrete042A", new Color(1.15f, 0.84f, 0.46f), 0.45f, 0.4f, 0f, 0.5f, 0.8f),
                    Floor    = StoneMat("Clock_Floor", "PavingStones138", new Color(0.66f, 0.66f, 0.74f), 0.42f, 0.35f, 0.3f, 1.1f, 0.8f),
                    Ground   = StoneMat("Clock_Ground", "Concrete042A", new Color(0.14f, 0.14f, 0.17f), 0.3f, 0.2f, 0f, 1f, 1f),
                    Disc     = StoneMat("Clock_Disc", "MetalPlates004", new Color(1.05f, 0.80f, 0.52f), 0.6f, 0.6f, 0f, 1.2f, 0.7f),
                    Ambient = new Color(0.21f, 0.20f, 0.24f),
                    AmbientSky = new Color(0.44f, 0.44f, 0.54f), AmbientGround = new Color(0.28f, 0.26f, 0.25f),
                    Moon = new Color(0.72f, 0.74f, 0.96f), MoonIntensity = 0.52f, MoonDir = new Vector3(-0.58f, 0.80f, 0.40f),
                    Torch = new Color(1f, 0.66f, 0.34f),
                    Exit = new Color(0.55f, 0.90f, 1f), Accent = new Color(1f, 0.62f, 0.20f),
                    Mist = new Color(0.74f, 0.70f, 0.70f), MistAmount = 0.5f, Fog = new Color(0.11f, 0.10f, 0.14f),
                    Dust = new Color(0.60f, 0.54f, 0.46f), Mote = new Color(1f, 0.75f, 0.4f), Rubble = new Color(0.30f, 0.25f, 0.20f),
                    Wind = new Vector3(0.1f, 0.9f, 0f),
                    EnemyTint = new Color(0.95f, 0.72f, 0.42f), EnemyTex = SpiderTex("BlackWidow Color"), EnemyRim = new Color(0.34f, 0.24f, 0.12f),
                    Background = new Color(0.11f, 0.10f, 0.14f),
                },
            };

            bank.ShardMat = GemMat("Shard", new Color(0.10f, 0.62f, 1f), 0.75f, 0f);
            bank.KeyMat = GemMat("Key", new Color(1f, 0.55f, 0.08f), 0.75f, 1f);
            bank.HourglassMat = GemMat("Hourglass", new Color(1f, 0.52f, 0.12f), 0.42f, 1f);
            bank.HourglassGlass = GemMat("HourglassGlass", new Color(1f, 0.80f, 0.42f), 0.95f, 0f);
            bank.CrystalMat = GemMat("Crystal", new Color(0.32f, 0.42f, 1f), 0.75f, 0f);
            bank.PlayerMat = Mat("Runner", creature, m =>
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Arissa_Color.jpg"));
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Arissa_Normal.jpg"));
                m.SetColor("_BaseColor", new Color(1.55f, 1.5f, 1.45f)); m.SetFloat("_Gloss", 0.38f); m.SetFloat("_Spec", 0.22f);
                m.SetColor("_Rim", new Color(0.20f, 0.26f, 0.38f)); m.SetFloat("_Lift", 0.09f);
            });
            bank.GateMat = Mat("Gate", lit, m => { m.SetColor("_BaseColor", new Color(0.18f, 0.17f, 0.16f)); m.SetFloat("_Metallic", 0.85f); m.SetFloat("_Smoothness", 0.45f); });

            bank.EnemyMat = Mat("Enemy", creature, m =>
            {
                m.SetTexture("_BaseMap", SpiderTex("SandSpiser Color"));
                m.SetTexture("_BumpMap", SpiderTex("Spider Norms"));
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Gloss", 0.62f);
            });

            var glowShader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Glow.shader");
            bank.Glow = Mat("Glow", glowShader, m => m.SetColor("_Color", Color.white));

            bank.Player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StarterAssets/ThirdPersonController/Prefabs/Player_Arissa.prefab");
            bank.Spider = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/External/Spiders/SandSpider.prefab");
            bank.SpiderWalk = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/External/Spiders/SpiderWalk.anim");
            bank.SpiderIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/External/Spiders/SpiderIdle.anim");
            bank.Hourglass = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/External/Artifacts/hourglass.fbx");
            bank.Crystal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/External/Artifacts/crystal.fbx");
            bank.Ambience = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Art/External/Audio/dungeon_ambience.wav");
            bank.Shift = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Art/External/Audio/stone_sliding.wav");
            bank.Growl = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Art/External/Audio/creature_growl.wav");
            bank.Sounds = System.Array.ConvertAll(AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Art/Audio" }), g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)));
            bank.SpiderAttack = LegacyClip("Assets/Spiders/Animations/Attack1.anim", "Assets/_Project/Art/External/Spiders/SpiderAttack.anim");

            bank.Font = FontAsset("PTSans-Bold");
            bank.TitleFont = FontAsset("RussoOne-Regular");
            bank.Profile = PostProfile();

            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();

            BuildScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[MR] ProjectBuilder.BuildAll done");
        }

        static Shader _stone;

        static Texture2D SpiderTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Spiders/Textures/{name}.png");

        /// <summary>The spider plays clips through the legacy Animation component; the asset ships Mecanim ones.</summary>
        static AnimationClip LegacyClip(string source, string target)
        {
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(source);
            if (src == null) return null;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(target);
            if (clip == null)
            {
                clip = Object.Instantiate(src);
                clip.legacy = true; clip.wrapMode = WrapMode.Loop;
                AssetDatabase.CreateAsset(clip, target);
            }
            return clip;
        }

        static Material StoneMat(string name, string tex, Color tint, float gloss, float spec, float wet, float bump, float grime) => Mat(name, _stone, m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + tex + "_Color.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + tex + "_Normal.jpg"));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Gloss", gloss); m.SetFloat("_Spec", spec); m.SetFloat("_Wet", wet); m.SetFloat("_BumpScale", bump); m.SetFloat("_Grime", grime);
            m.shaderKeywords = System.Array.Empty<string>();
        });

        // ── textures & materials ────────────────────────────────────────────────
        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Art/Textures" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                bool normal = path.EndsWith("_Normal.jpg");
                bool changed = false;
                if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; changed = true; }
                if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; changed = true; }
                if (imp.anisoLevel != 4) { imp.anisoLevel = 4; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
        }

        /// <summary>Keeps the APK small: compressed audio, tiny textures for the spider (its materials are replaced at runtime).</summary>
        static void ConfigureSizeBudget()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Art/External/Audio", Root + "/Art/Audio" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                var set = imp.defaultSampleSettings;
                if (path.Contains("/Music/")) { ConfigureMusic(imp); continue; }
                bool loop = path.Contains("ambience") || path.EndsWith("/wind.wav");
                var want = new AudioImporterSampleSettings
                {
                    compressionFormat = AudioCompressionFormat.Vorbis,
                    quality = 0.45f,
                    loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory,
                    sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
                    sampleRateOverride = 22050,
                    preloadAudioData = !loop,
                };
                if (set.compressionFormat != want.compressionFormat || set.loadType != want.loadType || !imp.forceToMono || set.sampleRateOverride != 22050)
                {
                    imp.forceToMono = true;
                    imp.defaultSampleSettings = want;
                    imp.SaveAndReimport();
                }
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Spiders/Textures" }))
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                // The kill shot looks it in the eyes: colour and normals need detail, the unused roughness maps do not.
                bool normal = imp.assetPath.Contains("Norms");
                int size = imp.assetPath.Contains("Roughness") ? 32 : 512;
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.maxTextureSize != size || imp.textureType != type) { imp.maxTextureSize = size; imp.textureType = type; imp.SaveAndReimport(); }
            }
        }

        static Material Mat(string name, Shader shader, System.Action<Material> setup)
        {
            string path = Mats + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            setup(m);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GemMat(string name, Color color, float glow, float metal) => Mat(name, AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Gem.shader"), m =>
        {
            m.SetColor("_Color", color); m.SetFloat("_Glow", glow); m.SetFloat("_Metal", metal);
            m.shaderKeywords = System.Array.Empty<string>();
        });

        // ── fonts ───────────────────────────────────────────────────────────────
        const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·—–«»…№" +
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяІіЇїЄєҐґ";

        static TMP_FontAsset FontAsset(string file)
        {
            string path = Fonts + file + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(Fonts + file + ".ttf");
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = file + " SDF";
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTextures[0].name = file + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = file + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.TryAddCharacters(Charset, out var missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[MR] font {file} missing glyphs: {missing}");
            // Pages created while pre-populating must be saved too.
            foreach (var t in fa.atlasTextures)
                if (t != null && !AssetDatabase.Contains(t)) { t.name = file + " Atlas+"; AssetDatabase.AddObjectToAsset(t, fa); }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        // ── post processing ─────────────────────────────────────────────────────
        static VolumeProfile PostProfile()
        {
            string path = Root + "/Art/Post/GameProfile.asset";
            var old = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);

            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.15f);
            bloom.scatter.Override(0.62f);
            bloom.highQualityFiltering.Override(false);

            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = p.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.7f);
            color.contrast.Override(14f);
            color.saturation.Override(8f);

            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.32f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(Color.black);

            // Neutral here, animated by ScreenFx at runtime: being in the profile keeps their shader variants in the build.
            p.Add<ChromaticAberration>(true).intensity.Override(0.05f);
            p.Add<LensDistortion>(true).intensity.Override(-0.01f);

            foreach (var c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            EditorUtility.SetDirty(p);
            return p;
        }

        // ── scene & settings ────────────────────────────────────────────────────
        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("App").AddComponent<App>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>Layers must start on the same sample: kept compressed in memory, never streamed.</summary>
        static void ConfigureMusic(AudioImporter imp)
        {
            var s = imp.defaultSampleSettings;
            if (s.compressionFormat == AudioCompressionFormat.Vorbis && s.loadType == AudioClipLoadType.CompressedInMemory && Mathf.Abs(s.quality - 0.5f) < 0.01f && s.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate && !imp.forceToMono) return;
            s.compressionFormat = AudioCompressionFormat.Vorbis; s.loadType = AudioClipLoadType.CompressedInMemory; s.quality = 0.5f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; s.preloadAudioData = true;
            imp.forceToMono = false; imp.defaultSampleSettings = s; imp.SaveAndReimport();
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.productName = "The Maze";
            // 32-bit too: many budget phones run 32-bit Android and reject arm64-only packages as "invalid".
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.bundleVersion = "1.4.0";
            // Google Play has versionCode 21 (v1.0.0); every upload must be higher.
            if (PlayerSettings.Android.bundleVersionCode < 24) PlayerSettings.Android.bundleVersionCode = 24;

            const string iconPath = Root + "/Art/Icon.png";
            var imp = (TextureImporter)AssetImporter.GetAtPath(iconPath);
            if (imp != null && (imp.maxTextureSize != 1024 || imp.mipmapEnabled))
            {
                imp.maxTextureSize = 1024; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (icon != null)
            {
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                var sizes = PlayerSettings.GetIconSizes(UnityEditor.Build.NamedBuildTarget.Android, IconKind.Any);
                var arr = new Texture2D[sizes.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = icon;
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Android, arr, IconKind.Any);
            }
        }
    }
}
