using SymbolMagician;

int simpleGames = int.TryParse(Environment.GetCommandLineArgs().ElementAtOrDefault(1), out var s) ? s : 200;
int advGames = int.TryParse(Environment.GetCommandLineArgs().ElementAtOrDefault(2), out var a) ? a : 40;

double simpleCasts = 0, simpleDmg = 0, simpleKos = 0;
for (int i = 0; i < simpleGames; i++)
{
    var e = new GameEngine(RuleSets.CreateSimple(), 3, humanIndex: 0, seed: i + 1);
    e.Players[0].IsHuman = false;
    int guard = 0;
    while (!e.GameOver && guard < 5000)
    {
        guard++;
        var info = e.StartCurrentTurn();
        if (info.ForcedPass)
        {
            e.Pass();
            continue;
        }
        while (true)
        {
            var p = e.CurrentPlayer;
            var play = AiPlayer.ChoosePlay(e, p);
            if (play == null)
            {
                e.Pass();
                break;
            }
            var target = AiPlayer.ChooseTarget(e, p, play);
            var extra = play.HasBind ? AiPlayer.ChooseExtraTarget(e, p, play, target!) : null;
            bool ult = AiPlayer.WantsUltimate(e, p, play);
            e.Cast(p, play, target, extra, ult);
            if (e.GameOver)
                break;
            if (!e.HasExtraCastThisTurn)
                break;
        }
    }
    if (guard >= 5000)
        throw new Exception($"Simple game did not finish (seed {i + 1})");
    simpleCasts += e.Players.Sum(p => p.Casts);
    simpleDmg += e.Players.Sum(p => p.DamageDealt);
    simpleKos += e.Players.Sum(p => p.KoDealt);
}

double advCasts = 0, advDmg = 0, advKos = 0;
for (int i = 0; i < advGames; i++)
{
    var e = new GameEngine(RuleSets.CreateAdvanced(), 6, humanIndex: 0, seed: i + 1000);
    e.Players[0].IsHuman = false;
    int guard = 0;
    while (!e.GameOver && guard < 5000)
    {
        guard++;
        var info = e.StartCurrentTurn();
        if (info.ForcedPass)
        {
            e.Pass();
            continue;
        }
        while (true)
        {
            var p = e.CurrentPlayer;
            var play = AiPlayer.ChoosePlay(e, p);
            if (play == null)
            {
                e.Pass();
                break;
            }
            var target = AiPlayer.ChooseTarget(e, p, play);
            var extra = play.HasBind ? AiPlayer.ChooseExtraTarget(e, p, play, target!) : null;
            bool ult = AiPlayer.WantsUltimate(e, p, play);
            e.Cast(p, play, target, extra, ult);
            if (e.GameOver)
                break;
            if (!e.HasExtraCastThisTurn)
                break;
        }
    }
    if (guard >= 5000)
        throw new Exception($"Advanced game did not finish (seed {i + 1000})");
    advCasts += e.Players.Sum(p => p.Casts);
    advDmg += e.Players.Sum(p => p.DamageDealt);
    advKos += e.Players.Sum(p => p.KoDealt);
}

Console.WriteLine($"Simple {simpleGames} games: avg casts/game={simpleCasts/simpleGames:F2}, avg dmg/game={simpleDmg/simpleGames:F2}, avg ko/game={simpleKos/simpleGames:F2}");
Console.WriteLine($"Advanced {advGames} games: avg casts/game={advCasts/advGames:F2}, avg dmg/game={advDmg/advGames:F2}, avg ko/game={advKos/advGames:F2}");