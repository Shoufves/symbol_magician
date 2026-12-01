"""批量跑对局 + 指标汇总。"""
from __future__ import annotations

import json
import math
import os
import statistics
import sys
import time
from collections import Counter, defaultdict
from typing import Any, Dict, List, Optional

from .ai import make_ai
from .engine import Game
from .model import RuleSet


def run_one(rules: RuleSet, n: int, ai_kind: str, seed: int) -> Dict[str, Any]:
    ai = make_ai(ai_kind)
    g = Game(rules, n, seed=seed, ai=ai)
    return g.start()


def run_batch(rules: RuleSet, n: int, ai_kind: str = "smart", games: int = 200,
              seed0: int = 0, progress: bool = False) -> Dict[str, Any]:
    t0 = time.time()
    agg: Dict[str, Any] = {
        "ruleset": rules.name, "n": n, "ai": ai_kind, "games": games,
        "turns": [], "rounds": [], "n_alive_end": [], "survivor_counts": Counter(),
        "first_cast_turn": [], "cast_power": [], "casts_per_player": [],
        "passes_per_player": [], "deaths_order": [], "school_usage": Counter(),
        "char_wins": Counter(), "char_games": Counter(),
        "seat_wins": Counter(), "seat_survive": Counter(),
        "damage_per_player": [], "no_playable_turns": 0, "total_turns": 0,
        "cards_played": 0, "cards_drawn": 0, "cards_discarded": 0,
        "anti_triggered": 0, "casts_total": 0,
        "info_effect_cards_played": 0, "kill_events": 0,
        "casts_per_turn_hist": Counter(), "hp_end": [],
        "multi_survivor": 0, "timeouts": 0, "no_winner": 0,
        "score_spread": [], "lead_lock_games": 0,
    }
    for i in range(games):
        res = run_one(rules, n, ai_kind, seed0 + i)
        agg["turns"].append(res["turns"])
        agg["rounds"].append(res["rounds_done"])
        agg["n_alive_end"].append(res["n_alive"])
        agg["survivor_counts"][res["n_alive"]] += 1
        sc = sorted(res["scores"], reverse=True)
        if len(sc) > 1:
            agg["score_spread"].append(sc[0] - sc[1])
        if res["winner"] is None:
            agg["no_winner"] += 1
        st = res["stats"]
        agg["no_playable_turns"] += st["no_playable_turns"]
        agg["total_turns"] += res["turns"]
        agg["cards_played"] += st["cards_played"]
        agg["cards_drawn"] += st["cards_drawn"]
        agg["cards_discarded"] += st["cards_discarded"]
        agg["anti_triggered"] += st["anti_triggered"]
        agg["casts_total"] += sum(st["casts_by_school"].values())
        agg["info_effect_cards_played"] += st["info_effect_cards_played"]
        agg["kill_events"] += st["kill_events"]
        for k, v in st["casts_per_turn_hist"].items():
            agg["casts_per_turn_hist"][k] += v
        for k, v in st["casts_by_school"].items():
            agg["school_usage"][k] += v
        for pw in st["cast_power_hist"]:
            agg["cast_power"].append(pw)
        if res["turns"] >= rules.turn_limit:
            agg["timeouts"] += 1
        if res["n_alive"] > 1:
            agg["multi_survivor"] += 1
        agg["hp_end"].extend(res["hp"])
        # 领先锁定：首名击杀发生得很早
        elim = st["eliminations"]
        if elim and elim[0][0] < res["turns"] * 0.3:
            agg["lead_lock_games"] += 1
        for pl in res["players"]:
            agg["casts_per_player"].append(pl["casts"])
            agg["passes_per_player"].append(pl["passes"])
            agg["damage_per_player"].append(pl["damage_dealt"])
            if pl["first_cast_turn"] is not None:
                agg["first_cast_turn"].append(pl["first_cast_turn"])
            if pl["char"]:
                agg["char_games"][pl["char"]] += 1
            alive = pl["alive"]
            agg["seat_survive"][pl["idx"]] += 1 if alive else 0
        if res["winner"] is not None:
            w = res["winner"]
            agg["seat_wins"][w] += 1
            ch = res["players"][w]["char"]
            if ch:
                agg["char_wins"][ch] += 1
        if progress and (i + 1) % max(1, games // 10) == 0:
            print(f"  ...{i+1}/{games}", file=sys.stderr)
    agg["elapsed_s"] = round(time.time() - t0, 2)
    return summarize(agg)


def _pct(vals: List[float], q: float) -> float:
    if not vals:
        return 0.0
    s = sorted(vals)
    i = min(len(s) - 1, max(0, int(round(q * (len(s) - 1)))))
    return s[i]


def _mean(v: List[float]) -> float:
    return round(statistics.fmean(v), 2) if v else 0.0


def summarize(a: Dict[str, Any]) -> Dict[str, Any]:
    n = a["n"]
    games = a["games"]
    turns = a["turns"]
    total_turns = max(1, a["total_turns"])
    out: Dict[str, Any] = {
        "ruleset": a["ruleset"], "n": n, "ai": a["ai"], "games": games,
        "elapsed_s": a["elapsed_s"],
        "turns_mean": _mean(turns),
        "turns_p25": _pct(turns, 0.25),
        "turns_p75": _pct(turns, 0.75),
        "rounds_mean": _mean(a["rounds"]),
        "rounds_p25": _pct(a["rounds"], 0.25),
        "rounds_p75": _pct(a["rounds"], 0.75),
        "timeout_rate": round(a["timeouts"] / games, 3),
        "no_winner_rate": round(a["no_winner"] / games, 3),
        "multi_survivor_rate": round(a["multi_survivor"] / games, 3),
        "turns_per_player": round(statistics.fmean(turns) / n, 2),
        "score_spread_mean": _mean(a["score_spread"]),
        "first_cast_turn_mean": _mean(a["first_cast_turn"]),
        "cast_power_mean": _mean(a["cast_power"]),
        "cast_power_p90": _pct(a["cast_power"], 0.9),
        "casts_per_player_mean": _mean(a["casts_per_player"]),
        "casts_per_turn_hist": dict(a["casts_per_turn_hist"]),
        "pass_rate": round(a["passes_per_player"].count(0) / total_turns, 4),
        "passes_per_player_mean": _mean(a["passes_per_player"]),
        "no_playable_turn_rate": round(a["no_playable_turns"] / total_turns, 3),
        "cast_rate_per_turn": round(a["casts_total"] / total_turns, 3),
        "dead_card_rate": round(1 - a["cards_played"] / max(1, a["cards_drawn"]), 3),
        "cards_played_per_game": round(a["cards_played"] / games, 1),
        "anti_trigger_rate": round(a["anti_triggered"] / max(1, a["casts_total"]), 3),
        "info_card_share": round(a["info_effect_cards_played"] / max(1, a["cards_played"]), 3),
        "kills_per_game": round(a["kill_events"] / games, 2),
        "school_usage": dict(a["school_usage"]),
        "school_entropy": round(_entropy(a["school_usage"]), 3),
        "damage_per_player": _mean(a["damage_per_player"]),
    }
    su = a["seat_wins"]
    out["seat_win_rate"] = {k: round(v / games, 3) for k, v in sorted(su.items())}
    out["seat_win_spread"] = round(
        (max(su.values()) - min(su.values())) / games, 3) if su else 0.0
    cg, cw = a["char_games"], a["char_wins"]
    out["char_win_rate"] = {k: round(cw.get(k, 0) / max(1, cg[k]), 3) for k in sorted(cg)}
    # 多人局里"先手位胜率"参考（随机策略下应接近 1/n）
    out["hp_end_mean"] = _mean(a["hp_end"])
    return out


def _entropy(counter: Counter) -> float:
    tot = sum(counter.values())
    if tot <= 0:
        return 0.0
    h = 0.0
    for v in counter.values():
        p = v / tot
        if p > 0:
            h -= p * math.log(p)
    return h


def run_mixed_batch(rules: RuleSet, ai_kinds: List[str], games: int = 200,
                    seed0: int = 0) -> Dict[str, Any]:
    """混合策略对局：用于量化"策略深度"。
    每个座位固定一种 AI，统计各策略胜率；随机基线 = 1/n。"""
    from .ai import AI_REGISTRY
    n = len(ai_kinds)
    wins = Counter()
    survives = Counter()
    seat_wins = Counter()
    turns = []
    casts = Counter()
    dmg = Counter()
    for i in range(games):
        ais = {}
        # 每个座位一个 AI 实例
        g = Game.__new__(Game)
        Game.__init__(g, rules, n, seed=seed0 + i, ai=None)
        # 手动按座位分派：用一个路由器
        router = _SeatRouter({k: AI_REGISTRY[k]() for k in set(ai_kinds)},
                             ai_kinds, g)
        g.ai = router
        res = g.start()
        turns.append(res["turns"])
        for p in res["players"]:
            k = ai_kinds[p["idx"]]
            casts[k] += p["casts"]
            dmg[k] += p["damage_dealt"]
            if p["alive"]:
                survives[k] += 1
        if res["winner"] is not None:
            wins[ai_kinds[res["winner"]]] += 1
            seat_wins[res["winner"]] += 1
    out = {
        "ruleset": rules.name, "n": n, "games": games, "mix": ai_kinds,
        "turns_mean": _mean(turns),
        "win_rate": {k: round(wins[k] / games, 3) for k in sorted(set(ai_kinds))},
        "survive_rate": {k: round(survives[k] / (games * ai_kinds.count(k)), 3)
                         for k in sorted(set(ai_kinds))},
        "casts_per_game": {k: round(casts[k] / (games * ai_kinds.count(k)), 2)
                           for k in sorted(set(ai_kinds))},
        "damage_per_game": {k: round(dmg[k] / (games * ai_kinds.count(k)), 2)
                            for k in sorted(set(ai_kinds))},
        "seat_win_rate": {k: round(v / games, 3) for k, v in sorted(seat_wins.items())},
    }
    return out


class _SeatRouter:
    """把调用转发给"当前行动座位"对应的 AI。"""

    def __init__(self, instances, kinds, game):
        self.inst = instances
        self.kinds = kinds
        self.game = game

    def _cur(self):
        return self.inst[self.kinds[self.game.pos]]

    def choose_action(self, game, p, plays, casts):
        return self.inst[self.kinds[p.idx]].choose_action(game, p, plays, casts)

    def choose_target(self, game, p, play):
        return self.inst[self.kinds[p.idx]].choose_target(game, p, play)

    def choose_discard(self, game, p):
        return self.inst[self.kinds[p.idx]].choose_discard(game, p)

    def choose_bind_target(self, game, p, play, tgt):
        return self.inst[self.kinds[p.idx]].choose_bind_target(game, p, play, tgt)

    def choose_redirect(self, game, p, tgt):
        return self.inst[self.kinds[p.idx]].choose_redirect(game, p, tgt)

    def choose_fetch(self, game, p):
        return self.inst[self.kinds[p.idx]].choose_fetch(game, p)


def run_matrix(specs: List[Dict[str, Any]], out_dir: str = "sim/results") -> List[Dict[str, Any]]:
    os.makedirs(out_dir, exist_ok=True)
    results = []
    for sp in specs:
        r = run_batch(sp["rules"], sp["n"], sp.get("ai", "smart"),
                      sp.get("games", 200), sp.get("seed0", 0))
        results.append(r)
        print(json.dumps(r, ensure_ascii=False))
    return results


if __name__ == "__main__":  # pragma: no cover
    from .presets import v0_original
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("--n", type=int, default=3)
    ap.add_argument("--games", type=int, default=200)
    ap.add_argument("--ai", default="smart")
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--casts", type=int, default=1)
    args = ap.parse_args()
    r = run_batch(v0_original(max_cast=args.casts), args.n, args.ai, args.games,
                  seed0=args.seed, progress=True)
    print(json.dumps(r, ensure_ascii=False, indent=2))
