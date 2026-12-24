import unittest

from evaluate_squad import evaluate


class BenchmarkChecks(unittest.TestCase):
    def setUp(self):
        self.rows = [dict(match=i, pair=i//2, candidateResult=("win", "loss")[i % 2],
                          seconds=150, candidateKills=4, opponentKills=3) for i in range(100)]

    def test_swapped_positions(self):
        result = evaluate(reversed(self.rows))
        self.assertEqual(result["pairs"], (0, 50, 0))
        self.assertEqual((result["first"], result["swapped"]), (1, 0))
        self.assertEqual(result["kill_delta"], 1)

    def test_draws(self):
        self.rows[1]["candidateResult"] = "draw"
        result = evaluate(self.rows)
        self.assertEqual(result["pairs"], (1, 49, 0))
        self.assertEqual(result["games"], (50, 1, 49))
        self.assertAlmostEqual(result["score"], .505)

    def test_invalid_input(self):
        for key, value in (("seconds", "nan"), ("candidateResult", "unfinished"),
                           ("match", 1), ("pair", 2), ("opponentKills", -1)):
            with self.subTest(field=key):
                with self.assertRaises(ValueError):
                    evaluate([dict(self.rows[0], **{key: value})] + self.rows[1:])

    def test_partial_run(self):
        with self.assertRaises(ValueError):
            evaluate(self.rows[:-1])
