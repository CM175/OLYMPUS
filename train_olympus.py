"""Run from the OLYMPUS root, inside your working ML-Agents Python environment."""
import argparse
import re
import subprocess
import sys
from pathlib import Path


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("mode", choices=["install", "check", "smoke", "train", "report"])
    p.add_argument("--run-id")
    p.add_argument("--resume", action="store_true")
    p.add_argument("--env", help="Path to a Unity player built with Training Env as first scene")
    args = p.parse_args()
    here = Path(__file__).resolve().parent
    root = Path.cwd()
    run = args.run_id or ("OlympusSmoke01" if args.mode == "smoke" else "OlympusTemple01")
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", run):
        sys.exit("Use a plain run ID with letters, numbers, underscores or hyphens.")
    out = root / "results" / run

    def report():
        from tensorboard.backend.event_processing.event_accumulator import EventAccumulator
        files = sorted({f.parent for f in out.rglob("events.out.tfevents.*")})
        if not files:
            sys.exit(f"No events found in {out}")
        seen = set()
        for folder in files:
            events = EventAccumulator(str(folder), size_guidance={"scalars": 0}).Reload()
            for key in sorted(events.Tags()["scalars"]):
                if key.startswith(("Olympus/", "Self-play/", "Combat/HasTarget", "Combat/DamageDealt",
                                   "Objective/NeededButAbsentFraction", "Objective/OnPointFraction")):
                    values = events.Scalars(key)[-5:]
                    print(f"{key:48} {sum(v.value for v in values)/len(values):.4f}  step {values[-1].step}")
                    seen.add(key)
        for i in range(1,4):
            if f"Olympus/L{i}/Draw" not in seen:
                print(f"Lesson {i} has no completed matches logged yet.")
    if args.mode == "report":
        report()
        sys.exit()

    def require(path):
        f = root / path
        if not f.is_file():
            sys.exit(f"Missing {path}. Run from the Reinforcement-Learning-AIs project root.")
        return f.read_text(encoding="utf-8-sig")

    require("Assets/Scenes/Training Env.unity")
    prefab = require("Assets/Prefabs/Enemy.prefab")
    for token in ("m_BehaviorName: CombatAgent", "VectorObservationSize: 89",
                  "BranchSizes: 0500000006000000090000000200000003000000",
                  "m_BehaviorType: 0", "TakeActionsBetweenDecisions: 0"):
        if token not in prefab:
            sys.exit("Review Enemy.prefab. Expected " + token)

    def git(*flags):
        return subprocess.run(["git", "apply", "--ignore-space-change", *flags,
                               str(here / "olympus.patch")], capture_output=True, text=True)
    try:
        installed = git("--reverse", "--check").returncode == 0
    except FileNotFoundError:
        sys.exit("Install Git and put git on PATH.")
    if not installed:
        result = git("--check")
        if result.returncode:
            sys.exit("Patch conflict. No changes applied. Review olympus.patch.\n"+result.stderr)
        if args.mode != "install":
            sys.exit("First run python train_olympus.py install")
        result = git()
        if result.returncode:
            sys.exit(result.stderr)
    if "PrepareLessonSpawn" not in require("Assets/Scripts/TrainingArena.cs"):
        sys.exit("Patch was skipped. Check the current working directory.")
    if args.mode == "install":
        print("Curriculum installed. Open Assets/Scenes/Training Env.unity and wait for Unity to compile.")
        sys.exit()

    try:
        from mlagents.trainers.learn import parse_command_line, run_cli
    except ImportError as exc:
        sys.exit(f"{exc}\nActivate your ML-Agents trainer environment. Current Python is {sys.executable}")
    def options(mode):
        config = here / "config" / ("olympus_smoke.yaml" if mode=="smoke" else "olympus_curriculum.yaml")
        flags = [str(config), "--run-id", run]
        if args.env:
            if not Path(args.env).exists():
                sys.exit("Training player missing.")
            flags += ["--env", str(Path(args.env).resolve()), "--no-graphics"]
        if args.resume:
            flags.append("--resume")
        return parse_command_line(flags)
    if args.mode == "check":
        for mode in ("smoke","train"):
            options(mode)
        print("Prefab and patch checked. Trainer parsed both configurations.")
        sys.exit()
    if out.exists() and not args.resume:
        sys.exit(f"{out} exists. Use --resume or choose another --run-id.")
    if args.resume and not any(out.rglob("*.pt")):
        sys.exit("No .pt checkpoint under this run. An ONNX file alone cannot resume PPO.")
    opts = options(args.mode)
    print("Starting",run,"in",out,flush=True)
    if not args.env:
        print("Press Play in Training Env when the trainer is listening.", flush=True)
    run_cli(opts)


# Spawned Unity workers import this file. Only the parent may start the trainer.
if __name__ == "__main__":
    from multiprocessing import freeze_support
    freeze_support()
    main()
