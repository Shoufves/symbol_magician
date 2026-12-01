"""命名配置注册表：实验脚本与探针脚本共用同一批候选规则集。"""
from __future__ import annotations

from typing import Callable, Dict, List, Optional, Tuple

from .model import (ORIGINAL_CHARACTERS, ORIGINAL_CONFLICT, ORIGINAL_SYMBOLS,
                    DeckSpec, RuleSet, School)
from .presets import (COLOR_PAIRS, NON_COLOR_ANTI, V1_SCHOOL_DEFS, v3, v4,
                      v_simple, build_schools, v0_original, v1)

F1 = {k: 1 for k in V1_SCHOOL_DEFS}
F2 = {k: 2 for k in V1_SCHOOL_DEFS}

# 简化版固定加伤表：攻击向高一点，功能向低一点
F_MIX = {"flame": 2, "freeze": 1, "env": 1, "matter": 1,
         "amp": 0, "destroy": 2, "heal": 1, "space": 0, "abstract": 1}


def v2_base(n: int = 3, **kw) -> RuleSet:
    """进阶模式主线候选（R4 之后的定标结果）。"""
    d = dict(flats=F1, hand_limit=10, start_hand=5, draw=4,
             extra_power_cap=5, anti_flat_penalty=2, base_hp=22,
             end_mode="fixed_rounds", rounds_limit=12, ko_reset=True,
             score_per_ko=5)
    d.update(kw)
    return v1(**d)


REGISTRY: Dict[str, Callable[..., RuleSet]] = {
    "v0": lambda **kw: v0_original(**kw),
    "v1": lambda **kw: v1(**kw),
    "v2": lambda **kw: v2_base(**kw),
    "v3": lambda **kw: v3(**kw),
    "v4": lambda **kw: v4(**kw),
    "simple": lambda **kw: v_simple(**kw),
}


def get(name: str, **kw) -> RuleSet:
    return REGISTRY[name](**kw)
