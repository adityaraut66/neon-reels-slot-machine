using System;
using System.Collections.Generic;
using System.IO;
using SlotGame.Audio;
using SlotGame.Core;
using SlotGame.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.EditorTools
{
    /// <summary>
    /// Reproducible project setup. Running <see cref="BuildAll"/> (menu: Slot Game > Rebuild Main Scene)
    /// performs every "art pipeline" step from code so the repository can be regenerated from the
    /// raw art, audio and scripts without any manual Inspector work:
    ///
    ///   1. import settings for every sprite (sprite mode, 100 PPU, uncompressed, 9-slice borders)
    ///      and every audio clip (PCM, decompress on load, mono);
    ///   2. the SlotConfig asset (Assets/Config/SlotGameConfig.asset) with symbols + icons;
    ///   3. the CoinFx / SparkleFx / Reel prefabs (Assets/Prefabs);
    ///   4. the legacy BannerPop animation clip (Assets/Animations);
    ///   5. the complete Main scene (Assets/Scenes/Main.unity) with the whole UI hierarchy and
    ///      every component wired up, added to the build settings.
    ///
    /// The scene-building code is split across partial class files:
    ///   SlotGameSceneBuilder.Canvas.cs  - canvas, background, cabinet, reels, paylines, banner
    ///   SlotGameSceneBuilder.Hud.cs     - HUD columns, status ticker, popup dialogs
    /// </summary>
    public static partial class SlotGameSceneBuilder
    {
        public const string ArtDir = "Assets/Art/Slot Machine/";
        public const string ProvidedDir = "Assets/UI/Sprites/Provided/";
        public const string GeneratedDir = "Assets/UI/Sprites/Generated/";
        public const string SoundDir = "Assets/Sounds/";
        public const string ConfigPath = "Assets/Config/SlotGameConfig.asset";
        public const string PrefabDir = "Assets/Prefabs/";
        public const string AnimDir = "Assets/Animations/";
        public const string ScenePath = "Assets/Scenes/Main.unity";

        public const string CoinPrefabPath = PrefabDir + "CoinFx.prefab";
        public const string SparklePrefabPath = PrefabDir + "SparkleFx.prefab";
        public const string ReelPrefabPath = PrefabDir + "Reel.prefab";
        public const string BannerClipPath = AnimDir + "BannerPop.anim";

        /// <summary>All sprites used by the builder, loaded once in <see cref="LoadSprites"/>.</summary>
        internal static class Art
        {
            // Supplied art
            public static Sprite BgGradient, Machine1, Machine2, Machine3, Machine4, Machine5;
            public static Sprite SymbolSeven, SymbolCherry, SymbolBell, SymbolBar;

            // Supplied UI (single sprites sliced by Tools/slice_provided_buttons.py)
            public static Sprite Popup, MiddleBox;
            public static Sprite BtnCloseNormal, BtnCloseHighlighted, BtnClosePressed, BtnCloseDisabled;
            public static Sprite BtnLeftNormal, BtnLeftHighlighted, BtnLeftPressed, BtnLeftDisabled;
            public static Sprite BtnRightNormal, BtnRightHighlighted, BtnRightPressed, BtnRightDisabled;
            public static Sprite YesNormal, YesHighlighted, YesPressed;
            public static Sprite NoNormal, NoHighlighted, NoPressed;

            // Generated UI
            public static Sprite PanelGlass, PillGlass, ChipPill, PaylineBar, GlowRadial, Vignette, ReelBlur, Coin, Sparkle, BannerRibbon;
        }

        internal static Sprite SpritePillChip => Art.ChipPill;

        [MenuItem("Slot Game/Rebuild Main Scene")]
        public static void RebuildFromMenu()
        {
            BuildAll();
            Debug.Log("[SlotGame] Main scene rebuilt successfully.");
        }

        /// <summary>Entry point used by the CLI: rebuilds assets, prefabs, clip and scene.</summary>
        public static void BuildAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EnsureFolder("Assets/Config");
            EnsureFolder(PrefabDir.TrimEnd('/'));
            EnsureFolder(AnimDir.TrimEnd('/'));
            EnsureFolder("Assets/Scenes");

            ConfigureAllImports();
            LoadSprites();

            SlotConfig config = CreateOrUpdateConfigAsset();

            GameObject coinPrefab = BuildParticlePrefab("CoinFx.prefab", Art.Coin);
            GameObject sparklePrefab = BuildParticlePrefab("SparkleFx.prefab", Art.Sparkle);
            GameObject reelPrefab = BuildReelPrefab();
            AnimationClip bannerClip = BuildBannerClip();

            BuildMainScene(config, reelPrefab, coinPrefab, sparklePrefab, bannerClip);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ folders & imports

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void ConfigureAllImports()
        {
            // ---- supplied art (world / cabinet sprites, drawn 1:1 at the reference resolution) ----
            ConfigureSprite(ArtDir + "bg_gradient.png");
            for (int i = 1; i <= 5; i++)
            {
                ConfigureSprite(ArtDir + "slot-machine" + i + ".png");
            }

            for (int i = 1; i <= 4; i++)
            {
                ConfigureSprite(ArtDir + "slot-symbol" + i + ".png");
            }

            // ---- supplied UI: 9-slice borders are (left, bottom, right, top) in source pixels ----
            ConfigureSprite(ProvidedDir + "popup.png", new Vector4(140f, 140f, 140f, 140f));
            ConfigureSprite(ProvidedDir + "slot_machine_Middle_box.png", new Vector4(70f, 66f, 70f, 68f));

            // ---- generated UI ----
            ConfigureSprite(GeneratedDir + "panel_glass.png", new Vector4(40f, 40f, 40f, 40f));
            ConfigureSprite(GeneratedDir + "pill_glass.png", new Vector4(36f, 36f, 36f, 36f));
            ConfigureSprite(GeneratedDir + "chip_pill.png", new Vector4(26f, 26f, 26f, 26f));
            ConfigureSprite(GeneratedDir + "payline_bar.png", new Vector4(22f, 22f, 22f, 22f));
            ConfigureSprite(GeneratedDir + "glow_radial.png");
            ConfigureSprite(GeneratedDir + "vignette.png");
            ConfigureSprite(GeneratedDir + "reel_blur.png");
            ConfigureSprite(GeneratedDir + "coin.png");
            ConfigureSprite(GeneratedDir + "sparkle.png");
            ConfigureSprite(GeneratedDir + "banner_ribbon.png", new Vector4(50f, 50f, 50f, 50f));

            string[] slicedButtons =
            {
                "btn_close_normal", "btn_close_highlighted", "btn_close_pressed", "btn_close_disabled",
                "btn_left_normal", "btn_left_highlighted", "btn_left_pressed", "btn_left_disabled",
                "btn_right_normal", "btn_right_highlighted", "btn_right_pressed", "btn_right_disabled",
                "yes_normal", "yes_highlighted", "yes_pressed",
                "no_normal", "no_highlighted", "no_pressed"
            };
            foreach (string name in slicedButtons)
            {
                ConfigureSprite(GeneratedDir + name + ".png");
            }

            // ---- audio ----
            foreach (string clip in new[]
                     {
                         "reel_loop", "reel_stop", "reel_tick", "lever_pull", "button_click", "win_small", "win_big",
                         "jackpot", "free_spin", "gamble_win", "gamble_lose", "bailout", "coin_tick", "whoosh"
                     })
            {
                ConfigureAudio(SoundDir + clip + ".wav");
            }
        }

        /// <summary>
        /// Imports one texture as an uncompressed, bilinear, mip-less UI sprite with a FullRect mesh
        /// (required for 9-slicing). <paramref name="border"/> is (left, bottom, right, top) in pixels.
        /// </summary>
        private static void ConfigureSprite(string path, Vector4 border = default)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Sprite source is missing. Run the generators in Tools/ first.", path);
            }

            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }

            if (importer == null)
            {
                throw new InvalidOperationException("No TextureImporter found for " + path);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 1;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.isReadable = false;
            importer.sRGBTexture = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteBorder = border;
            settings.spriteExtrude = 1;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        /// <summary>Imports a WAV as mono, uncompressed PCM that is fully preloaded (ideal for short SFX in WebGL).</summary>
        private static void ConfigureAudio(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Audio source is missing. Run Tools/generate_audio.py first.", path);
            }

            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as AudioImporter;
            }

            if (importer == null)
            {
                throw new InvalidOperationException("No AudioImporter found for " + path);
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            importer.ambisonic = false;
            importer.SaveAndReimport();
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException("Failed to load sprite at " + path);
            }

            return sprite;
        }

        private static void LoadSprites()
        {
            Art.BgGradient = LoadSprite(ArtDir + "bg_gradient.png");
            Art.Machine1 = LoadSprite(ArtDir + "slot-machine1.png");
            Art.Machine2 = LoadSprite(ArtDir + "slot-machine2.png");
            Art.Machine3 = LoadSprite(ArtDir + "slot-machine3.png");
            Art.Machine4 = LoadSprite(ArtDir + "slot-machine4.png");
            Art.Machine5 = LoadSprite(ArtDir + "slot-machine5.png");
            Art.SymbolSeven = LoadSprite(ArtDir + "slot-symbol1.png");
            Art.SymbolCherry = LoadSprite(ArtDir + "slot-symbol2.png");
            Art.SymbolBell = LoadSprite(ArtDir + "slot-symbol3.png");
            Art.SymbolBar = LoadSprite(ArtDir + "slot-symbol4.png");

            Art.Popup = LoadSprite(ProvidedDir + "popup.png");
            Art.MiddleBox = LoadSprite(ProvidedDir + "slot_machine_Middle_box.png");

            Art.BtnCloseNormal = LoadSprite(GeneratedDir + "btn_close_normal.png");
            Art.BtnCloseHighlighted = LoadSprite(GeneratedDir + "btn_close_highlighted.png");
            Art.BtnClosePressed = LoadSprite(GeneratedDir + "btn_close_pressed.png");
            Art.BtnCloseDisabled = LoadSprite(GeneratedDir + "btn_close_disabled.png");
            Art.BtnLeftNormal = LoadSprite(GeneratedDir + "btn_left_normal.png");
            Art.BtnLeftHighlighted = LoadSprite(GeneratedDir + "btn_left_highlighted.png");
            Art.BtnLeftPressed = LoadSprite(GeneratedDir + "btn_left_pressed.png");
            Art.BtnLeftDisabled = LoadSprite(GeneratedDir + "btn_left_disabled.png");
            Art.BtnRightNormal = LoadSprite(GeneratedDir + "btn_right_normal.png");
            Art.BtnRightHighlighted = LoadSprite(GeneratedDir + "btn_right_highlighted.png");
            Art.BtnRightPressed = LoadSprite(GeneratedDir + "btn_right_pressed.png");
            Art.BtnRightDisabled = LoadSprite(GeneratedDir + "btn_right_disabled.png");
            Art.YesNormal = LoadSprite(GeneratedDir + "yes_normal.png");
            Art.YesHighlighted = LoadSprite(GeneratedDir + "yes_highlighted.png");
            Art.YesPressed = LoadSprite(GeneratedDir + "yes_pressed.png");
            Art.NoNormal = LoadSprite(GeneratedDir + "no_normal.png");
            Art.NoHighlighted = LoadSprite(GeneratedDir + "no_highlighted.png");
            Art.NoPressed = LoadSprite(GeneratedDir + "no_pressed.png");

            Art.PanelGlass = LoadSprite(GeneratedDir + "panel_glass.png");
            Art.PillGlass = LoadSprite(GeneratedDir + "pill_glass.png");
            Art.ChipPill = LoadSprite(GeneratedDir + "chip_pill.png");
            Art.PaylineBar = LoadSprite(GeneratedDir + "payline_bar.png");
            Art.GlowRadial = LoadSprite(GeneratedDir + "glow_radial.png");
            Art.Vignette = LoadSprite(GeneratedDir + "vignette.png");
            Art.ReelBlur = LoadSprite(GeneratedDir + "reel_blur.png");
            Art.Coin = LoadSprite(GeneratedDir + "coin.png");
            Art.Sparkle = LoadSprite(GeneratedDir + "sparkle.png");
            Art.BannerRibbon = LoadSprite(GeneratedDir + "banner_ribbon.png");
        }

        private static AudioClip LoadClip(string name)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + name + ".wav");
            if (clip == null)
            {
                throw new InvalidOperationException("Failed to load audio clip " + name);
            }

            return clip;
        }

        // ------------------------------------------------------------------ config asset

        private static SlotConfig CreateOrUpdateConfigAsset()
        {
            SlotConfig config = AssetDatabase.LoadAssetAtPath<SlotConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SlotConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            config.ApplyDefaults();

            // The supplied symbol art is numbered differently from our enum, so map explicitly:
            // slot-symbol1 = Seven, slot-symbol2 = Cherries, slot-symbol3 = Bell, slot-symbol4 = BAR.
            foreach (SymbolDefinition definition in config.symbols)
            {
                switch (definition.symbol)
                {
                    case SlotSymbol.Cherry: definition.icon = Art.SymbolCherry; break;
                    case SlotSymbol.Bell: definition.icon = Art.SymbolBell; break;
                    case SlotSymbol.Bar: definition.icon = Art.SymbolBar; break;
                    case SlotSymbol.Seven: definition.icon = Art.SymbolSeven; break;
                }
            }

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        // ------------------------------------------------------------------ audio object

        private static AudioManager BuildAudioManagerObject()
        {
            // Built in the scene directly (not as a prefab) because there is exactly one per scene.
            var go = new GameObject("AudioManager");
            var audio = go.AddComponent<AudioManager>();
            audio.reelLoop = LoadClip("reel_loop");
            audio.reelStop = LoadClip("reel_stop");
            audio.reelTick = LoadClip("reel_tick");
            audio.leverPull = LoadClip("lever_pull");
            audio.buttonClick = LoadClip("button_click");
            audio.winSmall = LoadClip("win_small");
            audio.winBig = LoadClip("win_big");
            audio.jackpot = LoadClip("jackpot");
            audio.freeSpin = LoadClip("free_spin");
            audio.gambleWin = LoadClip("gamble_win");
            audio.gambleLose = LoadClip("gamble_lose");
            audio.bailout = LoadClip("bailout");
            audio.coinTick = LoadClip("coin_tick");
            audio.whoosh = LoadClip("whoosh");
            audio.backgroundMusic = null; // no music was supplied; the mix supports one if added later
            return audio;
        }

        // ------------------------------------------------------------------ prefabs

        private static GameObject SaveAndLoadPrefab(GameObject temp, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            UnityEngine.Object.DestroyImmediate(temp);
            if (prefab == null)
            {
                throw new InvalidOperationException("Failed to save prefab " + path);
            }

            return prefab;
        }

        /// <summary>Image-only particle prefab (the FxController pools instances of it at runtime).</summary>
        private static GameObject BuildParticlePrefab(string fileName, Sprite sprite)
        {
            string path = PrefabDir + fileName;
            var go = new GameObject(Path.GetFileNameWithoutExtension(fileName), typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(54f, 54f);
            Image image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.type = Image.Type.Simple;
            return SaveAndLoadPrefab(go, path);
        }

        /// <summary>
        /// Reel window prefab: a 108 x 210 RectMask2D viewport matching the exact glass opening of
        /// the supplied cabinet art (art y 246..456). It is split into three 108 x 70 row cells
        /// (ReelView builds them at runtime, one RectMask2D each) so every symbol is drawn at most
        /// 70 units tall and stays inside its own row - symbols scroll row by row and can never
        /// overlap each other. A 108 x 210 blur overlay sits on top while the reel is moving.
        /// </summary>
        private static GameObject BuildReelPrefab()
        {
            var root = new GameObject("Reel", typeof(RectTransform));
            root.layer = 5;
            RectTransform rootRt = (RectTransform)root.transform;
            rootRt.anchorMin = new Vector2(0f, 1f);
            rootRt.anchorMax = new Vector2(0f, 1f);
            rootRt.pivot = new Vector2(0f, 1f);
            rootRt.sizeDelta = new Vector2(108f, 210f);
            rootRt.anchoredPosition = Vector2.zero;
            root.AddComponent<RectMask2D>();
            ReelView view = root.AddComponent<ReelView>();

            Color glowTint = new Color(1f, 0.82f, 0.28f, 0f);
            Image glowTop = UiKit.CreateCenteredImage("Glow_Top", rootRt, Art.GlowRadial, 54f, 45f, 110f, 70f, glowTint);
            Image glowMiddle = UiKit.CreateCenteredImage("Glow_Middle", rootRt, Art.GlowRadial, 54f, 105f, 110f, 70f, glowTint);
            Image glowBottom = UiKit.CreateCenteredImage("Glow_Bottom", rootRt, Art.GlowRadial, 54f, 165f, 110f, 70f, glowTint);
            glowTop.gameObject.SetActive(false);
            glowMiddle.gameObject.SetActive(false);
            glowBottom.gameObject.SetActive(false);

            RectTransform strip = UiKit.Create("Strip", rootRt).TopLeft(0f, 0f, 108f, 210f);

            Image blur = UiKit.CreateImage("Blur", rootRt, Art.ReelBlur, 0f, 0f, 108f, 210f, Color.white);
            blur.gameObject.SetActive(false);

            view.viewport = rootRt;
            view.strip = strip;
            view.blurOverlay = blur;
            view.rowGlows = new[] { glowTop, glowMiddle, glowBottom };
            view.symbolSize = 70f; // one symbol per 70-unit row: no overlap between rows
            // Indexed by (int)SlotSymbol: Cherry = 0, Bell = 1, Bar = 2, Seven = 3.
            view.symbolSprites = new[] { Art.SymbolCherry, Art.SymbolBell, Art.SymbolBar, Art.SymbolSeven };

            return SaveAndLoadPrefab(root, ReelPrefabPath);
        }

        // ------------------------------------------------------------------ animation clip

        /// <summary>
        /// Legacy animation clip used by FxController for the banner pop: scales the banner from
        /// 0.55x up to a 1.14x overshoot and settles at 1.0x. Legacy clips are not driven by an
        /// AnimatorController, so they work with no extra assets and are trivial to tweak here.
        /// </summary>
        private static AnimationClip BuildBannerClip()
        {
            if (File.Exists(BannerClipPath))
            {
                AssetDatabase.DeleteAsset(BannerClipPath);
            }

            var clip = new AnimationClip
            {
                name = "BannerPop",
                frameRate = 60f,
                legacy = true,
                wrapMode = WrapMode.ClampForever
            };

            Keyframe[] keys =
            {
                new Keyframe(0.00f, 0.55f),
                new Keyframe(0.16f, 1.14f),
                new Keyframe(0.26f, 0.96f),
                new Keyframe(0.34f, 1.03f),
                new Keyframe(0.42f, 1.00f)
            };

            foreach (string property in new[] { "localScale.x", "localScale.y", "localScale.z" })
            {
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                }

                clip.SetCurve(string.Empty, typeof(Transform), property, curve);
            }

            AssetDatabase.CreateAsset(clip, BannerClipPath);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(BannerClipPath);
        }

        // ------------------------------------------------------------------ TEMP marker
    }
}
