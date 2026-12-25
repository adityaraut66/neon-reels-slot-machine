using System;
using System.Collections.Generic;

namespace SlotGame.Core
{
    /// <summary>
    /// The complete, immutable record of what a single spin produced.
    /// Produced by <see cref="SpinEvaluator"/> before any credits move; the session later commits it.
    /// </summary>
    public sealed class SpinOutcome
    {
        private static readonly LineWin[] NoWins = new LineWin[0];

        /// <summary>The 3 x 3 grid of symbols that was drawn for this spin.</summary>
        public SymbolGrid Grid { get; }

        /// <summary>Every winning payline, in top-to-bottom order.</summary>
        public IReadOnlyList<LineWin> Wins { get; }

        /// <summary>Total credits won by this spin (sum of all line payouts, jackpot included).</summary>
        public int TotalWin { get; }

        /// <summary>Credits awarded by the progressive jackpot (0 if it was not hit).</summary>
        public int JackpotAmount { get; }

        /// <summary>True when the middle line showed three jackpot symbols.</summary>
        public bool WonJackpot { get; }

        /// <summary>Total free spins awarded by this spin (0 if none).</summary>
        public int FreeSpinsAwarded { get; }

        /// <summary>True when this spin was played with a free spin (no credits were charged).</summary>
        public bool IsFreeSpin { get; }

        /// <summary>The stake the payout maths used (the paid bet, also used as reference on free spins).</summary>
        public int BetReference { get; }

        /// <summary>Win multiplier applied to regular line payouts (1 in the base game, e.g. 2 on free spins).</summary>
        public int Multiplier { get; }

        public bool IsWin => TotalWin > 0;
        public bool TriggersFreeSpins => FreeSpinsAwarded > 0;

        public SpinOutcome(
            SymbolGrid grid,
            IReadOnlyList<LineWin> wins,
            int totalWin,
            int jackpotAmount,
            bool wonJackpot,
            int freeSpinsAwarded,
            bool isFreeSpin,
            int betReference,
            int multiplier)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Wins = wins ?? NoWins;
            TotalWin = totalWin;
            JackpotAmount = jackpotAmount;
            WonJackpot = wonJackpot;
            FreeSpinsAwarded = freeSpinsAwarded;
            IsFreeSpin = isFreeSpin;
            BetReference = betReference;
            Multiplier = multiplier;
        }

        /// <summary>True when at least one winning line sits on the given payline.</summary>
        public bool HasWinOn(Payline line)
        {
            for (int i = 0; i < Wins.Count; i++)
            {
                if (Wins[i].Line == line)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
