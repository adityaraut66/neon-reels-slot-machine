namespace SlotGame.Core
{
    /// <summary>
    /// A spin that has been drawn and evaluated, but whose credits/free spins have not been
    /// credited yet. Exists so the view layer can show the reels landing before the win arrives.
    /// </summary>
    internal sealed class PendingSpin
    {
        public SpinOutcome Outcome { get; }
        public int BetReference { get; }
        public bool IsFreeSpin { get; }

        public PendingSpin(SpinOutcome outcome, int betReference, bool isFreeSpin)
        {
            Outcome = outcome;
            BetReference = betReference;
            IsFreeSpin = isFreeSpin;
        }
    }
}
