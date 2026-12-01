"""核心规则单元测试：确认 game.md 里写的公式与引擎行为一致。

跑法：python test_rules.py
"""
from __future__ import annotations

import sys

from sim.engine import Game, Play
from sim.presets import v4, v_simple

failed = 0


def check(cond, msg):
    global failed
    print(("  OK   " if cond else "  FAIL ") + msg)
    if not cond:
        failed += 1


def new_game(rules, n, hand=None, idx=0):
    g = Game(rules, n, seed=1, ai=None)
    if hand is not None:
        g.players[idx].hand = list(hand)
    return g


# ==========================================================================
print("== 简易模式（3 人）==")
rs = v_simple()
check(sum(rs.card_counts().values()) == 51, "牌堆 51 张")
check(len(rs.symbols) == 12, "象征 12 种")
check(len(rs.schools) == 5, "流派 5 个")
check(not rs.anti and not rs.conflict, "无相性不合、无冲突")
check(rs.hand_limit == 10 and rs.draw_per_turn == 4 and rs.start_hand == 5,
      "手牌上限 10 / 每回合抽 4 / 起始 5")
check(rs.rounds_limit == 12 and rs.ko_reset, "固定 12 轮 + 击破后重构")
check(all(len(s.pool) == 5 for s in rs.schools.values()), "五派池子都是 5 张")
check(all((len(s.req) + len(s.req_any)) == 2 for s in rs.schools.values()),
      "五派必要象征都是 2 个")

g = new_game(rs, 3, ["red", "impact", "purify", "transmute", "path"])
flame = rs.schools["flame"]
# 强度公式：固定加伤 + 额外匹配牌数（必要牌不计强度）
check(g.power_of(g.players[0], flame, ["red", "impact"], [])[0] == 2,
      "最少投入（红+冲击）= 强度 2")
check(g.power_of(g.players[0], flame, ["red", "impact"], ["purify"])[0] == 3,
      "多打 1 张额外牌 = 强度 3")
check(g.power_of(g.players[0], flame, ["red", "impact"], ["purify", "path"])[0] == 4,
      "多打 2 张额外牌 = 强度 4")
check(g.power_of(g.players[0], flame, ["impact", "transmute"], [])[0] == 2,
      "【转化】顶替【红色】：仍然只是强度 2（万能不提供额外强度）")
# 额外牌上限
many = ["purify", "path", "transmute", "red"]
check(g.power_of(g.players[0], flame, ["red", "impact"], many)[0] == 2 + 3,
      "简易模式额外匹配牌最多计 3 张")
check(g.enumerate_plays(g.players[0]), "手牌能枚举出可构筑魔法")

# 治愈：对自己 = 回复，对他人 = 伤害
g4 = new_game(rs, 3, ["white", "vessel"])
g4.players[0].hp = 10
g4.apply_play(g4.players[0], Play("heal", ("white", "vessel"), 2, "single", "heal"),
              g4.players[0])
check(g4.players[0].hp == 13, f"治愈对自己 10 -> {g4.players[0].hp}（回复 2+1）")
g5 = new_game(rs, 3, ["white", "vessel"])
g5.apply_play(g5.players[0], Play("heal", ("white", "vessel"), 2, "single", "heal"),
              g5.players[1])
check(g5.players[1].hp == 18, f"治愈对他人 20 -> {g5.players[1].hp}（造成 2 点）")

# 溅射（简易模式固定 1 点）
g7 = new_game(rs, 3, ["red", "impact"])
pl7 = [p for p in g7.enumerate_plays(g7.players[0]) if p.school == "flame"][0]
g7.apply_play(g7.players[0], pl7, g7.players[1])
check(g7.players[1].hp == 18 and g7.players[2].hp == 19,
      f"溅射：目标 -2、左右相邻各 -1（实际 {20 - g7.players[1].hp} / {20 - g7.players[2].hp}）")

# 击破与重构
g6 = new_game(rs, 3)
g6.players[1].hp = 1
g6.deal_damage(g6.players[0], g6.players[1], 5)
check(g6.players[1].alive and g6.players[1].hp == 20, "被击破后回满血继续")
check(g6.players[0].ko_dealt == 1 and g6.players[1].ko_taken == 1, "击破计数正确")
sc = g6.result()["scores"]
check(sc[0] == 5 + 10 + 5,
      f"击破方 = 5 点伤害 + 10 击破 + 5 未被击破 = 20（实际 {sc[0]}）")
check(sc[1] == 0, f"被击破方失去 5 分存活奖励（实际 {sc[1]}）")


# ==========================================================================
print("== 进阶模式（6 人）==")
rs2 = v4()
check(sum(rs2.card_counts().values()) == 87, "牌堆 87 张")
check(len(rs2.symbols) == 24, "象征 24 种")
check(len(rs2.schools) == 9, "流派 9 个")
check(all(len(s.pool) == 6 for s in rs2.schools.values()), "九派池子都是 6 张")
check(rs2.use_characters and len(rs2.characters) == 6, "启用 6 名角色")
check(rs2.anti_flat_penalty == 2 and len(rs2.anti) == 8, "8 条相性不合，每对 -2")
check(len(rs2.conflict) == 3, "3 条冲突")
check(all(any((a in s.pool and b in s.pool) for s in rs2.schools.values())
          for a, b in rs2.anti), "每条相性不合都落在某个流派的池子内（可触发）")

g8 = new_game(rs2, 6, ["black", "oppose", "path", "impact", "erode"])
destroy = rs2.schools["destroy"]
check(g8.power_of(g8.players[0], destroy, ["black", "oppose"], [])[0] == 2,
      "破坏最少投入 = 强度 2")
check(g8.power_of(g8.players[0], destroy, ["black", "oppose"],
                  ["path", "impact", "erode"])[0] == 5,
      "破坏全力（+3 张额外牌）无相性不合时 = 强度 5")

# 相性不合：冲击 x 虚无，一对 -2
p_clean = g8.power_of(g8.players[0], destroy, ["black", "oppose"], ["path", "impact"])[0]
p_anti = g8.power_of(g8.players[0], destroy, ["black", "oppose"], ["path", "impact", "void"])[0]
check(p_clean == 4 and p_anti == 3,
      f"多打【虚无】虽然 +1 张，但触发相性不合 -2，净 -1（{p_clean} -> {p_anti}）")
check(g8.power_of(g8.players[0], destroy, ["black", "oppose"],
                  ["path", "impact", "void"])[1] == 1, "相性不合命中 1 对")

# 冲突：微观 x 宏观 不能共存
g10 = new_game(rs2, 6, ["vessel", "micro", "macro", "path"])
pl10 = [p for p in g10.enumerate_plays(g10.players[0]) if p.school == "matter"]
check(bool(pl10) and all(not ({"micro", "macro"} <= set(p.cards)) for p in pl10),
      "微观 x 宏观 冲突：任何候选中都不会同时出现")

# 抽象魔法：单体伤害 + 目标弃 2 张
g11 = new_game(rs2, 6, ["chaos", "singularity", "transmute"])
g11.players[1].hand = ["red", "blue", "green", "white", "black"]
ab = [p for p in g11.enumerate_plays(g11.players[0]) if p.school == "abstract"][0]
g11.apply_play(g11.players[0], ab, g11.players[1])
check(len(g11.players[1].hand) == 3, f"抽象魔法令目标弃 2 张（剩 {len(g11.players[1].hand)}）")
check(not any(p.mode == "abstract" and p.scope == "global"
              for p in g11.enumerate_plays(g11.players[0])), "抽象魔法已不是全局 AOE")

# 环境魔法：全场伤害 +1 只持续一轮
g12 = new_game(rs2, 6, ["green", "path", "transmute"])
env = [p for p in g12.enumerate_plays(g12.players[0]) if p.school == "env"][0]
g12.apply_play(g12.players[0], env, g12.players[1])
check(g12.turn < g12.env_bonus_until_turn, "环境魔法施放后本回合内 +1 有效")
g12.turn += 6
check(not (g12.turn < g12.env_bonus_until_turn), "环境魔法的 +1 在一轮后失效")

# 空间魔法：可以再构筑一次
g13 = new_game(rs2, 6, ["path", "bind", "weight"])
sp = [p for p in g13.enumerate_plays(g13.players[0]) if p.school == "space"][0]
g13.apply_play(g13.players[0], sp, g13.players[1])
check(g13.extra_cast_available, "空间魔法授予一次额外施法")

# 共通必杀：强度 x2
g14 = new_game(rs2, 6, ["black", "oppose", "path", "impact"])
g14.players[0].ult_available = True
pl14 = [p for p in g14.enumerate_plays(g14.players[0]) if p.school == "destroy"][0]
hp0 = g14.players[1].hp
g14.apply_play(g14.players[0], Play(pl14.school, pl14.cards, pl14.power * 2,
                                    pl14.scope, pl14.mode), g14.players[1])
check(hp0 - g14.players[1].hp == pl14.power * 2,
      f"必杀：强度 {pl14.power} -> 伤害 {hp0 - g14.players[1].hp}")

# 相性不合的候选不再被"牌数"任意裁掉：并列最优的方案应保留多个
g15 = new_game(rs2, 6, ["blue", "fixedpt", "star", "star", "purify"])
cands = [p for p in g15.enumerate_plays(g15.players[0]) if p.school == "freeze"]
check(len(cands) >= 2 and any("star" in p.cards for p in cands),
      "并列最优时保留多个候选（含带【摘星】抽牌的那一个）")

# ==========================================================================
print()
if failed:
    print(f"{failed} 项失败")
    sys.exit(1)
print("全部通过")
