"""
AI 玩家。

三档策略用于量化"策略深度"：
  * RandomAI  —— 随机合法行动（下限基准）
  * GreedyAI  —— 贪心：能打最大就打，目标血最少
  * SmartAI   —— 启发式：统一"收益估值"选牌/选目标，会留牌攒大招，会按计划弃牌
RandomAI 与 SmartAI 的胜率差，是"这游戏有多少可操作空间"的代理指标。

注意：SmartAI 必须对所有流派一视同仁（用同一套估值口径），
否则"某流派使用率低"可能只是 AI 偏见而非设计问题。
"""
from __future__ import annotations

import random
from typing import Dict, List, Optional, Sequence, Tuple

from .engine import Game, Play, Player


# --------------------------------------------------------------------------
# 共享工具
# --------------------------------------------------------------------------
def need_progress(game: Game, hand: Sequence[str], school) -> Tuple[int, int, float]:
    """返回 (已覆盖的必要象征数, 必要象征总数, 池内牌数)。"""
    fixed = list(school.req)
    groups = [list(g) for g in school.req_any]
    total = len(fixed) + len(groups)
    have = 0
    cnt: Dict[str, int] = {}
    for c in hand:
        cnt[c] = cnt.get(c, 0) + 1
    for nd in fixed:
        if cnt.get(nd, 0) > 0:
            have += 1
            cnt[nd] -= 1
    for g in groups:
        for alt in g:
            if cnt.get(alt, 0) > 0:
                cnt[alt] -= 1
                have += 1
                break
    poolcnt = sum(1 for c in hand if c in set(school.pool))
    return have, total, poolcnt


def best_plan(game: Game, hand: Sequence[str]):
    best = None
    for sk, sc in game.r.schools.items():
        h, t, pc = need_progress(game, hand, sc)
        score = (h / max(1, t)) * 3.0 + h + pc * 0.35 + sc.flat * 0.2
        if best is None or score > best[0]:
            best = (score, sk, h, t, pc)
    return best[1:]


def card_value(game: Game, p: Player, key: str, plan_key: str) -> float:
    if plan_key is None:
        return 0.0
    sc = game.r.schools[plan_key]
    v = 0.0
    if key in sc.pool:
        v += 1.0
    if key in sc.req or any(key in g for g in sc.req_any):
        v += 1.5
    if game.r.symbols[key].wildcard:
        v += 1.5
    for a, b in game.r.anti:
        other = b if a == key else (a if b == key else None)
        if other and other in p.hand:
            v -= 0.8
    return v


def hand_potential(game: Game, hand: Sequence[str]) -> float:
    sk, h, t, pc = best_plan(game, hand)
    if sk is None:
        return 0.0
    sc = game.r.schools[sk]
    if h < t:
        return 0.0
    return sum(game._units(c) for c in hand if c in sc.pool) + sc.flat


def target_score(game: Game, p: Player, t: Player, dmg: int) -> float:
    """选择攻击目标的启发式评分。区分"最后生还"与"固定轮计分"。"""
    s = 0.0
    if game.r.end_mode == "last_standing":
        if dmg >= t.hp:
            s += 100.0
        s += t.damage_dealt * 0.15
        s -= t.hp * 0.05
    else:
        eff = min(dmg, t.hp)
        s += eff * 1.0                            # 别浪费输出（溢出不计分）
        s -= max(0, dmg - t.hp) * 1.2
        if dmg >= t.hp:
            s += 4.0 * game.r.score_per_ko        # 能补刀就优先补刀
        s += t.damage_dealt * 0.12                # 压制当前领跑者
        s -= t.hp * 0.03                          # 但不无脑打满血的人
    s += len(t.hand) * 0.03
    return s


def rounds_left(game: Game) -> float:
    if game.r.end_mode != "fixed_rounds":
        return 6.0
    done = game.stats.get("rounds_done", 0)
    return max(0.0, game.r.rounds_limit - done)


# 象征附带效果的"等效强度"估值。
# 没有这张表，AI 就只会看强度数字，于是"相性不合扣 2 点"永远是亏的、
# 【虚无】【震荡】这类控制牌也永远被低估——那测出来的不是设计问题，是 AI 的偏见。
EFFECT_VALUE: Dict[str, float] = {
    "impact": 1.2,      # 溅射，另按强度加权
    "void": 3.0,        # 弃 2 + 下回合不抽牌
    "purify": 1.0,      # 目标弃 1
    "oscillate": 1.8,   # 目标下回合不能施法
    "fixedpt": 2.2,     # 目标下回合只能 Pass
    "star": 1.0,        # 自抽 4
    "erode": 1.8,       # 持续掉血
    "weight": 1.2,      # 目标下回合攻击 -50%
    "bind": 2.0,        # 额外目标承受相同伤害
    "oppose": 1.0,      # 永久互相 +2
    "vessel": 1.0,      # 容量 ±1
    "micro": 1.2,       # 自抽 1
    "macro": 0.8,       # 全场弃 1
    "weave": 1.0,       # 偷 1 张
    "lightspeed": 2.5,  # 抽 2 + 再施法一次
    "chaos": 0.6,       # 目标少抽 1
}


def effect_value(game: Game, p: Player, pl: Play) -> float:
    v = 0.0
    seen = set()
    for c in pl.cards:
        if c in seen:
            continue
        seen.add(c)
        if c == "lightspeed" and pl.mode == "space":
            continue      # 空间魔法本身已经给了"再施法一次"的估值，别重复计
        ev = EFFECT_VALUE.get(c, 0.0)
        if c == "impact" and ev:
            nb = 0
            opps = [q for q in game.alive_players() if q is not p]
            if opps:
                tgt = max(opps, key=lambda q: target_score(game, p, q, pl.power))
                nb = min(2, len(game.neighbors(tgt.idx)))
            if game.r.splash_flat is not None:
                ev = float(game.r.splash_flat) * nb
            else:
                ev = 0.6 * pl.power * nb
        v += ev
    return v


# --------------------------------------------------------------------------
# 策略基类
# --------------------------------------------------------------------------
class BaseAI:
    def choose_action(self, game: Game, p: Player, plays: List[Play], casts: int):
        raise NotImplementedError

    def choose_target(self, game: Game, p: Player, play: Play) -> Player:
        opps = [q for q in game.alive_players() if q is not p]
        if not opps:
            return p
        return max(opps, key=lambda t: target_score(game, p, t, play.power))

    def choose_discard(self, game: Game, p: Player) -> str:
        return game.rng.choice(p.hand) if p.hand else ""

    def choose_bind_target(self, game: Game, p: Player, play: Play, tgt: Player) -> Player:
        cand = [q for q in game.alive_players() if q is not p and q is not tgt]
        return cand[0] if cand else tgt

    def choose_redirect(self, game: Game, p: Player, tgt: Player) -> Optional[int]:
        cand = [q for q in game.alive_players() if q is not p and q is not tgt]
        if not cand:
            return None
        return max(cand, key=lambda t: t.damage_dealt).idx

    def choose_fetch(self, game: Game, p: Player) -> Optional[str]:
        if not game.discard:
            return None
        sk, h, t, pc = best_plan(game, p.hand)
        return max(game.discard, key=lambda k: card_value(game, p, k, sk))


class RandomAI(BaseAI):
    def choose_action(self, game: Game, p: Player, plays: List[Play], casts: int):
        opps = [q for q in game.alive_players() if q is not p]
        if plays and opps and game.rng.random() < 0.75:
            return ("cast", game.rng.choice(plays), game.rng.choice(opps))
        return ("pass",)

    def choose_discard(self, game: Game, p: Player) -> str:
        return game.rng.choice(p.hand) if p.hand else ""

    def choose_fetch(self, game: Game, p: Player) -> Optional[str]:
        return game.rng.choice(game.discard) if game.discard else None


class GreedyAI(BaseAI):
    def choose_action(self, game: Game, p: Player, plays: List[Play], casts: int):
        if not plays:
            return ("pass",)
        opps = [q for q in game.alive_players() if q is not p]
        pl = plays[0]
        if pl.mode == "heal":
            if p.hp < p.max_hp * 0.7:
                return ("cast", pl, p)
            if not opps:
                return ("pass",)
            pl = next((x for x in plays if x.mode != "heal"), None)
            if pl is None:
                return ("pass",)
        if pl.mode in ("damage", "environment", "abstract") and pl.power < 2:
            return ("pass",)
        if pl.mode == "abstract":
            return ("cast", pl, p)
        return ("cast", pl, self.choose_target(game, p, pl) if opps else p)

    def choose_discard(self, game: Game, p: Player) -> str:
        sk, h, t, pc = best_plan(game, p.hand)
        return min(p.hand, key=lambda k: card_value(game, p, k, sk)) if p.hand else ""


class SmartAI(BaseAI):
    """统一"收益估值"：所有流派放在同一把尺子上比较，再决定出手还是留牌。"""
    HOLD_THRESHOLD = 2.0

    # ---- 估值 ----
    def play_value(self, game: Game, p: Player, pl: Play) -> Tuple[float, Optional[Player]]:
        opps = [q for q in game.alive_players() if q is not p]
        n_alive = len(game.alive_players())
        m = pl.mode
        ev = effect_value(game, p, pl)
        if m == "heal":
            missing = p.max_hp - p.hp
            if missing <= 0:
                return -1.0, p
            heal_amt = min(missing, pl.power + 1)
            return heal_amt * 1.15, p
        if m == "buff":
            best_v, best_t = -1.0, p
            if pl.power > 0:
                # 对自己：永久 +1 强度，价值随剩余回合数增长
                v_self = 1.4 + rounds_left(game) * 0.45
                # 对他人：易伤 +2 持续 2 回合
                if opps:
                    t = max(opps, key=lambda q: target_score(game, p, q, pl.power))
                    v_other = pl.power + 3.2 + ev
                    if v_other > v_self:
                        return v_other, t
                return v_self, p
            return -1.0, p
        if m == "space":
            v = pl.power + 3.0 + ev
            t = max(opps, key=lambda q: target_score(game, p, q, pl.power)) if opps else p
            return v, t
        if m == "matter":
            v = pl.power + ev + 0.5
            t = max(opps, key=lambda q: target_score(game, p, q, pl.power)) if opps else p
            return v, t
        if m == "abstract":
            t = max(opps, key=lambda q: target_score(game, p, q, pl.power)) if opps else p
            return pl.power + ev + 0.5, t
        if m == "environment":
            v = pl.power + 1.0 + ev
            t = max(opps, key=lambda q: target_score(game, p, q, pl.power)) if opps else p
            return v, t
        # damage
        if not opps:
            return -1.0, p
        t = max(opps, key=lambda q: target_score(game, p, q, pl.power))
        return float(pl.power) + ev, t

    def choose_action(self, game: Game, p: Player, plays: List[Play], casts: int):
        if not plays:
            return ("pass",)
        best_v, best = -1e9, None
        for pl in plays:
            v, t = self.play_value(game, p, pl)
            if v > best_v:
                best_v, best = v, (pl, t)
        if best is None or best_v < 0:
            return ("pass",)
        pl, tgt = best
        # 留牌：手牌很有前途时，不强出小魔法
        pot = hand_potential(game, p.hand)
        remaining_cards = len(p.hand) - self._capacity_left(game, p)
        if pl.mode == "damage":
            if best_v < self.HOLD_THRESHOLD and pot >= best_v + 3 and remaining_cards <= 0:
                return ("pass",)
        # 必杀：强度够大、或能直接击破时才用
        use_ult = False
        if getattr(p, "ult_available", False) and pl.mode in ("damage", "abstract", "environment"):
            if tgt is not None and tgt is not p and pl.power * 2 >= tgt.hp and pl.power >= 3:
                use_ult = True
            elif pl.power >= 5:
                use_ult = True
        return ("cast", pl, tgt if tgt is not None else p, use_ult)

    @staticmethod
    def _capacity_left(game: Game, p: Player) -> int:
        return max(0, len(p.hand) - game.capacity(p))

    def choose_discard(self, game: Game, p: Player) -> str:
        if not p.hand:
            return ""
        sk, h, t, pc = best_plan(game, p.hand)
        return min(p.hand, key=lambda k: card_value(game, p, k, sk))

    def choose_bind_target(self, game: Game, p: Player, play: Play, tgt: Player) -> Player:
        cand = [q for q in game.alive_players() if q is not p and q is not tgt]
        if not cand:
            return tgt
        return max(cand, key=lambda t: target_score(game, p, t, play.power))


AI_REGISTRY = {
    "random": RandomAI,
    "greedy": GreedyAI,
    "smart": SmartAI,
}


def make_ai(kind: str) -> BaseAI:
    return AI_REGISTRY[kind]()
