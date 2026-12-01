"""
实验驱动器：集中定义每一次迭代要跑的对照实验。
用法： python -m sim2exp <experiment-name> [games]
结果写入 sim/results/<name>.json
"""
from __future__ import annotations

import json
import os
import sys
from typing import Any, Dict, List

from sim.presets import v0_original, v1, v3
from sim.runner import run_batch
from sim.model import RuleSet

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "sim", "results")


def _row(r: Dict[str, Any]) -> str:
    return (f"{r['ruleset']:<34} n={r['n']} ai={r['ai']:<6} "
            f"turns={r['turns_mean']:<6} rounds={r['rounds_mean']:<5} "
            f"1st_cast={r['first_cast_turn_mean']:<5} "
            f"cast/ply={r['casts_per_player_mean']:<5} "
            f"power={r['cast_power_mean']:<5} "
            f"no_play={r['no_playable_turn_rate']:<6} "
            f"deadcard={r['dead_card_rate']:<6} "
            f"ani={r['anti_trigger_rate']:<5} "
            f"H={r['school_entropy']}")


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else "r0"
    games = int(sys.argv[2]) if len(sys.argv) > 2 else 200
    os.makedirs(OUT, exist_ok=True)
    results: List[Dict[str, Any]] = []

    if name == "r0":
        specs = []
        for casts in (1, 3):
            for n in (3, 6):
                for ai in ("random", "smart"):
                    specs.append(dict(rules=v0_original(max_cast=casts), n=n,
                                      ai=ai, games=games, seed0=1000))
    elif name == "r1":
        # 结构修复：强度公式 / 必要数 / 手牌 / 负荷 / 相性不合
        specs = []
        for ai in ("random", "smart"):
            for n in (3, 6):
                specs.append(dict(rules=v0_original(), n=n, ai=ai, games=games, seed0=1000))
                specs.append(dict(rules=v1(hand_limit=10, draw=4, power_mode="cards"),
                                  n=n, ai=ai, games=games, seed0=1000))
                specs.append(dict(rules=v1(hand_limit=10, draw=4, power_mode="extras"),
                                  n=n, ai=ai, games=games, seed0=1000))
                specs.append(dict(rules=v1(hand_limit=12, start_hand=6, draw=5,
                                           power_mode="extras"),
                                  n=n, ai=ai, games=games, seed0=1000))
    elif name == "r2":
        # 数值矫正：血量 / 固定加伤 / 相性不合形态
        F1 = {"flame": 1, "freeze": 1, "env": 1, "matter": 1,
              "amp": 1, "destroy": 1, "heal": 1, "space": 1, "abstract": 1}
        F0 = {k: 0 for k in F1}
        F2 = {"flame": 2, "freeze": 2, "env": 2, "matter": 2,
              "amp": 2, "destroy": 2, "heal": 2, "space": 2, "abstract": 2}
        specs = []
        for ai in ("smart",):
            for n in (3, 6):
                for hp in (12, 16, 20, 26):
                    specs.append(dict(rules=v1(base_hp=hp, flats=F1, hand_limit=10,
                                               extra_power_cap=5, anti_flat_penalty=2),
                                      n=n, ai=ai, games=games, seed0=1000))
                specs.append(dict(rules=v1(base_hp=20, flats=F2, hand_limit=10,
                                           extra_power_cap=5, anti_flat_penalty=2),
                                  n=n, ai=ai, games=games, seed0=1000))
                specs.append(dict(rules=v1(base_hp=16, flats=F0, hand_limit=10,
                                           extra_power_cap=5, anti_flat_penalty=2),
                                  n=n, ai=ai, games=games, seed0=1000))
                specs.append(dict(rules=v1(base_hp=20, flats=F1, hand_limit=10,
                                           extra_power_cap=5, anti_flat_penalty=0,
                                           anti_mult=0.5),
                                  n=n, ai=ai, games=games, seed0=1000))
    elif name == "r3":
        # 结束条件实验：最后生还 / 固定轮 / 固定轮+重构
        F1 = {"flame": 1, "freeze": 1, "env": 1, "matter": 1,
              "amp": 1, "destroy": 1, "heal": 1, "space": 1, "abstract": 1}
        base = dict(flats=F1, hand_limit=10, extra_power_cap=5,
                    anti_flat_penalty=2, base_hp=22)
        variants = {
            "A最后生还": dict(end_mode="last_standing"),
            "B固定8轮-淘汰": dict(end_mode="fixed_rounds", rounds_limit=8),
            "C固定8轮-重构": dict(end_mode="fixed_rounds", rounds_limit=8, ko_reset=True),
            "D固定12轮-重构": dict(end_mode="fixed_rounds", rounds_limit=12, ko_reset=True),
            "E固定12轮-淘汰": dict(end_mode="fixed_rounds", rounds_limit=12),
        }
        specs = []
        for ai in ("smart",):
            for n in (3, 6):
                for k, extra in variants.items():
                    specs.append(dict(rules=v1(**base, **extra, tag="+" + k),
                                      n=n, ai=ai, games=games, seed0=1000))
    elif name == "r4":
        # 计分制 + 轮数定标
        F1 = {"flame": 1, "freeze": 1, "env": 1, "matter": 1,
              "amp": 1, "destroy": 1, "heal": 1, "space": 1, "abstract": 1}
        base = dict(flats=F1, hand_limit=10, extra_power_cap=5,
                    anti_flat_penalty=2, base_hp=22,
                    end_mode="fixed_rounds", ko_reset=True)
        specs = []
        for n in (3, 6):
            for R in (9, 12, 15):
                for ai in ("smart", "random"):
                    specs.append(dict(rules=v1(**base, rounds_limit=R,
                                               tag=f"+R{R}"),
                                      n=n, ai=ai, games=games, seed0=1000))
    elif name == "r6":
        # 双计牌规则 + 溅射强度 + 环境固定加伤
        specs = []
        variants = {
            "A双计 T,溅0.5": dict(double_counts_power=True, splash_frac=0.5),
            "B双计 F,溅0.5": dict(double_counts_power=False, splash_frac=0.5),
            "C双计 T,溅0.25": dict(double_counts_power=True, splash_frac=0.25),
            "D双计 F,溅0.25": dict(double_counts_power=False, splash_frac=0.25),
        }
        for n in (3, 6):
            for k, v in variants.items():
                specs.append(dict(rules=v3(**v, tag="+" + k), n=n, ai="smart",
                                  games=games, seed0=1000))
    elif name == "r5":
        # 计分权重：让"击破"成为主要得分来源，检验各流派是否更均衡
        specs = []
        variants = {
            "S1伤1KO5": dict(score_per_damage=1, score_per_ko=5),
            "S2伤1KO20": dict(score_per_damage=1, score_per_ko=20),
            "S3纯KO": dict(score_per_damage=0, score_per_ko=1),
            "S4伤1KO15": dict(score_per_damage=1, score_per_ko=15),
        }
        for n in (3, 6):
            for k, v in variants.items():
                specs.append(dict(rules=v3(**v, tag="+" + k), n=n, ai="smart",
                                  games=games, seed0=1000))
    elif name == "r7":
        # 牌堆份数：必要牌 vs 纯可选牌的份数配比，决定各流派的强度上限
        specs = []
        variants = {
            "E基4非3胶1": dict(deck_base=4, deck_nonreq=3, deck_glue=1),
            "F全4": dict(deck_base=4, deck_nonreq=4, deck_glue=0),
            "G基4非2胶1": dict(deck_base=4, deck_nonreq=2, deck_glue=1),
            "H基5非3胶1": dict(deck_base=5, deck_nonreq=3, deck_glue=1),
            "I基3非3胶1": dict(deck_base=3, deck_nonreq=3, deck_glue=1),
        }
        for n in (3, 6):
            for k, v in variants.items():
                specs.append(dict(rules=v3(**v, tag="+" + k), n=n, ai="smart",
                                  games=games, seed0=1000))
    elif name == "r8":
        # 固定加伤微调 + 手牌上限
        B = dict(flame=2, freeze=1, env=1, matter=1, amp=1,
                 destroy=2, heal=1, space=1, abstract=1)
        J = dict(B, flame=1, heal=2, env=2)
        K = dict(B, heal=2, env=2)
        L = dict(B, flame=1, heal=2, env=2, destroy=1, abstract=2)
        specs = []
        variants = {
            "J火1愈2环2": dict(flats=J),
            "K愈2环2": dict(flats=K),
            "L火1破1愈2环2抽2": dict(flats=L),
            "M基线+手11": dict(flats=None, hand_limit=11),
            "N基线+手11抽5": dict(flats=None, draw=5, hand_limit=11),
        }
        for n in (3, 6):
            for k, v in variants.items():
                specs.append(dict(rules=v3(**v, tag="+" + k), n=n, ai="smart",
                                  games=games, seed0=1000))
    else:
        raise SystemExit(f"unknown experiment {name}")

    for sp in specs:
        r = run_batch(sp["rules"], sp["n"], sp["ai"], sp["games"], sp["seed0"])
        results.append(r)
        print(_row(r))
    with open(os.path.join(OUT, f"{name}.json"), "w", encoding="utf-8") as f:
        json.dump(results, f, ensure_ascii=False, indent=1)
    print(f"\n-> {os.path.join(OUT, name + '.json')}")


if __name__ == "__main__":
    main()
