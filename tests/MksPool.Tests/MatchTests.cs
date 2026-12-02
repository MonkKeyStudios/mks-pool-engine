using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MksPool.Ai;
using MksPool.Core;
using MksPool.Rules;

public static class MatchTests
{
    /// <summary>Rule set's table-ball bookkeeping must always agree with the physics world.</summary>
    static string? Consistency(MatchController m)
    {
        var sim = m.Sim; double R = m.Physics.BallRadius; var t = m.Table;
        if (sim.Aborted) return "sim aborted";
        if (m.Rules.Id != "three-cushion")
            for (int id = 1; id < m.Rules.BallCount; id++)
            {
                bool inRules = m.Rules.OnTable.Contains(id), active = sim.Balls[id].Active;
                if (inRules != active) return $"ball {id}: rules say onTable={inRules} but sim active={active}";
            }
        foreach (var b in sim.Balls)
        {
            if (!b.Active) continue;
            if (double.IsNaN(b.S.Pos.X) || double.IsNaN(b.S.Pos.Y)) return $"ball {b.Id} NaN";
            if (!t.InsideRect(b.S.Pos, 1e-6)) return $"ball {b.Id} off the table at {b.S.Pos}";
        }
        var act = sim.Balls.Where(b => b.Active).ToList();
        for (int i = 0; i < act.Count; i++) for (int j = i + 1; j < act.Count; j++)
        {
            double pen = 2 * R - (act[i].S.Pos - act[j].S.Pos).Length;
            if (pen > 2e-3) return $"balls {act[i].Id},{act[j].Id} overlap {pen * 1000:F2} mm";
        }
        return null;
    }

    sealed record Stat(string Id, int Games, int Finished, int Shots, int Fouls, int Decisions, int Errors, double Seconds, Dictionary<string, int> Reasons);

    static Stat Play(string id, int games, int maxShots, Func<RuleSet> make)
    {
        int finished = 0, shots = 0, fouls = 0, decisions = 0, errors = 0; var reasons = new Dictionary<string, int>();
        var sw = Stopwatch.StartNew();
        for (int g = 0; g < games; g++)
        {
            var rules = make(); rules.StartingPlayer = g % 2;
            var m = new MatchController(rules, seed: 100 + g, trackOrientation: false);
            var bot = new SimpleBot(500 + g);
            int guard = 0;
            while (!m.GameOver && guard++ < maxShots)
            {
                ShotResult res;
                try { res = bot.PlayTurn(m); }
                catch (Exception ex) { errors++; Console.WriteLine($"        {id} game {g}: EXCEPTION {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}"); break; }
                if (!res.Accepted) { errors++; Console.WriteLine($"        {id} game {g}: rejected action: {res.Error} | turn: player {m.Turn.Player} call={m.Turn.Call} callable=[{string.Join(",", m.Turn.CallableBalls)}] onTable=[{string.Join(",", m.Rules.OnTable.OrderBy(x => x))}] anyFirst={m.Turn.AnyFirstContactLegal} bih={m.Turn.BallInHand} shot#{m.ShotCount}"); break; }
                if (res.Outcome != null) { if (res.Outcome.Foul) fouls++; if (res.Outcome.DecisionPending) decisions++; }
                var bad = Consistency(m);
                if (bad != null) { errors++; Console.WriteLine($"        {id} game {g} shot {guard}: INCONSISTENT: {bad}"); break; }
            }
            shots += m.ShotCount;
            if (m.GameOver) { finished++; string key = rules.EndReason ?? "?"; reasons[key] = reasons.GetValueOrDefault(key) + 1; }
        }
        return new Stat(id, games, finished, shots, fouls, decisions, errors, sw.Elapsed.TotalSeconds, reasons);
    }

    public static void Run()
    {
        Console.WriteLine("[full matches: SimpleBot vs SimpleBot on the real physics]");
        var plan = new (string id, int games, int maxShots, double minFinish, Func<RuleSet> make)[]
        {
            ("8-ball", 40, 600, 0.9, () => new EightBall()),
            ("8-ball (call all)", 20, 700, 0.8, () => new EightBall(new EightBallOptions { CallShot = CallRule.Always })),
            ("9-ball", 40, 600, 0.9, () => new RotationGame(RotationOptions.NineBall())),
            ("10-ball", 30, 700, 0.8, () => new RotationGame(RotationOptions.TenBall())),
            ("straight-pool (to 20)", 10, 800, 0.8, () => new StraightPool(new StraightPoolOptions { TargetScore = 20 })),
            ("one-pocket (to 3)", 20, 900, 0.8, () => new OnePocket(new OnePocketOptions { Target = 3 })),
            ("bank-pool (to 2)", 10, 1500, 0.5, () => new BankPool(new BankPoolOptions { Target = 2 })),
            ("three-cushion (to 2)", 20, 2000, 0.9, () => new ThreeCushion(new ThreeCushionOptions { Target = 2 })),
        };
        foreach (var (id, games, maxShots, minFinish, make) in plan)
        {
            var s = Play(id, games, maxShots, make);
            H.Check($"{id}: {s.Games} bot games, no errors/inconsistencies", s.Errors == 0, $"({s.Errors} errors)");
            H.Check($"{id}: at least {minFinish:P0} of games reach a result", s.Finished >= minFinish * s.Games, $"({s.Finished}/{s.Games} finished)");
            Console.WriteLine($"        {id}: {s.Shots} shots ({(double)s.Shots / Math.Max(1, s.Finished + (s.Games - s.Finished)):F0}/game), {s.Fouls} fouls, {s.Decisions} decisions, {s.Seconds:F1}s total");
            foreach (var kv in s.Reasons.OrderByDescending(k => k.Value).Take(4)) Console.WriteLine($"           {kv.Value,3} x {kv.Key}");
        }
    }
}
