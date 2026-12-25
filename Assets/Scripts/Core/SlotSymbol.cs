namespace SlotGame.Core
{
    /// <summary>
    /// The four symbols that can land on a reel.
    /// The numeric order is the canonical order used everywhere (weights, payouts, sprite arrays),
    /// so a <see cref="SlotSymbol"/> converts to an array index with a simple cast.
    /// Art mapping: Cherry = slot-symbol2, Bell = slot-symbol3, Bar = slot-symbol4, Seven = slot-symbol1.
    /// </summary>
    public enum SlotSymbol
    {
        Cherry = 0,
        Bell = 1,
        Bar = 2,
        Seven = 3
    }
}
