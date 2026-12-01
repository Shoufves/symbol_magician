"""综合探针：对某个命名配置输出「策略深度 + 座位平衡」两份报告。"""
from __future__ import annotations

import json
import os
import sys
from typing import Any, Dict, List

from sim.configs import get as get_rules
from sim.runner import run_batch, run_mixed_batch

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sim", "results")


def seat_report(rules, n: int, games: int) -> Dict[str, Any]:
    r = run_batch(rules, n, "smart", games, seed0=4242)
    return {"n": n, "seat_win_rate": r["seat_win_rate"],
            "seat_win_spread": r["seat_win_spread"],
            "no_winner_rate": r["no_winner_rate"],
            "score_spread_mean": r["score_spread_mean"],
            "school_entropy": r["school_entropy"],
            "school_usage": r["school_usage"]}


def depth_report(rules, n: int, games: int) -> Dict[str, Any]:
    """1 个 smart + (n-1) 个 random，轮换 smart 座位。"""
    tot_w = tot_s = 0.0
    tot = 0
    seat: Dict[int, float] = {}
    for shift in range(n):
        kinds = ["random"] * n
        kinds[shift] = "smart"
        r = run_mixed_batch(rules, kinds, games, seed0=9000 + shift * 131)
        tot_w += r["win_rate"]["smart"] * games
        tot_s += r["survive_rate"]["smart"] * games
        tot += games
        for s, v in r["seat_win_rate"].items():
            seat[s] = seat.get(s, 0.0) + v / n
    return {"n": n, "smart_win": round(tot_w / tot, 3),
            "baseline": round(1 / n, 3), "lift": round(tot_w / tot * n, 3),
            "smart_survive": round(tot_s / tot, 3),
            "seat_avg": {k: round(v, 3) for k, v in sorted(seat.items())}}


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else "v2"
    games = int(sys.argv[2]) if len(sys.argv) > 2 else 150
    ns = [int(x) for x in sys.argv[3].split(",")] if len(sys.argv) > 3 else [3, 6]
    rules = get_rules(name)
    os.makedirs(OUT, exist_ok=True)
    out = {"rules": rules.name, "seat": [], "depth": []}
    print("rules:", rules.name)
    for n in ns:
        sr = seat_report(rules, n, games)
        out["seat"].append(sr)
        print(f"  n={n} seat_win={sr['seat_win_rate']} spread={sr['seat_win_spread']} "
              f"nowin={sr['no_winner_rate']}")
        dr = depth_report(rules, n, games)
        out["depth"].append(dr)
        print(f"       depth: smart={dr['smart_win']} (base {dr['baseline']}) "
              f"lift={dr['lift']} survive={dr['smart_survive']}")
    print("  schools:", json.dumps(rules_usage(out), ensure_ascii=False))
    with open(os.path.join(OUT, f"probe_{name}.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)


def rules_usage(out) -> Dict[str, Any]:
    return {s["n"]: s["school_usage"] for s in out["seat"]}


if __name__ == "__main__":
    main()
