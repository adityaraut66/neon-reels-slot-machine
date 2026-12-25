using SlotGame.Audio;
using SlotGame.Core;
using SlotGame.Game;
using SlotGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SlotGame.EditorTools
{
    public static partial class SlotGameSceneBuilder
    {
        private sealed class MachineParts
        {
            public RectTransform root;
            public ReelView[] reels;
            public LeverView lever;
            public Image[] paylines;
        }

        private sealed class BannerParts
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image glow;
            public Text title;
            public Text amount;
        }

        private sealed class PopupParts
        {
            public PopupManager manager;
        }

        // ------------------------------------------------------------------ scene assembly

        private static void BuildMainScene(SlotConfig config, GameObject reelPrefab, GameObject coinPrefab, GameObject sparklePrefab, AnimationClip bannerClip)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // A camera is not needed to draw a Screen Space Overlay canvas, but the scene should
            // have one so the Game view (and any future world-space effects) render cleanly.
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.03f, 0.10f, 1f);
            camera.allowHDR = false;
            camera.allowMSAA = false;
            cameraGo.AddComponent<AudioListener>();

            // UI input: the project uses the Input System package only, so the EventSystem gets
            // the InputSystemUIInputModule (it assigns its default "UI" action map on enable).
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            // ---- Canvas (1920 x 1080 reference, scales with the window) ----
            var canvasGo = new GameObject("GameCanvas", typeof(RectTransform));
            canvasGo.layer = 5;
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Expand mode guarantees the canvas is never smaller than 1920 x 1080 in either
            // dimension, so the fixed-size Stage below always fits whatever the window aspect is.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;
            canvasGo.AddComponent<GraphicRaycaster>();
            RectTransform canvasRt = (RectTransform)canvasGo.transform;

            // Backdrop: supplied purple gradient + a soft generated vignette. These fill the whole
            // canvas (including any letterbox area on non-16:9 screens).
            UiKit.AddImage(UiKit.Create("Background", canvasRt).Stretch(), Art.BgGradient);
            UiKit.AddImage(UiKit.Create("Vignette", canvasRt).Stretch(), Art.Vignette, new Color(1f, 1f, 1f, 0.85f));

            // Stage: the 1920 x 1080 playfield, centred in the canvas. Everything else is laid out
            // inside this rect using design-space coordinates (origin = top-left, y down).
            RectTransform stageRt = UiKit.Create("Stage", canvasRt);
            stageRt.anchorMin = new Vector2(0.5f, 0.5f);
            stageRt.anchorMax = new Vector2(0.5f, 0.5f);
            stageRt.pivot = new Vector2(0.5f, 0.5f);
            stageRt.sizeDelta = new Vector2(1920f, 1080f);
            stageRt.anchoredPosition = Vector2.zero;

            // Layers are created strictly back-to-front; sibling order is draw order.
            // 1. Cabinet, reels, paylines and lever.
            MachineParts machine = BuildMachine(stageRt, reelPrefab);

            // 2. HUD columns and the status ticker on the tray.
            HudView hud = BuildHud(stageRt, config);

            // 3. Announcement banner (hidden until a win / feature fires).
            BannerParts banner = BuildBanner(stageRt, bannerClip);

            // 4. Particle layer: full-stage, pivot at the top-left so FxController's local-space
            //    positions match anchoredPosition of the pooled particles directly.
            RectTransform particleLayer = UiKit.Create("ParticleLayer", stageRt).Stretch();
            particleLayer.pivot = new Vector2(0f, 1f);

            // 5. Modal popups (dim scrim + paytable + YES/NO confirm).
            PopupParts popup = BuildPopups(stageRt, config);

            // ---- Audio + game logic ----
            AudioManager audio = BuildAudioManagerObject();

            FxController fx = canvasGo.AddComponent<FxController>();
            fx.machineRoot = machine.root;
            fx.particleLayer = particleLayer;
            fx.paylineBars = machine.paylines;
            fx.coinPrefab = coinPrefab;
            fx.sparklePrefab = sparklePrefab;
            fx.bannerRoot = banner.root;
            fx.bannerGroup = banner.group;
            fx.bannerGlow = banner.glow;
            fx.bannerTitle = banner.title;
            fx.bannerAmount = banner.amount;

            SlotGameController controller = canvasGo.AddComponent<SlotGameController>();
            controller.config = config;
            controller.reels = machine.reels;
            controller.lever = machine.lever;
            controller.hud = hud;
            controller.popups = popup.manager;
            controller.fx = fx;
            controller.audioManager = audio;
            hud.controller = controller;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ------------------------------------------------------------------ cabinet & reels

        /// <summary>
        /// Builds MachineRoot: the supplied 816 x 624 cabinet art scaled by 1.68 (so the three reel
        /// windows are 181 x 302 canvas units), with this child order, back to front:
        ///   Base (slot-machine1) -> Glass strips (slot-machine5) -> Reels -> Payline bars
        ///   -> Frame with window cut-outs (slot-machine4) -> Lever poses (slot-machine2 / 3).
        /// A RectMask2D on the root clips the sliding lever at the cabinet bounds.
        /// </summary>
        private static MachineParts BuildMachine(Transform canvasRt, GameObject reelPrefab)
        {
            const float scale = 1.68f;
            RectTransform root = UiKit.Create("MachineRoot", canvasRt).TopLeft(232f, 16f, 816f, 624f);
            root.localScale = new Vector3(scale, scale, 1f);
            root.gameObject.AddComponent<RectMask2D>();

            UiKit.AddImage(UiKit.Create("Base", root).Stretch(), Art.Machine1);
            UiKit.AddImage(UiKit.Create("GlassStrips", root).Stretch(), Art.Machine5);

            // Reel windows in art pixels (measured from the supplied frame's glass openings):
            // x = 229, 359, 489; y = 246; each 108 wide x 210 tall (three 70-unit rows centred on
            // the paylines at y = 291 / 351 / 411).
            RectTransform reelsLayer = UiKit.Create("Reels", root).Stretch();
            float[] windowX = { 229f, 359f, 489f };
            var reels = new ReelView[3];
            for (int i = 0; i < SymbolGrid.ReelCount; i++)
            {
                GameObject reelGo = (GameObject)PrefabUtility.InstantiatePrefab(reelPrefab, reelsLayer);
                reelGo.name = "Reel_" + i;
                ((RectTransform)reelGo.transform).TopLeft(windowX[i], 246f, 108f, 210f);
                reels[i] = reelGo.GetComponent<ReelView>();
            }

            UiKit.AddImage(UiKit.Create("Frame", root).Stretch(), Art.Machine4);

            // Payline highlight bars span all three windows and sit ON TOP of the frame (just
            // under the lever) so a winning line reads as one bold golden capsule running across
            // the whole reel area. They only switch on while a winning outcome is presented.
            RectTransform paylinesLayer = UiKit.Create("Paylines", root).Stretch();
            var paylines = new Image[3];
            for (int row = 0; row < SymbolGrid.RowCount; row++)
            {
                float centerY = 261f + 30f + row * 60f;
                paylines[row] = UiKit.CreateCenteredImage("Payline_" + row, paylinesLayer, Art.PaylineBar, 413f, centerY, 384f, 46f, Color.white, false, true, 1f);
                paylines[row].gameObject.SetActive(false);
            }

            // Lever: two supplied poses, stacked in the same 816 x 624 rect. LeverView slides the
            // "up" pose down by 268 art units and cross-fades into the "down" pose.
            Image leverUp = UiKit.AddImage(UiKit.Create("LeverUp", root).Stretch(), Art.Machine2);
            Image leverDown = UiKit.AddImage(UiKit.Create("LeverDown", root).Stretch(), Art.Machine3);
            LeverView lever = root.gameObject.AddComponent<LeverView>();
            lever.leverUp = (RectTransform)leverUp.transform;
            lever.leverUpImage = leverUp;
            lever.leverDown = (RectTransform)leverDown.transform;
            lever.leverDownImage = leverDown;
            lever.travel = 268f;

            return new MachineParts { root = root, reels = reels, lever = lever, paylines = paylines };
        }

        // ------------------------------------------------------------------ banner

        /// <summary>
        /// Centre-screen announcement banner: glow, big title and optional amount line. Hidden at
        /// start; FxController.ShowBanner() activates it, plays the legacy BannerPop clip (scale
        /// pop) and fades the CanvasGroup in/out.
        /// </summary>
        private static BannerParts BuildBanner(Transform canvasRt, AnimationClip bannerClip)
        {
            RectTransform root = UiKit.Create("Banner", canvasRt).Centered(960f, 545f, 1200f, 330f);

            Animation animation = root.gameObject.AddComponent<Animation>();
            animation.playAutomatically = false;
            animation.cullingType = AnimationCullingType.AlwaysAnimate;
            animation.wrapMode = WrapMode.ClampForever;
            animation.AddClip(bannerClip, "BannerPop");
            animation.clip = bannerClip;

            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;

            Image glow = UiKit.CreateCenteredImage("BannerGlow", root, Art.GlowRadial, 600f, 165f, 1180f, 330f, new Color(1f, 0.70f, 0.16f, 0.5f));
            // Dark indigo ribbon with a glowing gold rim: keeps the words readable over the bright reels.
            UiKit.CreateCenteredImage("BannerRibbon", root, Art.BannerRibbon, 600f, 164f, 1160f, 246f, Color.white, false, true, 1.0f);
            Text title = UiKit.CreateCenteredText(root, "BannerTitle", "JACKPOT!", 600f, 108f, 1180f, 140f, 104, UiKit.GoldBright);
            Shadow shadow = title.GetComponent<Shadow>();
            shadow.effectDistance = new Vector2(4f, -5f);
            shadow.effectColor = new Color(0.05f, 0f, 0.10f, 0.78f);
            Text amount = UiKit.CreateCenteredText(root, "BannerAmount", string.Empty, 600f, 222f, 1100f, 64f, 42, Color.white);

            root.gameObject.SetActive(false);
            return new BannerParts { root = root, group = group, glow = glow, title = title, amount = amount };
        }
    }
}
