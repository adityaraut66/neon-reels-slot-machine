using System;
using System.Collections.Generic;

namespace SlotGame.Core
{
    /// <summary>Result of a double-or-nothing gamble attempt.</summary>
    public enum GambleResult
    {
        /// <summary>The session did not allow the gamble; nothing changed.</summary>
        NotAllowed,
        Won,
        Lost
    }

    /// <summary>
    /// The complete state machine of one player's slot session, independent of Unity
    /// (no MonoBehaviours, no scene objects), so every rule can be unit tested in milliseconds.
    ///
    /// A paid spin uses two phases:
    ///   1. BeginSpin(rng)    - validates, takes the stake (or one free spin), accrues the jackpot
    ///                          contribution, draws the grid and evaluates it. Credits are NOT
    ///                          credited yet; the outcome is held as "pending".
    ///   2. CommitPendingWin()- called by the controller once the reels have finished landing:
    ///                          credits the win, adds awarded free spins, resets the pot on a
    ///                          jackpot and remembers LastWin for the gamble feature.
    /// Splitting the two phases is what lets the view animate the reels before the credits and
    /// win banner appear, while the accounting itself stays atomic and testable.
    /// </summary>
    public sealed class SlotGameSession
    {
        private readonly SlotConfig _config;
        private readonly WeightedSymbolPicker _picker;
        private PendingSpin _pending;

        public SlotConfig Config => _config;

        /// <summary>Player balance in credits.</summary>
        public int Credits { get; private set; }

        /// <summary>Progressive jackpot pot in credits. Grows by a fraction of every paid bet.</summary>
        public double JackpotPool { get; private set; }

        /// <summary>The pot rounded down to whole credits, as displayed and paid.</summary>
        public int JackpotAmount => Math.Max(0, (int)Math.Floor(JackpotPool + 1e-9));

        /// <summary>Index into <see cref="SlotConfig.betOptions"/>.</summary>
        public int BetIndex { get; private set; }

        /// <summary>The stake per spin in credits.</summary>
        public int CurrentBet => _config.betOptions[BetIndex];

        /// <summary>Free spins still waiting to be played.</summary>
        public int FreeSpinsRemaining { get; private set; }

        /// <summary>Total free spins won so far (including retriggers).</summary>
        public int FreeSpinsAwardedTotal { get; private set; }

        /// <summary>True while a drawn spin has not been committed yet.</summary>
        public bool HasPendingSpin => _pending != null;

        /// <summary>The drawn but uncommitted outcome, or null.</summary>
        public SpinOutcome PendingOutcome => _pending?.Outcome;

        /// <summary>True when the next spin is a free spin (one is queued or currently pending).</summary>
        public bool NextSpinIsFree => FreeSpinsRemaining > 0 || (_pending != null && _pending.IsFreeSpin);

        /// <summary>True while the free-spins feature is running (until the last one is committed).</summary>
        public bool InFreeSpins => FreeSpinsRemaining > 0 || (_pending != null && _pending.IsFreeSpin);

        /// <summary>Credits won by the most recently committed spin (before any gamble). 0 if it lost.</summary>
        public int LastWin { get; private set; }

        /// <summary>True when the last committed win was the progressive jackpot (jackpots cannot be gambled).</summary>
        public bool LastWinWasJackpot { get; private set; }

        /// <summary>How many times the current LastWin has been successfully doubled.</summary>
        public int GambleRound { get; private set; }

        public long TotalWagered { get; private set; }
        public long TotalWon { get; private set; }
        public int BaseSpinsPlayed { get; private set; }
        public int FreeSpinsPlayed { get; private set; }
        public int JackpotsWon { get; private set; }
        public int FreeSpinAwards { get; private set; }
        public int BailoutsClaimed { get; private set; }

        public int MinBet => _config.MinBet;

        /// <summary>A new spin can start now: nothing pending and the spin can be paid for (or is free).</summary>
        public bool CanSpin => _pending == null && (FreeSpinsRemaining > 0 || Credits >= CurrentBet);

        /// <summary>Bet can only be changed between spins and outside the free-spins feature.</summary>
        public bool CanChangeBet => _pending == null && FreeSpinsRemaining == 0;

        /// <summary>
        /// The gamble offer is available when the last spin won something, no free spins are
        /// running, the win was not a jackpot and the round cap has not been reached.
        /// </summary>
        public bool CanGamble =>
            _pending == null &&
            FreeSpinsRemaining == 0 &&
            LastWin > 0 &&
            Credits >= LastWin &&
            !LastWinWasJackpot &&
            GambleRound < _config.gambleMaxRounds;

        /// <summary>True when the player cannot afford even the smallest bet and no free spins remain.</summary>
        public bool NeedsBailout => _pending == null && FreeSpinsRemaining == 0 && Credits < MinBet;

        public SlotGameSession(SlotConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));

            List<string> errors = config.Validate();
            if (errors.Count > 0)
            {
                throw new ArgumentException("Invalid SlotConfig: " + string.Join(" ", errors), nameof(config));
            }

            _picker = config.CreatePicker();
            Reset();
        }

        /// <summary>Restores the fresh-start state: starting credits, seeded jackpot, default bet, no free spins.</summary>
        public void Reset()
        {
            Credits = _config.startingCredits;
            JackpotPool = _config.jackpotSeed;
            BetIndex = Math.Min(Math.Max(_config.defaultBetIndex, 0), _config.betOptions.Length - 1);
            FreeSpinsRemaining = 0;
            FreeSpinsAwardedTotal = 0;
            _pending = null;
            LastWin = 0;
            LastWinWasJackpot = false;
            GambleRound = 0;
            TotalWagered = 0;
            TotalWon = 0;
            BaseSpinsPlayed = 0;
            FreeSpinsPlayed = 0;
            JackpotsWon = 0;
            FreeSpinAwards = 0;
            BailoutsClaimed = 0;
        }

        /// <summary>
        /// Restores a saved balance/pot/bet (used by the persistence layer on startup).
        /// Run history is not persisted; free spins are not persisted either.
        /// </summary>
        public void RestoreProgress(int credits, double jackpotPool, int betIndex)
        {
            if (_pending != null)
            {
                throw new InvalidOperationException("Cannot restore progress while a spin is pending.");
            }

            Credits = Math.Max(0, credits);
            JackpotPool = Math.Max(_config.jackpotResetAmount, jackpotPool);
            BetIndex = Math.Min(Math.Max(betIndex, 0), _config.betOptions.Length - 1);
            FreeSpinsRemaining = 0;
            LastWin = 0;
            LastWinWasJackpot = false;
            GambleRound = 0;
        }

        // ------------------------------------------------------------------ betting

        /// <summary>Selects a specific bet option. Returns false when the change is not allowed.</summary>
        public bool SelectBet(int index)
        {
            if (!CanChangeBet || index < 0 || index >= _config.betOptions.Length || index == BetIndex)
            {
                return false;
            }

            BetIndex = index;
            return true;
        }

        /// <summary>Moves the bet one option up (+1) or down (-1). Returns true when the bet changed.</summary>
        public bool StepBet(int direction)
        {
            return SelectBet(Math.Min(Math.Max(BetIndex + direction, 0), _config.betOptions.Length - 1));
        }

        /// <summary>
        /// If the balance dropped below the selected bet, falls back to the highest affordable
        /// option (so the player can keep spinning at a lower stake instead of being blocked).
        /// Returns true when the bet changed.
        /// </summary>
        public bool SelectHighestAffordableBet()
        {
            if (!CanChangeBet || Credits >= CurrentBet)
            {
                return false;
            }

            int best = -1;
            for (int i = 0; i < _config.betOptions.Length; i++)
            {
                if (_config.betOptions[i] <= Credits && (best < 0 || _config.betOptions[i] > _config.betOptions[best]))
                {
                    best = i;
                }
            }

            if (best < 0 || best == BetIndex)
            {
                return false;
            }

            BetIndex = best;
            return true;
        }

        // ------------------------------------------------------------------ spinning

        /// <summary>
        /// Phase 1 of a spin: takes the stake (or one free spin), accrues the jackpot contribution,
        /// draws the grid using the weighted picker and evaluates the paylines.
        /// </summary>
        public SpinOutcome BeginSpin(IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (_pending != null) throw new InvalidOperationException("A spin is already in progress.");
            if (!CanSpin) throw new InvalidOperationException("Not enough credits to spin.");

            bool isFreeSpin = FreeSpinsRemaining > 0;
            int betReference = CurrentBet;

            if (isFreeSpin)
            {
                FreeSpinsRemaining--;
            }
            else
            {
                Credits -= betReference;
                TotalWagered += betReference;
                JackpotPool += betReference * _config.jackpotContributionRate;
            }

            int multiplier = isFreeSpin ? _config.freeSpinMultiplier : 1;
            SymbolGrid grid = DrawGrid(random);

            SpinOutcome outcome = SpinEvaluator.Evaluate(
                grid, _config, betReference, multiplier, isFreeSpin, JackpotPool);

            _pending = new PendingSpin(outcome, betReference, isFreeSpin);
            return outcome;
        }

        /// <summary>
        /// Phase 2 of a spin: credits the win, adds any free spins won, resets the pot on a
        /// jackpot and records the win for the gamble feature.
        /// </summary>
        public SpinOutcome CommitPendingWin()
        {
            if (_pending == null)
            {
                throw new InvalidOperationException("There is no pending spin to commit.");
            }

            PendingSpin pending = _pending;
            _pending = null;
            SpinOutcome outcome = pending.Outcome;

            Credits += outcome.TotalWin;
            TotalWon += outcome.TotalWin;

            if (outcome.WonJackpot)
            {
                // Pot was paid out in full: restart it from the configured reset amount.
                JackpotPool = _config.jackpotResetAmount;
                JackpotsWon++;
            }

            if (outcome.FreeSpinsAwarded > 0)
            {
                FreeSpinsRemaining += outcome.FreeSpinsAwarded;
                FreeSpinsAwardedTotal += outcome.FreeSpinsAwarded;
                FreeSpinAwards++;
            }

            LastWin = outcome.TotalWin;
            LastWinWasJackpot = outcome.WonJackpot;
            GambleRound = 0;

            if (pending.IsFreeSpin)
            {
                FreeSpinsPlayed++;
            }
            else
            {
                BaseSpinsPlayed++;
            }

            return outcome;
        }

        /// <summary>
        /// Draws a grid without touching any credits. Used for the idle reels shown before the
        /// first spin. Each of the nine cells is an independent weighted draw.
        /// </summary>
        public SymbolGrid DrawGrid(IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));

            var grid = new SymbolGrid();
            for (int reel = 0; reel < SymbolGrid.ReelCount; reel++)
            {
                for (int row = 0; row < SymbolGrid.RowCount; row++)
                {
                    grid[reel, row] = _picker.Pick(random);
                }
            }

            return grid;
        }

        // ------------------------------------------------------------------ gamble

        /// <summary>
        /// Double or nothing: with probability gambleWinChance the already credited LastWin is
        /// credited again and doubles; otherwise it is taken back and LastWin becomes 0.
        /// </summary>
        public GambleResult Gamble(IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (!CanGamble) return GambleResult.NotAllowed;

            bool won = random.NextDouble() < _config.gambleWinChance;
            if (won)
            {
                Credits += LastWin;
                TotalWon += LastWin;
                LastWin *= 2;
                GambleRound++;
                return GambleResult.Won;
            }

            Credits -= LastWin;
            TotalWon -= LastWin;
            LastWin = 0;
            GambleRound++;
            return GambleResult.Lost;
        }

        // ------------------------------------------------------------------ bailout

        /// <summary>
        /// Grants the bailout when the player is out of credits (below the minimum bet) and no
        /// free spins are owed. Returns the credits granted, or 0 when no bailout was due.
        /// </summary>
        public int ClaimBailout()
        {
            if (!NeedsBailout)
            {
                return 0;
            }

            Credits += _config.bailoutAmount;
            BailoutsClaimed++;
            return _config.bailoutAmount;
        }
    }
}
