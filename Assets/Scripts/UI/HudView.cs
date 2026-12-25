using System.Collections;
using System.Globalization;
using SlotGame.Core;
using SlotGame.Game;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.UI
{
    /// <summary>
    /// The always-visible HUD: credits / win / jackpot read-outs, the free-spins badge, bet
    /// controls, SPIN, autoplay, gamble, sound and reset buttons plus the small status ticker on
    /// the machine tray.
    ///
    /// It is a "pull" view: every frame it reads the session through <see cref="controller"/> and
    /// updates labels, button interactability and colours only when needed. Credits, win and
    /// jackpot values are eased toward their true values so wins visibly count up. Button clicks
    /// are wired here in Awake and forwarded to the controller, which owns all game rules.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [Header("Controller")]
        public SlotGameController controller;

        [Header("Credits panel")]
        public Text creditsText;

        [Header("Win panel")]
        public Text winText;
        public RectTransform winValueRoot;

        [Header("Jackpot panel")]
        public Text jackpotText;
        public RectTransform jackpotValueRoot;

        [Header("Free spins badge")]
        public GameObject freeSpinsBadge;
        public Text freeSpinsCountText;
        public Text freeSpinsMultiplierText;

        [Header("Bet panel")]
        public Text betText;
        public Button betPrevButton;
        public Button betNextButton;
        public Button[] betChipButtons = new Button[0];
        public Image[] betChipBackgrounds = new Image[0];
        public Text[] betChipLabels = new Text[0];
        public Text betHintText;

        [Header("Spin / autoplay")]
        public Button spinButton;
        public Image spinButtonImage;
        public Text spinLabel;
        public Image spinGlow;
        public Button autoPlayButton;
        public Text autoPlayLabel;

        [Header("Gamble panel")]
        public Button gambleButton;
        public Image gambleButtonBackground;
        public Text gambleButtonLabel;
        public Text gambleInfoText;

        [Header("Utility buttons")]
        public Button paytableButton;
        public Button soundButton;
        public Text soundLabel;
        public Button resetButton;

        [Header("Machine tray ticker")]
        public Text statusText;

        // Palette shared with the SceneBuilder so runtime state colours match the static layout.
        public static readonly Color Gold = new Color(1f, 0.82f, 0.36f, 1f);
        public static readonly Color GoldBright = new Color(1f, 0.92f, 0.62f, 1f);
        public static readonly Color Navy = new Color(0.09f, 0.08f, 0.26f, 1f);
        public static readonly Color Lavender = new Color(0.78f, 0.8f, 0.97f, 1f);
        public static readonly Color ChipIdle = new Color(0.55f, 0.58f, 0.86f, 0.55f);
        public static readonly Color ChipDisabled = new Color(0.42f, 0.44f, 0.62f, 0.55f);

        private float _shownCredits;
        private float _shownWin;
        private float _shownJackpot;
        private bool _initialised;
        private Coroutine _winPulse;
        private Coroutine _jackpotPulse;

        private void Awake()
        {
            BindButtons();
        }

        private void BindButtons()
        {
            if (spinButton != null) spinButton.onClick.AddListener(() => controller.RequestSpin());
            if (betPrevButton != null) betPrevButton.onClick.AddListener(() => controller.RequestBetStep(-1));
            if (betNextButton != null) betNextButton.onClick.AddListener(() => controller.RequestBetStep(1));
            if (autoPlayButton != null) autoPlayButton.onClick.AddListener(() => controller.ToggleAutoPlay());
            if (gambleButton != null) gambleButton.onClick.AddListener(() => controller.RequestGamble());
            if (paytableButton != null) paytableButton.onClick.AddListener(() => controller.RequestPaytable());
            if (soundButton != null) soundButton.onClick.AddListener(() => controller.ToggleSound());
            if (resetButton != null) resetButton.onClick.AddListener(() => controller.RequestReset());

            for (int i = 0; i < betChipButtons.Length; i++)
            {
                int index = i; // capture per iteration
                if (betChipButtons[i] != null)
                {
                    betChipButtons[i].onClick.AddListener(() => controller.RequestBetIndex(index));
                }
            }
        }

        /// <summary>Jumps every displayed number straight to the session values (used on start/reset).</summary>
        public void SnapToSession()
        {
            if (controller == null || controller.Session == null) return;
            SlotGameSession s = controller.Session;
            _shownCredits = s.Credits;
            _shownWin = s.LastWin;
            _shownJackpot = s.JackpotAmount;
            _initialised = true;
            ApplyTexts(s);
        }

        /// <summary>Updates the single-line status ticker on the machine tray.</summary>
        public void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message ?? string.Empty;
        }

        // ------------------------------------------------------------------ pulses

        public void PulseWin()
        {
            if (winValueRoot == null || !isActiveAndEnabled) return;
            if (_winPulse != null) StopCoroutine(_winPulse);
            _winPulse = StartCoroutine(PulseRoutine(winValueRoot, 1.30f, 0.5f));
        }

        public void PulseJackpot()
        {
            if (jackpotValueRoot == null || !isActiveAndEnabled) return;
            if (_jackpotPulse != null) StopCoroutine(_jackpotPulse);
            _jackpotPulse = StartCoroutine(PulseRoutine(jackpotValueRoot, 1.34f, 0.85f));
        }

        private static IEnumerator PulseRoutine(RectTransform target, float peak, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                // A decaying bounce: hits "peak" immediately, wobbles, settles at 1.
                float scale = 1f + (peak - 1f) * (1f - u) * (1f - u) * Mathf.Abs(Mathf.Cos(u * Mathf.PI * 2f));
                target.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }

            target.localScale = Vector3.one;
        }

        // ------------------------------------------------------------------ per-frame refresh

        private void Update()
        {
            if (controller == null || controller.Session == null) return;
            SlotGameSession s = controller.Session;

            if (!_initialised)
            {
                SnapToSession();
            }

            float dt = Time.unscaledDeltaTime;

            // Ease displayed numbers toward their targets: fast when far, slow when close.
            _shownCredits = Mathf.MoveTowards(_shownCredits, s.Credits, Mathf.Max(260f, Mathf.Abs(s.Credits - _shownCredits) * 5.5f) * dt);
            _shownWin = Mathf.MoveTowards(_shownWin, s.LastWin, Mathf.Max(180f, Mathf.Abs(s.LastWin - _shownWin) * 4.5f) * dt);
            _shownJackpot = Mathf.MoveTowards(_shownJackpot, s.JackpotAmount, Mathf.Max(240f, Mathf.Abs(s.JackpotAmount - _shownJackpot) * 3.5f) * dt);
            ApplyTexts(s);

            bool busy = controller.IsSpinning || s.HasPendingSpin;
            float now = Time.unscaledTime;

            // ---- SPIN button ----
            bool spinAvailable = !busy && (s.CanSpin || s.NeedsBailout);
            if (spinButton != null) spinButton.interactable = spinAvailable;
            if (spinButtonImage != null)
            {
                spinButtonImage.color = spinAvailable ? Color.white : new Color(0.60f, 0.60f, 0.68f, 0.92f);
            }

            if (spinLabel != null)
            {
                bool freeSpinLabel = s.NextSpinIsFree;
                string label = freeSpinLabel ? "FREE SPIN" : "SPIN";
                if (spinLabel.text != label) spinLabel.text = label;
                // "FREE SPIN" is much wider than "SPIN", so it gets a smaller size to stay inside the button.
                int size = freeSpinLabel ? 44 : 58;
                if (spinLabel.fontSize != size) spinLabel.fontSize = size;
            }

            if (spinGlow != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.4f);
                spinGlow.color = new Color(1f, 0.72f, 0.25f, spinAvailable ? 0.16f + 0.20f * pulse : 0f);
            }

            // ---- autoplay ----
            if (autoPlayLabel != null)
            {
                string label = controller.IsAutoPlay ? "AUTOPLAY: ON" : "AUTOPLAY: OFF";
                if (autoPlayLabel.text != label) autoPlayLabel.text = label;
                autoPlayLabel.color = controller.IsAutoPlay ? Gold : Color.white;
            }

            // ---- bet controls ----
            bool canChangeBet = s.CanChangeBet && !busy;
            if (betPrevButton != null) betPrevButton.interactable = canChangeBet && s.BetIndex > 0;
            if (betNextButton != null) betNextButton.interactable = canChangeBet && s.BetIndex < s.Config.betOptions.Length - 1;

            for (int i = 0; i < betChipButtons.Length && i < betChipBackgrounds.Length && i < betChipLabels.Length; i++)
            {
                bool active = i == s.BetIndex;
                if (betChipButtons[i] != null) betChipButtons[i].interactable = canChangeBet && !active;
                betChipBackgrounds[i].color = active ? Gold : (canChangeBet ? ChipIdle : ChipDisabled);
                betChipLabels[i].color = active ? Navy : Lavender;
            }

            if (betHintText != null)
            {
                bool lockedByFreeSpins = s.NextSpinIsFree;
                string hint = lockedByFreeSpins ? "Bet is locked while free spins run" : "Bet applies to all 3 paylines";
                if (betHintText.text != hint) betHintText.text = hint;
                betHintText.color = lockedByFreeSpins ? new Color(0.55f, 0.9f, 1f, 0.95f) : new Color(0.72f, 0.74f, 0.95f, 0.9f);
            }

            // ---- free spins badge ----
            int freeSpinsLeft = s.FreeSpinsRemaining + (s.HasPendingSpin && s.PendingOutcome.IsFreeSpin ? 1 : 0);
            bool freeSpinsOn = freeSpinsLeft > 0;
            if (freeSpinsBadge != null && freeSpinsBadge.activeSelf != freeSpinsOn)
            {
                freeSpinsBadge.SetActive(freeSpinsOn);
            }

            if (freeSpinsOn)
            {
                if (freeSpinsCountText != null) freeSpinsCountText.text = freeSpinsLeft.ToString(CultureInfo.InvariantCulture);
                if (freeSpinsMultiplierText != null) freeSpinsMultiplierText.text = "ALL WINS ×" + s.Config.freeSpinMultiplier;
                if (freeSpinsBadge != null)
                {
                    float pulse = 1f + 0.018f * Mathf.Sin(now * 5.2f);
                    freeSpinsBadge.transform.localScale = new Vector3(pulse, pulse, 1f);
                }
            }

            // ---- gamble panel ----
            bool canGamble = !busy && s.CanGamble;
            if (gambleButton != null) gambleButton.interactable = canGamble;
            if (gambleButtonBackground != null) gambleButtonBackground.color = canGamble ? Gold : ChipDisabled;
            if (gambleButtonLabel != null) gambleButtonLabel.color = canGamble ? Navy : new Color(0.72f, 0.74f, 0.9f, 0.85f);

            if (gambleInfoText != null)
            {
                string info;
                Color infoColor;
                if (s.LastWin <= 0)
                {
                    info = "No win to gamble";
                    infoColor = new Color(0.72f, 0.74f, 0.95f, 0.85f);
                }
                else if (s.LastWinWasJackpot)
                {
                    info = "Jackpots cannot be gambled";
                    infoColor = new Color(0.72f, 0.74f, 0.95f, 0.85f);
                }
                else if (s.GambleRound >= s.Config.gambleMaxRounds && s.CanGamble == false && !busy)
                {
                    info = "Round limit reached — win is safe!";
                    infoColor = GoldBright;
                }
                else
                {
                    info = "Last win " + Format(s.LastWin) + " G  •  Round " + s.GambleRound + "/" + s.Config.gambleMaxRounds;
                    infoColor = GoldBright;
                }

                if (gambleInfoText.text != info) gambleInfoText.text = info;
                gambleInfoText.color = infoColor;
            }

            // ---- utility ----
            if (paytableButton != null) paytableButton.interactable = !busy;
            if (resetButton != null) resetButton.interactable = !busy;
            if (soundLabel != null)
            {
                string label = controller.IsMuted ? "SOUND: OFF" : "SOUND: ON";
                if (soundLabel.text != label) soundLabel.text = label;
                soundLabel.color = controller.IsMuted ? new Color(1f, 0.62f, 0.6f, 1f) : Color.white;
            }
        }

        private void ApplyTexts(SlotGameSession s)
        {
            if (creditsText != null) creditsText.text = Format(Mathf.RoundToInt(_shownCredits));
            if (winText != null) winText.text = Format(Mathf.RoundToInt(_shownWin));
            if (jackpotText != null) jackpotText.text = Format(Mathf.RoundToInt(_shownJackpot));
            if (betText != null)
            {
                string bet = Format(s.CurrentBet) + " G";
                if (betText.text != bet) betText.text = bet;
            }
        }

        /// <summary>Formats an amount with invariant thousands separators, e.g. 12940 -> "12,940".</summary>
        public static string Format(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
