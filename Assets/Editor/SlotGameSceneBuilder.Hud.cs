using SlotGame.Core;
using SlotGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.EditorTools
{
    public static partial class SlotGameSceneBuilder
    {
        // Column geometry (1920 x 1080 design space).
        private const float LeftX = 40f;
        private const float LeftW = 380f;
        private const float RightX = 1536f;
        private const float RightW = 352f;
        private const float RightCenterX = RightX + RightW * 0.5f; // 1712

        /// <summary>Round icon button with supplied 4-state art (close X, left arrow, right arrow).</summary>
        private static Button CreateIconButton(Transform parent, string name, Sprite normal, Sprite highlighted, Sprite pressed, Sprite disabled, float cx, float cy, float width, float height)
        {
            RectTransform rt = UiKit.Create(name, parent).Centered(cx, cy, width, height);
            Image image = UiKit.AddImage(rt, normal, Color.white, true);
            return UiKit.AddButton(rt, image, null, UiKit.SwapSprites(normal, highlighted, pressed, disabled), 1.08f, 0.93f);
        }

        /// <summary>YES / NO button with supplied 3-state art (the words are baked into the art).</summary>
        private static Button CreateConfirmSpriteButton(Transform parent, string name, Sprite normal, Sprite highlighted, Sprite pressed, float cx, float cy, float width, float height)
        {
            RectTransform rt = UiKit.Create(name, parent).Centered(cx, cy, width, height);
            Image image = UiKit.AddImage(rt, normal, Color.white, true);
            return UiKit.AddButton(rt, image, null, UiKit.SwapSprites(normal, highlighted, pressed, normal), 1.05f, 0.95f);
        }

        // ------------------------------------------------------------------ HUD

        /// <summary>
        /// Builds the HUD layer and returns its fully wired HudView. Every button listener is bound
        /// at runtime by HudView.Awake; here we only create the hierarchy, wire serialized fields
        /// and set the initial visual state so the scene looks finished even before Play.
        /// </summary>
        private static HudView BuildHud(Transform canvasRt, SlotConfig config)
        {
            RectTransform layer = UiKit.Create("HudLayer", canvasRt).Stretch();
            HudView hud = layer.gameObject.AddComponent<HudView>();
            Sprite panel = Art.PanelGlass;
            Sprite chip = Art.ChipPill;

            // ============================================================ LEFT COLUMN
            // ---- Credits ----
            RectTransform creditsPanel = UiKit.Create("CreditsPanel", layer).TopLeft(LeftX, 36f, LeftW, 148f);
            UiKit.AddImage(creditsPanel, panel, Color.white, false, true, 1.0f);
            UiKit.CreateText(creditsPanel, "Label", "CREDITS", 26f, 14f, 220f, 34f, 24, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(creditsPanel, "Caption", "PLAY MONEY", 190f, 18f, 164f, 26f, 15, UiKit.LavenderDim, TextAnchor.MiddleRight, FontStyle.Bold, false, false);
            hud.creditsText = UiKit.CreateCenteredText(creditsPanel, "CreditsValue", "1,000", 190f, 88f, 340f, 80f, 62, UiKit.Cream);

            // ---- Win ----
            RectTransform winPanel = UiKit.Create("WinPanel", layer).TopLeft(LeftX, 198f, LeftW, 128f);
            UiKit.AddImage(winPanel, panel, Color.white, false, true, 1.0f);
            UiKit.CreateText(winPanel, "Label", "WIN", 26f, 12f, 160f, 32f, 24, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(winPanel, "Caption", "THIS SPIN", 214f, 16f, 140f, 26f, 15, UiKit.LavenderDim, TextAnchor.MiddleRight, FontStyle.Bold, false, false);
            hud.winText = UiKit.CreateCenteredText(winPanel, "WinValue", "0", 190f, 88f, 330f, 72f, 54, UiKit.GoldBright);
            hud.winValueRoot = hud.winText.rectTransform;

            // ---- Progressive jackpot ----
            RectTransform jackpotPanel = UiKit.Create("JackpotPanel", layer).TopLeft(LeftX, 340f, LeftW, 156f);
            UiKit.AddImage(jackpotPanel, panel, Color.white, false, true, 1.0f);
            UiKit.CreateCenteredImage("Glow", jackpotPanel, Art.GlowRadial, 190f, 80f, 360f, 140f, new Color(1f, 0.78f, 0.25f, 0.20f));
            UiKit.CreateText(jackpotPanel, "Label", "JACKPOT", 26f, 12f, 190f, 32f, 24, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(jackpotPanel, "Caption", "GROWS EVERY SPIN", 170f, 16f, 184f, 26f, 14, UiKit.LavenderDim, TextAnchor.MiddleRight, FontStyle.Bold, false, false);
            hud.jackpotText = UiKit.CreateCenteredText(jackpotPanel, "JackpotValue", "1,000", 190f, 78f, 340f, 68f, 54, UiKit.Gold);
            hud.jackpotValueRoot = hud.jackpotText.rectTransform;
            UiKit.CreateText(jackpotPanel, "Rule", "3 SEVENS ON THE MIDDLE LINE", 20f, 118f, 340f, 26f, 16, UiKit.Cyan, TextAnchor.MiddleCenter);

            // ---- Free spins badge (hidden until the feature is active) ----
            RectTransform freeSpinsBadge = UiKit.Create("FreeSpinsBadge", layer).TopLeft(LeftX, 510f, LeftW, 104f);
            UiKit.AddImage(freeSpinsBadge, panel, new Color(0.72f, 0.88f, 1f, 1f), false, true, 1.0f);
            UiKit.CreateText(freeSpinsBadge, "Title", "FREE SPINS", 26f, 10f, 220f, 30f, 23, Color.white, TextAnchor.MiddleLeft);
            UiKit.CreateText(freeSpinsBadge, "Caption", "PLAYING AUTOMATICALLY", 160f, 14f, 196f, 24f, 13, new Color(0.90f, 0.97f, 1f, 0.92f), TextAnchor.MiddleRight, FontStyle.Bold, false, false);
            hud.freeSpinsCountText = UiKit.CreateText(freeSpinsBadge, "Count", "5", 24f, 40f, 96f, 56f, 48, Color.white, TextAnchor.MiddleCenter);
            hud.freeSpinsMultiplierText = UiKit.CreateText(freeSpinsBadge, "Multiplier", "ALL WINS ×2", 122f, 40f, 240f, 56f, 23, Color.white, TextAnchor.MiddleLeft);
            hud.freeSpinsBadge = freeSpinsBadge.gameObject;
            freeSpinsBadge.gameObject.SetActive(false);

            // ---- Payout legend (always visible quick reference built from the config asset) ----
            RectTransform legend = UiKit.Create("PayoutLegend", layer).TopLeft(LeftX, 630f, LeftW, 318f);
            UiKit.AddImage(legend, panel, Color.white, false, true, 1.0f);
            UiKit.CreateText(legend, "Title", "LINE PAYOUTS", 24f, 12f, 220f, 32f, 22, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(legend, "Caption", "PER LINE", 240f, 16f, 116f, 24f, 14, UiKit.LavenderDim, TextAnchor.MiddleRight, FontStyle.Bold, false, false);
            for (int i = 0; i < config.symbols.Length && i < 4; i++)
            {
                SymbolDefinition definition = config.symbols[i];
                float rowY = 52f + i * 49f;
                UiKit.CreateImage("Icon_" + definition.symbol, legend, definition.icon, 26f, rowY + 2f, 44f, 44f);
                UiKit.CreateText(legend, "Name_" + definition.symbol, definition.displayName, 82f, rowY, 120f, 48f, 19, UiKit.Cream, TextAnchor.MiddleLeft);
                string payoutText;
                Color payoutColor;
                switch (definition.symbol)
                {
                    case SlotSymbol.Cherry: payoutText = "×2 per line"; payoutColor = UiKit.Gold; break;
                    case SlotSymbol.Bell: payoutText = "×4 + FREE SPINS"; payoutColor = UiKit.Cyan; break;
                    case SlotSymbol.Bar: payoutText = "×4 per line"; payoutColor = UiKit.Gold; break;
                    default: payoutText = "×15 + JACKPOT"; payoutColor = UiKit.GoldBright; break;
                }

                UiKit.CreateText(legend, "Pay_" + definition.symbol, payoutText, 190f, rowY, 166f, 48f, 18, payoutColor, TextAnchor.MiddleRight);
            }

            UiKit.CreateText(legend, "Footnote", "3 matching symbols on any of the 3 horizontal paylines wins.", 24f, 256f, 332f, 46f, 16, UiKit.LavenderDim, TextAnchor.UpperLeft, FontStyle.Normal, true, false, 1.05f);

            // ============================================================ RIGHT COLUMN
            // ---- Bet panel ----
            RectTransform betPanel = UiKit.Create("BetPanel", layer).TopLeft(RightX, 36f, RightW, 232f);
            UiKit.AddImage(betPanel, panel, Color.white, false, true, 1.0f);
            UiKit.CreateText(betPanel, "Title", "BET PER SPIN", 24f, 12f, 200f, 30f, 23, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(betPanel, "Caption", "TOTAL STAKE", 214f, 16f, 114f, 24f, 13, UiKit.LavenderDim, TextAnchor.MiddleRight, FontStyle.Bold, false, false);

            hud.betPrevButton = CreateIconButton(betPanel, "BetPrev", Art.BtnLeftNormal, Art.BtnLeftHighlighted, Art.BtnLeftPressed, Art.BtnLeftDisabled, 52f, 94f, 58f, 58f);
            hud.betNextButton = CreateIconButton(betPanel, "BetNext", Art.BtnRightNormal, Art.BtnRightHighlighted, Art.BtnRightPressed, Art.BtnRightDisabled, 300f, 94f, 58f, 58f);

            RectTransform betPill = UiKit.Create("BetValuePill", betPanel).TopLeft(94f, 64f, 164f, 60f);
            UiKit.AddImage(betPill, Art.PillGlass, Color.white, false, true, 2.0f);
            hud.betText = UiKit.CreateText(betPill, "BetValue", "10 G", 0f, 0f, 164f, 60f, 32, UiKit.Cream);

            hud.betHintText = UiKit.CreateText(betPanel, "Hint", "Bet applies to all 3 paylines", 16f, 130f, 320f, 26f, 16, UiKit.LavenderDim, TextAnchor.MiddleCenter, FontStyle.Normal, false, false);

            hud.betChipButtons = new Button[3];
            hud.betChipBackgrounds = new Image[3];
            hud.betChipLabels = new Text[3];
            for (int i = 0; i < 3 && i < config.betOptions.Length; i++)
            {
                bool active = i == config.defaultBetIndex;
                RectTransform chipRt = UiKit.Create("BetChip_" + config.betOptions[i], betPanel).Centered(66f + i * 110f, 192f, 100f, 52f);
                Image chipBg = UiKit.AddImage(chipRt, chip, active ? HudView.Gold : HudView.ChipIdle, true, true, 1.0f);
                hud.betChipButtons[i] = UiKit.AddButton(chipRt, chipBg, null, null, 1.06f, 0.93f);
                hud.betChipBackgrounds[i] = chipBg;
                hud.betChipLabels[i] = UiKit.CreateText(chipRt, "Label", config.betOptions[i] + "G", 0f, 0f, 100f, 52f, 22, active ? HudView.Navy : HudView.Lavender, TextAnchor.MiddleCenter, FontStyle.Bold, false, false);
            }

            // ---- SPIN (big golden 9-sliced box from the supplied art) ----
            RectTransform spinRt = UiKit.Create("SpinButton", layer).Centered(RightCenterX, 356f, RightW, 148f);
            Image spinBg = UiKit.AddImage(spinRt, Art.MiddleBox, Color.white, true, true, 2.0f);
            hud.spinButton = UiKit.AddButton(spinRt, spinBg, null, null, 1.03f, 0.97f);
            hud.spinButtonImage = spinBg;
            hud.spinGlow = UiKit.CreateCenteredImage("SpinGlow", spinRt, Art.GlowRadial, 176f, 74f, 310f, 130f, new Color(1f, 0.72f, 0.25f, 0.22f));
            hud.spinLabel = UiKit.CreateText(spinRt, "SpinLabel", "SPIN", 0f, 0f, RightW, 148f, 58, UiKit.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);

            // ---- Autoplay ----
            hud.autoPlayButton = UiKit.CreatePillButton(layer, "AutoPlayButton", "AUTOPLAY: OFF", RightCenterX, 477f, RightW, 62f,
                UiKit.PurpleButton, new Color(0.42f, 0.45f, 0.90f, 1f), new Color(0.24f, 0.26f, 0.60f, 1f), 24, UiKit.Cream, out hud.autoPlayLabel, 1.03f);

            // ---- Gamble ----
            RectTransform gamblePanel = UiKit.Create("GamblePanel", layer).TopLeft(RightX, 522f, RightW, 150f);
            UiKit.AddImage(gamblePanel, panel, Color.white, false, true, 1.0f);
            UiKit.CreateText(gamblePanel, "Title", "GAMBLE", 24f, 10f, 150f, 28f, 22, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(gamblePanel, "Caption", "DOUBLE OR NOTHING", 170f, 14f, 158f, 22f, 12, UiKit.LavenderDim, TextAnchor.MiddleRight, FontStyle.Bold, false, false);
            hud.gambleInfoText = UiKit.CreateText(gamblePanel, "Info", "No win to gamble", 20f, 40f, 312f, 42f, 16, UiKit.Lavender, TextAnchor.UpperLeft, FontStyle.Normal, true, false, 1.05f);

            RectTransform gambleRt = UiKit.Create("GambleButton", gamblePanel).Centered(176f, 112f, 304f, 52f);
            Image gambleBg = UiKit.AddImage(gambleRt, chip, HudView.ChipDisabled, true, true, 1.0f);
            hud.gambleButton = UiKit.AddButton(gambleRt, gambleBg, null, null, 1.04f, 0.95f);
            hud.gambleButtonBackground = gambleBg;
            hud.gambleButtonLabel = UiKit.CreateText(gambleRt, "Label", "GAMBLE ×2", 0f, 0f, 304f, 52f, 24, new Color(0.72f, 0.74f, 0.90f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold, false, false);

            // ---- Utility buttons ----
            hud.paytableButton = UiKit.CreatePillButton(layer, "PaytableButton", "PAYTABLE", RightCenterX, 723f, RightW, 66f,
                new Color(0.92f, 0.74f, 0.32f, 1f), new Color(1f, 0.85f, 0.45f, 1f), new Color(0.72f, 0.58f, 0.28f, 1f), 26, UiKit.Navy, out _, 1.03f);

            hud.soundButton = UiKit.CreatePillButton(layer, "SoundButton", "SOUND: ON", RightCenterX, 800f, RightW, 60f,
                UiKit.PurpleButton, new Color(0.42f, 0.45f, 0.90f, 1f), new Color(0.24f, 0.26f, 0.60f, 1f), 22, UiKit.Cream, out hud.soundLabel, 1.03f);

            hud.resetButton = UiKit.CreatePillButton(layer, "ResetButton", "RESET", RightCenterX, 871f, RightW, 58f,
                UiKit.RedButton, new Color(0.68f, 0.36f, 0.52f, 1f), new Color(0.40f, 0.20f, 0.30f, 1f), 22, UiKit.Cream, out _, 1.03f);

            UiKit.CreateText(layer, "Disclaimer", "Play-money slot machine\nNo real money involved", RightX, 918f, RightW, 48f, 15, new Color(0.66f, 0.69f, 0.92f, 0.62f), TextAnchor.MiddleCenter, FontStyle.Normal, false, false, 1.05f);

            // ---- Status ticker on the cabinet's lower tray ----
            hud.statusText = UiKit.CreateText(layer, "StatusTicker", "Welcome! Press SPIN or hit SPACE to play.", 500f, 986f, 780f, 60f, 24, new Color(0.92f, 0.95f, 1f), TextAnchor.MiddleCenter);

            return hud;
        }

        // ------------------------------------------------------------------ popups

        /// <summary>
        /// Builds the modal layer. The PopupManager component lives on the always-active "Popups"
        /// host; "PopupContent" (scrim + both panels) starts inactive and is toggled by the manager.
        /// </summary>
        private static PopupParts BuildPopups(Transform canvasRt, SlotConfig config)
        {
            RectTransform host = UiKit.Create("Popups", canvasRt).Stretch();
            PopupManager manager = host.gameObject.AddComponent<PopupManager>();

            RectTransform popupRoot = UiKit.Create("PopupContent", host).Stretch();
            CanvasGroup rootGroup = popupRoot.gameObject.AddComponent<CanvasGroup>();
            rootGroup.alpha = 1f;
            rootGroup.interactable = true;
            rootGroup.blocksRaycasts = true;

            // ---- dimming scrim (clicking it cancels) ----
            RectTransform scrimRt = UiKit.Create("Scrim", popupRoot).Stretch();
            Image scrim = UiKit.AddImage(scrimRt, null, UiKit.Scrim, true);
            Button scrimButton = UiKit.AddButton(scrimRt, scrim, null, null, 1f, 1f, false);

            // ============================================================ PAYTABLE PANEL
            RectTransform paytable = UiKit.Create("PaytablePanel", popupRoot).Centered(960f, 540f, 1320f, 700f);
            UiKit.AddImage(paytable, Art.Popup, Color.white, true, true, 1.35f);

            // The supplied popup.png has a transparent margin (~62 canvas units at the 9-slice
            // scale used here), so the visible panel body spans roughly x 62..1258, y 53..651 of
            // this 1320 x 700 rect. All content below is inset to stay inside that body.
            UiKit.CreateText(paytable, "Title", "PAYTABLE", 0f, 62f, 1320f, 58f, 46, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.CreateText(paytable, "Subtitle", "3 matching symbols on any horizontal line wins", 0f, 120f, 1320f, 28f, 21, UiKit.Lavender, TextAnchor.MiddleCenter, FontStyle.Normal, false, false);

            // Left column: the four symbols and their line payouts (built from the config asset).
            UiKit.CreateText(paytable, "SymbolsHeader", "SYMBOL PAYOUTS", 92f, 160f, 420f, 28f, 20, UiKit.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < config.symbols.Length && i < 4; i++)
            {
                SymbolDefinition definition = config.symbols[i];
                float rowY = 196f + i * 64f;
                UiKit.CreateImage("Icon_" + definition.symbol, paytable, definition.icon, 92f, rowY, 58f, 58f);
                UiKit.CreateText(paytable, "Name_" + definition.symbol, definition.displayName, 168f, rowY - 2f, 460f, 30f, 25, UiKit.Cream, TextAnchor.MiddleLeft);
                string detail;
                switch (definition.symbol)
                {
                    case SlotSymbol.Cherry: detail = "3 on a line pay 2× your bet"; break;
                    case SlotSymbol.Bell: detail = "Pays 4× per line"; break;
                    case SlotSymbol.Bar: detail = "3 on a line pay 4× your bet"; break;
                    default: detail = "Pays 15× per line"; break;
                }

                UiKit.CreateText(paytable, "Detail_" + definition.symbol, detail, 168f, rowY + 29f, 470f, 26f, 18, UiKit.Lavender, TextAnchor.MiddleLeft, FontStyle.Normal, false, false);
            }

            UiKit.CreateText(paytable, "SpecialNote", "Middle line: 3 Bells award 5 free spins  •  3 Sevens win the JACKPOT", 92f, 462f, 560f, 28f, 17, UiKit.Cyan, TextAnchor.MiddleLeft);
            UiKit.CreateText(paytable, "SpecialNote2", "Free spins double every win (×2) and are played at the bet that triggered them.", 92f, 494f, 540f, 50f, 16, UiKit.LavenderDim, TextAnchor.UpperLeft, FontStyle.Normal, true, false, 1.05f);

            // Right column: bonus features.
            UiKit.CreateText(paytable, "BonusHeader", "BONUS FEATURES", 700f, 160f, 480f, 28f, 20, UiKit.Gold, TextAnchor.MiddleLeft);

            UiKit.CreateText(paytable, "FreeSpinsTitle", "FREE SPINS", 700f, 198f, 520f, 30f, 24, UiKit.Cyan, TextAnchor.MiddleLeft);
            UiKit.CreateText(paytable, "FreeSpinsBody",
                "3 Bells on the middle line award 5 free spins. Every win is doubled (×2) and the feature can retrigger. Free spins play automatically at your current bet.",
                700f, 230f, 530f, 80f, 18, UiKit.Lavender, TextAnchor.UpperLeft, FontStyle.Normal, true, false, 1.08f);

            UiKit.CreateText(paytable, "JackpotTitle", "PROGRESSIVE JACKPOT", 700f, 320f, 520f, 30f, 24, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.CreateText(paytable, "JackpotBody",
                "3 Sevens on the middle line win the whole pot (never multiplied). Every paid spin adds 3% of your bet to the pot, which restarts at 100 G after a win.",
                700f, 352f, 530f, 80f, 18, UiKit.Lavender, TextAnchor.UpperLeft, FontStyle.Normal, true, false, 1.08f);

            UiKit.CreateText(paytable, "GambleTitle", "DOUBLE OR NOTHING", 700f, 442f, 520f, 30f, 24, UiKit.GoldBright, TextAnchor.MiddleLeft);
            UiKit.CreateText(paytable, "GambleBody",
                "After a win, gamble it for a 50/50 chance to double — up to 3 rounds. Lose the gamble and the win is gone. Jackpots cannot be gambled.",
                700f, 474f, 530f, 80f, 18, UiKit.Lavender, TextAnchor.UpperLeft, FontStyle.Normal, true, false, 1.08f);

            UiKit.CreateText(paytable, "Footer", "Play money only  •  Payouts are multiples of your bet", 92f, 588f, 520f, 28f, 16, UiKit.LavenderDim, TextAnchor.MiddleLeft, FontStyle.Normal, false, false);

            Button paytableCloseButton = UiKit.CreatePillButton(paytable, "CloseButton", "CLOSE", 660f, 592f, 230f, 52f,
                new Color(0.92f, 0.74f, 0.32f, 1f), new Color(1f, 0.85f, 0.45f, 1f), new Color(0.72f, 0.58f, 0.28f, 1f), 24, UiKit.Navy, out _, 1.04f);
            Button paytableCloseIcon = CreateIconButton(paytable, "CloseIcon", Art.BtnCloseNormal, Art.BtnCloseHighlighted, Art.BtnClosePressed, Art.BtnCloseDisabled, 1248f, 66f, 54f, 54f);

            // ============================================================ CONFIRM PANEL
            RectTransform confirm = UiKit.Create("ConfirmPanel", popupRoot).Centered(960f, 540f, 800f, 580f);
            UiKit.AddImage(confirm, Art.Popup, Color.white, true, true, 1.35f);
            Text confirmTitle = UiKit.CreateText(confirm, "Title", "ARE YOU SURE?", 60f, 56f, 680f, 60f, 42, UiKit.Gold, TextAnchor.MiddleCenter);
            Text confirmMessage = UiKit.CreateText(confirm, "Message", string.Empty, 70f, 130f, 660f, 236f, 26, UiKit.Lavender, TextAnchor.MiddleCenter, FontStyle.Normal, true, false, 1.14f);
            Button yesButton = CreateConfirmSpriteButton(confirm, "YesButton", Art.YesNormal, Art.YesHighlighted, Art.YesPressed, 250f, 452f, 270f, 112f);
            Button noButton = CreateConfirmSpriteButton(confirm, "NoButton", Art.NoNormal, Art.NoHighlighted, Art.NoPressed, 550f, 452f, 270f, 112f);

            // ---- wiring ----
            manager.popupRoot = popupRoot.gameObject;
            manager.rootGroup = rootGroup;
            manager.scrimButton = scrimButton;
            manager.paytablePanel = paytable;
            manager.paytableCloseButton = paytableCloseButton;
            manager.paytableCloseIconButton = paytableCloseIcon;
            manager.confirmPanel = confirm;
            manager.confirmTitle = confirmTitle;
            manager.confirmMessage = confirmMessage;
            manager.yesButton = yesButton;
            manager.noButton = noButton;

            paytable.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
            popupRoot.gameObject.SetActive(false);

            return new PopupParts { manager = manager };
        }
    }
}
