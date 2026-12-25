using System;
using System.Collections.Generic;
using NUnit.Framework;
using SlotGame.Core;

namespace SlotGame.Tests
{
    /// <summary>Shared helpers for the EditMode tests.</summary>
    internal static class TestHelpers
    {
        public const int DefaultBet = 10;

        /// <summary>
        /// Returns the integer roll (in [0, 100)) that makes the default weighted picker
        /// (Cherry 36, Bell 24, BAR 30, Seven 10) land on the given symbol.
        /// </summary>
        public static int RollFor(SlotSymbol symbol)
        {
            switch (symbol)
            {
                case SlotSymbol.Cherry: return 0;   // [0, 36)
                case SlotSymbol.Bell: return 40;    // [36, 60)
                case SlotSymbol.Bar: return 70;     // [60, 90)
                case SlotSymbol.Seven: return 95;   // [90, 100)
                default: throw new ArgumentOutOfRangeException(nameof(symbol));
            }
        }

        /// <summary>
        /// Rolls in the exact order <see cref="SlotGameSession.BeginSpin"/> consumes them:
        /// reel 0 rows 0..2, then reel 1 rows 0..2, then reel 2 rows 0..2.
        /// </summary>
        public static int[] RollsFor(SymbolGrid grid)
        {
            var rolls = new List<int>(9);
            for (int reel = 0; reel < SymbolGrid.ReelCount; reel++)
            {
                for (int row = 0; row < SymbolGrid.RowCount; row++)
                {
                    rolls.Add(RollFor(grid[reel, row]));
                }
            }

            return rolls.ToArray();
        }

        /// <summary>Builds a 3x3 grid from nine symbols given in [reel, row] draw order.</summary>
        public static SymbolGrid Grid(params SlotSymbol[] reelMajor)
        {
            Assert.AreEqual(9, reelMajor.Length, "A grid needs exactly nine symbols.");
            var grid = new SymbolGrid();
            int index = 0;
            for (int reel = 0; reel < SymbolGrid.ReelCount; reel++)
            {
                for (int row = 0; row < SymbolGrid.RowCount; row++)
                {
                    grid[reel, row] = reelMajor[index++];
                }
            }

            return grid;
        }

        /// <summary>Grid with all nine cells set to the same symbol.</summary>
        public static SymbolGrid UniformGrid(SlotSymbol symbol)
        {
            var grid = new SymbolGrid();
            for (int reel = 0; reel < SymbolGrid.ReelCount; reel++)
            {
                for (int row = 0; row < SymbolGrid.RowCount; row++)
                {
                    grid[reel, row] = symbol;
                }
            }

            return grid;
        }

        /// <summary>A grid with no winning line at all.</summary>
        public static SymbolGrid LosingGrid()
        {
            // Reels: [Cherry, Cherry, Cherry], [Cherry, Cherry, Cherry], [BAR, BAR, BAR] -> no row matches.
            return Grid(
                SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Cherry,
                SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Cherry,
                SlotSymbol.Bar, SlotSymbol.Bar, SlotSymbol.Bar);
        }
    }

    /// <summary>
    /// Deterministic <see cref="IRandomSource"/> that replays a fixed script of integers and
    /// doubles. Every request asserts that the caller asked for a valid range, so tests also guard
    /// the way gameplay code consumes randomness.
    /// </summary>
    internal sealed class ScriptedRandom : IRandomSource
    {
        private readonly Queue<int> _ints;
        private readonly Queue<double> _doubles;

        public int IntsRemaining => _ints.Count;
        public int DoublesRemaining => _doubles.Count;

        public ScriptedRandom(IEnumerable<int> ints = null, IEnumerable<double> doubles = null)
        {
            _ints = new Queue<int>(ints ?? new int[0]);
            _doubles = new Queue<double>(doubles ?? new double[0]);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            Assert.Greater(maxExclusive, minInclusive, "NextInt called with an empty range.");
            Assert.Greater(_ints.Count, 0, "NextInt was called more times than the script provides.");
            int value = _ints.Dequeue();
            Assert.That(value, Is.InRange(minInclusive, maxExclusive - 1), "Scripted roll is outside the requested range.");
            return value;
        }

        public double NextDouble()
        {
            Assert.Greater(_doubles.Count, 0, "NextDouble was called more times than the script provides.");
            double value = _doubles.Dequeue();
            Assert.That(value, Is.GreaterThanOrEqualTo(0d).And.LessThan(1d));
            return value;
        }
    }
}
