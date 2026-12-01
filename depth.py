"""策略深度探针：同一桌里混入不同水平的 AI，看强者能赢多少。"""
from __future__ import annotations

import json
import os
import sys
from typing import Any, Dict, List

from sim.presets import v0_original
from sim.runner import run_mixed_batch

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sim", "results")


def probe(rules, n: int, games: int, tag: str) -> Dict[str, Any]:
    """1 个 smart + (n-1) 个 random。随机基线 = 1/n。"""
    kinds = ["smart"] + ["random"] * (n - 1)
    # 轮换 smart 的座位，消除座位偏差
    agg: Dict[str, float] = {}
    all_seat: Dict[int, float] = {}
    tot_win_smart = 0.0
    tot_surv_smart = 0.0
    tot_games = 0
    turns = []
    for shift in range(n):
        k = kinds[shift:] + kinds[:shift]
        r = run_mixed_batch(rules, k, games, seed0=7000 + shift * 999)
        tot_win_smart += r["win_rate"]["smart"] * games
        tot_surv_smart += r["survive_rate"]["smart"] * games
        tot_games += games
        turns.append(r["turns_mean"])
        for s, v in r["seat_win_rate"].items():
            all_seat[s] = all_seat.get(s, 0.0) + v / n
    return {
        "tag": tag, "ruleset": rules.name, "n": n,
        "smart_win_rate": round(tot_win_smart / tot_games, 3),
        "baseline_1_over_n": round(1 / n, 3),
        "lift": round(tot_win_smart / tot_games * n, 3),
        "smart_survive_rate": round(tot_surv_smart / tot_games, 3),
        "turns_mean": round(sum(turns) / len(turns), 2),
        "seat_win_rate_avg": {k: round(v, 3) for k, v in sorted(all_seat.items())},
    }


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else "depth0"
    games = int(sys.argv[2]) if len(sys.argv) > 2 else 150
    os.makedirs(OUT, exist_ok=True)
    out = []
    if name == "depth0":
        for n in (3, 6):
            out.append(probe(v0_original(max_cast=1), n, games, f"v0 n={n}"))
    for r in out:
        print(json.dumps(r, ensure_ascii=False))
    with open(os.path.join(OUT, f"{name}.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
