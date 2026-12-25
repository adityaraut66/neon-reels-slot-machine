using System;

namespace SlotGame.Core
{
    /// <summary>
    /// The three horizontal paylines. The numeric value is also the row index (0 = top, 1 = middle, 2 = bottom).
    /// </summary>
    public enum Payline
    {
        Top = 0,
        Middle = 1,
        Bottom = 2
    }

    /// <summary>
    /// The 3 x 3 grid of symbols produced by one spin.
    /// Indexing is [reel, row] so a payline is simply a fixed row across all three reels:
    /// grid[0, row], grid[1, row], grid[2, row].
    /// </summary>
    public sealed class SymbolGrid
    {
        public const int ReelCount = 3;
        public const int RowCount = 3;

        private readonly SlotSymbol[,] _cells = new SlotSymbol[ReelCount, RowCount];

        public SlotSymbol this[int reel, int row]
        {
            get
            {
                ValidateIndices(reel, row);
                return _cells[reel, row];
            }
            set
            {
                ValidateIndices(reel, row);
                _cells[reel, row] = value;
            }
        }

        /// <summary>
        /// Returns true when all three reels show the same symbol on the given payline.
        /// </summary>
        public bool TryGetLine(Payline line, out SlotSymbol symbol)
        {
            int row = (int)line;
            SlotSymbol first = _cells[0, row];
            if (first == _cells[1, row] && first == _cells[2, row])
            {
                symbol = first;
                return true;
            }

            symbol = default;
            return false;
        }

        /// <summary>Symbols on one row ordered by reel (left to right).</summary>
        public SlotSymbol[] GetRow(int row)
        {
            ValidateIndices(0, row);
            return new[] { _cells[0, row], _cells[1, row], _cells[2, row] };
        }

        private static void ValidateIndices(int reel, int row)
        {
            if (reel < 0 || reel >= ReelCount)
            {
                throw new ArgumentOutOfRangeException(nameof(reel));
            }

            if (row < 0 || row >= RowCount)
            {
                throw new ArgumentOutOfRangeException(nameof(row));
            }
        }
    }
}
