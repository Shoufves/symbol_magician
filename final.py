"""最终验收：把原版 v0 与两个交付模式放在同一张表上对比。"""
from __future__ import annotations

import json
import os
import sys
from typing import Any, Dict, List

from sim.configs import get
from sim.runner import run_batch, run_mixed_batch

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sim", "results")


def depth(rules, n: int, games: int) -> Dict[str, Any]:
    tw = ts = 0.0
    tot = 0
    for shift in range(n):
        kinds = ["random"] * n
        kinds[shift] = "smart"
        r = run_mixed_batch(rules, kinds, games, seed0=3300 + shift * 77)
        tw += r["win_rate"]["smart"] * games
        tot += games
    return {"smart_win": round(tw / tot, 3), "baseline": round(1 / n, 3),
            "lift": round(tw / tot * n, 3)}


def main():
    games = int(sys.argv[1]) if len(sys.argv) > 1 else 400
    rows: List[Dict[str, Any]] = []
    plan = [("v0_原版", "v0", 3), ("v0_原版", "v0", 6),
            ("简易模式", "simple", 3), ("简易模式", "simple", 4),
            ("进阶模式", "v4", 3), ("进阶模式", "v4", 4),
            ("进阶模式", "v4", 5), ("进阶模式", "v4", 6)]
    for label, name, n in plan:
        rules = get(name)
        b = run_batch(rules, n, "smart", games, seed0=20250914)
        d = depth(rules, n, max(80, games // 4))
        b["label"] = label
        b["depth"] = d
        rows.append(b)
        cw = b.get("char_win_rate") or {}
        print(f"{label:<8} n={n} | 轮数={b['rounds_mean']:<5} "
              f"首施={b['first_cast_turn_mean']:<5} 施法/人={b['casts_per_player_mean']:<5} "
              f"强度={b['cast_power_mean']:<5} 空转={b['no_playable_turn_rate']:<6} "
              f"死牌={b['dead_card_rate']:<6} 熵={b['school_entropy']:<6} "
              f"座差={b['seat_win_spread']:<6} lift={d['lift']}")
        if cw:
            print(f"{'':<8}   角色胜率: "
                  f"{ {k: v for k, v in sorted(cw.items(), key=lambda x: -x[1])} }")
    with open(os.path.join(OUT, "final.json"), "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    print(f"\n-> {os.path.join(OUT, 'final.json')}")


if __name__ == "__main__":
    main()
