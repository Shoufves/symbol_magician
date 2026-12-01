using System;
using System.Collections.Generic;
using System.Linq;

namespace SymbolMagician;

public static class AiPlayer
{
    public static PlayOption? ChoosePlay(GameEngine engine, PlayerState ai)
    {
        var options = engine.GetPlayOptions(ai, maxPerSchool: 8);
        if (options.Count == 0)
            return null;
        if (ai.NoMagicThisTurn)
            return null;

        // 先看收益，再保留少量手牌与效果价值，避免每个 AI 都只追求同一种高伤害牌。
        return options
            .OrderByDescending(o => o.Power
                + o.Cards.Count(c => c != "red" && c != "blue" && c != "green" && c != "white" && c != "black" && c != "path" && c != "transmute") * .65
                + (o.Mode == "buff" ? 1.2 : 0))
            .ThenByDescending(o => o.Power)
            .First();
    }

    public static PlayerState? ChooseTarget(GameEngine engine, PlayerState ai, PlayOption play,
        PlayerState? extraExclude = null)
    {
        var opponents = engine.Players
            .Where(q => q != ai && q != extraExclude)
            .ToList();
        if (opponents.Count == 0)
            return null;

        if (play.Mode == "heal")
        {
            // 血量偏低时优先自保
            if (ai.Hp <= ai.MaxHp - 4)
                return ai;
            return ChooseOffensiveTarget(engine, ai, opponents, play);
        }
        if (play.Mode == "buff")
        {
            // 前期/优势时增幅自己，劣势时打人
            if (ai.PermFlat == 0 && ai.Hp > ai.MaxHp - 5)
                return ai;
            return ChooseOffensiveTarget(engine, ai, opponents, play);
        }

        // 低血量仍然有补刀价值，但会惩罚近期被集火的角色，并用轮次/座位
        // 做轻微轮换，避免所有 AI 在整局中把同一个人当成固定目标。
        return ChooseOffensiveTarget(engine, ai, opponents, play);
    }

    static PlayerState ChooseOffensiveTarget(GameEngine engine, PlayerState ai, List<PlayerState> opponents, PlayOption play)
    {
        int rotation = Math.Abs(engine.GlobalTurn / Math.Max(1, engine.Players.Count) + ai.Idx) % opponents.Count;
        return opponents
            .OrderByDescending(q =>
                (1.0 - (double)q.Hp / Math.Max(1, q.MaxHp)) * 3.2
                + (q.Hp <= play.Power + 2 ? 1.6 : 0)
                - engine.TargetedTimes(q) * 1.7
                - (q.Idx == opponents[rotation].Idx ? 0 : .22))
            .ThenBy(q => Math.Abs(q.Idx - opponents[rotation].Idx))
            .First();
    }

    public static PlayerState? ChooseExtraTarget(GameEngine engine, PlayerState ai, PlayOption play,
        PlayerState target)
    {
        var candidates = engine.Players
            .Where(q => q != ai && q != target)
            .ToList();
        return candidates.Count > 0
            ? candidates.OrderBy(q => engine.TargetedTimes(q)).ThenBy(q => q.Hp).First()
            : null;
    }

    public static bool WantsUltimate(GameEngine engine, PlayerState ai, PlayOption play)
    {
        return ai.Character != null && ai.UltAvailable && play.Power >= 6;
    }
}
