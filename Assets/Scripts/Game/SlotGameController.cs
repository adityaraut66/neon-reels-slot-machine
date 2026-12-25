using System.Collections;
using System.Globalization;
using SlotGame.Audio;
using SlotGame.Core;
using SlotGame.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SlotGame.Game
{
    /// <summary>
    /// The conductor of the game. It owns the <see cref="SlotGameSession"/> (all rules live in
    /// Core), feeds the view layer and translates player intent (HUD clicks, keyboard) into
    /// session calls. Flow of one spin:
    ///
    ///   RequestSpin() -> RunSpinRoutine()
    ///     session.BeginSpin(rng)            take stake / free spin, draw grid, evaluate lines
    ///     lever.Pull() + reels.SpinTo(...)  staggered reel animation with ticks, blur and bounce
    ///     session.CommitPendingWin()        credit the win, add free spins
    ///     PresentOutcome()                  paylines, glows, coins, shake, banner, sounds
    ///     -> free spins / autoplay continue automatically, or bailout is offered
    ///
    /// The class also persists credits, jackpot and bet to PlayerPrefs between sessions.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SlotGameController : MonoBehaviour
    {
        [Header("Config asset (Assets/Config/SlotGameConfig.asset)")]
        public SlotConfig config;

        [Header("Scene references")]
        public ReelView[] reels = new ReelView[3];
        public LeverView lever;
        public HudView hud;
        public PopupManager popups;
        public FxController fx;
        public AudioManager audioManager;

        [Header("Persistence")]
        public bool persistProgress = true;

        [Header("Reel strip tuning")]
        [Min(6)] public int baseTravelCells = 18;
        [Min(0)] public int travelCellsPerReel = 2;
        [Min(1)] public int overshootBufferCells = 2;
        public float reelStartGap = 0.11f;

        [Header("Timing")]
        public float spinLeadIn = 0.10f;
        public float revealPause = 0.10f;

        private const string PrefSaved = "slot.saved";
        private const string PrefCredits = "slot.credits";
        private const string PrefJackpot = "slot.jackpot";
        private const string PrefBetIndex = "slot.betIndex";

        private const float BigWinMultiple = 12f; // a single spin paying >= 12x its stake is a "BIG WIN"

        private IRandomSource _rng;
        private CryptoRandomSource _cryptoRng;
        private SlotGameSession _session;
        private WeightedSymbolPicker _picker;
        private bool _isSpinning;
        private bool _autoPlay;
        private int _landedCount;
        private float _autoSpinAt = -1f;

        public SlotGameSession Session => _session;
        public bool IsSpinning => _isSpinning;
        public bool IsAutoPlay => _autoPlay;
        public bool IsMuted => audioManager != null && audioManager.IsMuted;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (config == null)
            {
                Debug.LogError("[SlotGame] No SlotConfig assigned to SlotGameController.");
                enabled = false;
                return;
            }

            System.Collections.Generic.List<string> errors = config.Validate();
            if (errors.Count > 0)
            {
                Debug.LogError("[SlotGame] Invalid SlotConfig: " + string.Join(" ", errors));
                enabled = false;
                return;
            }

            // Gameplay randomness comes from the OS CSPRNG (falls back automatically if unavailable).
            _cryptoRng = new CryptoRandomSource();
            _rng = _cryptoRng;
            _session = new SlotGameSession(config);
            _picker = config.CreatePicker();

            LoadProgress();
            SubscribeReels();

            if (hud != null)
            {
                hud.SnapToSession();
                hud.SetStatus("Welcome! Press SPIN or hit SPACE to play.");
            }

            PrimeIdleReels();
        }

        private void OnDestroy()
        {
            if (reels != null)
            {
                foreach (ReelView reel in reels)
                {
                    if (reel == null) continue;
                    reel.Landed -= OnReelLanded;
                    reel.CellCrossed -= OnReelCellCrossed;
                }
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) FlushProgress();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) FlushProgress();
        }

        private void OnApplicationQuit()
        {
            FlushProgress();
        }

        private void SubscribeReels()
        {
            if (reels == null) return;
            foreach (ReelView reel in reels)
            {
                if (reel == null) continue;
                reel.Landed += OnReelLanded;
                reel.CellCrossed += OnReelCellCrossed;
            }
        }

        private void OnReelLanded(ReelView reel)
        {
            _landedCount++;
            if (audioManager != null)
            {
                int index = reels != null ? System.Array.IndexOf(reels, reel) : 0;
                audioManager.PlayReelStop(Mathf.Max(0, index));
            }
        }

        private void OnReelCellCrossed(ReelView reel, int tickIndex)
        {
            if (audioManager != null) audioManager.PlayReelTick(tickIndex);
        }

        // ------------------------------------------------------------------ per-frame

        private void Update()
        {
            if (_session == null) return;
            HandleKeyboard();
            UpdateAutoSpin();
        }

        private void HandleKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.escapeKey.wasPressedThisFrame && popups != null)
            {
                popups.HandleEscape();
            }

            if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                if (popups != null && popups.IsOpen) return;
                RequestSpin();
            }

            if (keyboard.pKey.wasPressedThisFrame)
            {
                RequestPaytable();
            }
        }

        /// <summary>
        /// Keeps free spins and autoplay moving: whenever a spin is allowed to run automatically
        /// and nothing is blocking (popup closed, no spin in flight) it schedules the next spin.
        /// </summary>
        private void UpdateAutoSpin()
        {
            bool popupOpen = popups != null && popups.IsOpen;
            bool canAutoSpin = !_isSpinning && !_session.HasPendingSpin && !popupOpen && _session.CanSpin &&
                               (_session.FreeSpinsRemaining > 0 || _autoPlay);

            if (canAutoSpin && _autoSpinAt < 0f)
            {
                _autoSpinAt = Time.time + 0.3f;
            }

            if (_autoSpinAt >= 0f && Time.time >= _autoSpinAt)
            {
                _autoSpinAt = -1f;
                if (canAutoSpin)
                {
                    RequestSpin();
                }
            }

            // Autoplay cannot continue when even the smallest bet is unaffordable: switch it off
            // once the bailout dialog is no longer on screen.
            if (_autoPlay && !_isSpinning && !_session.HasPendingSpin && !popupOpen && _session.NeedsBailout)
            {
                SetAutoPlay(false);
            }
        }

        // ------------------------------------------------------------------ player actions (HUD / keyboard)

        /// <summary>SPIN button / Space. Starts a spin when allowed, otherwise offers the bailout.</summary>
        public void RequestSpin()
        {
            if (_session == null) return;
            if (popups != null && popups.IsOpen) return;
            if (_isSpinning || _session.HasPendingSpin) return;

            if (!_session.CanSpin)
            {
                if (_session.NeedsBailout) OfferBailout();
                return;
            }

            StartCoroutine(RunSpinRoutine());
        }

        public void RequestBetStep(int direction)
        {
            if (_session == null || _isSpinning || _session.HasPendingSpin) return;
            if (_session.StepBet(direction))
            {
                StoreProgress();
            }
        }

        public void RequestBetIndex(int index)
        {
            if (_session == null || _isSpinning || _session.HasPendingSpin) return;
            if (_session.SelectBet(index))
            {
                StoreProgress();
            }
        }

        public void ToggleAutoPlay()
        {
            SetAutoPlay(!_autoPlay);
        }

        public void SetAutoPlay(bool enabledState)
        {
            _autoPlay = enabledState;
            if (_autoPlay)
            {
                if (hud != null) hud.SetStatus("Autoplay on — sit back and enjoy!");
                // Autoplay cannot start without credits: offer the bailout right away.
                if (!_isSpinning && !_session.HasPendingSpin && !_session.CanSpin && _session.NeedsBailout)
                {
                    OfferBailout();
                }
            }
            else if (hud != null && !_isSpinning)
            {
                hud.SetStatus("Autoplay off.");
            }
        }

        public void RequestGamble()
        {
            if (_session == null || _isSpinning || _session.HasPendingSpin || popups == null || popups.IsOpen) return;
            if (!_session.CanGamble) return;

            int win = _session.LastWin;
            int chancePercent = Mathf.RoundToInt(config.gambleWinChance * 100f);
            int round = _session.GambleRound + 1;
            string message = "Gamble your " + HudView.Format(win) + " G win?\n\n" +
                             "YES: " + chancePercent + "% chance to double it — or lose it all.\n" +
                             "NO: keep your win.\n\n" +
                             "Round " + round + " of " + config.gambleMaxRounds;
            popups.ShowConfirm("DOUBLE OR NOTHING?", message, ConfirmGamble, null);
        }

        public void RequestPaytable()
        {
            if (_session == null || _isSpinning || _session.HasPendingSpin || popups == null || popups.IsOpen) return;
            popups.ShowPaytable();
        }

        public void RequestReset()
        {
            if (_session == null || _isSpinning || _session.HasPendingSpin || popups == null || popups.IsOpen) return;
            string message = "Restore your credits to " + HudView.Format(config.startingCredits) +
                             " G and reset the jackpot to " + HudView.Format(config.jackpotSeed) + " G?\n\n" +
                             "Your current balance of " + HudView.Format(_session.Credits) + " G will be replaced.";
            popups.ShowConfirm("START FRESH?", message, ConfirmReset, null);
        }

        public void ToggleSound()
        {
            if (audioManager != null) audioManager.ToggleMuted();
        }

        // ------------------------------------------------------------------ spin coroutine

        private IEnumerator RunSpinRoutine()
        {
            _isSpinning = true;
            _autoSpinAt = -1f;

            if (fx != null) fx.ClearPaylines();
            ClearReelHighlights();

            // Phase 1: stake is taken, grid drawn and evaluated. Credits/win are NOT changed yet.
            SpinOutcome outcome = _session.BeginSpin(_rng);
            bool isFreeSpin = outcome.IsFreeSpin;
            StoreProgress();

            if (audioManager != null) audioManager.PlayLever();
            if (lever != null) lever.Pull();
            if (hud != null)
            {
                hud.SetStatus(isFreeSpin ? "FREE SPIN — good luck!" : "Round and round they go...");
            }

            if (spinLeadIn > 0f) yield return new WaitForSeconds(spinLeadIn);

            // Start all three reels: each has its own strip length and start delay so they stop
            // one after another (left to right) like a real cabinet.
            _landedCount = 0;
            if (audioManager != null) audioManager.PlayReelLoop();
            for (int i = 0; i < SymbolGrid.ReelCount; i++)
            {
                ReelView reel = reels != null && i < reels.Length ? reels[i] : null;
                if (reel == null)
                {
                    _landedCount++;
                    continue;
                }

                int travel = baseTravelCells + i * travelCellsPerReel;
                SlotSymbol[] strip = BuildStrip(outcome.Grid, i, travel);
                reel.SpinTo(strip, travel, i * reelStartGap);
            }

            while (_landedCount < SymbolGrid.ReelCount) yield return null;

            if (audioManager != null) audioManager.StopReelLoop();
            if (lever != null) lever.Release();

            if (revealPause > 0f) yield return new WaitForSeconds(revealPause);

            // Phase 2: the reels have landed, so the win is credited and free spins are added.
            SpinOutcome committed = _session.CommitPendingWin();
            float celebrate = PresentOutcome(committed);
            StoreProgress();

            yield return new WaitForSeconds(celebrate);

            if (committed.WonJackpot && _autoPlay)
            {
                SetAutoPlay(false); // breaking the bank stops autoplay
            }

            _isSpinning = false;

            if (_session.FreeSpinsRemaining > 0)
            {
                _autoSpinAt = Time.time + 0.25f; // free spins run back to back
                yield break;
            }

            if (_session.NeedsBailout)
            {
                OfferBailout();
                yield break;
            }

            // If the balance dropped below the selected stake, fall back to the best affordable bet.
            _session.SelectHighestAffordableBet();
            if (_autoPlay && _session.CanSpin)
            {
                _autoSpinAt = Time.time + 0.35f;
            }
        }

        /// <summary>
        /// Builds the full strip for one reel: <paramref name="travelCells"/> random filler symbols,
        /// then the three result symbols for this reel, then a small random buffer that covers the
        /// strip while the landing bounce overshoots.
        /// </summary>
        private SlotSymbol[] BuildStrip(SymbolGrid grid, int reel, int travelCells)
        {
            int total = travelCells + 3 + Mathf.Max(0, overshootBufferCells);
            var strip = new SlotSymbol[total];

            for (int k = 0; k < travelCells; k++)
            {
                strip[k] = _picker.Pick(_rng);
            }

            strip[travelCells] = grid[reel, 0];
            strip[travelCells + 1] = grid[reel, 1];
            strip[travelCells + 2] = grid[reel, 2];

            for (int k = travelCells + 3; k < total; k++)
            {
                strip[k] = _picker.Pick(_rng);
            }

            return strip;
        }

        // ------------------------------------------------------------------ presentation of a resolved spin

        /// <summary>
        /// Plays every win effect for the committed outcome and returns how many seconds the
        /// celebration should last before the next automatic spin may start.
        /// </summary>
        private float PresentOutcome(SpinOutcome outcome)
        {
            bool jackpot = outcome.WonJackpot;
            bool freeSpinsAwarded = outcome.FreeSpinsAwarded > 0;
            bool win = outcome.IsWin;
            bool bigWin = win && !jackpot && outcome.TotalWin >= BigWinMultiple * Mathf.Max(1, outcome.BetReference);

            // ---- paylines + per-reel symbol highlights ----
            if (win)
            {
                if (fx != null) fx.HighlightPaylines(outcome);

                int rowMask = 0;
                for (int row = 0; row < SymbolGrid.RowCount; row++)
                {
                    if (outcome.HasWinOn((Payline)row)) rowMask |= 1 << row;
                }

                if (reels != null)
                {
                    foreach (ReelView reel in reels)
                    {
                        if (reel != null) reel.SetWinningRows(rowMask);
                    }
                }

                if (hud != null)
                {
                    hud.PulseWin();
                    if (jackpot) hud.PulseJackpot();
                }
            }
            else
            {
                ClearReelHighlights();
            }

            // ---- coins, sparkles, screen shake ----
            if (fx != null)
            {
                if (win)
                {
                    int coinsPerReel = jackpot ? 26 : (bigWin ? 15 : 7);
                    float power = jackpot ? 1.25f : (bigWin ? 1.1f : 0.9f);
                    if (reels != null)
                    {
                        foreach (ReelView reel in reels)
                        {
                            if (reel != null) fx.BurstCoins(reel.viewport, coinsPerReel, power);
                        }
                    }
                }

                if (jackpot)
                {
                    fx.Shake(16f, 0.8f);
                    BurstSparklesOnAllReels(10, 170f);
                }
                else if (bigWin)
                {
                    fx.Shake(9f, 0.5f);
                    BurstSparklesOnAllReels(7, 150f);
                }
                else if (freeSpinsAwarded)
                {
                    fx.Shake(5f, 0.32f);
                    if (reels != null && reels.Length > 1 && reels[1] != null) fx.BurstSparkles(reels[1].viewport, 14, 180f);
                }
            }

            // ---- sound ----
            if (audioManager != null)
            {
                if (jackpot) audioManager.PlayJackpot();
                else if (freeSpinsAwarded) audioManager.PlayFreeSpin();
                else if (bigWin) audioManager.PlayWin(true);
                else if (win) audioManager.PlayWin(false);
            }

            // ---- banner, ticker and celebration length ----
            if (jackpot)
            {
                if (fx != null) fx.ShowBanner(BannerStyle.Jackpot, "JACKPOT!", "+" + HudView.Format(outcome.JackpotAmount) + " G", 2.15f);
                if (hud != null) hud.SetStatus("JACKPOT! The pot is yours!");
                return 2.75f;
            }

            if (freeSpinsAwarded)
            {
                string title = outcome.IsFreeSpin ? "RETRIGGER!" : "FREE SPINS!";
                if (fx != null)
                {
                    fx.ShowBanner(BannerStyle.FreeSpins, title, outcome.FreeSpinsAwarded + " FREE SPINS  •  WINS ×" + config.freeSpinMultiplier, 1.3f);
                }

                if (hud != null) hud.SetStatus(outcome.FreeSpinsAwarded + " free spins awarded — they play automatically!");
                return 1.8f;
            }

            if (bigWin)
            {
                if (fx != null) fx.ShowBanner(BannerStyle.BigWin, "BIG WIN!", "+" + HudView.Format(outcome.TotalWin) + " G", 1.0f);
                if (hud != null) hud.SetStatus("BIG WIN! +" + HudView.Format(outcome.TotalWin) + " G");
                return 1.5f;
            }

            if (win)
            {
                if (hud != null)
                {
                    hud.SetStatus((outcome.IsFreeSpin ? "Free spin win: +" : "You win +") + HudView.Format(outcome.TotalWin) + " G!");
                }

                return 0.95f;
            }

            if (hud != null) hud.SetStatus(outcome.IsFreeSpin ? "Free spin — no win this time." : "No win — spin again!");
            return 0.35f;
        }

        private void BurstSparklesOnAllReels(int count, float radius)
        {
            if (fx == null || reels == null) return;
            foreach (ReelView reel in reels)
            {
                if (reel != null) fx.BurstSparkles(reel.viewport, count, radius);
            }
        }

        private void ClearReelHighlights()
        {
            if (reels == null) return;
            foreach (ReelView reel in reels)
            {
                if (reel != null) reel.ClearHighlights();
            }
        }

        // ------------------------------------------------------------------ gamble / reset / bailout callbacks

        private void ConfirmGamble()
        {
            if (!_session.CanGamble) return;

            GambleResult result = _session.Gamble(_rng);
            if (audioManager != null) audioManager.PlayGambleResult(result == GambleResult.Won);

            if (result == GambleResult.Won)
            {
                if (hud != null) hud.PulseWin();
                if (fx != null)
                {
                    Transform source = reels != null && reels.Length > 1 && reels[1] != null ? reels[1].viewport : null;
                    if (source != null)
                    {
                        fx.BurstCoins(source, 16, 1.05f);
                        fx.BurstSparkles(source, 10, 150f);
                    }

                    fx.ShowBanner(BannerStyle.Win, "GAMBLE WON!", "Win doubled to " + HudView.Format(_session.LastWin) + " G", 1.25f);
                }

                if (hud != null) hud.SetStatus("Gamble won! Your win is now " + HudView.Format(_session.LastWin) + " G.");
            }
            else if (result == GambleResult.Lost)
            {
                ClearReelHighlights();
                if (fx != null)
                {
                    fx.ClearPaylines();
                    fx.ShowBanner(BannerStyle.Lose, "GAMBLE LOST", "The win slipped away...", 1.15f);
                }

                if (hud != null) hud.SetStatus("Gamble lost — better luck on the next spin!");
            }

            StoreProgress();
            if (result == GambleResult.Lost) FlushProgress();
        }

        private void ConfirmReset()
        {
            if (_isSpinning || _session.HasPendingSpin) return;

            _autoPlay = false;
            _autoSpinAt = -1f;
            _session.Reset();

            if (fx != null)
            {
                fx.ClearPaylines();
                fx.HideBanner();
            }

            if (lever != null) lever.SnapUp();
            if (audioManager != null) audioManager.PlayWhoosh();

            PrimeIdleReels();

            if (hud != null)
            {
                hud.SnapToSession();
                hud.SetStatus("Fresh start — " + HudView.Format(config.startingCredits) + " G ready to play!");
            }

            if (fx != null)
            {
                fx.ShowBanner(BannerStyle.Info, "FRESH START!", "Balance " + HudView.Format(config.startingCredits) + " G  •  Jackpot " + HudView.Format(config.jackpotSeed) + " G", 1.25f);
            }

            StoreProgress();
            FlushProgress();
        }

        private void OfferBailout()
        {
            if (popups == null || popups.IsOpen || !_session.NeedsBailout) return;

            string message = "You need at least " + _session.MinBet + " G to spin.\n\nClaim a " +
                             HudView.Format(config.bailoutAmount) + " G bailout and keep the reels turning?";
            popups.ShowConfirm("OUT OF CREDITS", message, ConfirmBailout, null);
        }

        private void ConfirmBailout()
        {
            int granted = _session.ClaimBailout();
            if (granted <= 0) return;

            if (audioManager != null) audioManager.PlayBailout();
            if (fx != null) fx.ShowBanner(BannerStyle.Info, "BAILOUT!", "+" + HudView.Format(granted) + " G — good luck!", 1.25f);

            _session.SelectHighestAffordableBet();

            if (hud != null)
            {
                hud.SnapToSession();
                hud.SetStatus("Bailout claimed — welcome back!");
            }

            StoreProgress();
            FlushProgress();
        }

        // ------------------------------------------------------------------ idle reels & persistence

        /// <summary>Shows a fresh random grid on the reels at rest (startup and after a reset).</summary>
        private void PrimeIdleReels()
        {
            SymbolGrid grid = _session.DrawGrid(_rng);
            if (reels == null) return;
            for (int i = 0; i < reels.Length && i < SymbolGrid.ReelCount; i++)
            {
                if (reels[i] != null)
                {
                    reels[i].ShowImmediate(grid[i, 0], grid[i, 1], grid[i, 2]);
                }
            }
        }

        private void LoadProgress()
        {
            if (!persistProgress || PlayerPrefs.GetInt(PrefSaved, 0) != 1) return;

            int credits = PlayerPrefs.GetInt(PrefCredits, config.startingCredits);
            int betIndex = PlayerPrefs.GetInt(PrefBetIndex, config.defaultBetIndex);
            double pot = config.jackpotSeed;
            string potText = PlayerPrefs.GetString(PrefJackpot, string.Empty);
            if (!double.TryParse(potText, NumberStyles.Float, CultureInfo.InvariantCulture, out pot))
            {
                pot = config.jackpotSeed;
            }

            _session.RestoreProgress(credits, pot, betIndex);
        }

        /// <summary>Marks the saved values as changed (cheap; flushed on focus loss / quit / big events).</summary>
        private void StoreProgress()
        {
            if (!persistProgress) return;

            PlayerPrefs.SetInt(PrefSaved, 1);
            PlayerPrefs.SetInt(PrefCredits, _session.Credits);
            PlayerPrefs.SetInt(PrefBetIndex, _session.BetIndex);
            PlayerPrefs.SetString(PrefJackpot, _session.JackpotPool.ToString("R", CultureInfo.InvariantCulture));
        }

        private void FlushProgress()
        {
            if (!persistProgress) return;
            PlayerPrefs.Save();
        }
    }
}
