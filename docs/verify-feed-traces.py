"""Independently check Feed Recovery's CSV results from the original UDP traces."""
import csv
import gzip
import hashlib
import json
import sys
from math import ceil
from pathlib import Path


def require(condition, error):
    if not condition:
        raise ValueError(error)


def audit_trial(t, rows, index):
    offered = int(t["expected"])
    rate = int(t["rate"])
    require(int(t["trial"]) == index and offered == rate, "unexpected schedule")
    samples = []
    sent = lost = injected = late = 0
    for i in range(rate):
        values = [int(v) for v in next(rows)]
        trial, seq, due, wake, a, aa, b, bb, _, replay, release = values
        require((trial, seq, due) == (index, i + 16, i * 10**9 // rate), "event schedule")
        late += wake - due >= 10**9 // rate
        pairs = [(a, aa), (b, bb)]
        if t["mode"] == "single":
            require(pairs.pop() == (-1, -1), "unexpected second leg")
        for leg, (send, arrive) in enumerate(pairs):
            omit = ((t["loss"] == "A100" and leg == 0 and (i + 1) % 100 == 0)
                    or (t["loss"] == "burst" and 249 <= i % 500 <= 258))
            require((send < 0) == omit, "injection schedule")
            if omit:
                injected += 1
                require(arrive < 0, "omitted copy arrived")
            else:
                sent += 1
                lost += arrive < 0
                require(arrive < 0 or arrive >= send, "arrival before send")
        if release >= 0:
            require(len(samples) == i and any(0 <= v <= release for v in (aa, bb, replay)),
                    "release beyond the prefix or before arrival")
            samples.append(release - due)
    fields = ["copies_sent", "copies_lost", "injected", "late_periods", "released", "unresolved"]
    actual = [sent, lost, injected, late, len(samples), offered - len(samples)]
    require(actual == [int(t[name]) for name in fields], f"trial {index} accounting")
    samples.sort()
    for pct, name in [(50, "p50_ns"), (95, "p95_ns"), (99, "p99_ns"), (100, "max_ns")]:
        rank = ceil(len(samples) * pct / 100)
        value = str(samples[rank - 1]) if samples else "NA"
        require(value == t[name], f"trial {index} {name}")
    return offered, len(samples), lost, late


def audit(folder):
    with (folder / "results.csv").open() as data:
        trials = list(csv.DictReader(data))
    require(len(trials) == 108, "trial matrix")
    raw = folder / "trace.csv"
    with (raw.open() if raw.exists() else gzip.open(folder / "trace.csv.gz", "rt")) as events:
        rows = csv.reader(events)
        next(rows)
        counts = [audit_trial(t, rows, i) for i, t in enumerate(trials, 1)]
        require(next(rows, None) is None, "extra records")
    expected, released, lost, late = (sum(col) for col in zip(*counts))
    require(expected == 324000, "event total")
    return dict(result="PASS", source=folder.name,
                results_sha256=hashlib.sha256((folder / "results.csv").read_bytes()).hexdigest(),
                trials=len(trials), expected=expected, released=released, copies_lost=lost,
                sender_period_misses=late, percentile_checks=4 * len(trials),
                checks=["planned schedule", "injected loss by leg", "copy accounting",
                        "contiguous release", "nearest-rank p50 p95 p99 and max over delivered events"])


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Pass the benchmark run directory as the only argument.")
    print(json.dumps(audit(Path(sys.argv[1])), indent=2))
