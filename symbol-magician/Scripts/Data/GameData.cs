using System;
using System.Collections.Generic;

namespace SymbolMagician;

public enum EffectType
{
    None,
    Splash,
    NoDraw,
    DiscardRandom,
    NoMagic,
    ForcedPass,
    SelfDraw,
    ExtraCast,
    Steal,
    FetchDiscard,
    AllDiscard,
    Capacity,
    Erosion,
    Opposition,
    Weight,
    Bind,
    Multiply
}

public sealed class EffectDef
{
    public EffectType Type = EffectType.None;
    public int N;
    public double Frac = 0.5;
    public int Turns = 1;
    public int Self;
    public int Target;

    public EffectDef(EffectType type, int n = 0, double frac = 0.5, int turns = 1,
        int self = 0, int target = 0)
    {
        Type = type;
        N = n;
        Frac = frac;
        Turns = turns;
        Self = self;
        Target = target;
    }
}

public sealed class SymbolDef
{
    public string Key = "";
    public string Name = "";
    public int Units = 1;
    public bool Wildcard;
    public List<EffectDef> Effects = new();
    public string Hint = "";
}

public sealed class SchoolDef
{
    public string Key = "";
    public string Name = "";
    public List<string> Pool = new();
    public List<string> Required = new();
    public List<List<string>> RequiredAny = new();
    public int Flat;
    public string Mode = "damage";
    public string Note = "";
}

public sealed class CharacterDef
{
    public string Key = "";
    public string Name = "";
    public int MaxHp;
    public string Passive = "";
    public string PassiveText = "";
    public string UltimateText = "必杀（一局一次）：本回合你施法时，魔法强度 ×2";
    public int ParamN;

    public CharacterDef(string key, string name, int maxHp, string passive, string passiveText,
        int paramN = 0)
    {
        Key = key;
        Name = name;
        MaxHp = maxHp;
        Passive = passive;
        PassiveText = passiveText;
        ParamN = paramN;
    }
}

public sealed class RuleSet
{
    public string Name = "";
    public Dictionary<string, SymbolDef> Symbols = new();
    public Dictionary<string, SchoolDef> Schools = new();
    public Dictionary<string, int> DeckCounts = new();
    public List<(string, string)> Anti = new();
    public List<(string, string)> Conflict = new();
    public int HandLimit = 10;
    public int StartHand = 5;
    public int DrawPerTurn = 4;
    public int BaseHp = 20;
    public int RoundsLimit = 12;
    public int ExtraPowerCap = 3;
    public bool DoubleCountsPower;
    public int? SplashFlat;
    public double SplashFraction = 0.5;
    public int ScorePerDamage = 1;
    public int ScorePerKo = 10;
    public int ScoreNoKoBonus = 5;
    public bool UseCharacters;
    public List<CharacterDef> Characters = new();
}

public static class RuleSets
{
    static SymbolDef Sym(string key, string name, int units = 1, bool wildcard = false,
        params EffectDef[] effects)
    {
        var s = new SymbolDef
        {
            Key = key,
            Name = name,
            Units = units,
            Wildcard = wildcard,
        };
        s.Effects.AddRange(effects);
        return s;
    }

    static SchoolDef Sch(string key, string name, string[] pool, string[] req,
        int flat, string mode, string note = "", string[][]? reqAny = null)
    {
        var s = new SchoolDef
        {
            Key = key,
            Name = name,
            Flat = flat,
            Mode = mode,
            Note = note,
        };
        s.Pool.AddRange(pool);
        s.Required.AddRange(req);
        if (reqAny != null)
        {
            foreach (var g in reqAny)
                s.RequiredAny.Add(new List<string>(g));
        }
        return s;
    }

    public static RuleSet CreateSimple()
    {
        var symbols = new Dictionary<string, SymbolDef>
        {
            ["red"] = Sym("red", "红色"),
            ["blue"] = Sym("blue", "蓝色"),
            ["green"] = Sym("green", "绿色"),
            ["white"] = Sym("white", "白色"),
            ["black"] = Sym("black", "黑色"),
            ["transmute"] = Sym("transmute", "转化", 1, true),
            ["path"] = Sym("path", "路径"),
            ["impact"] = Sym("impact", "冲击", 1, false,
                new EffectDef(EffectType.Splash)),
            ["purify"] = Sym("purify", "纯化", 1, false,
                new EffectDef(EffectType.DiscardRandom, n: 1)),
            ["vessel"] = Sym("vessel", "容器", 1, false,
                new EffectDef(EffectType.Capacity, turns: 3, self: 1, target: -1)),
            ["weight"] = Sym("weight", "重量", 1, false,
                new EffectDef(EffectType.Weight)),
            ["erode"] = Sym("erode", "侵蚀", 1, false,
                new EffectDef(EffectType.Erosion, frac: 0.25)),
        };

        var schools = new Dictionary<string, SchoolDef>
        {
            ["flame"] = Sch("flame", "火焰魔法",
                new[] { "red", "impact", "purify", "transmute", "path" },
                new[] { "red", "impact" }, 2, "damage", "溅射：左右相邻各受 1 点"),
            ["freeze"] = Sch("freeze", "冻结魔法",
                new[] { "blue", "weight", "purify", "transmute", "path" },
                new[] { "blue", "weight" }, 2, "damage", "目标下回合伤害 -50%"),
            ["env"] = Sch("env", "环境魔法",
                new[] { "green", "path", "erode", "weight", "transmute" },
                new[] { "green", "path" }, 2, "damage", "侵蚀：目标持续掉血"),
            ["heal"] = Sch("heal", "治愈魔法",
                new[] { "white", "vessel", "purify", "transmute", "path" },
                new[] { "white", "vessel" }, 2, "heal", "对自己 = 回复；对他人 = 伤害"),
            ["destroy"] = Sch("destroy", "破坏魔法",
                new[] { "black", "purify", "impact", "transmute", "path" },
                new[] { "black", "purify" }, 2, "damage", "纯化：目标弃 1 张手牌"),
        };

        var deck = new Dictionary<string, int>();
        foreach (var k in symbols.Keys)
            deck[k] = 4;
        deck["transmute"] = 6;
        deck["impact"] = 5;

        return new RuleSet
        {
            Name = "简易模式 · 3 人",
            Symbols = symbols,
            Schools = schools,
            DeckCounts = deck,
            HandLimit = 10,
            StartHand = 5,
            DrawPerTurn = 4,
            BaseHp = 20,
            RoundsLimit = 12,
            ExtraPowerCap = 3,
            DoubleCountsPower = false,
            SplashFlat = 1,
            SplashFraction = 0.5,
            ScorePerDamage = 1,
            ScorePerKo = 10,
            ScoreNoKoBonus = 5,
        };
    }

    public static RuleSet CreateAdvanced()
    {
        var symbols = new Dictionary<string, SymbolDef>
        {
            ["red"] = Sym("red", "红色"),
            ["blue"] = Sym("blue", "蓝色"),
            ["green"] = Sym("green", "绿色"),
            ["white"] = Sym("white", "白色"),
            ["black"] = Sym("black", "黑色"),
            ["transmute"] = Sym("transmute", "转化", 2, true),
            ["path"] = Sym("path", "路径"),
            ["chaos"] = Sym("chaos", "混沌", 2, true,
                new EffectDef(EffectType.NoDraw, n: 1, turns: 1)),
            ["impact"] = Sym("impact", "冲击", 1, false,
                new EffectDef(EffectType.Splash)),
            ["purify"] = Sym("purify", "纯化", 1, false,
                new EffectDef(EffectType.DiscardRandom, n: 1)),
            ["vessel"] = Sym("vessel", "容器", 1, false,
                new EffectDef(EffectType.Capacity, turns: 3, self: 1, target: -1)),
            ["weight"] = Sym("weight", "重量", 1, false,
                new EffectDef(EffectType.Weight)),
            ["bind"] = Sym("bind", "束缚", 1, false,
                new EffectDef(EffectType.Bind)),
            ["oppose"] = Sym("oppose", "对立", 1, false,
                new EffectDef(EffectType.Opposition)),
            ["erode"] = Sym("erode", "侵蚀", 1, false,
                new EffectDef(EffectType.Erosion, frac: 0.25)),
            ["oscillate"] = Sym("oscillate", "震荡", 1, false,
                new EffectDef(EffectType.NoMagic, turns: 1)),
            ["fixedpt"] = Sym("fixedpt", "不动点", 1, false,
                new EffectDef(EffectType.ForcedPass, turns: 1)),
            ["void"] = Sym("void", "虚无", 1, false,
                new EffectDef(EffectType.DiscardRandom, n: 2),
                new EffectDef(EffectType.NoDraw, n: 99, turns: 1)),
            ["micro"] = Sym("micro", "微观", 1, false,
                new EffectDef(EffectType.FetchDiscard, n: 1)),
            ["macro"] = Sym("macro", "宏观", 1, false,
                new EffectDef(EffectType.AllDiscard, n: 1)),
            ["weave"] = Sym("weave", "编织", 1, false,
                new EffectDef(EffectType.Steal, n: 1)),
            ["star"] = Sym("star", "摘星", 1, false,
                new EffectDef(EffectType.SelfDraw, n: 4)),
            ["lightspeed"] = Sym("lightspeed", "光速", 1, false,
                new EffectDef(EffectType.SelfDraw, n: 2),
                new EffectDef(EffectType.ExtraCast)),
            ["singularity"] = Sym("singularity", "奇点", 1, false,
                new EffectDef(EffectType.Multiply, frac: 1.3)),
        };

        var schools = new Dictionary<string, SchoolDef>
        {
            ["flame"] = Sch("flame", "火焰魔法",
                new[] { "red", "impact", "chaos", "transmute", "purify", "micro" },
                new[] { "red", "impact" }, 1, "damage", "溅射打法，上限高"),
            ["freeze"] = Sch("freeze", "冻结魔法",
                new[] { "blue", "fixedpt", "oscillate", "purify", "transmute", "star" },
                new[] { "blue", "fixedpt" }, 1, "damage", "控制：封锁对手行动"),
            ["env"] = Sch("env", "环境魔法",
                new[] { "green", "path", "oscillate", "weight", "erode", "transmute" },
                new[] { "green", "path" }, 2, "environment", "侵蚀持续伤害；本回合全场伤害 +1"),
            ["matter"] = Sch("matter", "物质魔法",
                new[] { "vessel", "micro", "macro", "path", "bind", "transmute" },
                new[] { "vessel" }, 1, "matter", "资源：微观/宏观/束缚",
                reqAny: new[] { new[] { "micro", "macro" } }),
            ["amp"] = Sch("amp", "增幅魔法",
                new[] { "transmute", "weave", "path", "purify", "singularity", "weight" },
                new[] { "transmute", "weave" }, 1, "buff", "对自己：永久 +1 基础伤害并抽 1"),
            ["destroy"] = Sch("destroy", "破坏魔法",
                new[] { "black", "oppose", "path", "impact", "void", "erode" },
                new[] { "black", "oppose" }, 2, "damage", "单发最高伤害 + 破坏手牌"),
            ["heal"] = Sch("heal", "治愈魔法",
                new[] { "white", "purify", "micro", "vessel", "weave", "transmute" },
                new[] { "white", "purify" }, 2, "heal", "对自己 = 回复；对他人 = 伤害"),
            ["space"] = Sch("space", "空间魔法",
                new[] { "path", "bind", "weight", "star", "lightspeed", "singularity" },
                new[] { "path", "bind" }, 1, "space", "折叠：本回合可再构筑一次"),
            ["abstract"] = Sch("abstract", "抽象魔法",
                new[] { "chaos", "singularity", "void", "impact", "erode", "transmute" },
                new[] { "chaos", "singularity" }, 1, "abstract", "单体伤害 + 弃 2 张"),
        };

        var deck = new Dictionary<string, int>
        {
            ["red"] = 4, ["blue"] = 4, ["green"] = 4, ["white"] = 4, ["black"] = 4,
            ["transmute"] = 5, ["path"] = 5, ["chaos"] = 4,
            ["impact"] = 4, ["purify"] = 5, ["vessel"] = 4, ["weight"] = 2,
            ["bind"] = 4, ["oppose"] = 4, ["erode"] = 2, ["oscillate"] = 2,
            ["fixedpt"] = 4, ["void"] = 2, ["micro"] = 4, ["macro"] = 4,
            ["weave"] = 4, ["star"] = 2, ["lightspeed"] = 2, ["singularity"] = 4,
        };

        var characters = new List<CharacterDef>
        {
            new("pyromancer", "烈焰使", 24, "splash_bonus", "燎原：你的【冲击】溅射伤害 +2", 2),
            new("rock", "磐", 23, "taken_minus1", "止水：你受到的每份伤害 -1（最低 1 点）"),
            new("quill", "速写者", 23, "draw_if_pass", "快笔：你的回合若没有施法，回合结束时抽 2 张牌", 2),
            new("amplifier", "增幅师", 20, "dmg_plus1", "共鸣：你每次施法造成的伤害 +1"),
            new("healer", "大治愈师", 23, "regen", "圣光：你的回合开始时，若生命值不满，回复 3 点生命", 3),
            new("recycler", "回收者", 19, "recycle_on_cast", "循环：你每次施法后，从弃牌堆随机取回 1 张牌加入手牌"),
        };

        return new RuleSet
        {
            Name = "进阶模式 · 6 人",
            Symbols = symbols,
            Schools = schools,
            DeckCounts = deck,
            Anti = new List<(string, string)>
            {
                ("chaos", "purify"),
                ("star", "fixedpt"),
                ("oscillate", "path"),
                ("singularity", "purify"),
                ("impact", "void"),
                ("weave", "purify"),
                ("star", "weight"),
                ("chaos", "void"),
            },
            Conflict = new List<(string, string)>
            {
                ("micro", "macro"),
                ("lightspeed", "singularity"),
                ("singularity", "void"),
            },
            HandLimit = 10,
            StartHand = 5,
            DrawPerTurn = 4,
            BaseHp = 22,
            RoundsLimit = 12,
            ExtraPowerCap = 4,
            DoubleCountsPower = true,
            SplashFraction = 0.5,
            ScorePerDamage = 1,
            ScorePerKo = 10,
            ScoreNoKoBonus = 5,
            UseCharacters = true,
            Characters = characters,
        };
    }
}