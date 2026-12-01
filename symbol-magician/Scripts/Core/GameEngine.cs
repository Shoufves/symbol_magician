using System;
using System.Collections.Generic;
using System.Linq;

namespace SymbolMagician;

public sealed class PlayerState
{
    public int Idx;
    public string Name = "";
    public bool IsHuman;
    public CharacterDef? Character;
    public int Hp;
    public int MaxHp;
    public List<string> Hand = new();
    public bool UltAvailable = true;
    public bool UsedUltimate;
    public int DamageDealt;
    public int KoDealt;
    public int KoTaken;
    public int Casts;
    public int Passes;
    public int Score;
    public int CapacityMod;
    public int CapacityTurns;
    public int NoMagicTurns;
    public bool NoMagicThisTurn;
    public int ForcedPassTurns;
    public bool ForcedPassThisTurn;
    public int NoDrawNext;
    public int AtkBonus;
    public double AtkPenalty;
    public HashSet<int> Opposed = new();
    public List<int> Erosion = new();
    public int PermFlat;
    public int VulnTurns;
    public int VulnBonus;
    public int LinkPartner = -1;
    public int LinkTurns;
}

public sealed class PlayOption
{
    public string SchoolKey = "";
    public string SchoolName = "";
    public List<string> Cards = new();
    public int Power;
    public int AntiHits;
    public int ExtraUnits;
    public string Mode = "damage";
    public bool HasBind;
    public string Description = "";
}

public sealed class TurnStartInfo
{
    public bool ForcedPass;
    public int Drawn;
    public List<string> ErosionTicks = new();
}

public sealed class CastImpact
{
    public PlayerState Target { get; }
    public int Amount { get; }
    public bool IsHealing { get; }

    public CastImpact(PlayerState target, int amount, bool isHealing)
    {
        Target = target;
        Amount = amount;
        IsHealing = isHealing;
    }
}

public sealed class GameEngine
{
    static readonly int NeighborSplashMin = 1;

    readonly Random _rng;
    public RuleSet Rules { get; }
    public List<PlayerState> Players { get; } = new();
    public List<string> Deck { get; } = new();
    public List<string> Discard { get; } = new();
    public int Round { get; private set; } = 1;
    public int TurnInRound { get; private set; }
    public int StartPlayer { get; private set; }
    public int GlobalTurn { get; private set; }
    public bool GameOver { get; private set; }
    public bool ExtraCastAvailable { get; private set; }
    public int EnvBonusUntilTurn { get; private set; } = -1;
    public List<string> Log { get; } = new();
    public List<CastImpact> LastCastImpacts { get; } = new();
    public List<PlayerState> LastCastKnockouts { get; } = new();
    public bool LastCastUsedUltimate { get; private set; }
    public int HumanIndex { get; }
    bool _recordCastImpacts;
    readonly Dictionary<(int Caster, int Target), int> _targetHistory = new();

    public PlayerState CurrentPlayer => Players[CurrentPlayerIndex];
    public int CurrentPlayerIndex => (StartPlayer + TurnInRound) % Players.Count;
    public bool HasExtraCastThisTurn => ExtraCastAvailable && !GameOver;

    public int TargetedTimes(PlayerState target)
        => Players.Where(p => p != target).Sum(p => _targetHistory.TryGetValue((p.Idx, target.Idx), out int count) ? count : 0);

    public GameEngine(RuleSet rules, int playerCount, int humanIndex = 0, int seed = 0)
    {
        Rules = rules;
        HumanIndex = humanIndex;
        _rng = seed != 0 ? new Random(seed) : new Random();
        Setup(playerCount);
    }

    void Setup(int playerCount)
    {
        var chars = new List<CharacterDef>(Rules.Characters);
        if (Rules.UseCharacters && chars.Count > 0)
            Shuffle(chars);
        for (int i = 0; i < playerCount; i++)
        {
            var ch = Rules.UseCharacters && chars.Count > 0 ? chars[i % chars.Count] : null;
            int hp = ch?.MaxHp ?? Rules.BaseHp;
            var p = new PlayerState
            {
                Idx = i,
                Name = i == HumanIndex ? "你" : $"AI {i}",
                IsHuman = i == HumanIndex,
                Character = ch,
                Hp = hp,
                MaxHp = hp,
            };
            Players.Add(p);
        }

        foreach (var kv in Rules.DeckCounts)
        {
            for (int i = 0; i < kv.Value; i++)
                Deck.Add(kv.Key);
        }
        Shuffle(Deck);

        foreach (var p in Players)
            DrawCards(p, Rules.StartHand);
        StartPlayer = _rng.Next(playerCount);
        Log.Add($"游戏开始：{Rules.Name}，共 {playerCount} 人，{Rules.RoundsLimit} 轮。");
    }

    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public string DrawCard()
    {
        if (Deck.Count == 0)
        {
            if (Discard.Count == 0)
                return "";
            Deck.AddRange(Discard);
            Discard.Clear();
            Shuffle(Deck);
        }
        string c = Deck[^1];
        Deck.RemoveAt(Deck.Count - 1);
        return c;
    }

    public int DrawCards(PlayerState p, int n)
    {
        int got = 0;
        for (int i = 0; i < n; i++)
        {
            string c = DrawCard();
            if (c.Length == 0)
                break;
            p.Hand.Add(c);
            got++;
        }
        return got;
    }

    public void DiscardFromHand(PlayerState p, string key)
    {
        if (p.Hand.Remove(key))
            Discard.Add(key);
    }

    public int DiscardRandom(PlayerState p, int n)
    {
        int got = 0;
        for (int i = 0; i < n; i++)
        {
            if (p.Hand.Count == 0)
                break;
            int idx = _rng.Next(p.Hand.Count);
            DiscardFromHand(p, p.Hand[idx]);
            got++;
        }
        return got;
    }

    public int HandLimit(PlayerState p)
    {
        int cap = Rules.HandLimit + p.CapacityMod;
        return Math.Max(3, cap);
    }

    public void Cleanup(PlayerState p)
    {
        int cap = HandLimit(p);
        while (p.Hand.Count > cap)
            DiscardFromHand(p, p.Hand[^1]);
    }

    public List<int> Neighbors(int idx)
    {
        int n = Players.Count;
        var res = new List<int>();
        if (n <= 1)
            return res;
        int right = (idx + 1) % n;
        int left = (idx - 1 + n) % n;
        if (left != right)
        {
            res.Add(right);
            res.Add(left);
        }
        else
        {
            res.Add(right);
        }
        return res;
    }

    // ---------- 回合流程 ----------
    public TurnStartInfo StartCurrentTurn()
    {
        var p = CurrentPlayer;
        var info = new TurnStartInfo();
        p.ForcedPassThisTurn = false;

        if (p.Character?.Passive == "regen" && p.Hp < p.MaxHp)
        {
            int amount = p.Character.ParamN > 0 ? p.Character.ParamN : 3;
            Heal(p, amount);
            Log.Add($"{p.Name} 的【圣光】回复 {amount} 点生命。");
        }
        if (p.CapacityTurns > 0)
        {
            p.CapacityTurns--;
            if (p.CapacityTurns == 0)
                p.CapacityMod = 0;
        }
        if (p.VulnTurns > 0)
        {
            p.VulnTurns--;
            if (p.VulnTurns == 0)
                p.VulnBonus = 0;
        }
        if (p.LinkTurns > 0)
        {
            p.LinkTurns--;
            if (p.LinkTurns == 0)
                p.LinkPartner = -1;
        }
        if (p.Erosion.Count > 0)
        {
            var next = new List<int>();
            foreach (int a in p.Erosion)
            {
                int dmg = DealDamage(null, p, a);
                if (dmg > 0)
                    info.ErosionTicks.Add($"{a} 点侵蚀");
                if (a / 2 >= 1)
                    next.Add(a / 2);
            }
            p.Erosion = next;
        }

        // Turn-scoped effects expire on every turn start, including a turn that
        // is immediately forced to Pass. A forced-pass target still does not draw.
        p.NoMagicThisTurn = p.NoMagicTurns > 0;
        if (p.NoMagicTurns > 0)
            p.NoMagicTurns--;
        ExtraCastAvailable = false;

        if (p.ForcedPassTurns > 0)
        {
            p.ForcedPassTurns--;
            p.ForcedPassThisTurn = true;
            info.ForcedPass = true;
            return info;
        }

        int drawN = Math.Max(0, Rules.DrawPerTurn - p.NoDrawNext);
        p.NoDrawNext = 0;
        info.Drawn = DrawCards(p, drawN);
        return info;
    }

    public void Pass()
    {
        if (GameOver)
            return;
        var p = CurrentPlayer;
        p.Passes++;
        Log.Add($"{p.Name} 选择 Pass。");
        FinishTurn(p, 0);
    }

    void AdvanceTurn()
    {
        TurnInRound++;
        if (TurnInRound >= Players.Count)
        {
            TurnInRound = 0;
            Round++;
            if (Round > Rules.RoundsLimit)
            {
                GameOver = true;
                return;
            }
            StartPlayer = (StartPlayer + 1) % Players.Count;
        }
    }

    void FinishTurn(PlayerState p, int casts)
    {
        if (p.Character?.Passive == "draw_if_pass" && casts == 0)
        {
            int amount = p.Character.ParamN > 0 ? p.Character.ParamN : 2;
            DrawCards(p, amount);
            Log.Add($"{p.Name} 的【快笔】抽 {amount} 张牌。");
        }
        Cleanup(p);
        p.AtkBonus = 0;
        p.AtkPenalty = 0;
        p.NoMagicThisTurn = false;
        p.ForcedPassThisTurn = false;
        ExtraCastAvailable = false;
        GlobalTurn++;
        AdvanceTurn();
        if (GameOver)
        {
            foreach (var q in Players)
            {
                q.Score = q.DamageDealt * Rules.ScorePerDamage
                          + q.KoDealt * Rules.ScorePerKo
                          + (q.KoTaken == 0 ? Rules.ScoreNoKoBonus : 0);
                Log.Add($"结算：{q.Name} 伤害 {q.DamageDealt}，击破 {q.KoDealt}，被击破 {q.KoTaken}，得分 {q.Score}。");
            }
        }
    }

    // ---------- 构筑枚举 ----------
    int UnitsOf(string key) => Rules.DoubleCountsPower ? Rules.Symbols[key].Units : 1;

    int AntiCount(IEnumerable<string> cards)
    {
        var set = cards.ToHashSet();
        int hits = 0;
        foreach ((string a, string b) in Rules.Anti)
            if (set.Contains(a) && set.Contains(b))
                hits++;
        return hits;
    }

    bool HasConflict(IEnumerable<string> cards)
    {
        var set = cards.ToHashSet();
        foreach ((string a, string b) in Rules.Conflict)
            if (set.Contains(a) && set.Contains(b))
                return true;
        return false;
    }

    // UI needs the complete legal set so a valid hand selection is never
    // rejected just because it fell outside an AI-oriented shortlist.
    public List<PlayOption> GetPlayOptions(PlayerState p, int maxPerSchool = 0)
    {
        var results = new List<PlayOption>();
        foreach (var school in Rules.Schools.Values)
        {
            var avail = p.Hand.Where(c => school.Pool.Contains(c)).ToList();
            if (avail.Count == 0)
                continue;
            var candidates = EnumerateForSchool(avail, school, p);
            var seen = new HashSet<string>();
            var keep = new List<PlayOption>();
            foreach (var cand in candidates
                         .OrderByDescending(c => c.Power)
                         .ThenByDescending(c => c.Cards.Count))
            {
                string sig = string.Join(",", cand.Cards);
                if (seen.Add(sig))
                    keep.Add(cand);
                if (maxPerSchool > 0 && keep.Count >= maxPerSchool)
                    break;
            }
            results.AddRange(keep);
        }
        return results.OrderByDescending(p => p.Power)
            .ThenByDescending(p => p.Cards.Count)
            .ToList();
    }

    List<PlayOption> EnumerateForSchool(List<string> avail, SchoolDef school, PlayerState p)
    {
        var options = new List<PlayOption>();
        var reqCombos = new List<List<string>>();

        if (school.RequiredAny.Count == 0)
        {
            reqCombos.Add(new List<string>(school.Required));
        }
        else
        {
            var groups = school.RequiredAny.Select(g => g.ToList()).ToList();
            foreach (var combo in Cartesian(groups))
            {
                var list = new List<string>(school.Required);
                list.AddRange(combo);
                reqCombos.Add(list);
            }
        }

        foreach (var requirement in reqCombos)
        {
            var count = new Dictionary<string, int>();
            foreach (var c in avail)
            {
                if (!count.ContainsKey(c))
                    count[c] = 1;
                else
                    count[c]++;
            }

            var used = new List<string>();
            var missing = new List<string>();
            foreach (var need in requirement)
            {
                if (count.TryGetValue(need, out int cnt) && cnt > 0)
                {
                    count[need] = cnt - 1;
                    used.Add(need);
                }
                else
                {
                    missing.Add(need);
                }
            }

            if (missing.Count > 0)
            {
                var wilds = avail
                    .Where(c => Rules.Symbols[c].Wildcard && count.ContainsKey(c) && count[c] > 0)
                    .ToList();
                bool ok = true;
                foreach (var need in missing)
                {
                    if (wilds.Count == 0)
                    {
                        ok = false;
                        break;
                    }
                    var w = wilds[0];
                    wilds.RemoveAt(0);
                    count[w]--;
                    used.Add(w);
                }
                if (!ok)
                    continue;
            }

            var leftover = new List<string>();
            foreach (var kv in count)
            {
                for (int i = 0; i < kv.Value; i++)
                    leftover.Add(kv.Key);
            }

            int total = leftover.Count;
            for (int mask = 0; mask < (1 << total); mask++)
            {
                var kept = new List<string>();
                for (int i = 0; i < total; i++)
                {
                    if ((mask & (1 << i)) != 0)
                        kept.Add(leftover[i]);
                }
                var cards = new List<string>(used);
                cards.AddRange(kept);
                if (HasConflict(cards))
                    continue;

                int extraUnits = kept.Sum(UnitsOf);
                if (Rules.ExtraPowerCap >= 0)
                    extraUnits = Math.Min(extraUnits, Rules.ExtraPowerCap);
                int power = extraUnits + school.Flat + p.PermFlat;
                if (cards.Contains("singularity"))
                    power = (int)(power * 1.3);
                int anti = AntiCount(cards);
                power -= anti * 2;
                if (power <= 0)
                    continue;

                var opt = new PlayOption
                {
                    SchoolKey = school.Key,
                    SchoolName = school.Name,
                    Cards = cards,
                    Power = Math.Max(0, power),
                    AntiHits = anti,
                    ExtraUnits = extraUnits,
                    Mode = school.Mode,
                    HasBind = cards.Contains("bind"),
                    Description = BuildDescription(school, cards, power),
                };
                options.Add(opt);
            }
        }

        return options;
    }

    static IEnumerable<List<string>> Cartesian(List<List<string>> groups)
    {
        if (groups.Count == 0)
        {
            yield return new List<string>();
            yield break;
        }
        var first = groups[0];
        var rest = groups.Skip(1).ToList();
        foreach (var item in first)
        {
            foreach (var tail in Cartesian(rest))
            {
                var list = new List<string> { item };
                list.AddRange(tail);
                yield return list;
            }
        }
    }

    string BuildDescription(SchoolDef school, List<string> cards, int power)
    {
        var names = cards.Select(c => Rules.Symbols[c].Name).ToList();
        return $"{school.Name}：{string.Join(" + ", names)} ＝ {power}";
    }

    // ---------- 伤害/治疗 ----------
    public int DealDamage(PlayerState? src, PlayerState tgt, int amount, int depth = 0)
    {
        if (amount <= 0)
            return 0;
        if (tgt.Character?.Passive == "taken_minus1")
            amount = Math.Max(1, amount - 1);
        if (_recordCastImpacts)
            LastCastImpacts.Add(new CastImpact(tgt, amount, false));
        tgt.Hp -= amount;
        if (src != null && src != tgt)
            src.DamageDealt += amount;

        if (depth == 0 && tgt.LinkTurns > 0 && tgt.LinkPartner >= 0)
            DealDamage(src, Players[tgt.LinkPartner], amount, depth: 1);

        if (tgt.Hp <= 0)
        {
            if (src != null && src != tgt)
                src.KoDealt++;
            tgt.KoTaken++;
            Log.Add($"{tgt.Name} 被击破！ {src?.Name ?? "侵蚀"} 获得 10 分。");
            tgt.Hp = tgt.MaxHp; // 重构
            if (_recordCastImpacts && !LastCastKnockouts.Contains(tgt))
                LastCastKnockouts.Add(tgt);
        }
        return amount;
    }

    public void Heal(PlayerState tgt, int amount)
    {
        if (amount <= 0)
            return;
        int before = tgt.Hp;
        tgt.Hp = Math.Min(tgt.MaxHp, tgt.Hp + amount);
        int restored = tgt.Hp - before;
        if (_recordCastImpacts && restored > 0)
            LastCastImpacts.Add(new CastImpact(tgt, restored, true));
    }

    // ---------- 施法 ----------
    public void Cast(PlayerState caster, PlayOption play, PlayerState? target,
        PlayerState? extraTarget, bool useUltimate = false)
    {
        if (GameOver)
            return;
        LastCastImpacts.Clear();
        LastCastKnockouts.Clear();
        LastCastUsedUltimate = false;
        _recordCastImpacts = true;
        // A space/lightspeed effect grants one additional cast window. Consume
        // the existing window before resolving the new cast; effects below may
        // grant it again, but it can never be reused indefinitely.
        ExtraCastAvailable = false;
        foreach (var c in play.Cards)
            DiscardFromHand(caster, c);
        caster.Casts++;
        if (target != null && target != caster)
        {
            var historyKey = (caster.Idx, target.Idx);
            _targetHistory[historyKey] = _targetHistory.TryGetValue(historyKey, out int prior) ? prior + 1 : 1;
        }
        Log.Add($"{caster.Name} 构筑 {play.Description}");

        int dmg = play.Power;
        if (useUltimate && caster.Character != null && caster.UltAvailable)
        {
            caster.UltAvailable = false;
            caster.UsedUltimate = true;
            LastCastUsedUltimate = true;
            dmg *= 2;
            Log.Add($"{caster.Name} 使用必杀，强度 ×2！");
        }
        if (caster.Character?.Passive == "dmg_plus1")
            dmg++;
        if (target != null && caster.Opposed.Contains(target.Idx))
            dmg += 2;
        if (caster.AtkBonus > 0)
            dmg = (int)(dmg * (1 + 0.25 * caster.AtkBonus));
        if (caster.AtkPenalty > 0)
            dmg = (int)(dmg * (1 - caster.AtkPenalty));
        if (GlobalTurn < EnvBonusUntilTurn)
            dmg += 1;
        if (target != null && target.VulnTurns > 0)
            dmg += target.VulnBonus;

        var mode = play.Mode;
        var targets = new List<PlayerState>();
        if (target != null)
            targets.Add(target);

        switch (mode)
        {
            case "damage":
                foreach (var t in targets)
                    DealDamage(caster, t, dmg);
                break;
            case "environment":
                foreach (var t in targets)
                    DealDamage(caster, t, dmg);
                EnvBonusUntilTurn = GlobalTurn + Players.Count;
                break;
            case "matter":
                foreach (var t in targets)
                    DealDamage(caster, t, dmg);
                if (play.Cards.Contains("micro"))
                    DrawCards(caster, 1);
                if (play.Cards.Contains("macro"))
                    foreach (var q in Players)
                        DrawCards(q, 1);
                break;
            case "heal":
                if (target == null || target == caster)
                    Heal(caster, dmg + 1);
                else
                    DealDamage(caster, target, dmg);
                break;
            case "buff":
                if (target == null || target == caster)
                {
                    caster.PermFlat += 1;
                    DrawCards(caster, 1);
                }
                else
                {
                    DealDamage(caster, target, dmg);
                    target.VulnTurns = Math.Max(target.VulnTurns, 2);
                    target.VulnBonus = 2;
                }
                break;
            case "space":
                foreach (var t in targets)
                    DealDamage(caster, t, dmg);
                ExtraCastAvailable = true;
                break;
            case "abstract":
                foreach (var t in targets)
                {
                    DealDamage(caster, t, dmg);
                    DiscardRandom(t, 2);
                }
                break;
            default:
                foreach (var t in targets)
                    DealDamage(caster, t, dmg);
                break;
        }

        foreach (var c in play.Cards)
        {
            var sym = Rules.Symbols[c];
            ApplySymbolEffects(caster, sym, target, extraTarget, dmg);
        }

        int weightCount = play.Cards.Count(c => c == "weight");
        if (weightCount > 0)
        {
            if (target != null && target != caster)
                target.AtkPenalty = Math.Max(target.AtkPenalty, 0.5);
            if (weightCount > 1)
                caster.AtkBonus += weightCount - 1;
        }

        if (caster.Character?.Passive == "recycle_on_cast" && Discard.Count > 0)
        {
            int idx = _rng.Next(Discard.Count);
            string k = Discard[idx];
            Discard.RemoveAt(idx);
            if (caster.Hand.Count < HandLimit(caster))
            {
                caster.Hand.Add(k);
                Log.Add($"{caster.Name} 的【循环】从弃牌堆取回 1 张牌。");
            }
            else
            {
                Discard.Add(k);
            }
        }

        if (!ExtraCastAvailable)
            FinishTurn(caster, 1);
        _recordCastImpacts = false;
    }

    void ApplySymbolEffects(PlayerState caster, SymbolDef sym, PlayerState? target,
        PlayerState? extraTarget, int dmg)
    {
        foreach (var eff in sym.Effects)
        {
            switch (eff.Type)
            {
                case EffectType.Splash:
                    if (target == null)
                        break;
                    foreach (int nb in Neighbors(target.Idx))
                    {
                        var q = Players[nb];
                        int amt = Rules.SplashFlat ?? (int)(dmg * eff.Frac);
                        if (caster.Character?.Passive == "splash_bonus")
                            amt += caster.Character.ParamN > 0 ? caster.Character.ParamN : 2;
                        amt = Math.Max(NeighborSplashMin, amt);
                        DealDamage(caster, q, amt);
                    }
                    break;
                case EffectType.NoDraw:
                    if (target != null && target != caster)
                        target.NoDrawNext = Math.Max(target.NoDrawNext, eff.N);
                    break;
                case EffectType.DiscardRandom:
                    if (target != null)
                        DiscardRandom(target, eff.N);
                    if (extraTarget != null)
                        DiscardRandom(extraTarget, eff.N);
                    break;
                case EffectType.NoMagic:
                    if (target != null && target != caster)
                        target.NoMagicTurns = Math.Max(target.NoMagicTurns, eff.Turns);
                    break;
                case EffectType.ForcedPass:
                    if (target != null && target != caster)
                        target.ForcedPassTurns = Math.Max(target.ForcedPassTurns, eff.Turns);
                    break;
                case EffectType.SelfDraw:
                    DrawCards(caster, eff.N);
                    break;
                case EffectType.ExtraCast:
                    ExtraCastAvailable = true;
                    break;
                case EffectType.Steal:
                    if (target != null && target.Hand.Count > 0)
                    {
                        int idx = _rng.Next(target.Hand.Count);
                        string k = target.Hand[idx];
                        target.Hand.RemoveAt(idx);
                        if (caster.Hand.Count < HandLimit(caster))
                            caster.Hand.Add(k);
                        else
                            Discard.Add(k);
                    }
                    break;
                case EffectType.FetchDiscard:
                    if (Discard.Count > 0)
                    {
                        int idx = _rng.Next(Discard.Count);
                        string k = Discard[idx];
                        Discard.RemoveAt(idx);
                        if (caster.Hand.Count < HandLimit(caster))
                            caster.Hand.Add(k);
                        else
                            Discard.Add(k);
                    }
                    break;
                case EffectType.AllDiscard:
                    foreach (var q in Players)
                        DiscardRandom(q, eff.N);
                    break;
                case EffectType.Capacity:
                    caster.CapacityMod += eff.Self;
                    caster.CapacityTurns = Math.Max(caster.CapacityTurns, eff.Turns);
                    if (target != null && target != caster)
                    {
                        target.CapacityMod += eff.Target;
                        target.CapacityTurns = Math.Max(target.CapacityTurns, eff.Turns);
                        Cleanup(target);
                    }
                    break;
                case EffectType.Erosion:
                    if (target != null && target != caster)
                    {
                        int amt = Math.Max(1, (int)(dmg * eff.Frac));
                        target.Erosion.Add(amt);
                    }
                    break;
                case EffectType.Opposition:
                    if (target != null && target != caster)
                    {
                        caster.Opposed.Add(target.Idx);
                        target.Opposed.Add(caster.Idx);
                    }
                    break;
                case EffectType.Weight:
                    // 实际结算在 Cast() 的 weightCount 区块统一处理
                    break;
                case EffectType.Bind:
                    if (target != null && extraTarget != null && extraTarget != target)
                    {
                        target.LinkPartner = extraTarget.Idx;
                        target.LinkTurns = 1;
                        extraTarget.LinkPartner = target.Idx;
                        extraTarget.LinkTurns = 1;
                    }
                    break;
                case EffectType.Multiply:
                case EffectType.None:
                    break;
            }
        }
    }
}
