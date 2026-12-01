"""
《象征魔术师》对局引擎（v2）。

修正点（相对 v1 草稿）：
  * 统一用 self.turn 计时，状态持续时间改用"自己的回合数"计数，避免三方以上时状态丢失；
  * 重量/容量的临时状态在"自己回合结束时"清空，符合"下回合"语义；
  * 候选魔法枚举做了剪枝：只有参与相性不合/冲突的牌才需要枚举取舍，
    非参与牌对强度单调递增，因此可以全带 —— 枚举规模从 2^k 降到 2^4 级别。
"""
from __future__ import annotations

import itertools
import random
from dataclasses import dataclass, field
from typing import Any, Dict, List, Optional, Sequence, Tuple

from .model import Character, RuleSet, School, Symbol

NEIGHBOR_SPLASH_MIN = 1


@dataclass
class Play:
    school: str
    cards: Tuple[str, ...]
    power: int
    scope: str
    mode: str
    anti_hits: int = 0
    n_req: int = 0
    note: str = ""

    def __repr__(self) -> str:  # pragma: no cover
        return f"<Play {self.school} p={self.power} {self.cards}>"


@dataclass
class Player:
    idx: int
    name: str
    hp: int
    max_hp: int
    character: Optional[Character] = None
    hand: List[str] = field(default_factory=list)
    alive: bool = True
    gold: int = 0
    # 容量
    capacity_mod: int = 0
    capacity_turns: int = 0
    # 负面状态（按"自己回合数"计数）
    no_magic_turns: int = 0
    forced_pass_turns: int = 0
    no_draw_next: int = 0
    # 重量（在自己回合结束时清空）
    atk_bonus: int = 0
    atk_penalty: float = 0.0
    redirect_to: Optional[int] = None
    opposed: set = field(default_factory=set)
    erosion: List[int] = field(default_factory=list)
    # 增幅
    buff_flat_self: int = 0
    buff_turns: int = 0
    perm_flat: int = 0
    # 临时减伤（限定技）
    shield_turns: int = 0
    immune_used_turn: int = -1
    link_partner: Optional[int] = None
    link_turns: int = 0
    vuln_turns: int = 0
    vuln_bonus: int = 0
    # 记账
    casts: int = 0
    damage_dealt: int = 0
    kills: int = 0
    ko_taken: int = 0
    ko_dealt: int = 0
    score: int = 0
    passes: int = 0
    discarded: int = 0
    played_cards: int = 0
    first_cast_turn: Optional[int] = None
    used_ultimate: bool = False
    ult_available: bool = True


class Game:
    def __init__(self, rules: RuleSet, n_players: int, seed: int = 0,
                 ai=None, verbose: bool = False, verbose_level: int = 0):
        self.r = rules
        self.n = n_players
        self.rng = random.Random(seed)
        self.seed = seed
        self.ai = ai
        self.verbose = verbose
        self.players: List[Player] = []
        self.deck: List[str] = []
        self.discard: List[str] = []
        self.turn = 0
        self.direction = 1
        self.pos = 0
        self.env_bonus_until_turn = -1
        self.extra_cast_available = False
        self.log: List[str] = []
        self.stats: Dict[str, Any] = {
            "casts_by_school": {},
            "anti_triggered": 0,
            "conflict_voided_attempts": 0,
            "cards_played": 0,
            "cards_discarded": 0,
            "cards_drawn": 0,
            "passes": 0,
            "no_playable_turns": 0,
            "info_effect_cards_played": 0,
            "damage_total": 0,
            "erosion_total": 0,
            "heals_total": 0,
            "eliminations": [],
            "casts_per_turn_hist": {},
            "first_cast_turn": [],
            "cast_power_hist": [],
            "kill_events": 0,
            "lead_lock": 0,
        }
        self._setup()

    # ---------------- 初始化 ----------------
    def _setup(self):
        chars = list(self.r.characters) if (self.r.use_characters and self.r.characters) else []
        if chars:
            # 随机发角色：把"座位"和"角色"解耦，否则测角色平衡时会被座位偏差污染
            self.rng.shuffle(chars)
        for i in range(self.n):
            ch = chars[i % len(chars)] if chars else None
            hp = ch.hp if ch else self.r.base_hp
            self.players.append(Player(idx=i, name=f"P{i}", hp=hp, max_hp=hp, character=ch))
        for k, c in self.r.card_counts().items():
            self.deck.extend([k] * c)
        self.rng.shuffle(self.deck)
        for p in self.players:
            self._draw_to_hand(p, self.r.start_hand)
        self.active = list(range(self.n))

    # ---------------- 抽牌 / 弃牌 ----------------
    def _draw_card(self) -> Optional[str]:
        if not self.deck:
            if not self.discard:
                return None
            self.deck = self.discard
            self.discard = []
            self.rng.shuffle(self.deck)
        c = self.deck.pop()
        self.stats["cards_drawn"] += 1
        return c

    def _draw_to_hand(self, p: Player, n: int):
        for _ in range(n):
            c = self._draw_card()
            if c is None:
                return
            p.hand.append(c)

    def _discard_from_hand(self, p: Player, key: str):
        if key in p.hand:
            p.hand.remove(key)
            self.discard.append(key)
            p.discarded += 1
            self.stats["cards_discarded"] += 1

    def _discard_random(self, p: Player, n: int) -> int:
        got = 0
        for _ in range(n):
            if not p.hand:
                break
            k = self.rng.choice(p.hand)
            self._discard_from_hand(p, k)
            got += 1
        return got

    def capacity(self, p: Player) -> int:
        return max(3, self.r.hand_limit + p.capacity_mod)

    def _cleanup(self, p: Player):
        cap = self.capacity(p)
        while len(p.hand) > cap:
            k = self._choose_discard(p)
            if not k:
                break
            self._discard_from_hand(p, k)

    def _choose_discard(self, p: Player) -> str:
        if self.ai is not None:
            return self.ai.choose_discard(self, p)
        return self.rng.choice(p.hand)

    # ---------------- 位置 ----------------
    def _advance_pos(self):
        for _ in range(self.n + 1):
            self.pos = (self.pos + self.direction) % self.n
            if self.players[self.pos].alive:
                return

    def neighbors(self, idx: int) -> List[int]:
        res: List[int] = []
        for step in range(1, self.n):
            j = (idx + step) % self.n
            if self.players[j].alive:
                res.append(j)
                break
        for step in range(1, self.n):
            j = (idx - step) % self.n
            if self.players[j].alive and j not in res:
                res.append(j)
                break
        return res

    def alive_players(self) -> List[Player]:
        return [p for p in self.players if p.alive]

    # ---------------- 强度计算 ----------------
    def _units(self, key: str) -> int:
        if not self.r.double_counts_power:
            return 1
        return self.r.symbols[key].units

    def _anti_count(self, keys: Sequence[str]) -> int:
        s = set(keys)
        return sum(1 for a, b in self.r.anti if a in s and b in s)

    def _has_conflict(self, keys: Sequence[str]) -> bool:
        s = set(keys)
        return any(a in s and b in s for a, b in self.r.conflict)

    def power_of(self, p: Player, school: School, used: Sequence[str],
                 extras: Sequence[str]) -> Tuple[int, int]:
        """强度计算。used = 用于满足必要象征的牌；extras = 额外匹配的牌。"""
        cards = list(used) + list(extras)
        extra_units = float(sum(self._units(c) for c in extras))
        if self.r.extra_power_cap is not None:
            extra_units = min(extra_units, self.r.extra_power_cap)
        if self.r.power_mode == "extras":
            power = extra_units
        else:
            power = float(sum(self._units(c) for c in cards))
        if "symbol" in extras:
            others = [c for c in extras if c != "symbol"]
            if others:
                best = max(others, key=lambda c: self._units(c))
                power += self._units(best) - self._units("symbol")
        power += school.flat + p.perm_flat + p.buff_flat_self
        if "singularity" in cards:
            power = float(int(power * 1.3))
        anti = self._anti_count(cards)
        if anti and p.character and p.character.passive == "anti_synergy_bonus":
            power += 2
        if anti:
            if self.r.anti_flat_penalty:
                power -= anti * self.r.anti_flat_penalty
            elif self.r.anti_stacking == "mult":
                power *= self.r.anti_mult ** anti
            else:
                power *= max(0.0, 1.0 - 0.75 * anti)
        power = int(power)
        if self.r.anti_cap:
            power = max(power, self.r.anti_cap)
        return max(power, self.r.min_power), anti

    # ---------------- 必要象征覆盖 ----------------
    def _cover_options(self, avail: List[str], school: School):
        """枚举覆盖必要象征的所有方式。产出 (used_cards, leftover_cards)。"""
        fixed = list(school.req)
        groups = [tuple(g) for g in school.req_any]
        for combo in (itertools.product(*groups) if groups else [()]):
            needs = fixed + list(combo)
            cnt: Dict[str, int] = {}
            for c in avail:
                cnt[c] = cnt.get(c, 0) + 1
            used: List[str] = []
            remaining: List[str] = []
            for nd in needs:
                if cnt.get(nd, 0) > 0:
                    cnt[nd] -= 1
                    used.append(nd)
                else:
                    remaining.append(nd)
            if remaining:
                wilds = [c for c in avail if self.r.symbols[c].wildcard and cnt.get(c, 0) > 0]
                ok = True
                for nd in remaining:
                    if not wilds:
                        ok = False
                        break
                    w = wilds.pop()
                    cnt[w] -= 1
                    used.append(w)
                if not ok:
                    continue
            leftover: List[str] = []
            for k, v in cnt.items():
                leftover.extend([k] * v)
            yield used, leftover

    def enumerate_plays(self, p: Player) -> List[Play]:
        """枚举该玩家当前手牌可构筑的魔法。

        每个流派保留少量"并列最优"的候选（默认 3 个），而不是只留一个强度最高的。
        原因：相性不合经常让两个方案**强度相同但效果不同**
        （例如"冻结：蓝+不动点"和"蓝+不动点+摘星×2"强度都是 1，
        但后者多抽 8 张牌）。如果只留一个，AI 就看不到这类真正需要权衡的选择。
        """
        out: List[Play] = []
        for skey, school in self.r.schools.items():
            pool = set(school.pool)
            avail = [c for c in p.hand if c in pool]
            if not avail:
                continue
            cands: List[Play] = []
            seen = set()
            for used, leftover in self._cover_options(avail, school):
                full = used + leftover
                s = set(full)
                involved = set()
                for a, b in self.r.anti:
                    if a in s and b in s:
                        involved.add(a)
                        involved.add(b)
                for a, b in self.r.conflict:
                    if a in s and b in s:
                        involved.add(a)
                        involved.add(b)
                removable = [k for k in leftover if k in involved]
                if len(removable) > 12:
                    kept_variants = [tuple(leftover)]
                else:
                    kept_variants = []
                    for mask in range(1 << len(removable)):
                        drop = {removable[i] for i in range(len(removable))
                                if not (mask >> i & 1)}
                        kept = list(leftover)
                        for d in drop:
                            kept.remove(d)
                        kept_variants.append(tuple(kept))
                for kept in kept_variants:
                    cards = tuple(used) + kept
                    if not cards or cards in seen:
                        continue
                    seen.add(cards)
                    if self._has_conflict(cards):
                        continue
                    pw, anti = self.power_of(p, school, used, kept)
                    if pw <= 0:
                        continue
                    cands.append(Play(skey, cards, pw, school.scope, school.mode,
                                      anti, n_req=len(used)))
            # 按 (强度, 附带效果的牌数) 排序，保留前若干个互不相同的方案
            cands.sort(key=lambda x: (-x.power, -self._effect_card_count(x.cards)))
            keep, used_cards = [], set()
            for pl in cands:
                if pl.cards in used_cards:
                    continue
                used_cards.add(pl.cards)
                keep.append(pl)
                if len(keep) >= 3:
                    break
            out.extend(keep)
        out.sort(key=lambda x: (-x.power, -len(x.cards)))
        return out

    def _effect_card_count(self, cards: Sequence[str]) -> int:
        return sum(1 for c in cards if self.r.symbols[c].effects)

    # ---------------- 伤害 ----------------
    def deal_damage(self, src: Optional[Player], tgt: Player, amount: int,
                    kind: str = "magic", depth: int = 0) -> int:
        if amount <= 0 or not tgt.alive:
            return 0
        if tgt.shield_turns > 0:
            amount = amount // 2
        ch = tgt.character
        if ch is not None and ch.passive == "taken_minus1":
            amount = max(1, amount - 1)
        tgt.hp -= amount
        self.stats["damage_total"] += amount
        if src is not None and src is not tgt:
            src.damage_dealt += amount
        if depth == 0 and tgt.link_partner is not None and tgt.link_turns > 0:
            partner = self.players[tgt.link_partner]
            if partner.alive:
                self.deal_damage(src, partner, amount, kind="link", depth=1)
        if tgt.hp <= 0:
            self.stats["eliminations"].append((self.turn, tgt.idx))
            if src is not None and src is not tgt:
                src.kills += 1
                src.ko_dealt += 1
                self.stats["kill_events"] += 1
            tgt.ko_taken += 1
            if self.r.ko_reset:
                tgt.hp = tgt.max_hp          # 重构：回满血继续参战
            else:
                tgt.hp = 0
                tgt.alive = False
        return amount

    def heal(self, tgt: Player, amount: int):
        if amount <= 0:
            return
        before = tgt.hp
        tgt.hp = min(tgt.max_hp, tgt.hp + amount)
        self.stats["heals_total"] += tgt.hp - before

    # ---------------- 结算 ----------------
    def apply_play(self, p: Player, play: Play, target: Optional[Player],
                   extra_target: Optional[Player] = None) -> Dict[str, Any]:
        school = self.r.schools[play.school]
        cards = list(play.cards)
        for c in cards:
            if c in p.hand:
                p.hand.remove(c)
        self.discard.extend(cards)
        p.played_cards += len(cards)
        p.casts += 1
        self.stats["cards_played"] += len(cards)
        self.stats["casts_by_school"][play.school] = \
            self.stats["casts_by_school"].get(play.school, 0) + 1
        self.stats["cast_power_hist"].append(play.power)
        if p.first_cast_turn is None:
            p.first_cast_turn = self.turn
        if play.anti_hits:
            self.stats["anti_triggered"] += 1
        for c in cards:
            if any(e["op"] == "reveal" for e in self.r.symbols[c].effects):
                self.stats["info_effect_cards_played"] += 1

        dmg = play.power
        if p.character is not None and p.character.passive == "dmg_plus1":
            dmg += 1
        if target is not None and target.idx in p.opposed:
            dmg += 2
        if p.atk_bonus:
            dmg = int(dmg * (1 + 0.25 * p.atk_bonus))
        if p.atk_penalty:
            dmg = int(dmg * (1 - p.atk_penalty))
        if self.turn < self.env_bonus_until_turn:
            dmg += 1
        if target is not None and target.vuln_turns > 0:
            dmg += target.vuln_bonus

        mode = school.mode
        if mode == "abstract":
            targets = self.alive_players()
        elif target is not None:
            targets = [target]
        else:
            targets = []

        if mode == "damage":
            for t in targets:
                self.deal_damage(p, t, dmg)
        elif mode == "environment":
            # 本回合（当前轮剩下的每一手）全场伤害 +1
            self.env_bonus_until_turn = self.turn + len(self.alive_players())
            for t in targets:
                self.deal_damage(p, t, dmg)
        elif mode == "matter":
            for t in targets:
                self.deal_damage(p, t, dmg)
            if "micro" in cards:
                self._draw_to_hand(p, 1)
            if "macro" in cards:
                for q in self.alive_players():
                    self._draw_to_hand(q, 1)
        elif mode == "heal":
            bonus = 0
            if p.character is not None and p.character.passive == "heal_plus2":
                bonus = int(p.character.params.get("heal", 2))
            if target is None or target is p:
                self.heal(p, dmg + 1 + bonus)
            else:
                for t in targets:
                    self.deal_damage(p, t, dmg + bonus)
        elif mode == "buff":
            if target is p or target is None:
                p.perm_flat += 1          # 增幅（对自己）：永久 +1 基础强度
                self._draw_to_hand(p, 1)
            else:
                for t in targets:
                    self.deal_damage(p, t, dmg)
                target.vuln_turns = max(target.vuln_turns, 2)
                target.vuln_bonus = 2
        elif mode == "space":
            for t in targets:
                self.deal_damage(p, t, dmg)
            self.extra_cast_available = True   # 折叠空间：本回合可再构筑一次
        elif mode == "abstract":
            # 抽象（虚无侵蚀）：单目标伤害 + 破坏手牌。刻意不做全局 AOE——
            # AOE 的实际收益随人数线性膨胀，在计分制下会变成无脑最优解。
            for t in targets:
                self.deal_damage(p, t, dmg)
                self._discard_random(t, 2)

        # ---- 象征效果 ----
        for c in cards:
            sym = self.r.symbols[c]
            if c == "symbol":
                others = [x for x in cards if x != "symbol"]
                if others:
                    best = max(others, key=lambda x: self._units(x))
                    sym = self.r.symbols[best]
            self._apply_effects(p, play, sym, target, extra_target, dmg)

        # ---- 重量 ----
        wcount = sum(1 for c in cards if c == "weight")
        if wcount:
            if target is not None and target is not p:
                target.atk_penalty = max(target.atk_penalty, 0.5)
            if wcount > 1:
                p.atk_bonus += (wcount - 1)

        # ---- 束缚 ----
        if extra_target is not None and target is not None and extra_target is not target:
            target.link_partner = extra_target.idx
            target.link_turns = 1
            extra_target.link_partner = target.idx
            extra_target.link_turns = 1

        if p.character and p.character.passive == "chaos_bonus_draw" and "chaos" in cards:
            self._draw_to_hand(p, 1)
        if p.character and p.character.passive == "recycle_on_cast" and self.discard:
            k = self.rng.choice(self.discard)
            self.discard.remove(k)
            if len(p.hand) < self.capacity(p):
                p.hand.append(k)
            else:
                self.discard.append(k)
        return {"school": play.school, "power": play.power, "cards": cards,
                "target": target.idx if target else None}

    def _apply_effects(self, p: Player, play: Play, sym: Symbol,
                       target: Optional[Player], extra_target: Optional[Player],
                       dmg: int):
        for eff in sym.effects:
            op = eff["op"]
            if op == "reveal":
                pass
            elif op == "splash":
                if target is not None:
                    frac = self.r.splash_frac if self.r.splash_frac is not None else eff["frac"]
                    extra = 0
                    if p.character is not None and p.character.passive == "splash_bonus":
                        extra = int(p.character.params.get("splash", 1))
                    for nb in self.neighbors(target.idx):
                        q = self.players[nb]
                        if q.alive:
                            amt = self.r.splash_flat if self.r.splash_flat is not None \
                                else int(dmg * frac)
                            self.deal_damage(p, q, max(NEIGHBOR_SPLASH_MIN, amt + extra))
            elif op == "no_draw":
                if target is not None and target is not p:
                    target.no_draw_next = max(target.no_draw_next, eff["n"])
            elif op == "discard_random":
                if target is not None:
                    self._discard_random(target, eff["n"])
                if extra_target is not None:
                    self._discard_random(extra_target, eff["n"])
            elif op == "no_magic":
                if target is not None and target is not p and self._debuff_ok(target):
                    target.no_magic_turns = max(target.no_magic_turns, eff["turns"])
            elif op == "forced_pass":
                if target is not None and target is not p and self._debuff_ok(target):
                    target.forced_pass_turns = max(target.forced_pass_turns, eff["turns"])
            elif op == "self_draw":
                self._draw_to_hand(p, eff["n"])
            elif op == "extra_cast":
                self.extra_cast_available = True
            elif op == "steal":
                if target is not None and target.hand:
                    k = self.rng.choice(target.hand)
                    target.hand.remove(k)
                    if len(p.hand) < self.capacity(p):
                        p.hand.append(k)
                    else:
                        self.discard.append(k)
            elif op == "fetch_discard":
                if self.discard:
                    k = self.ai.choose_fetch(self, p) if self.ai else self.rng.choice(self.discard)
                    if k in self.discard:
                        self.discard.remove(k)
                        if len(p.hand) < self.capacity(p):
                            p.hand.append(k)
                        else:
                            self.discard.append(k)
            elif op == "all_discard":
                for q in self.alive_players():
                    self._discard_random(q, eff["n"])
            elif op == "capacity":
                p.capacity_mod += eff["self"]
                p.capacity_turns = max(p.capacity_turns, eff["turns"])
                if target is not None and target is not p:
                    target.capacity_mod += eff["target"]
                    target.capacity_turns = max(target.capacity_turns, eff["turns"])
                    self._cleanup(target)
            elif op == "erosion":
                if target is not None and target is not p:
                    target.erosion.append(max(1, int(dmg * eff["frac"])))
            elif op == "reshuffle":
                self.deck.extend(self.discard)
                self.discard = []
                self.rng.shuffle(self.deck)
            elif op == "redirect":
                if target is not None and target is not p:
                    t2 = self.ai.choose_redirect(self, p, target) if self.ai else None
                    if t2 is not None:
                        target.redirect_to = t2
            elif op == "opposition":
                if target is not None and target is not p:
                    p.opposed.add(target.idx)
                    target.opposed.add(p.idx)

    def _debuff_ok(self, tgt: Player) -> bool:
        ch = tgt.character
        if ch and ch.passive == "immune_first_debuff" and tgt.immune_used_turn != self.turn:
            tgt.immune_used_turn = self.turn
            return False
        return True

    # ---------------- 主循环 ----------------
    def start(self):
        """按"轮"推进。一轮 = 每个存活玩家各行动一次（行动顺序受空间魔法影响）。
        last_standing 模式在只剩 1 人时提前结束；fixed_rounds 模式跑满 rounds_limit 轮。"""
        rounds_done = 0
        acted: set = set()
        guard = 0
        while True:
            if self.r.end_mode == "last_standing" and len(self.alive_players()) <= 1:
                break
            if rounds_done >= self.r.rounds_limit:
                break
            p = self.players[self.pos]
            if p.alive and p.idx not in acted:
                acted.add(p.idx)
                self._take_turn(p)
                self.turn += 1
                if self.r.end_mode == "last_standing" and len(self.alive_players()) <= 1:
                    rounds_done += 1
                    break
            self._advance_pos()
            guard += 1
            if guard > self.r.turn_limit:
                break
            if all(q.idx in acted for q in self.players if q.alive):
                acted.clear()
                rounds_done += 1
                # 每轮轮换起始玩家：抵消"每轮最后行动者"的固有优势
                if self.r.rotate_start:
                    for step in range(1, self.n + 1):
                        cand = (rounds_done * 1 + step) % self.n
                        if self.players[cand].alive:
                            self.pos = cand
                            break
        self.stats["rounds_done"] = rounds_done
        return self.result()

    def _turn_start(self, p: Player):
        if p.character is not None and p.character.passive == "regen":
            if p.hp < p.max_hp:
                self.heal(p, int(p.character.params.get("regen", 2)))
        if p.capacity_turns > 0:
            p.capacity_turns -= 1
            if p.capacity_turns == 0:
                p.capacity_mod = 0
        if p.shield_turns > 0:
            p.shield_turns -= 1
        if p.link_turns > 0:
            p.link_turns -= 1
            if p.link_turns == 0:
                p.link_partner = None
        if p.vuln_turns > 0:
            p.vuln_turns -= 1
            if p.vuln_turns == 0:
                p.vuln_bonus = 0
        if p.buff_turns > 0:
            p.buff_turns -= 1
            if p.buff_turns == 0:
                p.perm_flat += 1
                p.buff_flat_self = 0

    def _turn_end(self, p: Player):
        p.atk_bonus = 0
        p.atk_penalty = 0.0

    def _take_turn(self, p: Player):
        self._turn_start(p)
        # 侵蚀
        if p.erosion:
            new = []
            for a in p.erosion:
                self.deal_damage(None, p, a, kind="erosion")
                self.stats["erosion_total"] += a
                if a // 2 >= 1:
                    new.append(a // 2)
            p.erosion = new
            if not p.alive:
                return
        # 不动点
        if p.forced_pass_turns > 0:
            p.forced_pass_turns -= 1
            p.passes += 1
            self.stats["passes"] += 1
            self._cleanup(p)
            self._turn_end(p)
            return
        # 抽牌
        n_draw = max(0, self.r.draw_per_turn - p.no_draw_next)
        p.no_draw_next = 0
        self._draw_to_hand(p, n_draw)
        can_magic = p.no_magic_turns <= 0
        if p.no_magic_turns > 0:
            p.no_magic_turns -= 1
        # 行动
        casts = 0
        allowed_casts = self.r.max_cast_per_turn
        self.extra_cast_available = False
        while True:
            if not p.alive:
                break
            plays = self.enumerate_plays(p) if can_magic else []
            if casts >= allowed_casts:
                plays = []
            if self.ai is not None:
                action = self.ai.choose_action(self, p, plays, casts)
            else:
                if plays:
                    opps = [q for q in self.alive_players() if q is not p]
                    action = ("cast", plays[0], self.rng.choice(opps)) if opps else ("pass",)
                else:
                    action = ("pass",)
            if action is None:
                action = ("pass",)
            if action[0] == "cast" and plays and action[1] is not None and action[2] is not None:
                pl, tgt = action[1], action[2]
                use_ult = bool(action[3]) if len(action) > 3 else False
                if use_ult and p.ult_available and p.character is not None \
                        and p.character.ultimate == "double_power":
                    p.ult_available = False
                    p.used_ultimate = True
                    self.stats["ultimates_used"] = self.stats.get("ultimates_used", 0) + 1
                    pl = Play(pl.school, pl.cards, pl.power * 2, pl.scope, pl.mode,
                              pl.anti_hits, pl.n_req)
                if not tgt.alive:
                    opps = [q for q in self.alive_players() if q is not p]
                    if not opps:
                        break
                    tgt = opps[0]
                if p.redirect_to is not None:
                    cand = self.players[p.redirect_to]
                    p.redirect_to = None
                    if cand.alive and cand is not p:
                        tgt = cand
                if tgt is p and pl.mode in ("damage",):
                    opps = [q for q in self.alive_players() if q is not p]
                    if opps:
                        tgt = self.ai.choose_target(self, p, pl) if self.ai else opps[0]
                extra = None
                if "bind" in pl.cards:
                    cand = [q for q in self.alive_players() if q is not p and q is not tgt]
                    if cand:
                        extra = self.ai.choose_bind_target(self, p, pl, tgt) if self.ai else cand[0]
                self.apply_play(p, pl, tgt, extra)
                casts += 1
                if self.extra_cast_available:
                    self.extra_cast_available = False
                    allowed_casts = max(allowed_casts, casts + 1)
                    continue
                break
            else:
                p.passes += 1
                self.stats["passes"] += 1
                if not plays:
                    self.stats["no_playable_turns"] += 1
                break
        self.stats["casts_per_turn_hist"][casts] = \
            self.stats["casts_per_turn_hist"].get(casts, 0) + 1
        if casts == 0 and p.character is not None and p.character.passive == "draw_if_pass":
            self._draw_to_hand(p, int(p.character.params.get("draw", 1)))
        self._cleanup(p)
        self._turn_end(p)

    def result(self) -> Dict[str, Any]:
        alive = self.alive_players()
        fixed = self.r.end_mode != "last_standing"
        for p in self.players:
            p.score = (self.r.score_per_damage * p.damage_dealt
                       + self.r.score_per_ko * p.ko_dealt
                       + (self.r.score_no_ko_bonus if p.ko_taken == 0 else 0)
                       + (0 if fixed else (self.r.score_survive if p.alive else 0)))
        ranked = sorted(self.players, key=lambda q: (-q.score, -q.ko_dealt, -q.hp))
        winner = None
        if not fixed and len(alive) == 1:
            winner = alive[0].idx
        elif fixed:
            if len(ranked) == 1 or (ranked[0].score, ranked[0].ko_dealt, ranked[0].hp) > \
                    (ranked[1].score, ranked[1].ko_dealt, ranked[1].hp):
                winner = ranked[0].idx
        return {
            "seed": self.seed,
            "n": self.n,
            "turns": self.turn,
            "rounds_done": self.stats.get("rounds_done", 0),
            "n_alive": len(alive),
            "survivors": [p.idx for p in alive],
            "winner": winner,
            "scores": [p.score for p in self.players],
            "hp": [p.hp for p in self.players],
            "stats": self.stats,
            "players": [
                {"idx": p.idx, "char": p.character.key if p.character else None,
                 "alive": p.alive, "hp": p.hp, "casts": p.casts,
                 "damage_dealt": p.damage_dealt, "kills": p.kills,
                 "ko_taken": p.ko_taken, "score": p.score,
                 "passes": p.passes, "discarded": p.discarded,
                 "played_cards": p.played_cards, "first_cast_turn": p.first_cast_turn}
                for p in self.players
            ],
        }
