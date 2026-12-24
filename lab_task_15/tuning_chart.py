#!/usr/bin/env python3
"""tuning_chart.py - bar chart of run time per program version, with speedup labels.
Input (tuning.csv), one version per line after the header:
    version,time_ms
    baseline,4414.4
    loop interchange,497.0
Usage: python3 tuning_chart.py tuning.csv [-o tuning.png]
"""
import csv
import sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

def main():
    if len(sys.argv) < 2:
        sys.exit("usage: tuning_chart.py tuning.csv [-o tuning.png]")
    out = sys.argv[sys.argv.index("-o") + 1] if "-o" in sys.argv else "tuning.png"
    with open(sys.argv[1]) as f:
        rows = [(r["version"], float(r["time_ms"])) for r in csv.DictReader(f)]
    base = rows[0][1]
    names = [r[0] for r in rows]
    times = [r[1] for r in rows]
    fig, ax = plt.subplots(figsize=(6.5, 3.6))
    bars = ax.bar(names, times, color=["#7F7F7F"] + ["#2F5496"] * (len(rows) - 1))
    for bar, t in zip(bars, times):
        label = f"{t:.0f} ms" if t == base else f"{t:.0f} ms\n{base / t:.2f}x"
        ax.text(bar.get_x() + bar.get_width() / 2, t, label, ha="center", va="bottom")
    ax.set_ylabel("run time (ms), lower is better")
    ax.set_ylim(0, max(times) * 1.2)
    plt.setp(ax.get_xticklabels(), rotation=15, ha="right")
    fig.tight_layout()
    fig.savefig(out, dpi=150)
    print("wrote", out)

if __name__ == "__main__":
    main()
