using System;
using System.Linq;
using MksPool.Ai;
using MksPool.Core;
using MksPool.Rules;

public static class DebugMatch
{
    public static void Run(string id, int game)
    {
        RuleSet make() => id == "three-cushion" ? new ThreeCushion(new ThreeCushionOptions { Target = 2 }) : RuleSets.Create(id);
        var rules = make(); rules.StartingPlayer = game % 2;
        var m = new MatchController(rules, seed: 100 + game, trackOrientation: false);
        var bot = new SimpleBot(500 + game);
        double R = m.Physics.BallRadius;
        for (int shot = 0; shot < 3000 && !m.GameOver; shot++)
        {
            var before = m.Sim.Balls.Select(b => (b.S.Pos, b.Active)).ToArray();
            if (m.Turn.AwaitingDecision) { m.ResolveDecision(bot.ChooseDecision(m)); continue; }
            if (m.Turn.BallInHand != BallInHand.None || !m.Sim.Balls[m.Turn.CueBall].Active) m.PlaceCueBall(bot.ChooseCuePlacement(m));
            var beforePlace = m.Sim.Balls.Select(b => (b.S.Pos, b.Active)).ToArray();
            var (sp, decl) = bot.ChooseShot(m);
            int evStart = m.Sim.Events.Count;
            var res = m.TakeShot(sp, decl);
            var act = m.Sim.Balls.Where(b => b.Active).ToList();
            for (int i = 0; i < act.Count; i++) for (int j = i + 1; j < act.Count; j++)
            {
                double pen = 2 * R - (act[i].S.Pos - act[j].S.Pos).Length;
                if (pen > 2e-3)
                {
                    Console.WriteLine($"OVERLAP after shot #{shot}: balls {act[i].Id},{act[j].Id} by {pen * 1000:F2} mm; shot az={sp.Azimuth:F5} speed={sp.Speed:F4} ox={sp.OffsetX:F3} oy={sp.OffsetY:F3}");
                    Console.WriteLine("positions before shot (after placement):");
                    for (int k = 0; k < beforePlace.Length; k++) Console.WriteLine($"  ball {k}: {beforePlace[k].Pos.X:R},{beforePlace[k].Pos.Y:R} active={beforePlace[k].Active}");
                    Console.WriteLine("final:");
                    foreach (var b in m.Sim.Balls) Console.WriteLine($"  ball {b.Id}: {b.S.Pos} {b.S.State}");
                    Console.WriteLine("events involving the two balls:");
                    foreach (var ev in m.Sim.Events.Skip(evStart).Where(e => e.BallA == act[i].Id || e.BallA == act[j].Id || e.BallB == act[i].Id || e.BallB == act[j].Id)) Console.WriteLine("  " + ev);
                    return;
                }
            }
        }
        Console.WriteLine("no overlap found in this game");
    }
}
