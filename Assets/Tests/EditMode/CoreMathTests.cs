using System;
using System.Collections.Generic;
using NUnit.Framework;
using SlotGame.Core;

namespace SlotGame.Tests
{
    /// <summary>Tests for RNG, weighted picking, configuration validation and payout evaluation.</summary>
    public sealed class CoreMathTests
    {
        // ------------------------------------------------------------------ RNG

        [Test]
        public void CryptoRng_NextInt_StaysInRange_AndCoversEveryValue()
        {
            var rng = new CryptoRandomSource();
            var seen = new HashSet<int>();
            for (int i = 0; i < 5000; i++)
            {
                int value = rng.NextInt(-3, 4);
                Assert.That(value, Is.InRange(-3, 3));
                seen.Add(value);
            }

            Assert.AreEqual(7, seen.Count, "Every value in the range should appear over 5000 draws.");
        }

        [Test]
        public void CryptoRng_NextInt_IsRoughlyUniform()
        {
            var rng = new CryptoRandomSource();
            const int buckets = 10;
            const int draws = 60000;
            var counts = new int[buckets];
            for (int i = 0; i < draws; i++)
            {
                counts[rng.NextInt(0, buckets)]++;
            }

            double expected = draws / (double)buckets;
            double chiSquare = 0;
            foreach (int count in counts)
            {
                double diff = count - expected;
                chiSquare += diff * diff / expected;
            }

            // 9 degrees of freedom: p < 0.001 starts around 27.9. With true randomness the chance
            // of failing this bound is below 0.1%.
            Assert.Less(chiSquare, 27.9, "Distribution looks biased: " + string.Join(",", counts));
        }

        [Test]
        public void CryptoRng_NextDouble_StaysInUnitInterval_WithSensibleMean()
        {
            var rng = new CryptoRandomSource();
            double sum = 0;
            const int draws = 20000;
            for (int i = 0; i < draws; i++)
            {
                double value = rng.NextDouble();
                Assert.That(value, Is.GreaterThanOrEqualTo(0d).And.LessThan(1d));
                sum += value;
            }

            double mean = sum / draws;
            Assert.That(mean, Is.InRange(0.48, 0.52), "Mean of NextDouble should be close to 0.5.");
        }

        [Test]
        public void CryptoRng_RejectsEmptyRanges()
        {
            var rng = new CryptoRandomSource();
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(5, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(6, 5));
            Assert.AreEqual(4, rng.NextInt(4, 5), "A single-value range must return that value.");
        }

        [Test]
        public void SystemRng_WithSameSeed_ProducesSameSequence()
        {
            var a = new SystemRandomSource(1234);
            var b = new SystemRandomSource(1234);
            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(a.NextInt(0, 1000), b.NextInt(0, 1000));
                Assert.AreEqual(a.NextDouble(), b.NextDouble(), 1e-12);
            }
        }

        // ------------------------------------------------------------------ weighted picker

        [Test]
        public void WeightedPicker_MapsRollsToTheRightSymbols_AtEveryBoundary()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            WeightedSymbolPicker picker = config.CreatePicker();
            Assert.AreEqual(100, picker.TotalWeight);

            var cases = new (int roll, SlotSymbol expected)[]
            {
                (0, SlotSymbol.Cherry), (35, SlotSymbol.Cherry),
                (36, SlotSymbol.Bell), (59, SlotSymbol.Bell),
                (60, SlotSymbol.Bar), (89, SlotSymbol.Bar),
                (90, SlotSymbol.Seven), (99, SlotSymbol.Seven)
            };

            foreach ((int roll, SlotSymbol expected) in cases)
            {
                var rng = new ScriptedRandom(new[] { roll });
                Assert.AreEqual(expected, picker.Pick(rng), $"Roll {roll} should map to {expected}.");
                Assert.AreEqual(0, rng.IntsRemaining);
            }
        }

        [Test]
        public void WeightedPicker_SkipsZeroWeightEntries()
        {
            var picker = new WeightedSymbolPicker(new[]
            {
                new SymbolWeight(SlotSymbol.Cherry, 0),
                new SymbolWeight(SlotSymbol.Bell, 3),
                new SymbolWeight(SlotSymbol.Bar, 0),
                new SymbolWeight(SlotSymbol.Seven, 1)
            });

            Assert.AreEqual(4, picker.TotalWeight);
            Assert.AreEqual(SlotSymbol.Bell, picker.Pick(new ScriptedRandom(new[] { 0 })));
            Assert.AreEqual(SlotSymbol.Bell, picker.Pick(new ScriptedRandom(new[] { 2 })));
            Assert.AreEqual(SlotSymbol.Seven, picker.Pick(new ScriptedRandom(new[] { 3 })));
            Assert.AreEqual(0d, picker.GetProbability(SlotSymbol.Cherry));
            Assert.AreEqual(0.75d, picker.GetProbability(SlotSymbol.Bell), 1e-12);
        }

        [Test]
        public void WeightedPicker_EmpiricalFrequenciesMatchWeights()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            WeightedSymbolPicker picker = config.CreatePicker();
            var rng = new SystemRandomSource(424242);
            var counts = new Dictionary<SlotSymbol, int>();
            const int draws = 100000;

            for (int i = 0; i < draws; i++)
            {
                SlotSymbol symbol = picker.Pick(rng);
                counts.TryGetValue(symbol, out int current);
                counts[symbol] = current + 1;
            }

            foreach (SymbolDefinition definition in config.symbols)
            {
                double expected = definition.weight / (double)picker.TotalWeight;
                double actual = counts[definition.symbol] / (double)draws;
                Assert.AreEqual(expected, actual, 0.006, $"{definition.symbol} frequency is off.");
            }
        }

        [Test]
        public void WeightedPicker_RejectsInvalidTables()
        {
            Assert.Throws<ArgumentException>(() => new WeightedSymbolPicker(new SymbolWeight[0]));
            Assert.Throws<ArgumentException>(() => new WeightedSymbolPicker(new[] { new SymbolWeight(SlotSymbol.Cherry, 0) }));
            Assert.Throws<ArgumentException>(() => new WeightedSymbolPicker(new[] { new SymbolWeight(SlotSymbol.Cherry, -5), new SymbolWeight(SlotSymbol.Bell, 5) }));
        }

        // ------------------------------------------------------------------ config

        [Test]
        public void DefaultConfig_IsValid_AndMatchesDocumentedPaytable()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            Assert.AreEqual(0, config.Validate().Count);
            Assert.AreEqual(1000, config.startingCredits);
            Assert.AreEqual(500, config.bailoutAmount);
            Assert.AreEqual(10, config.MinBet);

            Assert.AreEqual(36, config.GetWeight(SlotSymbol.Cherry));
            Assert.AreEqual(24, config.GetWeight(SlotSymbol.Bell));
            Assert.AreEqual(30, config.GetWeight(SlotSymbol.Bar));
            Assert.AreEqual(10, config.GetWeight(SlotSymbol.Seven));

            Assert.AreEqual(2, config.GetPayoutMultiplier(SlotSymbol.Cherry));
            Assert.AreEqual(4, config.GetPayoutMultiplier(SlotSymbol.Bell));
            Assert.AreEqual(4, config.GetPayoutMultiplier(SlotSymbol.Bar));
            Assert.AreEqual(15, config.GetPayoutMultiplier(SlotSymbol.Seven));

            Assert.AreEqual(5, config.freeSpinsAwarded);
            Assert.AreEqual(2, config.freeSpinMultiplier);
            Assert.AreEqual(0.03f, config.jackpotContributionRate, 1e-6f);
            Assert.AreEqual(1000, config.jackpotSeed);
            Assert.AreEqual(100, config.jackpotResetAmount);
        }

        [Test]
        public void ConfigValidation_ReportsBrokenSettings()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            foreach (SymbolDefinition definition in config.symbols)
            {
                definition.weight = 0;
            }

            List<string> errors = config.Validate();
            Assert.IsTrue(errors.Exists(e => e.Contains("Total symbol weight")));

            config = SlotConfig.CreateDefault();
            config.betOptions = new[] { 10, -5 };
            Assert.IsTrue(config.Validate().Exists(e => e.Contains("bet option")));

            config = SlotConfig.CreateDefault();
            config.symbols[0].weight = -1;
            Assert.IsTrue(config.Validate().Exists(e => e.Contains("Weight")));
        }

        // ------------------------------------------------------------------ evaluator

        [Test]
        public void Evaluator_PaysEachWinningRowBySymbolMultiplier()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Bar, SlotSymbol.Bell,
                SlotSymbol.Cherry, SlotSymbol.Bar, SlotSymbol.Bell,
                SlotSymbol.Cherry, SlotSymbol.Bar, SlotSymbol.Bell);

            SpinOutcome outcome = SpinEvaluator.Evaluate(grid, config, 10, 1, false, 1000.3);

            Assert.AreEqual(3, outcome.Wins.Count);
            Assert.AreEqual(20, outcome.Wins[0].Payout, "Cherry top line pays 10 x 2.");
            Assert.AreEqual(40, outcome.Wins[1].Payout, "BAR middle line pays 10 x 4.");
            Assert.AreEqual(40, outcome.Wins[2].Payout, "Bell bottom line pays 10 x 4 (no trigger on the bottom row).");
            Assert.AreEqual(100, outcome.TotalWin);
            Assert.IsFalse(outcome.WonJackpot);
            Assert.AreEqual(0, outcome.FreeSpinsAwarded, "Bells only trigger free spins on the middle line.");
            Assert.AreEqual(0, outcome.JackpotAmount);
        }

        [Test]
        public void Evaluator_LosingGrid_PaysNothing()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            SpinOutcome outcome = SpinEvaluator.Evaluate(TestHelpers.LosingGrid(), config, 50, 1, false, 1000);

            Assert.AreEqual(0, outcome.Wins.Count);
            Assert.AreEqual(0, outcome.TotalWin);
            Assert.IsFalse(outcome.IsWin);
            Assert.IsFalse(outcome.WonJackpot);
            Assert.AreEqual(0, outcome.FreeSpinsAwarded);
        }

        [Test]
        public void Evaluator_SevensOnTopOrBottom_AreRegularWins_NotJackpot()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            // Reels: [Seven, Cherry, Seven], [Seven, Bell, Seven], [Seven, BAR, Seven].
            // Top and bottom rows are three Sevens; the middle row is deliberately mixed.
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Seven, SlotSymbol.Cherry, SlotSymbol.Seven,
                SlotSymbol.Seven, SlotSymbol.Bell, SlotSymbol.Seven,
                SlotSymbol.Seven, SlotSymbol.Bar, SlotSymbol.Seven);

            SpinOutcome outcome = SpinEvaluator.Evaluate(grid, config, 10, 1, false, 5000);

            Assert.AreEqual(2, outcome.Wins.Count);
            Assert.IsFalse(outcome.WonJackpot, "Only the middle line pays the progressive jackpot.");
            Assert.AreEqual(150, outcome.Wins[0].Payout);
            Assert.AreEqual(150, outcome.Wins[1].Payout);
            Assert.AreEqual(300, outcome.TotalWin);
        }

        [Test]
        public void Evaluator_ThreeSevensOnMiddleLine_PaysJackpotInsteadOfLinePayout_NotMultiplied()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Bar);

            // Free-spin multiplier of 2 must NOT apply to the jackpot, but does apply to the other rows.
            SpinOutcome outcome = SpinEvaluator.Evaluate(grid, config, 10, 2, true, 1234.87);

            Assert.IsTrue(outcome.WonJackpot);
            Assert.AreEqual(1234, outcome.JackpotAmount, "Pot is floored to whole credits.");
            Assert.AreEqual(1234, outcome.Wins[1].Payout);
            Assert.IsTrue(outcome.Wins[1].IsJackpot);
            Assert.AreEqual(1, outcome.Wins[1].Multiplier);

            // Top Cherry: 10 x 2 x 2 = 40; bottom BAR: 10 x 4 x 2 = 80.
            Assert.AreEqual(40, outcome.Wins[0].Payout);
            Assert.AreEqual(80, outcome.Wins[2].Payout);
            Assert.AreEqual(1234 + 40 + 80, outcome.TotalWin);
        }

        [Test]
        public void Evaluator_ThreeBellsOnMiddleLine_AwardsFreeSpinsAndStillPaysTheLine()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Cherry,
                SlotSymbol.Bar, SlotSymbol.Bell, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Cherry);

            SpinOutcome baseOutcome = SpinEvaluator.Evaluate(grid, config, 10, 1, false, 1000);

            Assert.AreEqual(1, baseOutcome.Wins.Count);
            Assert.AreEqual(40, baseOutcome.TotalWin, "Bell line pays 10 x 4.");
            Assert.AreEqual(5, baseOutcome.FreeSpinsAwarded);
            Assert.IsTrue(baseOutcome.Wins[0].AwardsFreeSpins);
            Assert.IsTrue(baseOutcome.TriggersFreeSpins);

            // During free spins the payout is doubled and the trigger retriggers for +5.
            SpinOutcome freeOutcome = SpinEvaluator.Evaluate(grid, config, 10, 2, true, 1000);
            Assert.AreEqual(80, freeOutcome.TotalWin);
            Assert.AreEqual(5, freeOutcome.FreeSpinsAwarded);
            Assert.AreEqual(2, freeOutcome.Wins[0].Multiplier);

            // Retriggering can be disabled in the config.
            config.freeSpinsCanRetrigger = false;
            SpinOutcome noRetrigger = SpinEvaluator.Evaluate(grid, config, 10, 2, true, 1000);
            Assert.AreEqual(80, noRetrigger.TotalWin);
            Assert.AreEqual(0, noRetrigger.FreeSpinsAwarded);
            Assert.IsFalse(noRetrigger.TriggersFreeSpins);
        }

        [Test]
        public void Evaluator_TwoOfAKind_DoesNotPay()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            // Reels: [Cherry, Bell, Seven], [Cherry, Bell, Seven], [BAR, Cherry, Cherry].
            // Every row has exactly two matching symbols, which must not pay.
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Seven,
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Seven,
                SlotSymbol.Bar, SlotSymbol.Cherry, SlotSymbol.Cherry);

            SpinOutcome outcome = SpinEvaluator.Evaluate(grid, config, 100, 1, false, 1000);
            Assert.AreEqual(0, outcome.TotalWin);
            Assert.AreEqual(0, outcome.Wins.Count);
        }

        [Test]
        public void Evaluator_HasWinOn_ReportsWinningLines()
        {
            SlotConfig config = SlotConfig.CreateDefault();
            // Reels: [Cherry, Bell, Bell], [Cherry, Bar, Bar], [Cherry, Seven, Seven].
            // Only the top row matches; the middle and bottom rows are deliberately mixed.
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Bell,
                SlotSymbol.Cherry, SlotSymbol.Bar, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Seven);

            SpinOutcome outcome = SpinEvaluator.Evaluate(grid, config, 10, 1, false, 1000);
            Assert.IsTrue(outcome.HasWinOn(Payline.Top));
            Assert.IsFalse(outcome.HasWinOn(Payline.Middle));
            Assert.IsFalse(outcome.HasWinOn(Payline.Bottom));
        }
    }
}
