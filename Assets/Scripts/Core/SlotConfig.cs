using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotGame.Core
{
    /// <summary>
    /// Single source of truth for every tunable number in the game. Stored as an asset in
    /// Assets/Config so designers can tweak it in the Inspector without touching code.
    /// The math (RTP, hit rate, free-spin frequency) is documented in README.md and can be
    /// re-verified with Tools/rtp_simulation.py.
    /// </summary>
    [CreateAssetMenu(fileName = "SlotGameConfig", menuName = "Slot Game/Game Config", order = 0)]
    public sealed class SlotConfig : ScriptableObject
    {
        [Header("Credits & Stakes")]
        [Min(1)] public int startingCredits = 1000;
        [Min(1)] public int bailoutAmount = 500;
        public int[] betOptions = { 10, 50, 100 };
        [Min(0)] public int defaultBetIndex = 0;

        [Header("Symbols (weight = relative frequency, payout = x total bet per line)")]
        public SymbolDefinition[] symbols = new SymbolDefinition[0];

        [Header("Progressive Jackpot (middle line, three Sevens)")]
        [Min(0)] public int jackpotSeed = 1000;
        [Min(0)] public int jackpotResetAmount = 100;
        [Range(0f, 0.25f)] public float jackpotContributionRate = 0.03f;
        public SlotSymbol jackpotSymbol = SlotSymbol.Seven;
        public Payline jackpotLine = Payline.Middle;

        [Header("Free Spins (middle line, three Bells)")]
        public SlotSymbol freeSpinTriggerSymbol = SlotSymbol.Bell;
        public Payline freeSpinTriggerLine = Payline.Middle;
        [Min(0)] public int freeSpinsAwarded = 5;
        [Min(1)] public int freeSpinMultiplier = 2;
        public bool freeSpinsCanRetrigger = true;

        [Header("Gamble (double or nothing)")]
        [Range(1, 10)] public int gambleMaxRounds = 3;
        [Range(0.05f, 0.95f)] public float gambleWinChance = 0.5f;

        /// <summary>The smallest allowed stake; also the threshold under which a bailout is offered.</summary>
        public int MinBet
        {
            get
            {
                int min = int.MaxValue;
                if (betOptions != null)
                {
                    foreach (int bet in betOptions)
                    {
                        if (bet < min)
                        {
                            min = bet;
                        }
                    }
                }

                return min == int.MaxValue ? 0 : min;
            }
        }

        /// <summary>
        /// Fills the asset with the shipped, simulation-tuned defaults:
        /// Cherry 36 (x2), Bell 24 (x4 + free spins), BAR 30 (x4), Seven 10 (x15 + jackpot).
        /// </summary>
        public void ApplyDefaults()
        {
            startingCredits = 1000;
            bailoutAmount = 500;
            betOptions = new[] { 10, 50, 100 };
            defaultBetIndex = 0;

            symbols = new[]
            {
                new SymbolDefinition { symbol = SlotSymbol.Cherry, displayName = "Cherry", weight = 36, payoutMultiplier = 2 },
                new SymbolDefinition { symbol = SlotSymbol.Bell, displayName = "Bell", weight = 24, payoutMultiplier = 4 },
                new SymbolDefinition { symbol = SlotSymbol.Bar, displayName = "BAR", weight = 30, payoutMultiplier = 4 },
                new SymbolDefinition { symbol = SlotSymbol.Seven, displayName = "Lucky Seven", weight = 10, payoutMultiplier = 15 }
            };

            jackpotSeed = 1000;
            jackpotResetAmount = 100;
            jackpotContributionRate = 0.03f;
            jackpotSymbol = SlotSymbol.Seven;
            jackpotLine = Payline.Middle;

            freeSpinTriggerSymbol = SlotSymbol.Bell;
            freeSpinTriggerLine = Payline.Middle;
            freeSpinsAwarded = 5;
            freeSpinMultiplier = 2;
            freeSpinsCanRetrigger = true;

            gambleMaxRounds = 3;
            gambleWinChance = 0.5f;
        }

        /// <summary>Creates an in-memory instance with the default tuning (used by tests and tools).</summary>
        public static SlotConfig CreateDefault()
        {
            SlotConfig config = CreateInstance<SlotConfig>();
            config.ApplyDefaults();
            return config;
        }

        public SymbolDefinition GetDefinition(SlotSymbol symbol)
        {
            if (symbols != null)
            {
                foreach (SymbolDefinition definition in symbols)
                {
                    if (definition != null && definition.symbol == symbol)
                    {
                        return definition;
                    }
                }
            }

            throw new ArgumentException($"No SymbolDefinition configured for {symbol}.", nameof(symbol));
        }

        public int GetWeight(SlotSymbol symbol) => GetDefinition(symbol).weight;

        public int GetPayoutMultiplier(SlotSymbol symbol) => GetDefinition(symbol).payoutMultiplier;

        /// <summary>Builds the weighted picker used to draw symbols.</summary>
        public WeightedSymbolPicker CreatePicker()
        {
            var entries = new SymbolWeight[symbols.Length];
            for (int i = 0; i < symbols.Length; i++)
            {
                entries[i] = new SymbolWeight(symbols[i].symbol, symbols[i].weight);
            }

            return new WeightedSymbolPicker(entries);
        }

        /// <summary>
        /// Returns a human readable list of configuration problems (empty when the asset is valid).
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();

            if (startingCredits <= 0) errors.Add("startingCredits must be > 0.");
            if (bailoutAmount <= 0) errors.Add("bailoutAmount must be > 0.");
            if (betOptions == null || betOptions.Length == 0) errors.Add("betOptions must contain at least one bet.");
            else
            {
                foreach (int bet in betOptions)
                {
                    if (bet <= 0) errors.Add("Every bet option must be > 0.");
                }

                if (defaultBetIndex < 0 || defaultBetIndex >= betOptions.Length) errors.Add("defaultBetIndex is out of range.");
            }

            if (symbols == null || symbols.Length == 0) errors.Add("symbols must not be empty.");
            else
            {
                var seen = new HashSet<SlotSymbol>();
                long totalWeight = 0;
                foreach (SymbolDefinition definition in symbols)
                {
                    if (definition == null) { errors.Add("symbols contains a null entry."); continue; }
                    if (!seen.Add(definition.symbol)) errors.Add($"Duplicate symbol definition for {definition.symbol}.");
                    if (definition.weight < 0) errors.Add($"Weight of {definition.symbol} must not be negative.");
                    if (definition.payoutMultiplier < 0) errors.Add($"Payout of {definition.symbol} must not be negative.");
                    totalWeight += definition.weight;
                }

                if (totalWeight <= 0) errors.Add("Total symbol weight must be greater than zero.");
                if (!seen.Contains(jackpotSymbol)) errors.Add("jackpotSymbol is not present in symbols.");
                if (!seen.Contains(freeSpinTriggerSymbol)) errors.Add("freeSpinTriggerSymbol is not present in symbols.");
            }

            if (jackpotSeed < 0) errors.Add("jackpotSeed must not be negative.");
            if (jackpotResetAmount < 0) errors.Add("jackpotResetAmount must not be negative.");
            if (jackpotContributionRate < 0f || jackpotContributionRate > 0.25f) errors.Add("jackpotContributionRate must be within [0, 0.25].");
            if (freeSpinsAwarded < 0) errors.Add("freeSpinsAwarded must not be negative.");
            if (freeSpinMultiplier < 1) errors.Add("freeSpinMultiplier must be at least 1.");
            if (gambleMaxRounds < 1) errors.Add("gambleMaxRounds must be at least 1.");
            if (gambleWinChance <= 0f || gambleWinChance >= 1f) errors.Add("gambleWinChance must be between 0 and 1.");

            return errors;
        }
    }
}
