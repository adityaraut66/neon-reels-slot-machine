namespace SlotGame.Core
{
    /// <summary>
    /// One winning payline of a spin, with everything the UI and audio need to present it.
    /// Immutable: created by <see cref="SpinEvaluator"/>, read by the views.
    /// </summary>
    public readonly struct LineWin
    {
        /// <summary>The payline that matched (all three reels show <see cref="Symbol"/>).</summary>
        public Payline Line { get; }

        /// <summary>The symbol that filled the line.</summary>
        public SlotSymbol Symbol { get; }

        /// <summary>Credits paid for this line (already multiplied by the free-spin multiplier).</summary>
        public int Payout { get; }

        /// <summary>True when this line hit the progressive jackpot (middle line of Sevens).</summary>
        public bool IsJackpot { get; }

        /// <summary>True when this line awards free spins (middle line of Bells).</summary>
        public bool AwardsFreeSpins { get; }

        /// <summary>Number of free spins awarded by this line (0 if none).</summary>
        public int FreeSpinsAwarded { get; }

        /// <summary>The win multiplier that was applied to the base line payout (1 outside free spins).</summary>
        public int Multiplier { get; }

        public LineWin(Payline line, SlotSymbol symbol, int payout, bool isJackpot, bool awardsFreeSpins, int freeSpinsAwarded, int multiplier)
        {
            Line = line;
            Symbol = symbol;
            Payout = payout;
            IsJackpot = isJackpot;
            AwardsFreeSpins = awardsFreeSpins;
            FreeSpinsAwarded = freeSpinsAwarded;
            Multiplier = multiplier;
        }
    }
}
