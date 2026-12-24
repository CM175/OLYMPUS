"""Summarise one complete 50-pair Olympus frozen-model benchmark."""
import argparse
import csv
import math
from pathlib import Path
from statistics import mean


def evaluate(rows):
    outcomes = {"win": 1, "draw": .5, "loss": 0}
    games = {}
    for row in rows:
        index = int(row["match"])
        if not 0 <= index < 100 or index in games or int(row["pair"]) != index // 2:
            raise ValueError(f"Unexpected, duplicate or mispaired match {index}")
        result = row["candidateResult"]
        duration = float(row["seconds"])
        a, b = int(row["candidateKills"]), int(row["opponentKills"])
        if result not in outcomes or not math.isfinite(duration) or duration <= 0 or min(a, b) < 0:
            raise ValueError(f"Invalid data for match {index}")
        games[index] = outcomes[result], duration, a - b
    if len(games) != 100:
        raise ValueError(f"Expected 100 games, found {len(games)}. Finish the benchmark first.")
    scores = [games[i][0] for i in range(100)]
    pairs = [(scores[i] + scores[i+1]) / 2 for i in range(0, 100, 2)]
    return {
        "games": (scores.count(1), scores.count(.5), scores.count(0)),
        "pairs": (sum(p > .5 for p in pairs), pairs.count(.5), sum(p < .5 for p in pairs)),
        "score": mean(scores),
        "first": mean(scores[::2]),
        "swapped": mean(scores[1::2]),
        "seconds": mean(g[1] for g in games.values()),
        "kill_delta": mean(g[2] for g in games.values()),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv_path", type=Path)
    args = parser.parse_args()
    try:
        with args.csv_path.open(encoding="utf-8-sig", newline="") as stream:
            results = evaluate(csv.DictReader(stream))
    except (ValueError, KeyError, TypeError, csv.Error, OSError) as error:
        parser.error(str(error))
    print("Candidate wins / draws / losses  %d / %d / %d" % results["games"])
    print("Pairs ahead / tied / behind     %d / %d / %d" % results["pairs"])
    print(f"Score with half credit for draws  {results['score']:.1%}")
    print(f"First / swapped fixture score     {results['first']:.1%} / {results['swapped']:.1%}")
    print(f"Mean match length                 {results['seconds']:.1f} s")
    print(f"Mean candidate kill difference    {results['kill_delta']:+.2f}")


if __name__ == "__main__":
    main()
