"""把两个交付模式的关键数据打印出来，用于撰写 game.md。"""
from __future__ import annotations

from collections import defaultdict

from sim.model import ORIGINAL_SYMBOLS
from sim.presets import v4, v_simple


def dump(rs, title):
    print("=" * 70)
    print(title, "|", rs.name)
    print("=" * 70)
    c = rs.card_counts()
    print(f"牌堆 {sum(c.values())} 张，象征 {len(rs.symbols)} 种")
    print("--- 象征表 ---")
    for k, v in c.items():
        s = rs.symbols[k]
        used_in = [sc.cn for sc in rs.schools.values() if k in sc.pool]
        req_in = [sc.cn for sc in rs.schools.values()
                  if k in sc.req or any(k in g for g in sc.req_any)]
        eff = ",".join(e["op"] for e in s.effects) or "-"
        print(f"  {s.cn:<4} x{v} 单位{s.units} 万能{'Y' if s.wildcard else 'N'} "
              f"效果={eff:<22} 必要[{','.join(req_in)}] 池[{','.join(used_in)}]")
    print("--- 流派表 ---")
    for k, sc in rs.schools.items():
        pool = "".join(rs.symbols[x].cn for x in sc.pool)
        req = "+".join(rs.symbols[x].cn for x in sc.req)
        if sc.req_any:
            req += "".join("+(" + "|".join(rs.symbols[y].cn for y in g) + ")" for g in sc.req_any)
        print(f"  {sc.cn:<6} 必要={req:<12} 池={pool:<14} 固定{sub.flat} 模式{sub.mode}")
    print(f"相性不合 {rs.anti}  每对 -{rs.anti_flat_penalty}")
    print(f"冲突 {rs.conflict}")
    print(f"血量 {rs.base_hp}  轮数 {rs.rounds_limit}  起始手牌 {rs.start_hand}  "
          f"手牌上限 {rs.hand_limit}  每回合抽 {rs.draw_per_turn}")
    print(f"每回合施法上限 {rs.max_cast_per_turn}  强度公式 {rs.power_mode}  额外牌上限 {rs.extra_power_cap}")
    print(f"计分 伤害x{rs.score_per_damage} 击破x{rs.score_per_ko} 未被击破+{rs.score_no_ko_bonus}")
    print(f"角色 {[c.cn + '(' + str(c.hp) + ')' for c in (rs.characters or [])] if rs.use_characters else '不使用'}")
    print()


class sub:
    flat = 0
    mode = ""


for name, fn, title in (("简易模式", v_simple, "简易模式 / 3 人"),
                        ("进阶模式", v4, "进阶模式 / 6 人")):
    rs = fn()
    print("=" * 70)
    print(title, "|", rs.name)
    print("=" * 70)
    c = rs.card_counts()
    print(f"牌堆 {sum(c.values())} 张，象征 {len(rs.symbols)} 种")
    print("--- 象征表 ---")
    for k, v in c.items():
        s = rs.symbols[k]
        used_in = [sc.cn for sc in rs.schools.values() if k in sc.pool]
        req_in = [sc.cn for sc in rs.schools.values()
                  if k in sc.req or any(k in g for g in sc.req_any)]
        eff = ",".join(e["op"] for e in s.effects) or "-"
        print(f"  {s.cn:<4} x{v} 单位{s.units} 万能{'Y' if s.wildcard else 'N'} "
              f"效果={eff:<22} 必要[{','.join(req_in)}] 池[{','.join(used_in)}]")
    print("--- 流派表 ---")
    for k, sc in rs.schools.items():
        pool = "".join(rs.symbols[x].cn for x in sc.pool)
        req = "+".join(rs.symbols[x].cn for x in sc.req)
        if sc.req_any:
            req += "".join("+(" + "|".join(rs.symbols[y].cn for y in g) + ")" for g in sc.req_any)
        print(f"  {sc.cn:<6} 必要={req:<12} 池={pool:<14} 固定{sc.flat} 模式{sc.mode}")
    print(f"相性不合 {rs.anti}  每对 -{rs.anti_flat_penalty}")
    print(f"冲突 {rs.conflict}")
    print(f"血量 {rs.base_hp}  轮数 {rs.rounds_limit}  起始手牌 {rs.start_hand}  "
          f"手牌上限 {rs.hand_limit}  每回合抽 {rs.draw_per_turn}")
    print(f"每回合施法上限 {rs.max_cast_per_turn}  强度公式 {rs.power_mode}  额外牌上限 {rs.extra_power_cap}")
    print(f"计分 伤害x{rs.score_per_damage} 击破x{rs.score_per_ko} 未被击破+{rs.score_no_ko_bonus}")
    if rs.use_characters:
        for ch in rs.characters:
            print(f"  角色 {ch.cn} HP{ch.hp} 被动[{ch.passive}] {ch.passive_text} | {ch.ultimate_text}")
    print()
