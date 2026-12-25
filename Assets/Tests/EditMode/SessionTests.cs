using System;
using NUnit.Framework;
using SlotGame.Core;

namespace SlotGame.Tests
{
    /// <summary>Tests for the session accounting: two-phase spins, free spins, jackpot, gamble, bailout.</summary>
    public sealed class SessionTests
    {
        private static SlotConfig NewConfig() => SlotConfig.CreateDefault();

        private static ScriptedRandom RngFor(SymbolGrid grid, params double[] doubles)
        {
            return new ScriptedRandom(TestHelpers.RollsFor(grid), doubles);
        }

        /// <summary>Nine Cherry rolls: every row wins 10 x 2 = 20 at the default 10 G bet (60 G total).</summary>
        private static ScriptedRandom TripleCherryRng(params double[] doubles)
        {
            return RngFor(TestHelpers.UniformGrid(SlotSymbol.Cherry), doubles);
        }

        /// <summary>Middle row Bells, everything else mixed: pays 40 G and awards 5 free spins.</summary>
        private static ScriptedRandom TripleBellMiddleRng(params double[] doubles)
        {
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Bar,
                SlotSymbol.Bar, SlotSymbol.Bell, SlotSymbol.Cherry,
                SlotSymbol.Cherry, SlotSymbol.Bell, SlotSymbol.Bar);
            return RngFor(grid, doubles);
        }

        /// <summary>Middle row Sevens: hits the progressive jackpot.</summary>
        private static ScriptedRandom TripleSevenMiddleRng(params double[] doubles)
        {
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Cherry,
                SlotSymbol.Bar, SlotSymbol.Seven, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Cherry);
            return RngFor(grid, doubles);
        }

        private static ScriptedRandom LosingRng(params double[] doubles)
        {
            return RngFor(TestHelpers.LosingGrid(), doubles);
        }

        // ------------------------------------------------------------------ initial state

        [Test]
        public void NewSession_StartsWithDefaultBalanceSeededJackpotAndFirstBet()
        {
            var session = new SlotGameSession(NewConfig());

            Assert.AreEqual(1000, session.Credits);
            Assert.AreEqual(1000.0, session.JackpotPool, 1e-9);
            Assert.AreEqual(1000, session.JackpotAmount);
            Assert.AreEqual(0, session.BetIndex);
            Assert.AreEqual(10, session.CurrentBet);
            Assert.AreEqual(0, session.FreeSpinsRemaining);
            Assert.IsTrue(session.CanSpin);
            Assert.IsFalse(session.CanGamble);
            Assert.IsFalse(session.HasPendingSpin);
            Assert.IsFalse(session.NeedsBailout);
        }

        // ------------------------------------------------------------------ two-phase spin accounting

        [Test]
        public void BeginSpin_TakesStakeAndAccruesJackpot_ButDoesNotCreditWinUntilCommit()
        {
            var session = new SlotGameSession(NewConfig());

            SpinOutcome outcome = session.BeginSpin(TripleCherryRng());

            Assert.AreEqual(60, outcome.TotalWin, "All Cherry grid: three lines x 10 x 2.");
            Assert.AreEqual(990, session.Credits, "Stake leaves the balance immediately.");
            Assert.AreEqual(10, session.TotalWagered);
            Assert.AreEqual(1000.3, session.JackpotPool, 1e-6, "3% of the 10 G stake goes to the pot.");
            Assert.AreEqual(0, session.LastWin, "Win is only recorded on commit.");
            Assert.AreEqual(0, session.TotalWon);
            Assert.IsTrue(session.HasPendingSpin);
            Assert.AreSame(outcome, session.PendingOutcome);
            Assert.IsFalse(session.CanSpin, "Only one spin may be pending at a time.");

            SpinOutcome committed = session.CommitPendingWin();

            Assert.AreSame(outcome, committed);
            Assert.AreEqual(1050, session.Credits, "Win is credited on commit.");
            Assert.AreEqual(60, session.LastWin);
            Assert.AreEqual(60, session.TotalWon);
            Assert.AreEqual(1, session.BaseSpinsPlayed);
            Assert.AreEqual(0, session.FreeSpinsPlayed);
            Assert.IsFalse(session.HasPendingSpin);
            Assert.IsTrue(session.CanSpin);
        }

        [Test]
        public void Session_RejectsIllegalSpinCalls()
        {
            var session = new SlotGameSession(NewConfig());
            Assert.Throws<ArgumentNullException>(() => session.BeginSpin(null));
            Assert.Throws<InvalidOperationException>(() => session.CommitPendingWin(), "Nothing pending yet.");

            session.BeginSpin(TripleCherryRng());
            Assert.Throws<InvalidOperationException>(() => session.BeginSpin(TripleCherryRng()), "Second spin while one is pending.");

            session.CommitPendingWin();
            session.RestoreProgress(5, 1000, 0);
            Assert.IsFalse(session.CanSpin, "5 G cannot cover the 10 G minimum bet.");
            Assert.Throws<InvalidOperationException>(() => session.BeginSpin(LosingRng()));
        }

        [Test]
        public void LosingSpin_OnlyLosesTheStake()
        {
            var session = new SlotGameSession(NewConfig());
            session.BeginSpin(LosingRng());
            session.CommitPendingWin();

            Assert.AreEqual(990, session.Credits);
            Assert.AreEqual(0, session.LastWin);
            Assert.IsFalse(session.CanGamble);
            Assert.AreEqual(1, session.BaseSpinsPlayed);
        }

        // ------------------------------------------------------------------ free spins

        [Test]
        public void FreeSpins_AreAwardedOnCommit_PlayedForFree_WithDoubleWins_AndRunOut()
        {
            var session = new SlotGameSession(NewConfig());

            // Spin 1 (paid): three Bells on the middle line -> 40 G + 5 free spins.
            SpinOutcome trigger = session.BeginSpin(TripleBellMiddleRng());
            Assert.AreEqual(40, trigger.TotalWin);
            Assert.AreEqual(5, trigger.FreeSpinsAwarded);
            Assert.AreEqual(0, session.FreeSpinsRemaining, "Free spins are added on commit, not on begin.");

            session.CommitPendingWin();
            Assert.AreEqual(1030, session.Credits);
            Assert.AreEqual(5, session.FreeSpinsRemaining);
            Assert.AreEqual(5, session.FreeSpinsAwardedTotal);
            Assert.AreEqual(1, session.FreeSpinAwards);
            Assert.IsTrue(session.InFreeSpins);
            Assert.IsTrue(session.NextSpinIsFree);
            Assert.IsFalse(session.CanGamble, "No gambling while free spins are owed.");

            // Spin 2: first free spin. All Cherry -> 10 x 2 x 2 (multiplier) = 40 per line, 120 total.
            double potBefore = session.JackpotPool;
            int creditsBefore = session.Credits;
            SpinOutcome freeWin = session.BeginSpin(TripleCherryRng());

            Assert.IsTrue(freeWin.IsFreeSpin);
            Assert.AreEqual(2, freeWin.Multiplier);
            Assert.AreEqual(120, freeWin.TotalWin);
            Assert.AreEqual(creditsBefore, session.Credits, "Free spins cost nothing.");
            Assert.AreEqual(10, session.TotalWagered, "Free spins add nothing to the wager.");
            Assert.AreEqual(potBefore, session.JackpotPool, 1e-9, "Free spins do not feed the jackpot.");
            Assert.AreEqual(4, session.FreeSpinsRemaining);

            session.CommitPendingWin();
            Assert.AreEqual(1150, session.Credits);
            Assert.AreEqual(1, session.FreeSpinsPlayed);
            Assert.AreEqual(160, session.TotalWon);

            // Spins 3-6: four more free spins that lose. Only 4 remain, so all four are free.
            for (int i = 0; i < 4; i++)
            {
                SpinOutcome spin = session.BeginSpin(LosingRng());
                Assert.IsTrue(spin.IsFreeSpin, $"Spin {i + 1} of the remaining free spins should be free.");
                session.CommitPendingWin();
            }

            Assert.AreEqual(0, session.FreeSpinsRemaining);
            Assert.AreEqual(5, session.FreeSpinsPlayed);
            Assert.AreEqual(1150, session.Credits);
            Assert.IsFalse(session.InFreeSpins);
            Assert.IsTrue(session.NextSpinIsFree == false);

            // Spin 7: back to paid spins; the stake is charged again.
            SpinOutcome paid = session.BeginSpin(LosingRng());
            Assert.IsFalse(paid.IsFreeSpin);
            Assert.AreEqual(1140, session.Credits);
            session.CommitPendingWin();
            Assert.AreEqual(2, session.BaseSpinsPlayed);
            Assert.AreEqual(1, session.FreeSpinAwards);
        }

        [Test]
        public void FreeSpins_CanRetriggerDuringFreeSpins()
        {
            var session = new SlotGameSession(NewConfig());
            session.BeginSpin(TripleBellMiddleRng());
            session.CommitPendingWin();
            Assert.AreEqual(5, session.FreeSpinsRemaining);

            // First free spin retriggers: middle Bells again -> 40 x 2 = 80 G and +5 free spins.
            SpinOutcome retrigger = session.BeginSpin(TripleBellMiddleRng());
            Assert.AreEqual(80, retrigger.TotalWin);
            Assert.AreEqual(5, retrigger.FreeSpinsAwarded);
            Assert.AreEqual(4, session.FreeSpinsRemaining);

            session.CommitPendingWin();
            Assert.AreEqual(9, session.FreeSpinsRemaining, "4 left + 5 retriggered.");
            Assert.AreEqual(10, session.FreeSpinsAwardedTotal);
            Assert.AreEqual(2, session.FreeSpinAwards);
            Assert.AreEqual(1110, session.Credits, "1000 - 10 + 40 + 80.");
        }

        [Test]
        public void FreeSpins_CannotBeTriggeredWhenRetriggerIsDisabled()
        {
            SlotConfig config = NewConfig();
            config.freeSpinsCanRetrigger = false;
            var session = new SlotGameSession(config);

            session.BeginSpin(TripleBellMiddleRng());
            session.CommitPendingWin();
            Assert.AreEqual(5, session.FreeSpinsRemaining);

            SpinOutcome spin = session.BeginSpin(TripleBellMiddleRng());
            Assert.AreEqual(80, spin.TotalWin, "The Bell line still pays double.");
            Assert.AreEqual(0, spin.FreeSpinsAwarded);
            session.CommitPendingWin();
            Assert.AreEqual(4, session.FreeSpinsRemaining);
        }

        // ------------------------------------------------------------------ progressive jackpot

        [Test]
        public void Jackpot_PaysThePotOnCommit_AndRestartsAtResetAmount()
        {
            var session = new SlotGameSession(NewConfig());
            session.RestoreProgress(1000, 2500.75, 0);

            // The 10 G stake adds 0.30 to the pot before the grid is evaluated: 2500.75 + 0.30 = 2501.05.
            // The grid (see TripleSevenMiddleRng) only completes the middle line, so the win is
            // exactly the pot floored to 2501 whole credits.
            SpinOutcome outcome = session.BeginSpin(TripleSevenMiddleRng());

            Assert.IsTrue(outcome.WonJackpot);
            Assert.AreEqual(2501, outcome.JackpotAmount, "The pot is floored to whole credits.");
            Assert.AreEqual(2501, outcome.TotalWin, "Only the middle line wins on this grid.");
            Assert.AreEqual(1, outcome.Wins.Count);
            Assert.IsTrue(outcome.Wins[0].IsJackpot);
            Assert.AreEqual(990, session.Credits, "Nothing is credited before the commit.");

            SpinOutcome committed = session.CommitPendingWin();

            Assert.AreSame(outcome, committed);
            Assert.AreEqual(3491, session.Credits, "990 + 2501.");
            Assert.AreEqual(2501, session.LastWin);
            Assert.IsTrue(session.LastWinWasJackpot);
            Assert.AreEqual(100, session.JackpotAmount, "Pot restarts at the reset amount.");
            Assert.AreEqual(100.0, session.JackpotPool, 1e-9);
            Assert.AreEqual(1, session.JackpotsWon);
            Assert.IsTrue(session.CanSpin, "Credits from the jackpot can be played.");

            // The freshly reset pot grows again from the next paid stake.
            session.BeginSpin(LosingRng());
            Assert.AreEqual(100.3, session.JackpotPool, 1e-6);
        }

        [Test]
        public void Jackpot_IsNotDoubledByTheFreeSpinMultiplier_ButOtherLinesAre()
        {
            var session = new SlotGameSession(NewConfig());
            session.RestoreProgress(1000, 2000.5, 0);

            // Trigger free spins with a paid spin first.
            session.BeginSpin(TripleBellMiddleRng());
            session.CommitPendingWin();
            Assert.AreEqual(5, session.FreeSpinsRemaining);

            // Free spin: middle Sevens plus top and bottom Sevens? Build explicitly:
            // top Cherry, middle Seven, bottom BAR -> jackpot + 10x2x2 + 10x4x2.
            SymbolGrid grid = TestHelpers.Grid(
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Bar,
                SlotSymbol.Cherry, SlotSymbol.Seven, SlotSymbol.Bar);
            SpinOutcome outcome = session.BeginSpin(RngFor(grid));

            Assert.IsTrue(outcome.IsFreeSpin);
            double potAtDraw = 2000.5 + 0.3;
            int expectedPot = (int)Math.Floor(potAtDraw + 1e-9);
            Assert.AreEqual(expectedPot, outcome.JackpotAmount);
            Assert.AreEqual(1, outcome.Wins[1].Multiplier, "Jackpot line is never multiplied.");
            Assert.AreEqual(40 + 80, outcome.Wins[0].Payout + outcome.Wins[2].Payout, "Cherry 10x2x2=40, BAR 10x4x2=80.");
            Assert.AreEqual(expectedPot + 120, outcome.TotalWin);

            session.CommitPendingWin();
            Assert.AreEqual(100, session.JackpotAmount, "Pot resets after a free-spin jackpot too.");
            Assert.AreEqual(4, session.FreeSpinsRemaining, "One free spin consumed; the jackpot does not remove the rest.");
        }

        // ------------------------------------------------------------------ gamble

        [Test]
        public void Gamble_WinDoublesTheWin_LossTakesItBack()
        {
            var session = new SlotGameSession(NewConfig());
            session.BeginSpin(TripleCherryRng());
            session.CommitPendingWin();
            Assert.AreEqual(1050, session.Credits);
            Assert.AreEqual(60, session.LastWin);
            Assert.IsTrue(session.CanGamble);

            // Win: the 60 G on the table is matched, so 60 G more is credited and the win doubles.
            Assert.AreEqual(GambleResult.Won, session.Gamble(new ScriptedRandom(doubles: new[] { 0.10 })));
            Assert.AreEqual(1110, session.Credits, "990 after the stake + 60 original win + 60 gamble win.");
            Assert.AreEqual(120, session.LastWin, "The win on the table doubles.");
            Assert.AreEqual(1, session.GambleRound);
            Assert.AreEqual(120, session.TotalWon);
            Assert.IsTrue(session.CanGamble);

            // Loss: the whole 120 G on the table is taken back, leaving only the post-stake balance.
            Assert.AreEqual(GambleResult.Lost, session.Gamble(new ScriptedRandom(doubles: new[] { 0.90 })));
            Assert.AreEqual(990, session.Credits, "The doubled win is taken back in full.");
            Assert.AreEqual(0, session.LastWin);
            Assert.AreEqual(2, session.GambleRound);
            Assert.AreEqual(0, session.TotalWon, "TotalWon always equals Credits - startingCredits + TotalWagered.");
            Assert.IsFalse(session.CanGamble);
            Assert.AreEqual(GambleResult.NotAllowed, session.Gamble(new ScriptedRandom(doubles: new[] { 0.10 })));
            Assert.AreEqual(990, session.Credits);
        }

        [Test]
        public void Gamble_StopsAtTheRoundCap()
        {
            SlotConfig config = NewConfig();
            config.gambleMaxRounds = 2;
            var session = new SlotGameSession(config);

            session.BeginSpin(TripleCherryRng());
            session.CommitPendingWin();

            Assert.AreEqual(GambleResult.Won, session.Gamble(new ScriptedRandom(doubles: new[] { 0.2 })));
            Assert.AreEqual(GambleResult.Won, session.Gamble(new ScriptedRandom(doubles: new[] { 0.2 })));
            Assert.AreEqual(240, session.LastWin);
            Assert.AreEqual(2, session.GambleRound);
            Assert.IsFalse(session.CanGamble, "Round cap reached.");
            Assert.AreEqual(GambleResult.NotAllowed, session.Gamble(new ScriptedRandom(doubles: new[] { 0.2 })));
            Assert.AreEqual(240, session.LastWin, "A refused gamble changes nothing.");
        }

        [Test]
        public void Gamble_IsRefusedForJackpots_AndAtExactBoundaryChance()
        {
            var session = new SlotGameSession(NewConfig());
            session.RestoreProgress(1000, 1500, 0);
            session.BeginSpin(TripleSevenMiddleRng());
            session.CommitPendingWin();

            Assert.IsTrue(session.LastWinWasJackpot);
            Assert.IsFalse(session.CanGamble, "Jackpot wins cannot be gambled.");
            Assert.AreEqual(GambleResult.NotAllowed, session.Gamble(new ScriptedRandom(doubles: new[] { 0.01 })));

            // With a 50% win chance, a draw of exactly 0.5 is a loss (strictly-less-than comparison).
            var fresh = new SlotGameSession(NewConfig());
            fresh.BeginSpin(TripleCherryRng());
            fresh.CommitPendingWin();
            Assert.AreEqual(GambleResult.Lost, fresh.Gamble(new ScriptedRandom(doubles: new[] { 0.5 })));
        }

        // ------------------------------------------------------------------ bet management

        [Test]
        public void Bet_CanBeSteppedAndSelected_ButLocksDuringSpinsAndFreeSpins()
        {
            var session = new SlotGameSession(NewConfig());

            Assert.IsTrue(session.StepBet(1));
            Assert.AreEqual(50, session.CurrentBet);
            Assert.IsTrue(session.StepBet(1));
            Assert.AreEqual(100, session.CurrentBet);
            Assert.IsFalse(session.StepBet(1), "Already at the highest bet.");
            Assert.IsFalse(session.SelectBet(2), "Selecting the current bet is not a change.");

            Assert.IsTrue(session.SelectBet(0));
            Assert.AreEqual(10, session.CurrentBet);
            Assert.IsFalse(session.StepBet(-1), "Already at the lowest bet.");
            Assert.IsFalse(session.SelectBet(5), "Out of range.");

            // Locked while a spin is pending.
            session.BeginSpin(LosingRng());
            Assert.IsFalse(session.CanChangeBet);
            Assert.IsFalse(session.StepBet(1));
            Assert.IsFalse(session.SelectBet(2));
            session.CommitPendingWin();
            Assert.AreEqual(10, session.CurrentBet);

            // Locked while free spins are owed or running.
            session.BeginSpin(TripleBellMiddleRng());
            session.CommitPendingWin();
            Assert.AreEqual(5, session.FreeSpinsRemaining);
            Assert.IsFalse(session.CanChangeBet);
            Assert.IsFalse(session.StepBet(1));
            Assert.IsTrue(session.SelectBet(0) == false);
            session.BeginSpin(LosingRng());
            Assert.IsFalse(session.CanChangeBet, "Locked during a free spin as well.");
            session.CommitPendingWin();
        }

        [Test]
        public void SelectHighestAffordableBet_DropsToABetTheBalanceCanCover()
        {
            var session = new SlotGameSession(NewConfig());
            session.RestoreProgress(30, 1000, 2); // 30 G balance, 100 G selected
            Assert.AreEqual(100, session.CurrentBet);

            Assert.IsTrue(session.SelectHighestAffordableBet());
            Assert.AreEqual(10, session.CurrentBet, "Only the 10 G option is affordable with 30 G.");

            session.RestoreProgress(80, 1000, 2);
            Assert.IsTrue(session.SelectHighestAffordableBet());
            Assert.AreEqual(50, session.CurrentBet, "80 G can afford the 50 G bet but not 100 G.");

            session.RestoreProgress(500, 1000, 2);
            Assert.IsFalse(session.SelectHighestAffordableBet(), "Nothing to do when the bet is already affordable.");
            Assert.AreEqual(100, session.CurrentBet);
        }

        // ------------------------------------------------------------------ bailout

        [Test]
        public void Bailout_IsOnlyGrantedBelowTheMinimumBet()
        {
            var session = new SlotGameSession(NewConfig());
            session.RestoreProgress(9, 1000, 0);
            Assert.IsTrue(session.NeedsBailout);
            Assert.IsFalse(session.CanSpin);

            Assert.AreEqual(500, session.ClaimBailout());
            Assert.AreEqual(509, session.Credits);
            Assert.AreEqual(1, session.BailoutsClaimed);
            Assert.IsFalse(session.NeedsBailout);
            Assert.IsTrue(session.CanSpin);

            Assert.AreEqual(0, session.ClaimBailout(), "No second bailout while solvent.");
            Assert.AreEqual(509, session.Credits);

            session.RestoreProgress(10, 1000, 0);
            Assert.IsFalse(session.NeedsBailout, "Exactly the minimum bet is not broke.");
            Assert.AreEqual(0, session.ClaimBailout());
        }

        [Test]
        public void Bailout_IsNotOfferedWhileFreeSpinsAreOwed()
        {
            // Config where the Bell line itself pays nothing, so triggering free spins leaves the
            // player with an empty wallet: the owed free spins must still be playable, and the
            // bailout only becomes available once the last free spin has been used.
            SlotConfig config = NewConfig();
            config.startingCredits = 10;
            config.GetDefinition(SlotSymbol.Bell).payoutMultiplier = 0;
            var session = new SlotGameSession(config);

            session.BeginSpin(TripleBellMiddleRng());
            session.CommitPendingWin();

            Assert.AreEqual(0, session.Credits);
            Assert.AreEqual(5, session.FreeSpinsRemaining);
            Assert.IsFalse(session.NeedsBailout, "Free spins are owed, so the player is not stuck.");
            Assert.IsFalse(session.CanSpin == false);
            Assert.IsTrue(session.CanSpin, "Free spins can always be played, even with 0 credits.");
            Assert.AreEqual(0, session.ClaimBailout(), "No bailout while free spins are owed.");
            Assert.IsFalse(session.CanGamble, "No gambling while free spins are owed.");

            for (int i = 0; i < 5; i++)
            {
                SpinOutcome spin = session.BeginSpin(LosingRng());
                Assert.IsTrue(spin.IsFreeSpin);
                session.CommitPendingWin();
            }

            Assert.AreEqual(0, session.FreeSpinsRemaining);
            Assert.IsTrue(session.NeedsBailout, "Now that the feature is over the bailout is due.");
            Assert.IsFalse(session.CanSpin);
            Assert.AreEqual(500, session.ClaimBailout());
            Assert.AreEqual(500, session.Credits);
            Assert.IsTrue(session.CanSpin);
        }

        // ------------------------------------------------------------------ reset / restore

        [Test]
        public void Reset_RestoresEverythingToTheInitialState()
        {
            var session = new SlotGameSession(NewConfig());
            session.SelectBet(2);
            session.BeginSpin(TripleSevenMiddleRng());
            session.CommitPendingWin();
            session.Reset();

            Assert.AreEqual(1000, session.Credits);
            Assert.AreEqual(1000.0, session.JackpotPool, 1e-9);
            Assert.AreEqual(0, session.BetIndex);
            Assert.AreEqual(0, session.FreeSpinsRemaining);
            Assert.AreEqual(0, session.LastWin);
            Assert.AreEqual(0, session.BaseSpinsPlayed);
            Assert.AreEqual(0, session.JackpotsWon);
            Assert.IsFalse(session.HasPendingSpin);
        }

        [Test]
        public void RestoreProgress_ClampsInvalidValues()
        {
            var session = new SlotGameSession(NewConfig());
            session.RestoreProgress(-50, 5.0, 99);

            Assert.AreEqual(0, session.Credits);
            Assert.AreEqual(100, session.JackpotAmount, "Pot never restores below the reset amount.");
            Assert.AreEqual(session.Config.betOptions.Length - 1, session.BetIndex);
        }

        // ------------------------------------------------------------------ statistical sanity

        [Test]
        public void SeededSimulation_MatchesExpectedRtpHitRateAndFeatureRates()
        {
            SlotConfig config = NewConfig();
            var session = new SlotGameSession(config);
            var rng = new SystemRandomSource(20261225);
            const int baseSpins = 200000;
            int winningSpins = 0;

            while (session.BaseSpinsPlayed < baseSpins)
            {
                if (!session.CanSpin)
                {
                    if (session.NeedsBailout)
                    {
                        session.ClaimBailout();
                        continue;
                    }

                    Assert.Fail("Session stuck with no legal action at base spin " + session.BaseSpinsPlayed);
                }

                SpinOutcome outcome = session.BeginSpin(rng);
                session.CommitPendingWin();
                if (outcome.IsWin) winningSpins++;
            }

            double rtp = session.TotalWon / (double)session.TotalWagered;
            int totalSpins = session.BaseSpinsPlayed + session.FreeSpinsPlayed;
            double hitRate = winningSpins / (double)totalSpins;
            double freeSpinAwardRate = session.FreeSpinAwards / (double)session.BaseSpinsPlayed;
            double jackpotRate = session.JackpotsWon / (double)session.BaseSpinsPlayed;

            TestContext.WriteLine(
                $"RTP={rtp:P2} hit={hitRate:P2} FS-awards/100spins={freeSpinAwardRate * 100:F2} " +
                $"JPs/1000spins={jackpotRate * 1000:F2} wager={session.TotalWagered} won={session.TotalWon}");

            Assert.AreEqual((long)session.BaseSpinsPlayed * 10, session.TotalWagered, "Every paid spin costs 10 G; free spins are free.");
            Assert.That(rtp, Is.InRange(0.90, 1.00), "RTP should sit near the designed ~95%.");
            Assert.That(hitRate, Is.InRange(0.20, 0.29), "Roughly one in four spins should win something.");
            Assert.That(freeSpinAwardRate, Is.InRange(0.011, 0.019), "Free spins should trigger ~1.48 times per 100 paid spins.");
            Assert.That(jackpotRate, Is.InRange(0.0006, 0.0015), "Jackpot should hit roughly once per 1000 paid spins.");
        }
    }
}
