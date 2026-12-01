"""
《象征魔术师》数据模型。

本文件只放"数据"与"规则集的静态描述"，不含游戏推进逻辑（见 engine.py）。
所有规则数值都通过 RuleSet 参数化，便于做 A/B 对照测试。
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Dict, List, Optional, Sequence, Tuple


# --------------------------------------------------------------------------
# 1. 象征定义
# --------------------------------------------------------------------------
# 每个象征 = 一张牌的"符号名"。属性：
#   cn       : 中文显示名
#   units    : 打出时提供的象征单位数（原版"转化/混沌"相当于两张象征牌）
#   wildcard : 能否顶替方程式中的必要象征
#   effects  : 结算时施加的效果原语列表（由 engine 解释）
#   tags     : 供简化/分类使用的标签

@dataclass(frozen=True)
class Symbol:
    key: str
    cn: str
    units: int = 1
    wildcard: bool = False
    effects: Tuple[Dict[str, Any], ...] = ()
    tags: Tuple[str, ...] = ()


def _s(key, cn, units=1, wildcard=False, effects=(), tags=()):
    return Symbol(key, cn, units, wildcard, tuple(effects), tuple(tags))


# ---- 原版 30 种象征 -------------------------------------------------------
ORIGINAL_SYMBOLS: Dict[str, Symbol] = {
    # 颜色象征：原版无特殊功能
    "red":    _s("red", "红色", tags=("color",)),
    "blue":   _s("blue", "蓝色", tags=("color",)),
    "green":  _s("green", "绿色", tags=("color",)),
    "white":  _s("white", "白色", tags=("color",)),
    "black":  _s("black", "黑色", tags=("color",)),

    "clear":  _s("clear", "透明", effects=({"op": "reveal", "turns": 1},),
                 tags=("soft", "info")),
    "impact": _s("impact", "冲击", effects=({"op": "splash", "frac": 0.5},),
                 tags=("soft", "damage")),
    "transmute": _s("transmute", "转化", units=2, wildcard=True, tags=("core",)),
    "oscillate": _s("oscillate", "震荡", effects=({"op": "no_magic", "turns": 1},),
                    tags=("soft", "control")),
    "chaos":  _s("chaos", "混沌", units=2, wildcard=True,
                 effects=({"op": "no_draw", "n": 1, "turns": 1},), tags=("core",)),
    "purify": _s("purify", "纯化", effects=({"op": "discard_random", "n": 1},),
                 tags=("soft", "disrupt")),
    "fixedpt": _s("fixedpt", "不动点", effects=({"op": "forced_pass", "turns": 1},),
                  tags=("soft", "control")),
    "lightspeed": _s("lightspeed", "光速",
                     effects=({"op": "self_draw", "n": 2}, {"op": "extra_cast"},),
                     tags=("strong", "tempo")),
    "weave":  _s("weave", "编织", effects=({"op": "steal", "n": 1},),
                 tags=("soft", "economy")),
    "star":   _s("star", "摘星", effects=({"op": "self_draw", "n": 4},),
                 tags=("strong", "economy")),
    "micro":  _s("micro", "微观", effects=({"op": "fetch_discard", "n": 1},),
                 tags=("soft", "economy")),
    "macro":  _s("macro", "宏观", effects=({"op": "all_discard", "n": 1},),
                 tags=("soft", "disrupt")),
    "path":   _s("path", "路径", tags=("core",)),
    "vessel": _s("vessel", "容器",
                 effects=({"op": "capacity", "self": 1, "target": -1, "turns": 3},),
                 tags=("soft", "economy")),
    "weight": _s("weight", "重量", effects=({"op": "weight"},),
                 tags=("soft", "damage")),
    "bind":   _s("bind", "束缚", effects=({"op": "bind"},),
                 tags=("soft", "damage")),
    "language": _s("language", "语言", effects=({"op": "redirect"},),
                   tags=("strong", "control")),
    "oppose": _s("oppose", "对立", effects=({"op": "opposition"},),
                 tags=("soft", "damage")),
    "erode":  _s("erode", "侵蚀", effects=({"op": "erosion", "frac": 0.25},),
                 tags=("soft", "damage")),
    "void":   _s("void", "虚无",
                 effects=({"op": "discard_random", "n": 2},
                          {"op": "no_draw", "n": 99, "turns": 1},),
                 tags=("strong", "disrupt")),
    "observe": _s("observe", "观测", effects=({"op": "reveal", "turns": 1},),
                  tags=("strong", "info")),
    "time":   _s("time", "时间", effects=({"op": "reshuffle"},),
                 tags=("strong", "economy")),
    "symbol": _s("symbol", "符号", effects=({"op": "copy"},),
                 tags=("strong", "tempo")),
    "singularity": _s("singularity", "奇点", effects=({"op": "multiply", "f": 1.3},),
                      tags=("strong", "damage")),
    "unreal": _s("unreal", "非现实", tags=("strong", "blank")),
}

# 供"简易模式"使用的精简象征集（R2 之后启用，见 presets.py）
BASIC_SYMBOLS: Dict[str, Symbol] = {
    "red":    _s("red", "红色", tags=("color",)),
    "blue":   _s("blue", "蓝色", tags=("color",)),
    "green":  _s("green", "绿色", tags=("color",)),
    "white":  _s("white", "白色", tags=("color",)),
    "black":  _s("black", "黑色", tags=("color",)),
    "transmute": _s("transmute", "转化", units=2, wildcard=True, tags=("core",)),
    "path":   _s("path", "路径", tags=("core",)),
    "impact": _s("impact", "冲击", effects=({"op": "splash", "frac": 0.5},),
                 tags=("soft", "damage")),
    "purify": _s("purify", "纯化", effects=({"op": "discard_random", "n": 1},),
                 tags=("soft", "disrupt")),
    "vessel": _s("vessel", "容器",
                 effects=({"op": "capacity", "self": 1, "target": -1, "turns": 3},),
                 tags=("soft", "economy")),
    "oscillate": _s("oscillate", "震荡", effects=({"op": "no_magic", "turns": 1},),
                    tags=("soft", "control")),
    "observe": _s("observe", "观测", effects=({"op": "reveal", "turns": 1},),
                  tags=("soft", "info")),
}


# --------------------------------------------------------------------------
# 2. 魔法大类（方程式）
# --------------------------------------------------------------------------
@dataclass(frozen=True)
class School:
    key: str
    cn: str
    # 可用象征全集（打出的牌必须全部落在其中）
    pool: Tuple[str, ...]
    # 必要象征（必须全部满足）
    req: Tuple[str, ...] = ()
    # "或"型必要象征：每个子列表至少满足 1 个
    req_any: Tuple[Tuple[str, ...], ...] = ()
    # 固定加伤
    flat: int = 0
    # 目标模式：single / global
    scope: str = "single"
    # 结算模式标记，engine 据此处理特殊结算
    mode: str = "damage"   # damage/heal/buff/matter/space/abstract/environment
    note: str = ""

    @property
    def all_req_alternatives(self) -> List[Tuple[str, ...]]:
        return [tuple(self.req)] + [tuple(g) for g in self.req_any] if self.req else \
               [tuple(g) for g in self.req_any]


ORIGINAL_SCHOOLS: Dict[str, School] = {
    "flame": School(
        "flame", "火焰魔法",
        pool=("red", "transmute", "chaos", "impact", "micro", "purify"),
        req=("red", "transmute", "chaos"),
        flat=2, scope="single", mode="damage",
        note="基础伤害+2，对单人使用",
    ),
    "freeze": School(
        "freeze", "冻结魔法",
        pool=("blue", "transmute", "fixedpt", "micro", "time", "purify", "clear"),
        req=("blue", "transmute", "fixedpt"),
        flat=1, scope="single", mode="damage",
        note="基础伤害+1，对单人使用",
    ),
    "env": School(
        "env", "环境魔法",
        pool=("green", "macro", "path", "oscillate", "transmute", "weight", "erode"),
        req=("green", "macro", "path"),
        flat=1, scope="single", mode="environment",
        note="全场基础伤害+1持续1回合，对单人使用；必要条件含震荡/路径相性不合",
    ),
    "matter": School(
        "matter", "物质魔法",
        pool=("micro", "macro", "path", "vessel", "bind", "transmute", "weight"),
        req=("path", "vessel", "bind"), req_any=(("micro", "macro"),),
        flat=0, scope="single", mode="matter",
        note="微观:攻击方额外抽1张;宏观:全场额外抽1张",
    ),
    "amp": School(
        "amp", "增幅魔法",
        pool=("transmute", "path", "weave", "purify", "vessel", "observe", "symbol"),
        req=("transmute", "path", "weave", "purify"),
        flat=0, scope="single", mode="buff",
        note="自己:2回合内基础伤害+=伤害/2,2回合后永久+1;他人:对其伤害基础+2持续2回合",
    ),
    "destroy": School(
        "destroy", "破坏魔法",
        pool=("black", "chaos", "path", "oppose", "impact", "transmute",
              "void", "erode", "macro"),
        req=("black", "chaos", "path", "oppose"),
        flat=3, scope="single", mode="damage",
        note="基础伤害+3，对单人使用（内部无相性不合）",
    ),
    "heal": School(
        "heal", "治愈魔法",
        pool=("white", "clear", "purify", "micro", "vessel", "transmute", "path", "weave"),
        req=("purify", "micro", "vessel"), req_any=(("white", "clear"),),
        flat=0, scope="single", mode="heal",
        note="白色:回复等值攻击力;透明:基础伤害+2(自用再+2)",
    ),
    "space": School(
        "space", "空间魔法",
        pool=("path", "vessel", "bind", "weight", "star", "lightspeed",
              "fixedpt", "void", "singularity", "unreal"),
        req=("path", "vessel", "bind", "weight"),
        flat=0, scope="single", mode="space",
        note="逆转行动顺序",
    ),
    "abstract": School(
        "abstract", "抽象魔法",
        pool=("chaos", "unreal", "singularity", "time", "symbol", "observe",
              "language", "lightspeed", "fixedpt", "erode"),
        req=("chaos", "unreal", "singularity"),
        flat=0, scope="global", mode="abstract",
        note="所有玩家共享效果与伤害，攻击方受伤-25%",
    ),
}


# --------------------------------------------------------------------------
# 3. 相性不合 / 冲突
# --------------------------------------------------------------------------
# 原版：除白色/黑色以外的全部颜色组合 = 相性不合（-75%，可叠加）
_COLORS = ("red", "blue", "green", "white", "black")
_COLOR_PAIRS = tuple(
    (a, b) for i, a in enumerate(_COLORS) for b in _COLORS[i + 1:] if {a, b} != {"white", "black"}
)

ORIGINAL_ANTI: Tuple[Tuple[str, str], ...] = _COLOR_PAIRS + (
    ("impact", "observe"),
    ("impact", "vessel"),
    ("chaos", "purify"),
    ("oscillate", "path"),
    ("weave", "void"),
    ("star", "weight"),
    ("erode", "purify"),
    ("observe", "unreal"),
    ("time", "fixedpt"),
    ("symbol", "chaos"),
    ("language", "oppose"),
)

ORIGINAL_CONFLICT: Tuple[Tuple[str, str], ...] = (
    ("white", "black"),
    ("micro", "macro"),
    ("lightspeed", "fixedpt"),
    ("void", "singularity"),
)


# --------------------------------------------------------------------------
# 4. 角色
# --------------------------------------------------------------------------
@dataclass(frozen=True)
class Character:
    key: str
    cn: str
    hp: int
    passive: str          # 被动标签，engine 解释
    passive_text: str
    ultimate: str         # 限定技标签
    ultimate_text: str
    params: Dict[str, Any] = field(default_factory=dict)


ORIGINAL_CHARACTERS: Tuple[Character, ...] = (
    Character("builder", "构筑大师", 14, "need_minus1", "每回合第一次构筑魔法时必要象征数-1",
              "recycle_half", "成功构筑后无视负荷回收一半象征牌"),
    Character("collector", "收藏家", 13, "peek_on_damage", "造成伤害时观看对方1张手牌,可选择加入手牌",
              "strip", "指定一名玩家,其下次构筑不能使用你指定类型的象征"),
    Character("chaoshand", "混沌之手", 15, "chaos_bonus_draw", "因混沌让对方少摸牌时,自身额外抽1张",
              "no_req", "本回合所有玩家构筑指定大类无需必要象征"),
    Character("pathweaver", "路径编织者", 14, "path_as_weave_vessel", "路径象征可当作编织或容器打出",
              "fold_fold", "反转行动顺序,直到下回合所有玩家对你伤害-2"),
    Character("rock", "磐", 12, "immune_first_debuff", "每回合免疫第一次对手象征带来的负面状态",
              "half_damage", "直到下回合受伤减半,束缚无效"),
    Character("healer", "大治愈师桃骨", 13, "heal_plus2", "治愈魔法伤害+2;以自己为目标时可弃1张移除侵蚀",
              "group_heal", "回复全场2点,自己额外+2"),
    Character("observer", "观察态卡玛尔", 15, "start_observe", "开局额外获1张观测牌,可观看一名玩家手牌",
              "scry5", "抽牌阶段改为看牌堆顶5张任意排序后正常抽2张"),
    Character("singular", "奇点的理解者", 11, "anti_synergy_bonus", "因相性不合-75%时,基础强度+2",
              "free_rebuild", "从弃牌堆取回奇点/非现实,无视负荷与相性不合构筑一个魔法"),
)

# 重做后的角色：1 个被动 + 共通的「必杀」（一局一次，本次魔法强度 ×2）。
# 共通必杀意味着角色之间只有被动差异，平衡只需盯住被动，不再有"一发定胜负"的限定技。
ULTIMATE_TEXT = "必杀（一局一次）：本回合你施法时，魔法强度 ×2"
ULTIMATE_TAG = "double_power"

V4_CHARACTERS: Tuple[Character, ...] = (
    Character("pyromancer", "烈焰使", 24, "splash_bonus",
              "燎原：你的【冲击】溅射伤害 +2",
              ULTIMATE_TAG, ULTIMATE_TEXT, {"splash": 2}),
    Character("rock", "磐", 23, "taken_minus1",
              "止水：你受到的每份伤害 -1（最低 1 点）",
              ULTIMATE_TAG, ULTIMATE_TEXT),
    Character("quill", "速写者", 23, "draw_if_pass",
              "快笔：你的回合若没有施法，回合结束时抽 2 张牌",
              ULTIMATE_TAG, ULTIMATE_TEXT, {"draw": 2}),
    Character("amplifier", "增幅师", 20, "dmg_plus1",
              "共鸣：你每次施法造成的伤害 +1",
              ULTIMATE_TAG, ULTIMATE_TEXT),
    Character("healer", "大治愈师", 23, "regen",
              "圣光：你的回合开始时，若生命值不满，回复 3 点生命",
              ULTIMATE_TAG, ULTIMATE_TEXT, {"regen": 3}),
    Character("recycler", "回收者", 19, "recycle_on_cast",
              "循环：你每次施法后，从弃牌堆随机取回 1 张牌加入手牌",
              ULTIMATE_TAG, ULTIMATE_TEXT),
)


# --------------------------------------------------------------------------
# 5. 牌堆配置
# --------------------------------------------------------------------------
@dataclass(frozen=True)
class DeckSpec:
    """牌堆配置。explicit 给定时直接使用其"象征 -> 份数"表。"""
    basic: int = 4
    special: int = 3
    strong: int = 1
    strong_extra: Tuple[str, ...] = ("lightspeed", "fixedpt")  # 额外 +1 份的强力牌
    explicit: Optional[Dict[str, int]] = None

    def counts(self, symbols: Dict[str, Symbol]) -> Dict[str, int]:
        """按原版分档规则给出每种象征的份数。未分档的象征按 special 处理。"""
        if self.explicit is not None:
            return {k: v for k, v in self.explicit.items() if k in symbols and v > 0}
        basic = {"red", "blue", "green", "white", "black", "chaos", "transmute", "path"}
        special = {"micro", "macro", "purify", "vessel", "bind", "weave",
                   "weight", "oppose", "erode"}
        out: Dict[str, int] = {}
        for k in symbols:
            if k in basic:
                out[k] = self.basic
            elif k in special:
                out[k] = self.special
            else:
                out[k] = self.strong + (1 if k in self.strong_extra else 0)
        return out


# --------------------------------------------------------------------------
# 6. 规则集
# --------------------------------------------------------------------------
@dataclass
class RuleSet:
    """一整套可调规则。所有实验都通过生成新的 RuleSet 来做对照。"""
    name: str
    symbols: Dict[str, Symbol]
    schools: Dict[str, School]
    deck: DeckSpec = field(default_factory=DeckSpec)

    # 相性/冲突
    anti: Tuple[Tuple[str, str], ...] = ()
    anti_mult: float = 0.25          # 每命中一对相性不合的乘数（原版 -75%）
    anti_stacking: str = "mult"      # mult | add
    anti_flat_penalty: int = 0       # >0 时改用"每对固定扣 N 点强度"（把相性不合变成可算的取舍）
    anti_cap: float = 0.0            # 伤害下限
    conflict: Tuple[Tuple[str, str], ...] = ()

    # 手牌 / 抽牌
    hand_limit: int = 8
    start_hand: int = 4
    draw_per_turn: int = 4
    base_hp: int = 12                # 不使用角色卡时的血量

    # 魔力负荷：第 n 个魔法的强度惩罚（列表索引 = 第 n+1 次）
    load_penalty: Tuple[int, ...] = (0, 2, 4, 8, 16)
    max_cast_per_turn: int = 99

    # 必要象征数上限（None = 不限制）；用于"简化方程式"
    max_req: Optional[int] = None

    # 是否允许 转化/混沌 的双计数
    double_counts_power: bool = True

    # 伤害/强度
    min_power: int = 0
    splash_frac: float = 0.5          # 【冲击】溅射比例
    splash_flat: Optional[int] = None  # 若设定，则溅射固定为这个数值（简易模式用）
    units_only_matched: bool = True   # 打出的牌必须全部在方程式池内
    # 强度公式：
    #   "cards"  = 固定加伤 + 所有打出牌的象征单位数（原版：必要象征也计强度）
    #   "extras" = 固定加伤 + 额外匹配象征单位数（必要象征只是门槛，不计强度）
    power_mode: str = "cards"
    extra_power_cap: Optional[int] = None   # 额外匹配象征对强度的贡献上限

    # 自伤 / 全局
    abstract_self_reduction: float = 0.25

    # 胜率与结束
    turn_limit: int = 400
    # 结束方式：
    #   "last_standing" = 只剩一人存活即结束（原版）
    #   "fixed_rounds"  = 固定 R 轮后结算（轮数确定，人人行动次数相同，消除座位偏差）
    end_mode: str = "last_standing"
    rounds_limit: int = 8
    # HP 归零后是否"重构"（回满血继续），配合 fixed_rounds 使用可避免有人提前坐牢
    ko_reset: bool = False
    rotate_start: bool = True        # 每轮轮换起始玩家（抵消"每轮最后行动"的固有优势）
    score_per_ko: int = 3
    score_per_damage: int = 1
    score_no_ko_bonus: int = 0   # 整局未被击破的额外奖励（让治愈/防御类流派有得分价值）
    score_survive: int = 3
    score_kill: int = 1

    # 角色
    characters: Optional[Tuple[Character, ...]] = None
    use_characters: bool = True

    # 探针：把在原版中"纯信息类"的效果标记为无机制效果（用于统计死重）
    info_effects_are_dead: bool = True

    def card_counts(self) -> Dict[str, int]:
        return self.deck.counts(self.symbols)

    def deck_size(self) -> int:
        return sum(self.card_counts().values())
