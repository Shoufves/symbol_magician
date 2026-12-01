"""规则集预设：每一版玩法都是一个 RuleSet，便于 A/B 对照。"""
from __future__ import annotations

from typing import Dict, Iterable, Optional, Sequence, Tuple

from .model import (BASIC_SYMBOLS, ORIGINAL_ANTI, ORIGINAL_CHARACTERS,
                    ORIGINAL_CONFLICT, ORIGINAL_SCHOOLS, ORIGINAL_SYMBOLS,
                    DeckSpec, RuleSet, School, Symbol)

# 颜色相性不合在原版里是死规则（没有任何方程式含两种颜色），单独拎出来以便删除
_COLORS = ("red", "blue", "green", "white", "black")
COLOR_PAIRS = tuple((a, b) for i, a in enumerate(_COLORS) for b in _COLORS[i + 1:])
NON_COLOR_ANTI = tuple(p for p in ORIGINAL_ANTI if p not in COLOR_PAIRS)


# --------------------------------------------------------------------------
# v0：原版规则（忠实还原），仅把"每回合抽2张"按第4章取4张
# --------------------------------------------------------------------------
def v0_original(max_cast: int = 1, use_chars: bool = False) -> RuleSet:
    return RuleSet(
        name=f"v0原版(casts={max_cast},chars={use_chars})",
        symbols=ORIGINAL_SYMBOLS,
        schools=ORIGINAL_SCHOOLS,
        deck=DeckSpec(basic=4, special=3, strong=1,
                      strong_extra=("lightspeed", "fixedpt")),
        anti=ORIGINAL_ANTI, anti_mult=0.25, anti_stacking="mult",
        conflict=ORIGINAL_CONFLICT,
        hand_limit=8, start_hand=4, draw_per_turn=4,
        load_penalty=(0, 2, 4, 8, 16), max_cast_per_turn=max_cast,
        characters=ORIGINAL_CHARACTERS, use_characters=use_chars,
    )


# --------------------------------------------------------------------------
# v1：结构修复版
#   A. 强度公式 = 固定加伤 + 额外匹配象征（必要象征只当门槛）
#   B. 必要象征数一律降到 2
#   C. 放开手牌（可调）
#   D. 删除魔力负荷（每回合 1 次施法）
#   E. 删除颜色相性不合，相性不合改为单层 -50%
# --------------------------------------------------------------------------
# 池 / 必要象征 / 模式，均沿用原版意象，只是把必要数压到 2
V1_SCHOOL_DEFS: Dict[str, dict] = {
    "flame": dict(cn="火焰魔法",
                  pool=("red", "transmute", "chaos", "impact", "micro", "purify"),
                  req=("red", "chaos"), flat=2, mode="damage"),
    "freeze": dict(cn="冻结魔法",
                   pool=("blue", "transmute", "fixedpt", "micro", "time", "purify", "clear"),
                   req=("blue", "fixedpt"), flat=1, mode="damage"),
    "env": dict(cn="环境魔法",
                pool=("green", "macro", "path", "oscillate", "transmute", "weight", "erode"),
                req=("green", "path"), flat=1, mode="environment"),
    "matter": dict(cn="物质魔法",
                   pool=("micro", "macro", "path", "vessel", "bind", "transmute", "weight"),
                   req=("path", "vessel"), flat=1, mode="matter"),
    "amp": dict(cn="增幅魔法",
                pool=("transmute", "path", "weave", "purify", "vessel", "observe", "symbol"),
                req=("transmute", "weave"), flat=1, mode="buff"),
    "destroy": dict(cn="破坏魔法",
                    pool=("black", "chaos", "path", "oppose", "impact", "transmute",
                          "void", "erode", "macro"),
                    req=("black", "oppose"), flat=2, mode="damage"),
    "heal": dict(cn="治愈魔法",
                 pool=("white", "clear", "purify", "micro", "vessel", "transmute",
                       "path", "weave"),
                 req=("purify",), req_any=(("white", "clear"),), flat=1, mode="heal"),
    "space": dict(cn="空间魔法",
                  pool=("path", "vessel", "bind", "weight", "star", "lightspeed",
                        "fixedpt", "void", "singularity", "unreal"),
                  req=("path", "bind"), flat=1, mode="space"),
    "abstract": dict(cn="抽象魔法",
                     pool=("chaos", "unreal", "singularity", "time", "symbol", "observe",
                           "language", "lightspeed", "fixedpt", "erode"),
                     req=("chaos", "singularity"), flat=1, mode="abstract"),
}


# --------------------------------------------------------------------------
# v2：流派重排
#   每个流派固定 6 张象征池 + 2 个必要象征 —— "六池两式"，
#   这样"池宽 = 强"的失衡被消除，构筑信息量也降到可教学的范围。
# --------------------------------------------------------------------------
V2_SCHOOL_DEFS: Dict[str, dict] = {
    "flame": dict(cn="火焰魔法", pool=("red", "impact", "chaos", "transmute",
                                       "purify", "micro"),
                  req=("red", "impact"), flat=2, mode="damage",
                  note="溅射：左右相邻玩家各受 50% 伤害"),
    "freeze": dict(cn="冻结魔法", pool=("blue", "fixedpt", "clear", "time",
                                        "purify", "transmute"),
                   req=("blue", "fixedpt"), flat=1, mode="damage",
                   note="不动点：目标下回合只能 Pass"),
    "env": dict(cn="环境魔法", pool=("green", "path", "oscillate", "weight",
                                     "erode", "transmute"),
                req=("green", "path"), flat=1, mode="environment",
                note="本回合全场伤害 +1；侵蚀：持续掉血"),
    "matter": dict(cn="物质魔法", pool=("vessel", "micro", "macro", "path",
                                        "bind", "transmute"),
                   req=("vessel",), req_any=(("micro", "macro"),), flat=1,
                   mode="matter", note="微观：自己抽1；宏观：全场抽1"),
    "amp": dict(cn="增幅魔法", pool=("transmute", "weave", "path", "purify",
                                     "observe", "symbol"),
                req=("transmute", "weave"), flat=1, mode="buff",
                note="对自己：永久基础伤害 +1；对他人：其受伤 +2 持续2回合"),
    "destroy": dict(cn="破坏魔法", pool=("black", "oppose", "path", "impact",
                                         "void", "erode"),
                    req=("black", "oppose"), flat=2, mode="damage",
                    note="单发最高伤害；虚无：目标弃2且下回合不抽牌"),
    "heal": dict(cn="治愈魔法", pool=("white", "clear", "purify", "micro",
                                      "vessel", "weave"),
                 req=("purify",), req_any=(("white", "clear"),), flat=1,
                 mode="heal", note="白色：回复等值生命；透明：改为伤害且 +2"),
    "space": dict(cn="空间魔法", pool=("path", "bind", "weight", "star",
                                       "lightspeed", "singularity"),
                  req=("path", "bind"), flat=1, mode="space",
                  note="折叠：本回合可以再构筑一次魔法"),
    "abstract": dict(cn="抽象魔法", pool=("chaos", "singularity", "unreal",
                                          "symbol", "observe", "language"),
                     req=("chaos", "singularity"), flat=1, scope="global",
                     mode="abstract",
                     note="对所有人生效，自己少受 25%"),
}

# 进阶模式的相性不合（每对 -2 强度）——全部落在"同一流派池内"，且至少一方是可选项
V2_ANTI: Tuple[Tuple[str, str], ...] = (
    ("chaos", "purify"),      # 火焰：混沌 × 纯化
    ("time", "fixedpt"),      # 冻结：时间 × 不动点
    ("oscillate", "path"),    # 环境：震荡 × 路径
    ("symbol", "purify"),     # 增幅：符号 × 纯化
    ("impact", "void"),       # 破坏：冲击 × 虚无
    ("clear", "purify"),      # 治愈：透明 × 纯化
    ("star", "weight"),       # 空间：摘星 × 重量
    ("observe", "unreal"),    # 抽象：观测 × 非现实
    ("symbol", "chaos"),      # 抽象：符号 × 混沌
)

# 冲突：同一次魔法中不可共存（整次作废）
V2_CONFLICT: Tuple[Tuple[str, str], ...] = (
    ("micro", "macro"),       # 物质：微观 × 宏观
    ("lightspeed", "singularity"),   # 空间：光速 × 奇点
)


def v2(hand_limit: int = 10, start_hand: int = 5, draw: int = 4,
       base_hp: int = 22, rounds_limit: int = 12, ko_reset: bool = True,
       end_mode: str = "fixed_rounds",
       anti: Optional[Sequence[Tuple[str, str]]] = V2_ANTI,
       conflict: Optional[Sequence[Tuple[str, str]]] = V2_CONFLICT,
       anti_flat_penalty: int = 2, anti_mult: float = 0.5,
       extra_power_cap: Optional[int] = 5,
       flats: Optional[Dict[str, int]] = None,
       power_mode: str = "extras",
       score_per_ko: int = 5, score_per_damage: int = 1,
       decks: Optional[DeckSpec] = None,
       school_defs: Optional[Dict[str, dict]] = None,
       symbols: Optional[Dict[str, Symbol]] = None,
       tag: str = "") -> RuleSet:
    """进阶模式主线。flats=None 时使用 defs 里各自写的固定加伤。"""
    defs = school_defs if school_defs is not None else V2_SCHOOL_DEFS
    schools = build_schools(defs, flats)
    name = (f"v2(h={hand_limit},d={draw},hp={base_hp},end={end_mode}"
            f"{'' if end_mode == 'last_standing' else 'R' + str(rounds_limit)}"
            f"{',reset' if ko_reset else ''},afp={anti_flat_penalty},"
            f"ko={score_per_ko}){tag}")
    return RuleSet(
        name=name,
        symbols=symbols if symbols is not None else ORIGINAL_SYMBOLS,
        schools=schools,
        deck=decks if decks is not None else DeckSpec(
            basic=4, special=3, strong=1, strong_extra=("lightspeed", "fixedpt")),
        anti=tuple(anti), anti_mult=anti_mult, anti_stacking="mult",
        anti_flat_penalty=anti_flat_penalty,
        conflict=tuple(conflict),
        hand_limit=hand_limit, start_hand=start_hand, draw_per_turn=draw,
        base_hp=base_hp,
        load_penalty=(0,), max_cast_per_turn=1,
        power_mode=power_mode, extra_power_cap=extra_power_cap,
        double_counts_power=True,
        end_mode=end_mode,
        rounds_limit=999 if end_mode == "last_standing" else rounds_limit,
        ko_reset=ko_reset, score_per_ko=score_per_ko,
        score_per_damage=score_per_damage,
        characters=ORIGINAL_CHARACTERS, use_characters=False,
    )


# --------------------------------------------------------------------------
# v3：象征精简 + 牌池重排
#   1) 30 种 -> 24 种：删掉"透明/观测"（纯信息，无机制收益）、
#      "非现实"（原版就写"无特殊功能"）、"语言/时间/符号"（裁决复杂、收益边缘）；
#   2) "六池两式"：每个流派固定 6 张象征池、2 个必要象征，消除"池宽=强"；
#   3) 牌堆按"必要度"配份数：能当必要象征的多给，纯风味牌少给，
#      保证"凑得出"与"稀有牌很稀有"同时成立。
# --------------------------------------------------------------------------
SYMBOLS_V3: Tuple[str, ...] = (
    "red", "blue", "green", "white", "black",
    "transmute", "path", "chaos",
    "impact", "purify", "vessel", "weight", "bind", "oppose",
    "erode", "oscillate", "fixedpt", "void",
    "micro", "macro", "weave", "star", "lightspeed", "singularity",
)

V3_SCHOOL_DEFS: Dict[str, dict] = {
    "flame": dict(cn="火焰魔法",
                  pool=("red", "impact", "chaos", "transmute", "purify", "micro"),
                  req=("red", "impact"), flat=2, mode="damage",
                  note="溅射：目标的左右相邻玩家各受 50% 伤害"),
    "freeze": dict(cn="冻结魔法",
                   pool=("blue", "fixedpt", "oscillate", "purify", "transmute", "star"),
                   req=("blue", "fixedpt"), flat=1, mode="damage",
                   note="不动点：目标下回合只能 Pass；震荡：目标下回合不能施法"),
    "env": dict(cn="环境魔法",
                pool=("green", "path", "oscillate", "weight", "erode", "transmute"),
                req=("green", "path"), flat=1, mode="environment",
                note="本回合全场伤害 +1；侵蚀：持续掉血"),
    "matter": dict(cn="物质魔法",
                   pool=("vessel", "micro", "macro", "path", "bind", "transmute"),
                   req=("vessel",), req_any=(("micro", "macro"),), flat=1,
                   mode="matter", note="微观：自己抽 1；宏观：全场各抽 1"),
    "amp": dict(cn="增幅魔法",
                pool=("transmute", "weave", "path", "purify", "singularity", "weight"),
                req=("transmute", "weave"), flat=1, mode="buff",
                note="对自己：永久基础伤害 +1；对他人：其受到的伤害 +2 持续 2 回合"),
    "destroy": dict(cn="破坏魔法",
                    pool=("black", "oppose", "path", "impact", "void", "erode"),
                    req=("black", "oppose"), flat=2, mode="damage",
                    note="单发最高伤害；虚无：目标弃 2 张且下回合不抽牌"),
    "heal": dict(cn="治愈魔法",
                 pool=("white", "purify", "micro", "vessel", "weave", "transmute"),
                 req=("white", "purify"), flat=1, mode="heal",
                 note="回复等值于强度的生命（白色）；对自己使用时额外 +1"),
    "space": dict(cn="空间魔法",
                  pool=("path", "bind", "weight", "star", "lightspeed", "singularity"),
                  req=("path", "bind"), flat=1, mode="space",
                  note="折叠：本回合可以立刻再构筑一次魔法"),
    "abstract": dict(cn="抽象魔法",
                     pool=("chaos", "singularity", "void", "impact", "erode", "transmute"),
                     req=("chaos", "singularity"), flat=1, scope="single",
                     mode="abstract",
                     note="虚无侵蚀：单体伤害，并令目标随机弃 2 张手牌"),
}
# 治愈的必要象征：白色 + 纯化（"白色/透明"中的透明已被删除）

V3_ANTI: Tuple[Tuple[str, str], ...] = (
    ("chaos", "purify"),       # 火焰
    ("star", "fixedpt"),       # 冻结
    ("oscillate", "path"),     # 环境
    ("singularity", "purify"),  # 增幅
    ("impact", "void"),        # 破坏
    ("weave", "purify"),       # 治愈
    ("star", "weight"),        # 空间
    ("chaos", "void"),         # 抽象
)

V3_CONFLICT: Tuple[Tuple[str, str], ...] = (
    ("micro", "macro"),        # 物质
    ("lightspeed", "singularity"),   # 空间
    ("singularity", "void"),   # 抽象
)


def deck_weighted(symbols: Sequence[str], schools: Dict[str, School],
                  base: int = 4, nonreq: int = 2, glue_extra: int = 1,
                  cap: int = 6) -> Dict[str, int]:
    """按"是否能当必要象征"配份数：能当必要的给 base 张，纯可选牌给 nonreq 张，
    被多个流派共用的粘合牌 +glue_extra。"""
    counts: Dict[str, int] = {}
    for c in symbols:
        req_in = sum(1 for s in schools.values()
                     if c in s.req or any(c in g for g in s.req_any))
        use = sum(1 for s in schools.values() if c in s.pool)
        n = base if req_in else nonreq
        if use >= 4:
            n += glue_extra
        counts[c] = min(cap, n)
    return counts


def v3(base_hp: int = 22, rounds_limit: int = 12, hand_limit: int = 10,
       draw: int = 4, start_hand: int = 5, ko_reset: bool = True,
       end_mode: str = "fixed_rounds", anti_flat_penalty: int = 2,
       extra_power_cap: Optional[int] = 4,
       deck_base: int = 4, deck_nonreq: int = 2, deck_glue: int = 1,
       score_per_ko: int = 10, tag: str = "",
       score_no_ko_bonus: int = 5, score_per_damage: int = 1,
       double_counts_power: bool = True, splash_frac: float = 0.5,
       school_defs: Optional[Dict[str, dict]] = None,
       anti: Optional[Sequence[Tuple[str, str]]] = V3_ANTI,
       conflict: Optional[Sequence[Tuple[str, str]]] = V3_CONFLICT,
       deck_counts: Optional[Dict[str, int]] = None,
       flats: Optional[Dict[str, int]] = None,
       characters: Optional[Sequence] = None,
       use_characters: bool = False) -> RuleSet:
    defs = school_defs if school_defs is not None else V3_SCHOOL_DEFS
    schools = build_schools(defs, flats)
    syms = {k: ORIGINAL_SYMBOLS[k] for k in SYMBOLS_V3}
    counts = deck_counts or deck_weighted(SYMBOLS_V3, schools,
                                          base=deck_base, nonreq=deck_nonreq,
                                          glue_extra=deck_glue)
    name = (f"v3(h={hand_limit},d={draw},hp={base_hp},R{rounds_limit},"
            f"deck={sum(counts.values())},afp={anti_flat_penalty}){tag}")
    return RuleSet(
        name=name, symbols=syms, schools=schools,
        deck=DeckSpec(explicit=counts),
        anti=tuple(anti), anti_mult=0.5, anti_stacking="mult",
        anti_flat_penalty=anti_flat_penalty, conflict=tuple(conflict),
        hand_limit=hand_limit, start_hand=start_hand, draw_per_turn=draw,
        base_hp=base_hp, load_penalty=(0,), max_cast_per_turn=1,
        power_mode="extras", extra_power_cap=extra_power_cap,
        double_counts_power=double_counts_power, splash_frac=splash_frac,
        end_mode=end_mode,
        rounds_limit=999 if end_mode == "last_standing" else rounds_limit,
        ko_reset=ko_reset, score_per_ko=score_per_ko,
        score_per_damage=score_per_damage,
        score_no_ko_bonus=score_no_ko_bonus,
        characters=characters if characters is not None else ORIGINAL_CHARACTERS,
        use_characters=use_characters,
    )


# v4：定标后的固定加伤（由 R8 扫参得出，九派使用率最均衡的一组）
V4_FLATS: Dict[str, int] = {
    "flame": 1, "freeze": 1, "env": 2, "matter": 1, "amp": 1,
    "destroy": 2, "heal": 2, "space": 1, "abstract": 1,
}


def v4(**kw) -> RuleSet:
    """进阶模式最终版（6 人）。"""
    kw.setdefault("flats", V4_FLATS)
    kw.setdefault("base_hp", 22)
    kw.setdefault("rounds_limit", 12)
    kw.setdefault("hand_limit", 10)
    kw.setdefault("draw", 4)
    kw.setdefault("use_characters", True)
    kw.setdefault("score_per_ko", 10)
    from .model import V4_CHARACTERS
    kw.setdefault("characters", V4_CHARACTERS)
    return v3(**kw)


# --------------------------------------------------------------------------
# 简易模式（3 人）：12 种象征 / 5 个流派 / 零相性不合 / 零冲突
#   —— 保留"颜色象征 + 转化（万能）+ 几个一看就懂的效果象征"，
#      方程式一律"颜色 + 1 个概念"，玩家 5 分钟能背完。
# --------------------------------------------------------------------------
SIMPLE_SYMBOLS: Tuple[str, ...] = (
    "red", "blue", "green", "white", "black",
    "transmute", "path", "impact", "purify", "vessel", "weight", "erode",
)

SIMPLE_SCHOOL_DEFS: Dict[str, dict] = {
    "flame": dict(cn="火焰魔法",
                  pool=("red", "impact", "purify", "transmute", "path"),
                  req=("red", "impact"), flat=2, mode="damage",
                  note="溅射：目标的左右相邻玩家各受一半伤害"),
    "freeze": dict(cn="冻结魔法",
                   pool=("blue", "weight", "purify", "transmute", "path"),
                   req=("blue", "weight"), flat=2, mode="damage",
                   note="重量：目标下回合造成的伤害减半"),
    "env": dict(cn="环境魔法",
                pool=("green", "path", "erode", "weight", "transmute"),
                req=("green", "path"), flat=2, mode="damage",
                note="侵蚀：目标持续掉血"),
    "heal": dict(cn="治愈魔法",
                 pool=("white", "vessel", "purify", "transmute", "path"),
                 req=("white", "vessel"), flat=2, mode="heal",
                 note="对自己 = 回复等值生命；对他人 = 造成伤害"),
    "destroy": dict(cn="破坏魔法",
                    pool=("black", "purify", "impact", "transmute", "path"),
                    req=("black", "purify"), flat=2, mode="damage",
                    note="纯化：目标立刻弃 1 张手牌"),
}

SIMPLE_DECK: Dict[str, int] = {k: 4 for k in SIMPLE_SYMBOLS}
SIMPLE_DECK["transmute"] = 6     # 万能象征要常见，构筑才顺
SIMPLE_DECK["impact"] = 5


def v_simple(base_hp: int = 20, rounds_limit: int = 12, hand_limit: int = 10,
             draw: int = 4, start_hand: int = 5, ko_reset: bool = True,
             score_per_ko: int = 10, tag: str = "",
             splash_flat: Optional[int] = 1,
             characters: Optional[Sequence] = None,
             use_characters: bool = False) -> RuleSet:
    """简易模式（3 人）。无相性不合、无冲突，五个流派，一套牌 50 张。
    溅射改为固定 1 点：3 人局里 50% 溅射会同时打到两名对手，等于白送 100% 伤害。"""
    schools = build_schools(SIMPLE_SCHOOL_DEFS, None)
    return RuleSet(
        name=f"简易3人(hp={base_hp},R{rounds_limit},h={hand_limit},d={draw}){tag}",
        symbols={k: ORIGINAL_SYMBOLS[k] for k in SIMPLE_SYMBOLS},
        schools=schools, deck=DeckSpec(explicit=dict(SIMPLE_DECK)),
        anti=(), anti_mult=0.5, anti_stacking="mult",
        anti_flat_penalty=0, conflict=(),
        hand_limit=hand_limit, start_hand=start_hand, draw_per_turn=draw,
        base_hp=base_hp, load_penalty=(0,), max_cast_per_turn=1,
        power_mode="extras", extra_power_cap=3,
        double_counts_power=False, splash_frac=0.5, splash_flat=splash_flat,
        end_mode="fixed_rounds", rounds_limit=rounds_limit,
        ko_reset=ko_reset, score_per_ko=score_per_ko, score_per_damage=1,
        score_no_ko_bonus=5,
        characters=characters if characters is not None else ORIGINAL_CHARACTERS,
        use_characters=use_characters,
    )


def build_schools(defs: Dict[str, dict],
                  flat_override: Optional[Dict[str, int]] = None,
                  pool_override: Optional[Dict[str, Sequence[str]]] = None,
                  req_override: Optional[Dict[str, Sequence[str]]] = None) -> Dict[str, School]:
    out: Dict[str, School] = {}
    for key, d in defs.items():
        flat = d.get("flat", 0)
        if flat_override and key in flat_override:
            flat = flat_override[key]
        pool = tuple(pool_override[key]) if pool_override and key in pool_override \
            else tuple(d["pool"])
        req = tuple(req_override[key]) if req_override and key in req_override \
            else tuple(d.get("req", ()))
        out[key] = School(
            key, d["cn"], pool, req,
            tuple(tuple(g) for g in d.get("req_any", ())),
            flat, d.get("scope", "single"), d.get("mode", "damage"),
            d.get("note", ""),
        )
    return out


def v1(hand_limit: int = 10, start_hand: int = 5, draw: int = 4,
       power_mode: str = "extras", anti_mult: float = 0.5,
       include_color_anti: bool = False, flats: Optional[Dict[str, int]] = None,
       extra_power_cap: Optional[int] = None, double_count_power: bool = True,
       base_hp: int = 12, anti_flat_penalty: int = 0,
       anti: Optional[Sequence[Tuple[str, str]]] = None,
       end_mode: str = "last_standing", rounds_limit: int = 8,
       ko_reset: bool = False, score_per_ko: int = 3, score_per_damage: int = 1,
       schools: Optional[Dict[str, School]] = None,
       symbol_subset: Optional[Sequence[str]] = None,
       deck: Optional[DeckSpec] = None,
       tag: str = "") -> RuleSet:
    flat_override = flats or {"flame": 2, "freeze": 1, "env": 1, "matter": 1,
                              "amp": 1, "destroy": 2, "heal": 1, "space": 1, "abstract": 1}
    anti_set = tuple(anti) if anti is not None else \
        (ORIGINAL_ANTI if include_color_anti else NON_COLOR_ANTI)
    syms = ORIGINAL_SYMBOLS if symbol_subset is None else \
        {k: ORIGINAL_SYMBOLS[k] for k in symbol_subset}
    rl = 999 if end_mode == "last_standing" else rounds_limit
    name = (f"v1(h={hand_limit},d={draw},hp={base_hp},pow={power_mode},"
            f"cap={extra_power_cap},afp={anti_flat_penalty},end={end_mode}"
            f"{'R' + str(rounds_limit) if end_mode != 'last_standing' else ''}"
            f"{',reset' if ko_reset else ''}){tag}")
    return RuleSet(
        name=name,
        symbols=syms,
        schools=schools if schools is not None else build_schools(V1_SCHOOL_DEFS, flat_override),
        deck=deck if deck is not None else DeckSpec(
            basic=4, special=3, strong=1, strong_extra=("lightspeed", "fixedpt")),
        anti=anti_set, anti_mult=anti_mult, anti_stacking="mult",
        anti_flat_penalty=anti_flat_penalty,
        conflict=ORIGINAL_CONFLICT,
        hand_limit=hand_limit, start_hand=start_hand, draw_per_turn=draw,
        base_hp=base_hp,
        load_penalty=(0,), max_cast_per_turn=1,
        power_mode=power_mode, extra_power_cap=extra_power_cap,
        double_counts_power=double_count_power,
        end_mode=end_mode, rounds_limit=rl, ko_reset=ko_reset,
        score_per_ko=score_per_ko, score_per_damage=score_per_damage,
        characters=ORIGINAL_CHARACTERS, use_characters=False,
    )
