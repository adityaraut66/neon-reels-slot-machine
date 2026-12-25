using System;
using System.Collections.Generic;

namespace SlotGame.Core
{
    /// <summary>A symbol together with its relative integer weight.</summary>
    public readonly struct SymbolWeight
    {
        public SlotSymbol Symbol { get; }
        public int Weight { get; }

        public SymbolWeight(SlotSymbol symbol, int weight)
        {
            Symbol = symbol;
            Weight = weight;
        }
    }

    /// <summary>
    /// Immutable cumulative-weight table that turns a uniform integer roll into a symbol.
    ///
    /// Weighted sampling (the "weighted wheel" technique):
    ///   1. Lay the weights out end to end on a number line: [0, w0), [w0, w0+w1), ...
    ///   2. Roll one uniform integer in [0, totalWeight).
    ///   3. The rolled integer falls into exactly one segment; its symbol wins.
    /// Because the roll is uniform, a symbol is picked with probability weight / totalWeight.
    /// A single integer roll (instead of summing floating point doubles) also means the
    /// distribution is *exactly* what the config says, with no floating point drift.
    /// </summary>
    public sealed class WeightedSymbolPicker
    {
        private readonly SlotSymbol[] _symbols;
        private readonly int[] _cumulativeUpperBounds;
        private readonly int _totalWeight;

        public int TotalWeight => _totalWeight;
        public int Count => _symbols.Length;

        public WeightedSymbolPicker(IReadOnlyList<SymbolWeight> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (entries.Count == 0)
            {
                throw new ArgumentException("At least one weighted symbol is required.", nameof(entries));
            }

            _symbols = new SlotSymbol[entries.Count];
            _cumulativeUpperBounds = new int[entries.Count];
            long running = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Weight < 0)
                {
                    throw new ArgumentException($"Weight for {entries[i].Symbol} must not be negative.", nameof(entries));
                }

                running += entries[i].Weight;
                if (running > int.MaxValue)
                {
                    throw new ArgumentException("Total weight is too large.", nameof(entries));
                }

                _symbols[i] = entries[i].Symbol;
                _cumulativeUpperBounds[i] = (int)running;
            }

            if (running <= 0)
            {
                throw new ArgumentException("Total weight must be greater than zero.", nameof(entries));
            }

            _totalWeight = (int)running;
        }

        /// <summary>Draws one symbol. Entries with weight 0 are skipped automatically.</summary>
        public SlotSymbol Pick(IRandomSource random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            int roll = random.NextInt(0, _totalWeight);

            // Binary search for the first cumulative bound strictly greater than the roll.
            int lo = 0;
            int hi = _cumulativeUpperBounds.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (roll < _cumulativeUpperBounds[mid])
                {
                    hi = mid;
                }
                else
                {
                    lo = mid + 1;
                }
            }

            return _symbols[lo];
        }

        /// <summary>Exact probability (0..1) of drawing the given symbol, or 0 if it is not in the table.</summary>
        public double GetProbability(SlotSymbol symbol)
        {
            for (int i = 0; i < _symbols.Length; i++)
            {
                if (_symbols[i] == symbol)
                {
                    int lower = i == 0 ? 0 : _cumulativeUpperBounds[i - 1];
                    return (_cumulativeUpperBounds[i] - lower) / (double)_totalWeight;
                }
            }

            return 0d;
        }
    }
}
