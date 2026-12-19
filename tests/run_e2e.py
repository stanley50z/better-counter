"""Run the previously activated disposable game fixture and verify every player save."""
import csv
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
DATA = Path.home() / "AppData/LocalLow/Questing Goose Studio/Probably Stolen"
WORK = DATA / "ModData/better_counter_test"
EXE = "Probably Stolen.exe"


def game_dir():
    props = ROOT / "local.props"
    if props.exists():
        return Path(ET.parse(props).findtext(".//GameDir"))
    return Path(os.environ["PROBABLY_STOLEN_DIR"])


def saves():
    return {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in DATA.glob("save_*.es3")}


def index():
    path = DATA / "saves_index.es3"
    if not path.exists():
        return None
    try:
        return json.loads(path.read_bytes())
    except ValueError:
        return path.read_bytes()


def game_running():
    tasks = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq " + EXE, "/FO", "CSV", "/NH"],
                                    text=True, errors="replace")
    return any(row and row[0].lower() == EXE.lower() for row in csv.reader(tasks.splitlines()))


def main():
    if game_running():
        raise SystemExit("Quit the game before running the disposable test.")
    game = game_dir()
    for name in ("BetterCounter", "BetterCounterTest"):
        if not (game / "Mods" / name / (name + ".dll")).exists():
            raise SystemExit("Missing installed mod " + name)
    WORK.mkdir(parents=True, exist_ok=True)
    backup = Path(tempfile.mkdtemp(prefix="before-", dir=WORK))
    print("Backup", backup, flush=True)
    for pattern in ("save*.es3", "Player*.log", "mod-audit.log"):
        for path in DATA.glob(pattern):
            shutil.copy2(path, backup / path.name)
    before, original = saves(), index()
    results = WORK / "results.txt"
    if results.exists():
        results.rename(backup / results.name)
    # --demo stages the Workshop scenes and saves captures under shots/ instead of running the checks.
    trigger = WORK / ("demo.flag" if "--demo" in sys.argv else "run.flag")
    trigger.touch(exist_ok=False)
    try:
        # Steam can relaunch the executable in another process. Keep the trigger
        # until the game itself exits, regardless of the launcher's lifetime.
        os.startfile("steam://rungameid/4348910")
        while not results.exists() and not game_running():
            time.sleep(0.5)
        while game_running():
            time.sleep(0.5)
    finally:
        trigger.unlink(missing_ok=True)
    if before != saves() or original != index():
        raise SystemExit("Save check failed. Pre-test copies are in " + str(backup))
    print("PASS all original saves and save index unchanged")
    for path in backup.glob("save*.es3"):
        path.unlink()
    if not results.exists():
        raise SystemExit("No test result. Check activation and Player.log.")
    outcome = results.read_text(encoding="utf-8-sig")
    print(outcome)
    if not outcome.startswith("PASS") or "Removed test slot" not in outcome:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
