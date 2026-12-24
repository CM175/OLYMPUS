"""Run with python -m unittest discover -s Verification from the Unity root."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

import yaml

ROOT = Path(__file__).resolve().parents[1]


class TrainingChecks(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        for name in ("Assets/Prefabs/Enemy.prefab", "Assets/AIModels/CombatAgent.onnx.meta", "Assets/Scripts/TrainingArena.cs",
                     "Assets/Scripts/TrainingMatchManager.cs", "Assets/Scripts/SquadSession.cs",
                     "Assets/Scripts/RLEnemyCombatAgent.Squad.cs", "train_olympus.py"):
            (self.root / name).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT / name, self.root / name)
        shutil.copytree(ROOT / "config", self.root / "config")
        (self.root / "Assets/Scenes").mkdir()
        (self.root / "Assets/Scenes/Training Env.unity").touch()
        self.marker = self.root / "Library/OlympusSession.json"
        # Exercise the real launcher with a trainer double. No Unity or live training required.
        package = self.root / 'mlagents/trainers'
        package.mkdir(parents=True)
        (package.parent / '__init__.py').touch()
        (package / '__init__.py').touch()
        (package / 'learn.py').write_text("""
import json, os, yaml
from pathlib import Path
def parse_command_line(flags):
    assert yaml.safe_load(Path(flags[0]).read_text(encoding="utf-8"))["behaviors"]
    return flags
def run_cli(flags):
    data = os.environ["OLYMPUS_SESSION"] if "--env" in flags else Path("Library/OlympusSession.json").read_text()
    Path("received.json").write_text(json.dumps([flags, json.loads(data)]))
    if flags[2] == "interrupt": raise KeyboardInterrupt
""")

    def invoke(self, *args, fail=False):
        result = subprocess.run([sys.executable, "train_olympus.py", *args], cwd=self.root,
                                capture_output=True, text=True, timeout=20)
        self.assertEqual(result.returncode != 0, fail, result.stderr)
        return result.stderr

    def test_configurations(self):
        self.invoke("check")
        for mode in ("pilot", "squad"):
            data = yaml.safe_load((ROOT / f"config/olympus_{mode}.yaml").read_text())
            agent = data["behaviors"]["SquadAgent"]
            self.assertEqual(data["environment_parameters"]["olympus_lesson"], 3)
            self.assertGreaterEqual(agent["max_steps"], 2 * agent["self_play"]["team_change"])
            self.assertEqual(agent["hyperparameters"]["buffer_size"] % agent["hyperparameters"]["batch_size"], 0)

    def test_wrong_prefab_model(self):
        meta = self.root / "Assets/AIModels/CombatAgent.onnx.meta"
        meta.write_text("guid: " + "0" * 32)
        self.assertIn("89-input CombatAgent fallback", self.invoke("check", fail=True))

    def test_legacy(self):
        self.invoke("smoke")
        flags, cfg = json.loads((self.root / "received.json").read_text())
        self.assertFalse(cfg["squad"])
        self.assertEqual(cfg["players"], 1)
        self.assertFalse(self.marker.exists())

    def test_editor_and_player(self):
        for players in range(1, 6):
            self.invoke("pilot", "--players", str(players))
            flags, cfg = json.loads((self.root / "received.json").read_text())
            self.assertTrue(cfg["squad"] and cfg["cover"])
            self.assertEqual(cfg["players"], players)
            self.assertFalse(self.marker.exists())
        (self.root / "game.exe").touch()
        for name in ("styx", "olympus"):
            self.invoke("squad", "--map", name, "--env", "game.exe")
            flags, cfg = json.loads((self.root / "received.json").read_text())
            self.assertEqual(cfg["map"], name)
            self.assertIn("--no-graphics", flags)
            self.assertFalse(self.marker.exists())

    def test_interruption_and_lock(self):
        self.invoke("pilot", "--run-id", "interrupt", fail=True)
        self.assertFalse(self.marker.exists())
        self.marker.write_text("occupied")
        self.assertIn("already exists", self.invoke("pilot", fail=True))
        self.assertEqual(self.marker.read_text(), "occupied")

    def test_resume_and_initialization(self):
        run = self.root / "results/old"
        run.mkdir(parents=True)
        (run / "actor.onnx").touch()
        self.assertIn("exists", self.invoke("pilot", "--run-id", "old", fail=True))
        self.assertIn(".pt", self.invoke("pilot", "--run-id", "old", "--resume", fail=True))
        (run / "CombatAgent").mkdir()
        (run / "CombatAgent/ckpt.pt").touch()
        self.assertIn("SquadAgent", self.invoke("pilot", "--run-id", "old", "--resume", fail=True))
        (run / "SquadAgent").mkdir()
        (run / "SquadAgent/ckpt.pt").touch()
        self.invoke("pilot", "--run-id", "old", "--resume")
        self.invoke("squad", "--initialize-from", "old")
        flags, cfg = json.loads((self.root / "received.json").read_text())
        self.assertEqual(flags[-2:], ["--initialize-from", "old"])

    def test_invalid_options(self):
        for args in (("train", "--map", "styx"), ("pilot", "--players", "6"),
                     ("squad", "--resume", "--initialize-from", "x"),
                     ("pilot", "--run-id", "../old")):
            self.invoke(*args, fail=True)
        self.assertFalse(self.marker.exists())
