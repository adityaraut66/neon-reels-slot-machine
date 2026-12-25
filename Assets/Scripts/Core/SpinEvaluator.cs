using System;
using System.Collections.Generic;

namespace SlotGame.Core
{
    /// <summary>
    /// Pure payout rules. Given a grid it decides which paylines win and for how much.
    /// No side effects: the caller decides when credits actually move.
    /// </summary>
    public static class SpinEvaluator
    {
        /// <summary>
        /// Evaluates the three horizontal paylines.
        ///
        /// Rules (all in one place so they are easy to audit):
        ///   * A line wins when all three reels show the same symbol.
        ///   * Regular line payout = betReference * payoutMultiplier(symbol) * multiplier,
        ///     where multiplier is 1 in the base game and freeSpinMultiplier during free spins.
        ///   * Jackpot: jackpotLine filled with jackpotSymbol -> pays the progressive pot
        ///     (floored to whole credits). The pot is NOT multiplied by free spins. This line
        ///     replaces the regular payout of that symbol.
        ///   * Free spins: freeSpinTriggerLine filled with freeSpinTriggerSymbol -> awards
        ///     freeSpinsAwarded spins (also when triggered during free spins if retrigger is on).
        ///     The line still pays its regular payout like any other winning line.
        /// </summary>
        public static SpinOutcome Evaluate(
            SymbolGrid grid,
            SlotConfig config,
            int betReference,
            int multiplier,
            bool isFreeSpin,
            double jackpotPool)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (betReference < 0) throw new ArgumentOutOfRangeException(nameof(betReference));
            if (multiplier < 0) throw new ArgumentOutOfRangeException(nameof(multiplier));

            var wins = new List<LineWin>(3);
            int totalWin = 0;
            int freeSpinsAwarded = 0;
            int jackpotAmount = 0;
            bool wonJackpot = false;

            for (int row = 0; row < SymbolGrid.RowCount; row++)
            {
                var line = (Payline)row;
                if (!grid.TryGetLine(line, out SlotSymbol symbol))
                {
                    continue;
                }

                bool isJackpot = line == config.jackpotLine && symbol == config.jackpotSymbol;
                bool isTrigger = line == config.freeSpinTriggerLine && symbol == config.freeSpinTriggerSymbol;
                int freeSpinsFromLine = 0;

                if (isTrigger && (!isFreeSpin || config.freeSpinsCanRetrigger))
                {
                    freeSpinsFromLine = config.freeSpinsAwarded;
                }

                int payout;
                int appliedMultiplier = multiplier;

                if (isJackpot)
                {
                    // Floor to whole credits; the pot can never pay negative credits.
                    jackpotAmount = Math.Max(0, (int)Math.Floor(jackpotPool + 1e-9));
                    payout = jackpotAmount;
                    appliedMultiplier = 1;
                    wonJackpot = true;
                }
                else
                {
                    payout = betReference * config.GetPayoutMultiplier(symbol) * multiplier;
                }

                totalWin += payout;
                freeSpinsAwarded += freeSpinsFromLine;
                wins.Add(new LineWin(line, symbol, payout, isJackpot, freeSpinsFromLine > 0, freeSpinsFromLine, appliedMultiplier));
            }

            return new SpinOutcome(
                grid,
                wins,
                totalWin,
                jackpotAmount,
                wonJackpot,
                freeSpinsAwarded,
                isFreeSpin,
                betReference,
                multiplier);
        }
    }
}
