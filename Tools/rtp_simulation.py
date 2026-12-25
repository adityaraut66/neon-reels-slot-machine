#!/usr/bin/env python3
"""Monte Carlo verification of the slot's payout model (mirrors SlotGame.Core).

The C# core (Assets/Scripts/Core) is the source of truth; this script is an
independent re-implementation used to tune the symbol weights and to document
the expected return. Run it after changing any number in SlotConfig:

    python Tools/rtp_simulation.py                # 500,000 base spins
    python Tools/rtp_simulation.py 2000000 --seed 7
    python Tools/rtp_simulation.py --bet 100

Model (identical to SlotGameSession + SpinEvaluator):
  * 3 reels x 3 rows, each cell an independent weighted draw.
  * Weights: Cherry 36, Bell 24, BAR 30, Seven 10 (total 100).
  * A horizontal line wins when all three reels show the same symbol.
  * Line payout = bet * symbol multiplier * multiplier
    (Cherry x2, Bell x4, BAR x4, Seven x15; multiplier = 1 in base game, 2 in
    free spins).
  * Middle line, three Sevens: pays the whole jackpot pot (floored), NOT
    multiplied by free spins, and resets the pot to jackpotResetAmount.
  * Middle line, three Bells: awards 5 free spins (also when retriggered during
    free spins). The line still pays its normal x4.
  * Every PAID spin adds 3% of the bet to the pot (seed 1000, reset 100).
  * Free spins are played automatically at the bet that triggered them.
"""
from __future__ import annotations

import argparse
import math
import random
from dataclasses import dataclass

# --------------------------------------------------------------------------- config
BET_OPTIONS = (10, 50, 100)
CHERRY, BELL, BAR, SEVEN = "Cherry", "Bell", "BAR", "Seven"
WEIGHTS = {CHERRY: 36, BELL: 24, BAR: 30, SEVEN: 10}
PAYOUTS = {CHERRY: 2, BELL: 4, BAR: 4, SEVEN: 15}
TOTAL_WEIGHT = sum(WEIGHTS.values())

JACKPOT_SEED = 1000.0
JACKPOT_RESET = 100.0
JACKPOT_CONTRIBUTION = 0.03

FREE_SPINS_AWARDED = 5
FREE_SPIN_MULTIPLIER = 2
FREE_SPINS_CAN_RETRIGGER = True

ROWS = 3  # top, middle (jackpot / free-spin trigger line), bottom
MIDDLE = 1
JACKPOT_SYMBOL = SEVEN
TRIGGER_SYMBOL = BELL


@dataclass
class Stats:
    base_spins: int = 0
    free_spins: int = 0
    wagered: int = 0
    won_base_lines: int = 0
    won_free_lines: int = 0
    won_jackpot: int = 0
    fs_awards: int = 0
    jackpots: int = 0
    winning_base_spins: int = 0
    winning_free_spins: int = 0


def build_cumulative() -> list[tuple[int, str]]:
    table, acc = [], 0
    for symbol, weight in WEIGHTS.items():
        acc += weight
        table.append((acc, symbol))
    return table


def make_draw(rng: random.Random, table):
    """Uniform integer roll in [0, TOTAL_WEIGHT) mapped onto the weight table."""
    def draw() -> str:
        roll = rng.randrange(TOTAL_WEIGHT)
        for limit, symbol in table:
            if roll < limit:
                return symbol
        return table[-1][1]
    return draw


def evaluate(reels: list[list[str]], bet: int, multiplier: int, is_free: bool, pot: float):
    """Returns (total_win, free_spins_awarded, jackpot_amount, won_jackpot)."""
    total_win = 0
    awarded = 0
    jackpot_amount = 0
    won_jackpot = False
    for row in range(ROWS):
        a, b, c = reels[0][row], reels[1][row], reels[2][row]
        if not (a == b == c):
            continue
        symbol = a
        is_jackpot = row == MIDDLE and symbol == JACKPOT_SYMBOL
        if is_jackpot:
            jackpot_amount = max(0, int(math.floor(pot + 1e-9)))
            total_win += jackpot_amount  # never multiplied by free spins
            won_jackpot = True
        else:
            total_win += bet * PAYOUTS[symbol] * multiplier
        if row == MIDDLE and symbol == TRIGGER_SYMBOL and (not is_free or FREE_SPINS_CAN_RETRIGGER):
            awarded += FREE_SPINS_AWARDED
    return total_win, awarded, jackpot_amount, won_jackpot


def simulate(num_base_spins: int, bet: int, seed: int | None) -> Stats:
    rng = random.Random(seed)
    draw = make_draw(rng, build_cumulative())
    pot = JACKPOT_SEED
    stats = Stats()
    free_spins_left = 0

    for _ in range(num_base_spins):
        # Paid base spin (the player keeps spinning at a fixed bet).
        stats.base_spins += 1
        stats.wagered += bet
        pot += bet * JACKPOT_CONTRIBUTION
        free_spins_left = 0

        # Draw the grid: reel-major, 3 cells per reel, exactly like DrawGrid().
        reels = [[draw() for _ in range(ROWS)] for _ in range(3)]
        win, awarded, jackpot, got_jackpot = evaluate(reels, bet, 1, False, pot)
        stats.won_base_lines += win - jackpot
        free_spins_left += awarded
        if awarded:
            stats.fs_awards += 1
        if win > 0:
            stats.winning_base_spins += 1
        if got_jackpot:
            stats.won_jackpot += jackpot
            stats.jackpots += 1
            pot = JACKPOT_RESET

        # Free spins run automatically until none remain (retriggers included).
        while free_spins_left > 0:
            free_spins_left -= 1
            stats.free_spins += 1
            reels = [[draw() for _ in range(ROWS)] for _ in range(3)]
            win, awarded, jackpot, got_jackpot = evaluate(reels, bet, FREE_SPIN_MULTIPLIER, True, pot)
            stats.won_free_lines += win - jackpot
            stats.won_jackpot += jackpot
            if winning_free(win):
                stats.winning_free_spins += 1
            free_spins_left += awarded
            if awarded:
                stats.fs_awards += 1
            if got_jackpot:
                stats.jackpots += 1
                pot = JACKPOT_RESET

    return stats


def winning_free(win: int) -> bool:
    return win > 0


def report(stats: Stats, bet: int) -> None:
    total_won = stats.won_base_lines + stats.won_free_lines + stats.won_jackpot
    wagered = stats.wagered
    pct = lambda part: 100.0 * part / wagered

    print(f"Simulated {stats.base_spins:,} paid base spins at {bet} G  (+ {stats.free_spins:,} free spins)")
    print(f"Total wagered: {wagered:,} G   Total won: {total_won:,} G   Net: {total_won - wagered:+,} G")
    print()
    print("Return to player (RTP)")
    print(f"  Base-game line wins : {pct(stats.won_base_lines):6.2f}%")
    print(f"  Free-spin line wins : {pct(stats.won_free_lines):6.2f}%")
    print(f"  Progressive jackpot : {pct(stats.won_jackpot):6.2f}%")
    print(f"  ------------------------------------")
    print(f"  TOTAL RTP           : {pct(total_won):6.2f}%   (house edge {100 - pct(total_won):.2f}%)")
    print(f"  Jackpot contributions are already part of the bet (3% of everything wagered).")
    print()
    print("Hit rates")
    base_hits = stats.winning_base_spins / stats.base_spins
    print(f"  Base spins that paid something : {100 * base_hits:.2f}%  (1 in {1 / base_hits:.2f})")
    fs_per_100 = 100.0 * stats.fs_awards / stats.base_spins
    print(f"  Free-spin awards per 100 paid  : {fs_per_100:.2f}  (incl. retriggers)")
    print(f"  Free spins per base spin       : {stats.free_spins / stats.base_spins:.3f}")
    print(f"  Jackpot wins per 100,000 paid  : {100000.0 * stats.jackpots / stats.base_spins:.1f}")
    print(f"  Average win per paid spin      : {total_won / stats.base_spins:.2f} G")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("spins", nargs="?", type=int, default=500_000, help="number of paid base spins (default 500,000)")
    parser.add_argument("--bet", type=int, default=10, choices=BET_OPTIONS, help="bet per spin (default 10)")
    parser.add_argument("--seed", type=int, default=None, help="RNG seed for reproducible runs")
    args = parser.parse_args()

    stats = simulate(args.spins, args.bet, args.seed)
    report(stats, args.bet)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
