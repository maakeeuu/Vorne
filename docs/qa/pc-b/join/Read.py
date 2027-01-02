"""Verify the observer against the ordinary QA probe and export only numeric/enum data."""
import argparse
import csv
import json
import math
from pathlib import Path
import re

ROLES = ("move", "stay", "recover-Diver", "recover-Pilot", "retry", "resume")
STATES = ("Connecting", "Checking", "Map", "Waiting", "Playing")
FORMAT = re.compile(
    r"^B JOIN index=(?P<index>[12]) result=(?P<result>Joined|Timeout|Duplicate) "
    r"last=(?P<last>Connecting|Checking|Map|Waiting|Playing) "
    + " ".join(fr"{key}=(?P<{key}>-?\d+\.\d+)" for key in
               ("age", "first", "checking", "map", "waiting", "playing", "progress"))
    + r" tx=(?P<tx>\d+) rx=(?P<rx>\d+) "
    + " ".join(fr"{key}=(?P<{key}>-?\d+\.\d+)" for key in ("last_tx", "last_rx", "max_step"))
    + "$"
)


def require(ok, label):
    if not ok:
        raise ValueError(f"Inconsistent join data in {label}")


def observations(path):
    events, samples = [], []
    with path.open(encoding="utf-8-sig", errors="replace") as stream:
        for line in stream:
            if line.startswith("VORNE JOIN "):
                age = re.search(r" age=(\d+\.\d+)$", line)
                require(age, path)
                events.append(("Joined", float(age[1])))
            elif line.startswith("VORNE STOP "):
                stop = re.fullmatch(r"VORNE STOP IOException Session rejected (Timeout|Duplicate)", line.strip())
                require(stop, path)
                events.append((stop[1], None))
            elif line.startswith("B JOIN "):
                parsed = FORMAT.fullmatch(line.strip())
                require(parsed, path)
                sample = parsed.groupdict()
                for key in sample.keys() - {"last", "result"}:
                    sample[key] = int(sample[key]) if key in {"index", "tx", "rx"} else float(sample[key])
                    require(math.isfinite(sample[key]), path)
                samples.append(sample)
    require(len(events) == len(samples) and 1 <= len(events) <= (2 if path.stem == "move" else 1), path)
    for i, ((status, age), row) in enumerate(zip(events, samples), start=1):
        require(row["index"] == i and row["result"] == status, path)
        require(0 <= row["progress"] <= 1 and 0 <= row["max_step"] <= row["age"], path)
        timeline = [row[key] for key in ("first", "checking", "map", "waiting", "playing", "age")]
        require(row["first"] >= 0 and all(t >= 0 or t == -1 for t in timeline), path)
        observed = [t for t in timeline if t >= 0]
        require(observed == sorted(observed), path)
        states = [s for s in STATES[1:] if row[s.lower()] >= 0]
        require(row["last"] == (states[-1] if states else "Connecting"), path)
        for key in ("tx", "rx"):
            last = row["last_" + key]
            require((row[key] == 0 and last == -1) or
                    (row[key] > 0 and row["first"] <= last <= row["age"]), path)
        if status == "Joined":
            # The probe logs its age just before the observer is called.
            require(row["last"] == "Playing" and row["progress"] == 1 and row["tx"] > 0
                    and row["rx"] > 0 and -.001 <= row["age"] - age <= .5, path)
    return samples


def trial(folder, case):
    path = folder / f"LinkG{case}"
    with (path / "summary.json").open(encoding="utf-8-sig") as src:
        data = json.load(src)
    require(data["size_m"] in (1000, 3000) and data["single_loss"] in ("Pilot", "Diver", "None"), path)
    require(data["added_rtt_ms"] in (0, 50, 100, 200) and 0 <= data["loss_percent"] <= 5, path)
    require(data["stage"] in ("join", "rejoin", "complete"), path)
    for key in ("delivered", "dropped", "pending", "gap_drops", "seen"):
        require(type(data[key]) is int and data[key] >= 0, path)
    require(data["seen"] == data["delivered"] + data["dropped"] + data["gap_drops"] + data["pending"], path)
    require(data["delivered"] > 0 and data["pending"] == 0, path)
    if data["single_loss"] != "None":
        require(data["dropped"] == 1 and not data["loss_percent"] and
                data["first_loss_client"] == data["single_loss"] and data["first_loss_downlink"] == 6, path)
    elif data["loss_percent"] == 0:
        require(data["dropped"] == 0, path)
    traces = {role: observations(path / (role + ".log")) for role in ROLES if (path / (role + ".log")).exists()}
    require("move" in traces and "stay" in traces, path)
    outcomes = {role: [row["result"] for row in trace] for role, trace in traces.items()}
    failed = sorted(role for role, results in outcomes.items() if "Timeout" in results)
    require(sorted(data["timeouts"]) == failed, path)
    if data["stage"] == "join":
        require(not data["passed"] and failed and data["retry_after_timeout"] is True, path)
        # Latency.ps1 retries the first timed-out player, in mover-first order.
        recovery = "recover-Diver" if "move" in failed else "recover-Pilot"
        require(set(traces) == {"move", "stay", recovery} and outcomes.get(recovery) == ["Joined"], path)
    else:
        require(set(traces) <= {"move", "stay", "retry", "resume"}, path)
        require(not failed and outcomes["stay"] == ["Joined"] and outcomes["move"][0] == "Joined", path)
        require(outcomes.get("resume") == ["Joined"] and data["shutdown_tick"] == data["reloaded_tick"] > 0, path)
        if data["immediate_rejoin"]:
            require(outcomes["move"] == ["Joined", "Joined"] and "retry" not in outcomes, path)
        else:
            require(outcomes["move"] == ["Joined", "Duplicate"] and outcomes.get("retry") == ["Joined"]
                    and data["later_rejoin"], path)
        require(data["passed"] == (data["stage"] == "complete"), path)
    for role, trace in traces.items():
        for row in trace:
            yield dict(case=case, size_m=data["size_m"], rtt_ms=data["added_rtt_ms"],
                       loss_pct=data["loss_percent"], single=data["single_loss"], dropped=data["dropped"],
                       packets=data["seen"], role=role, **row)


def read(folder):
    with (folder / "matrix.csv").open(newline="", encoding="utf-8-sig") as src:
        matrix = list(csv.DictReader(src))
    cases = [int(item["case"]) for item in matrix]
    require(cases and len(cases) == len(set(cases)) and all(0 <= case <= 31 for case in cases), folder)
    require({x.name for x in folder.glob("LinkG*")} == {f"LinkG{i}" for i in cases}, folder)
    for case, record in zip(cases, matrix):
        observations = list(trial(folder, case))
        for key in ("size_m", "rtt_ms", "loss_pct", "single", "dropped"):
            require(record[key] == str(observations[0][key]), folder / "matrix.csv")
        require(record["seen"] == str(observations[0]["packets"]), folder / "matrix.csv")
        yield from observations


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("folders", type=Path, nargs="+")
    args = parser.parse_args()
    require(len({x.resolve() for x in args.folders}) == len(args.folders), "input list")
    rows = [dict(group=i, **row) for i, folder in enumerate(args.folders, 1) for row in read(folder)]
    with args.out.open("x", encoding="utf-8", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    for label in ("Joined", "Timeout", "Duplicate"):
        print(label, sum(row["result"] == label for row in rows))


if __name__ == "__main__":
    main()
