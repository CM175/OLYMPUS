"""Run from the OLYMPUS root, inside your working ML-Agents Python environment."""
import argparse
import re
import os
import json
import sys
from pathlib import Path


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("mode", choices=["install", "check", "smoke", "train", "report", "squad", "pilot"])
    p.add_argument("--run-id")
    p.add_argument("--resume", action="store_true")
    p.add_argument("--env", help="Training player for arena, game player for olympus or styx")
    p.add_argument("--players", type=int, choices=[1,2,3,4,5], default=2, help="Agents per side for squad or pilot")
    p.add_argument("--map", choices=["arena", "olympus", "styx"], default="arena")
    p.add_argument("--initialize-from", help="Earlier run with the same policy contract")
    args = p.parse_args()
    squad = args.mode in ("squad", "pilot")
    if args.resume and args.initialize_from:
        p.error("Choose resume or initialize-from.")
    if args.map != "arena" and not squad:
        p.error("World maps require squad or pilot mode.")
    here = Path(__file__).resolve().parent
    root = Path.cwd()
    run = args.run_id or ("OlympusSmoke01" if args.mode == "smoke" else "OlympusTemple01")
    if squad and not args.run_id:
        run = f"Olympus_{args.mode}_{args.map}_{args.players}v{args.players}"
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
                if key.startswith(("Olympus/", "Self-play/", "Combat/", "Ability/", "Hero/",
                                   "Objective/", "Navigation/", "Skill/")):
                    values = events.Scalars(key)[-5:]
                    print(f"{key:48} {sum(v.value for v in values)/len(values):.4f}  step {values[-1].step}")
                    seen.add(key)
        for i in ([3] if (out / "SquadAgent").exists() else range(1,4)):
            if f"Olympus/L{i}/Draw" not in seen:
                print(f"Lesson {i} has no completed matches logged yet.")
    if args.mode == "report":
        report()
        sys.exit()

    def require(path):
        f = root / path
        if not f.is_file():
            sys.exit(f"Missing {path}. Run from the OLYMPUS project root.")
        return f.read_text(encoding="utf-8-sig")

    require("Assets/Scenes/Training Env.unity")
    prefab = require("Assets/Prefabs/Enemy.prefab")
    for token in ("m_BehaviorName: CombatAgent", "VectorObservationSize: 89",
                  "BranchSizes: 0500000006000000090000000200000003000000",
                  "m_BehaviorType: 0", "TakeActionsBetweenDecisions: 0"):
        if token not in prefab:
            sys.exit("Review Enemy.prefab. Expected " + token)

    legacy = require("Assets/AIModels/CombatAgent.onnx.meta")
    guid = re.search(r"^guid: ([0-9a-f]{32})$", legacy, re.MULTILINE)
    if not guid or not re.search(r"m_Model: [^\n]*guid: " + guid.group(1), prefab):
        sys.exit("Enemy.prefab requires the 89-input CombatAgent fallback. Keep SquadAgent in Assets/Resources.")
    for name, marker in [("TrainingArena", "PrepareLessonSpawn"), ("TrainingMatchManager", "olympus_lesson"),
                         ("RLEnemyCombatAgent.Squad", "SquadBranches"), ("SquadSession", "OLYMPUS_SESSION")]:
        if marker not in require("Assets/Scripts/" + name + ".cs"):
            sys.exit(f"Missing training implementation in {name}.cs")
    if args.mode == "install":
        print("Training code is part of this checkout. No installation patch is needed.")
        return

    try:
        from mlagents.trainers.learn import parse_command_line, run_cli
    except ImportError as exc:
        sys.exit(f"{exc}\nActivate your ML-Agents trainer environment. Current Python is {sys.executable}")
    def options(mode):
        file = "curriculum" if mode == "train" else mode
        config = here / "config" / f"olympus_{file}.yaml"
        flags = [str(config), "--run-id", run]
        if args.env:
            if not Path(args.env).exists():
                sys.exit("Training player missing.")
            flags += ["--env", str(Path(args.env).resolve()), "--no-graphics"]
        if args.resume:
            flags.append("--resume")
        if args.initialize_from:
            if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", args.initialize_from):
                sys.exit("Invalid source run ID.")
            source = root / "results" / args.initialize_from / ("SquadAgent" if squad else "CombatAgent")
            if not any(source.glob("*.pt")):
                sys.exit(f"No compatible checkpoint found under {source}.")
            flags += ["--initialize-from", args.initialize_from]
        return parse_command_line(flags)
    if args.mode == "check":
        for mode in ("smoke","train","pilot","squad"):
            options(mode)
        print("Prefab and code checked. Trainer parsed all configurations.")
        sys.exit()
    if out.exists() and not args.resume:
        sys.exit(f"{out} exists. Use --resume or choose another --run-id.")
    if args.resume and not any(out.rglob("*.pt")):
        sys.exit("No .pt checkpoint under this run. An ONNX file alone cannot resume PPO.")
    brain = "SquadAgent" if squad else "CombatAgent"
    if args.resume and not any((out / brain).glob("*.pt")):
        sys.exit(f"Resume requires a {brain} checkpoint.")
    opts = options(args.mode)
    print("Starting",run,"in",out,flush=True)
    session = json.dumps(dict(squad=squad, players=args.players if squad else 1,
                              cover=squad, map=args.map, pid=os.getpid(), seed=1847))
    marker = root / "Library" / "OlympusSession.json"
    if args.env:
        os.environ["OLYMPUS_SESSION"] = session
    else:
        marker.parent.mkdir(exist_ok=True)
        try:
            with marker.open("x", encoding="utf-8") as stream:
                stream.write(session)
        except FileExistsError:
            sys.exit(f"An Editor session already exists. If the old trainer exited, remove {marker}.")
        scene = "Training Env" if args.map == "arena" else "OlympusGame"
        print(f"Press Play in {scene} when listening. Expect {brain}.", flush=True)
    try:
        run_cli(opts)
    finally:
        if not args.env and marker.is_file() and marker.read_text(encoding="utf-8") == session:
            marker.unlink()


# Spawned Unity workers import this file. Only the parent may start the trainer.
if __name__ == "__main__":
    from multiprocessing import freeze_support
    freeze_support()
    main()
