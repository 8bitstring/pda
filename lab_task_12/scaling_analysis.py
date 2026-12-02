#!/usr/bin/env python3
"""Performance analysis for the CS426L Lab 12 PerfBench benchmark.

Usage
-----
    python scaling_analysis.py fixed.txt -o analysis
    python scaling_analysis.py fixed.txt scaled.txt -o analysis

The input files are the raw outputs of PerfBench.  Every RESULT line has the
form

    RESULT p=4 scale=1 rows=400 ... total_ms=75.902 serial_ms=15.093 ...

and the best (smallest total) repetition for each p is used.  Input files may
also contain simple CSV rows of the form ``p,scale,total_ms`` for the optional
Task 5.

The script prints the strong-scaling and (when a second file is supplied)
weak-scaling tables, estimates the serial fraction in two ways, and writes
``<prefix>_strong.png`` and ``<prefix>_scaled.png``.
"""

from __future__ import annotations

import argparse
import math
import re
import sys
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Sequence, Tuple

try:
    import matplotlib

    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.ticker import MaxNLocator
except ImportError as exc:  # pragma: no cover - helpful message only
    sys.exit("matplotlib is required: pip install matplotlib\n" + str(exc))


KEY_VALUE = re.compile(r"([A-Za-z_]+)=([^\s]+)")


@dataclass
class Measurement:
    p: int
    scale: int
    rows: int
    total_ms: float
    serial_ms: Optional[float] = None
    parallel_ms: Optional[float] = None
    correct: str = ""
    rep: Optional[int] = None


def read_text(path: Path) -> str:
    """Read ASCII/UTF-8 output, tolerating the UTF-16LE that Windows Tee-Object writes."""
    payload = path.read_bytes()
    if payload.startswith((b"\xff\xfe", b"\xfe\xff")):
        return payload.decode("utf-16", errors="replace")
    return payload.decode("utf-8-sig", errors="replace")


def parse_file(path: Path) -> Dict[int, Measurement]:
    """Return the fastest valid measurement for each worker count."""
    best: Dict[int, Measurement] = {}
    for raw in read_text(path).splitlines():
        line = raw.strip()
        if not line:
            continue

        if line.startswith("RESULT"):
            fields = dict(KEY_VALUE.findall(line))
            try:
                p = int(fields["p"])
                measurement = Measurement(
                    p=p,
                    scale=int(fields.get("scale", "1")),
                    rows=int(fields.get("rows", "0")),
                    total_ms=float(fields["total_ms"]),
                    serial_ms=float(fields["serial_ms"]) if "serial_ms" in fields else None,
                    parallel_ms=float(fields["parallel_ms"]) if "parallel_ms" in fields else None,
                    correct=fields.get("correct", ""),
                    rep=int(fields["rep"]) if "rep" in fields else None,
                )
            except (KeyError, ValueError):
                continue

            if measurement.correct.upper() != "YES":
                continue
            if not _is_better(measurement, best.get(p)):
                continue
            best[p] = measurement
            continue

        # Optional simple CSV form used by Task 5: p,scale,total_ms
        parts = [part.strip() for part in line.split(",")]
        if len(parts) >= 3 and parts[0].isdigit():
            try:
                p = int(parts[0])
                measurement = Measurement(
                    p=p,
                    scale=int(parts[1]),
                    rows=0,
                    total_ms=float(parts[2]),
                    correct="YES",
                )
            except ValueError:
                continue
            if _is_better(measurement, best.get(p)):
                best[p] = measurement

    if not best:
        raise ValueError(f"no usable RESULT lines found in {path}")
    return dict(sorted(best.items()))


def _is_better(candidate: Measurement, incumbent: Optional[Measurement]) -> bool:
    return incumbent is None or candidate.total_ms < incumbent.total_ms


def amdahl_speedup(p: int, f: float) -> float:
    f = min(max(f, 0.0), 1.0)
    return 1.0 / (f + (1.0 - f) / p)


def karp_flatt(speedup: float, p: int) -> float:
    if p <= 1:
        return float("nan")
    return (1.0 / speedup - 1.0 / p) / (1.0 - 1.0 / p)


def fit_serial_fraction(points: Sequence[Tuple[int, float]]) -> float:
    """Least-squares fit of f in S(p) = 1 / (f + (1-f)/p)."""
    if not points:
        return float("nan")
    lo, hi = 1e-9, 0.999999
    # Golden-section search is unnecessary for a smooth one-dimensional
    # problem; a dense grid followed by bisection refinement is plenty.
    best_f, best_error = lo, float("inf")
    for index in range(2001):
        f = lo + (hi - lo) * index / 2000.0
        error = sum((amdahl_speedup(p, f) - s) ** 2 for p, s in points)
        if error < best_error:
            best_f, best_error = f, error
    left = max(lo, best_f - (hi - lo) / 2000.0)
    right = min(hi, best_f + (hi - lo) / 2000.0)
    for _ in range(80):
        m1 = left + (right - left) / 3.0
        m2 = right - (right - left) / 3.0
        e1 = sum((amdahl_speedup(p, m1) - s) ** 2 for p, s in points)
        e2 = sum((amdahl_speedup(p, m2) - s) ** 2 for p, s in points)
        if e1 < e2:
            right = m2
        else:
            left = m1
    return (left + right) / 2.0


def fmt(value: float, digits: int = 3) -> str:
    if value is None or (isinstance(value, float) and math.isnan(value)):
        return "-"
    return f"{value:.{digits}f}"


def print_strong_table(title: str, rows: Sequence[Tuple[int, float, float, float, float]]) -> None:
    print(f"\n{title}")
    print("-" * 76)
    print(f"{'p':>3} {'T(p) (ms)':>12} {'S(p)':>9} {'E(p)':>9} {'Karp-Flatt e(p)':>17}")
    print("-" * 76)
    for p, total, speedup, efficiency, kf in rows:
        print(f"{p:>3} {total:>12.3f} {speedup:>9.3f} {efficiency:>9.3f} {fmt(kf):>17}")
    print("-" * 76)


def print_amdahl_table(
    title: str,
    rows: Sequence[Tuple[int, float, float, float, float]],
    f_phases: float,
    f_fit: float,
) -> None:
    print(f"\n{title}")
    print("-" * 98)
    print(
        f"{'p':>3} {'T(p) (ms)':>11} {'Measured S(p)':>15} {'Amdahl f(phases)':>18} "
        f"{'Amdahl f(fitted)':>18} {'Measured - fitted':>19}"
    )
    print("-" * 98)
    for p, total, measured, _, _ in rows:
        predicted_phases = amdahl_speedup(p, f_phases)
        predicted_fit = amdahl_speedup(p, f_fit)
        print(
            f"{p:>3} {total:>15.3f} {measured:>15.3f} {predicted_phases:>18.3f} "
            f"{predicted_fit:>18.3f} {measured - predicted_fit:>+19.3f}"
        )
    print("-" * 86)


def strong_analysis(path: Path, prefix: Path) -> dict:
    data = parse_file(path)
    p_values = sorted(data)
    if 1 not in data:
        raise ValueError(f"{path} has no p=1 line, so speedup cannot be computed")

    t1 = data[1].total_ms
    rows: List[Tuple[int, float, float, float, float]] = []
    for p in p_values:
        total = data[p].total_ms
        speedup = t1 / total
        efficiency = speedup / p
        rows.append((p, total, speedup, efficiency, karp_flatt(speedup, p)))

    base = data[1]
    f_phases = float("nan")
    if base.serial_ms is not None and base.serial_ms > 0:
        f_phases = base.serial_ms / base.total_ms

    f_fit = fit_serial_fraction([(p, s) for p, _, s, _, _ in rows])
    kf_values = [kf for p, _, _, _, kf in rows if p > 1 and not math.isnan(kf)]
    f_kf_mean = sum(kf_values) / len(kf_values) if kf_values else float("nan")

    print(f"\n=== Strong scaling: {path} ===")
    print(f"Reference time T(1) = {t1:.3f} ms")
    print_strong_table("Speedup and efficiency", rows)
    print_amdahl_table("Measured speedup versus Amdahl prediction", rows, f_phases, f_fit)
    print(
        f"\nf from phase times (p=1): {f_phases:.4f}  -> limit 1/f = "
        f"{1.0 / f_phases if f_phases > 0 else float('inf'):.3f}"
    )
    print(
        f"f fitted to measured speedups: {f_fit:.4f}  -> limit 1/f = "
        f"{1.0 / f_fit if f_fit > 0 else float('inf'):.3f}"
    )
    print(f"Mean Karp-Flatt e(p) for p > 1: {f_kf_mean:.4f}")

    largest_70 = max((p for p, _, _, e, _ in rows if e >= 0.70), default=None)
    best = max(rows, key=lambda row: row[2])
    print(f"Largest p with efficiency >= 70%: {largest_70 if largest_70 is not None else 'none'}")
    print(f"Largest measured speedup: {best[2]:.3f} at p = {best[0]}")

    # First point where the measured curve is more than 5% below each
    # prediction.  The fitted curve is expected to follow the data closely;
    # the phase-based curve is the genuine a-priori prediction.
    divergence_fit = None
    divergence_phases = None
    for p, _, s, _, _ in rows:
        predicted_fit = amdahl_speedup(p, f_fit)
        predicted_phases = amdahl_speedup(p, f_phases)
        if (
            divergence_fit is None
            and predicted_fit > 0
            and (predicted_fit - s) / predicted_fit > 0.05
        ):
            divergence_fit = p
        if (
            divergence_phases is None
            and not math.isnan(f_phases)
            and predicted_phases > 0
            and (predicted_phases - s) / predicted_phases > 0.05
        ):
            divergence_phases = p
    print(
        "First p where measured speedup is >5% below the phase-based Amdahl curve: "
        f"{divergence_phases}"
    )
    print(
        "First p where measured speedup is >5% below the fitted Amdahl curve: "
        f"{divergence_fit}"
    )

    plot_strong(rows, f_phases, f_fit, prefix, divergence_phases)
    return {
        "data": data,
        "rows": rows,
        "f_phases": f_phases,
        "f_fit": f_fit,
        "f_kf_mean": f_kf_mean,
        "divergence": divergence_phases,
        "divergence_fit": divergence_fit,
        "best": best,
        "largest_70": largest_70,
    }


def plot_strong(
    rows: Sequence[Tuple[int, float, float, float, float]],
    f_phases: float,
    f_fit: float,
    prefix: Path,
    divergence: Optional[int] = None,
) -> None:
    p_values = [row[0] for row in rows]
    speedups = [row[2] for row in rows]
    efficiencies = [row[3] for row in rows]
    dense = list(range(1, max(p_values) + 1))

    fig, (ax_top, ax_bottom) = plt.subplots(2, 1, figsize=(9.2, 8.2), sharex=True)

    ax_top.plot(p_values, speedups, "o-", color="#1f77b4", linewidth=2, markersize=6, label="Measured S(p)")
    ax_top.plot(dense, dense, ":", color="#7f7f7f", linewidth=1.4, label="Ideal S(p) = p")
    ax_top.plot(
        dense,
        [amdahl_speedup(p, f_phases) for p in dense],
        "--",
        color="#ff7f0e",
        linewidth=1.7,
        label=f"Amdahl, f from phases = {f_phases:.3f}",
    )
    ax_top.plot(
        dense,
        [amdahl_speedup(p, f_fit) for p in dense],
        "-.",
        color="#d62728",
        linewidth=1.7,
        label=f"Amdahl, fitted f = {f_fit:.3f}",
    )
    if f_fit > 0:
        ax_top.axhline(
            1.0 / f_fit,
            color="#d62728",
            linestyle=(0, (1, 3)),
            linewidth=1.1,
            alpha=0.8,
            label=f"Limit 1/f = {1.0 / f_fit:.2f}",
        )
    ax_top.set_ylabel("Speedup S(p)")
    ax_top.set_title("Strong scaling: measured speedup and Amdahl prediction")
    ax_top.grid(True, alpha=0.3)
    ax_top.legend(fontsize=8, loc="upper left")

    ax_bottom.plot(p_values, efficiencies, "s-", color="#2ca02c", linewidth=2, markersize=6, label="Measured E(p)")
    ax_bottom.plot(
        dense,
        [amdahl_speedup(p, f_fit) / p for p in dense],
        "-.",
        color="#d62728",
        linewidth=1.5,
        label="Amdahl efficiency (fitted f)",
    )
    ax_bottom.axhline(1.0, color="#7f7f7f", linestyle=":", linewidth=1.2, label="Ideal E(p) = 1")
    ax_bottom.axhline(0.70, color="#9467bd", linestyle="--", linewidth=1.1, label="70% efficiency")
    ax_bottom.set_xlabel("Workers p")
    ax_bottom.set_ylabel("Efficiency E(p) = S(p)/p")
    ax_bottom.set_ylim(0.0, 1.05)
    ax_bottom.grid(True, alpha=0.3)
    ax_bottom.legend(fontsize=8, loc="lower left")
    ax_bottom.xaxis.set_major_locator(MaxNLocator(integer=True))

    if divergence is not None:
        for axis in (ax_top, ax_bottom):
            axis.axvline(divergence, color="#9467bd", linestyle=":", linewidth=1.0, alpha=0.8)
        ax_top.annotate(
            f"Measured curve starts to diverge\nfrom the phase-based Amdahl curve at p = {divergence}",
            xy=(divergence, dict(zip(p_values, speedups))[divergence]),
            xytext=(divergence + 1.2, 7.2),
            fontsize=8,
            color="#6a3d9a",
            arrowprops=dict(arrowstyle="->", color="#6a3d9a", linewidth=1.1),
        )

    fig.tight_layout()
    destination = prefix.parent / f"{prefix.name}_strong.png"
    fig.savefig(destination, dpi=200)
    plt.close(fig)
    print(f"Wrote {destination}")


def scaled_analysis(path: Path, prefix: Path) -> dict:
    data = parse_file(path)
    p_values = sorted(data)
    if 1 not in data:
        raise ValueError(f"{path} has no p=1 line, so scaled speedup cannot be computed")

    t1 = data[1].total_ms
    rows: List[Tuple[int, int, float, float, float, float]] = []
    for p in p_values:
        total = data[p].total_ms
        scaled_speedup = p * t1 / total
        weak_efficiency = scaled_speedup / p
        f_p = float("nan")
        if data[p].serial_ms is not None and data[p].serial_ms > 0:
            f_p = data[p].serial_ms / data[p].total_ms
        gustafson = p - f_p * (p - 1) if not math.isnan(f_p) else float("nan")
        rows.append((p, data[p].rows, total, scaled_speedup, gustafson, weak_efficiency))

    print(f"\n=== Weak scaling (Gustafson): {path} ===")
    print("-" * 88)
    print(
        f"{'p':>3} {'Rows':>6} {'T_scaled(p) (ms)':>18} {'Scaled speedup':>15} "
        f"{'Gustafson pred.':>16} {'Weak eff.':>11}"
    )
    print("-" * 88)
    for p, rows_count, total, scaled_speedup, gustafson, efficiency in rows:
        print(
            f"{p:>3} {rows_count:>6} {total:>18.3f} {scaled_speedup:>15.3f} "
            f"{fmt(gustafson):>16} {efficiency:>11.3f}"
        )
    print("-" * 88)

    plot_scaled(rows, prefix)
    return {"data": data, "rows": rows}


def plot_scaled(
    rows: Sequence[Tuple[int, int, float, float, float, float]],
    prefix: Path,
) -> None:
    p_values = [row[0] for row in rows]
    scaled_speedups = [row[3] for row in rows]
    gustafson = [row[4] for row in rows]
    efficiencies = [row[5] for row in rows]
    dense = list(range(1, max(p_values) + 1))

    fig, (ax_top, ax_bottom) = plt.subplots(2, 1, figsize=(9.2, 8.2), sharex=True)

    ax_top.plot(p_values, scaled_speedups, "o-", color="#1f77b4", linewidth=2, markersize=6, label="Measured scaled speedup")
    ax_top.plot(dense, dense, ":", color="#7f7f7f", linewidth=1.4, label="Ideal speedup = p")
    ax_top.plot(p_values, gustafson, "s--", color="#ff7f0e", linewidth=1.6, markersize=5, label="Gustafson prediction")
    ax_top.set_ylabel("Scaled speedup")
    ax_top.set_title("Weak scaling: measured scaled speedup and Gustafson prediction")
    ax_top.grid(True, alpha=0.3)
    ax_top.legend(fontsize=8, loc="upper left")

    ax_bottom.plot(p_values, efficiencies, "s-", color="#2ca02c", linewidth=2, markersize=6, label="Weak-scaling efficiency")
    ax_bottom.axhline(1.0, color="#7f7f7f", linestyle=":", linewidth=1.2, label="Ideal efficiency = 1")
    ax_bottom.axhline(0.70, color="#9467bd", linestyle="--", linewidth=1.1, label="70% efficiency")
    ax_bottom.set_xlabel("Workers p (= problem-size multiplier)")
    ax_bottom.set_ylabel("Weak-scaling efficiency")
    ax_bottom.set_ylim(0.0, 1.05)
    ax_bottom.grid(True, alpha=0.3)
    ax_bottom.legend(fontsize=8, loc="lower left")
    ax_bottom.xaxis.set_major_locator(MaxNLocator(integer=True))

    fig.tight_layout()
    destination = prefix.parent / f"{prefix.name}_scaled.png"
    fig.savefig(destination, dpi=200)
    plt.close(fig)
    print(f"Wrote {destination}")


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = argparse.ArgumentParser(description="Analyse PerfBench strong- and weak-scaling results.")
    parser.add_argument("fixed", type=Path, help="raw output of the fixed-size experiment")
    parser.add_argument("scaled", nargs="?", type=Path, help="raw output of the scaled experiment")
    parser.add_argument("-o", "--output", type=Path, default=Path("analysis"), help="output prefix")
    args = parser.parse_args(argv)

    prefix = args.output.with_suffix("")
    strong_analysis(args.fixed, prefix)
    if args.scaled is not None:
        scaled_analysis(args.scaled, prefix)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
