using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
using MksPool.Rules;

public static class RuleTests
{
    // ---- helpers: hand-built shot reports
    static ShotReport Rep(int first, bool rail = true, int cue = 0, params (int ball, int pocket)[] pk)
    {
        var r = new ShotReport { CueBall = cue, FirstContact = first, RailAfterContact = rail };
        double t = 0.5; foreach (var (b, p) in pk) r.Pocketed.Add(new PocketedBall(b, p, t += 0.1));
        return r;
    }
    static ShotReport WithRails(this ShotReport r, int n) { for (int i = 1; i <= n; i++) r.BallsToRail.Add(100 + i); return r; }
    static T New<T>(T rs) where T : RuleSet { rs.NewGame(new TableSpec(rs.CreateTableConfig()), rs.CreatePhysics(), new Random(1)); return rs; }
    static ShotOutcome Shot(RuleSet g, ShotReport r, ShotDeclaration d = default) => g.ProcessShot(r, d);
    static ShotDeclaration C(int ball, int pocket) => ShotDeclaration.Call(ball, pocket);

    public static void Run()
    {
        EightBallTests(); RotationTests(); StraightPoolTests(); OnePocketTests(); BankTests(); ThreeCushionTests(); RackTests();
    }

    // =====================================================================================================
    static EightBall Open8(EightBallOptions? opt = null)
    {   // legal break, no pocket: turn passes to player 1 with an open table
        var g = New(new EightBall(opt));
        Shot(g, Rep(1).WithRails(5));
        return g;
    }
    static EightBall Solids8(EightBallOptions? opt = null)
    {   // player 1 (index 1) pockets ball 3: player 1 = solids, player 0 = stripes; player 1 to shoot again
        var g = Open8(opt);
        Shot(g, Rep(3, true, 0, (3, 2)), opt?.CallShot == CallRule.Always ? C(3, 2) : default);
        return g;
    }

    static void EightBallTests()
    {
        Console.WriteLine("[rules: 8-ball]");
        { var g = New(new EightBall()); var o = Shot(g, Rep(1).WithRails(5));
          H.Check("break: legal, no pocket -> turn passes, table open", !o.Foul && o.NextPlayer == 1 && g.TableOpen); }
        { var g = New(new EightBall()); var o = Shot(g, Rep(1, true, 0, (4, 2)).WithRails(2));
          H.Check("break: pocketing a ball -> shooter continues, table still open", !o.Foul && o.NextPlayer == 0 && g.TableOpen); }
        { var g = New(new EightBall()); var o = Shot(g, Rep(1, true, 0, (0, 3)).WithRails(5));
          H.Check("break scratch: foul, ball in hand behind the head string", o.Foul && o.NextPlayer == 1 && o.BallInHand == BallInHand.BehindHeadString); }
        { var g = New(new EightBall()); var o = Shot(g, Rep(1, true, 0, (8, 2)).WithRails(5));
          H.Check("8 on the break: re-spotted, game continues", !o.GameOver && o.Respots.Any(r => r.Ball == 8) && g.OnTable.Contains(8)); }
        { var g = New(new EightBall(new EightBallOptions { EightOnBreak = EightOnBreakRule.Win })); var o = Shot(g, Rep(1, true, 0, (8, 2)).WithRails(5));
          H.Check("8 on the break (win option): breaker wins", o.GameOver && o.Winner == 0); }
        { var g = New(new EightBall()); var o = Shot(g, Rep(1).WithRails(2));
          H.Check("illegal break: decision pending", o.DecisionPending && g.Turn.Decisions.Count == 3 && g.Turn.Player == 1);
          var o2 = g.ResolveDecision(0);
          H.Check("illegal break: accepting gives ball in hand behind the string", o2.NextPlayer == 1 && o2.BallInHand == BallInHand.BehindHeadString && !g.Turn.IsBreak);
          var g3 = New(new EightBall()); Shot(g3, Rep(1).WithRails(2)); var o3 = g3.ResolveDecision(2);
          H.Check("illegal break: re-rack with offender breaking again", o3.Rerack != null && o3.NextPlayer == 0 && g3.Turn.IsBreak && g3.OnTable.Count == 15); }
        { var g = Open8(); var o = Shot(g, Rep(8, true, 0));
          H.Check("open table: hitting the 8 first is a foul", o.Foul && o.Fouls[0].Code == "wrong_ball"); }
        { var g = Solids8(); 
          H.Check("first pocketed ball assigns groups (player 1 solids)", g.GroupOf(1) == Group.Solids && g.GroupOf(0) == Group.Stripes && g.Turn.Player == 1);
          var o = Shot(g, Rep(10, true, 0));
          H.Check("assigned: hitting opponent's ball first is a foul with ball in hand anywhere", o.Foul && o.NextPlayer == 0 && o.BallInHand == BallInHand.Anywhere); }
        { var g = Solids8(); var o = Shot(g, Rep(4, true, 0, (11, 1)));
          H.Check("pocketing only an opponent ball: no foul, turn passes", !o.Foul && o.NextPlayer == 0); }
        { var g = Solids8(); var o = Shot(g, Rep(4, true, 0, (4, 1), (12, 2)));
          H.Check("pocketing own and opponent ball: shooter continues", !o.Foul && o.NextPlayer == 1); }
        { var g = Solids8(); var o = Shot(g, Rep(4, true, 0, (4, 1), (0, 3)));
          H.Check("own ball pocketed but scratched: foul, turn passes", o.Foul && o.NextPlayer == 0); }
        { var g = Solids8(); var o = Shot(g, Rep(-1, false, 0));
          H.Check("no ball hit is a foul", o.Foul && o.Fouls.Any(f => f.Code == "no_contact")); }
        { var g = Solids8(); var o = Shot(g, Rep(4, false, 0));
          H.Check("no cushion after contact (and no pocket) is a foul", o.Foul && o.Fouls.Any(f => f.Code == "no_rail")); }
        { var g = Solids8(); var o = Shot(g, Rep(8, true, 0, (8, 5)));
          H.Check("8 pocketed early: loss", o.GameOver && o.Winner == 0); }
        {   // clear all solids for player 1 then win on the 8
            var g = Solids8(); int guard = 0;
            while (g.OnTable.Any(b => b >= 1 && b <= 7) && guard++ < 20) { int b = g.OnTable.First(x => x >= 1 && x <= 7); Shot(g, Rep(b, true, 0, (b, 1))); }
            H.Check("group cleared: must now hit the 8 first", g.Turn.LegalFirstContacts.SequenceEqual(new[] { 8 }) && g.Turn.Call == CallMode.BallAndPocket);
            H.Check("8-ball needs a call (declaration validation)", !g.ValidateDeclaration(default, out _) && g.ValidateDeclaration(C(8, 5), out _));
            var o = Shot(g, Rep(8, true, 0, (8, 5)), C(8, 5));
            H.Check("8 in the called pocket: win", o.GameOver && o.Winner == 1);
        }
        {
            var g = Solids8(); while (g.OnTable.Any(b => b >= 1 && b <= 7)) { int b = g.OnTable.First(x => x >= 1 && x <= 7); Shot(g, Rep(b, true, 0, (b, 1))); }
            var o = Shot(g, Rep(8, true, 0, (8, 4)), C(8, 5));
            H.Check("8 in the wrong pocket: loss", o.GameOver && o.Winner == 0);
        }
        {
            var g = Solids8(); while (g.OnTable.Any(b => b >= 1 && b <= 7)) { int b = g.OnTable.First(x => x >= 1 && x <= 7); Shot(g, Rep(b, true, 0, (b, 1))); }
            var o = Shot(g, Rep(8, true, 0, (8, 5), (0, 2)), C(8, 5));
            H.Check("8 pocketed with a scratch: loss", o.GameOver && o.Winner == 0);
        }
        {
            var g = Solids8(); while (g.OnTable.Count(b => b >= 1 && b <= 7) > 1) { int b = g.OnTable.First(x => x >= 1 && x <= 7); Shot(g, Rep(b, true, 0, (b, 1))); }
            int last = g.OnTable.First(x => x >= 1 && x <= 7);
            var o = Shot(g, Rep(last, true, 0, (last, 1), (8, 5)), C(8, 5));
            H.Check("last group ball and 8 on the same shot: loss", o.GameOver && o.Winner == 0);
        }
        {   // strict call-everything mode
            var opt = new EightBallOptions { CallShot = CallRule.Always };
            var g = Open8(opt);
            H.Check("call-all mode: shot must be called", !g.ValidateDeclaration(default, out _) && g.ValidateDeclaration(C(3, 2), out _));
            var o = Shot(g, Rep(3, true, 0, (3, 4)), C(3, 2));
            H.Check("call-all: ball in the wrong pocket does not assign groups", !o.Foul && g.TableOpen && o.NextPlayer == 0);
            var g2 = Solids8(opt);
            var o2 = Shot(g2, Rep(4, true, 0, (4, 1), (5, 2)), C(4, 1));
            H.Check("call-all: called ball made, shooter continues", o2.NextPlayer == 1);
            var o3 = Shot(g2, Rep(4, true, 0, (6, 2)), C(6, 3));
            H.Check("call-all: called ball in wrong pocket, turn passes", o3.NextPlayer == 0);
        }
    }

    // =====================================================================================================
    static void RotationTests()
    {
        Console.WriteLine("[rules: 9-ball / 10-ball]");
        { var g = New(new RotationGame(RotationOptions.NineBall())); var o = Shot(g, Rep(1, true, 0, (9, 2)).WithRails(1));
          H.Check("9-ball: 9 on the break wins", o.GameOver && o.Winner == 0); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); var o = Shot(g, Rep(1, true, 0, (5, 2)).WithRails(2));
          H.Check("9-ball: legal break pocketing a ball continues", !o.Foul && o.NextPlayer == 0); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); var o = Shot(g, Rep(1, true, 0, (9, 2), (0, 3)).WithRails(5));
          H.Check("9 on break with scratch: 9 re-spotted, ball in hand", !o.GameOver && o.Foul && g.OnTable.Contains(9) && o.BallInHand == BallInHand.Anywhere); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); Shot(g, Rep(1).WithRails(5));
          var o = Shot(g, Rep(3, true, 0));
          H.Check("9-ball: not hitting the lowest ball first is a foul", o.Foul && o.Fouls[0].Code == "wrong_ball" && o.BallInHand == BallInHand.Anywhere); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); Shot(g, Rep(1).WithRails(5));
          var o = Shot(g, Rep(1, true, 0, (4, 1)));
          H.Check("9-ball: lowest ball first then pocketing any ball: continue, no foul", !o.Foul && o.NextPlayer == 1);
          H.Check("9-ball: next legal ball is the new lowest", g.Turn.LegalFirstContacts.SequenceEqual(new[] { 1 })); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); Shot(g, Rep(1).WithRails(5));
          var o = Shot(g, Rep(1, true, 0, (9, 1)));
          H.Check("9-ball: combination pocketing the 9 wins", o.GameOver && o.Winner == 1); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); Shot(g, Rep(1).WithRails(5));
          var o = Shot(g, Rep(1, true, 0, (9, 1), (0, 2)));
          H.Check("9 pocketed on a foul: re-spotted, no win", !o.GameOver && g.OnTable.Contains(9) && o.Respots.Any(r => r.Ball == 9)); }
        { var g = New(new RotationGame(RotationOptions.NineBall())); Shot(g, Rep(1).WithRails(5));
          var o = Shot(g, Rep(1, false, 0));
          H.Check("9-ball: no pocket and no cushion after contact: foul", o.Foul && o.Fouls.Any(f => f.Code == "no_rail")); }
        {   // three consecutive fouls
            var g = New(new RotationGame(RotationOptions.NineBall()));
            Shot(g, Rep(1, true, 0, (0, 3)).WithRails(5));                // P0 foul 1
            Shot(g, Rep(5, true, 0));                                      // P1 foul 1
            Shot(g, Rep(5, true, 0));                                      // P0 foul 2
            var warn = Shot(g, Rep(5, true, 0));                           // P1 foul 2
            var end = Shot(g, Rep(5, true, 0));                            // P0 foul 3
            H.Check("three consecutive fouls lose the game", end.GameOver && end.Winner == 1, $"({end.Reason})");
            H.Check("two fouls produce a warning", warn.Messages.Any(m => m.Contains("two consecutive")) || g.ConsecutiveFouls(1) == 2); }
        { var g = New(new RotationGame(RotationOptions.NineBall()));
          Shot(g, Rep(1).WithRails(5));                                    // P0 legal break, no pocket
          H.Check("push out is available on the shot after the break", g.Turn.PushOutAllowed && g.Turn.Player == 1);
          var o = Shot(g, Rep(6, false, 0), ShotDeclaration.Push());
          H.Check("push out: no first-contact or cushion requirement, decision pending", !o.Foul && o.DecisionPending && g.Turn.Decisions.Count == 2);
          var back = g.ResolveDecision(1);
          H.Check("push out: passing the shot back returns it to the pusher", back.NextPlayer == 1 && g.Turn.Player == 1 && !g.Turn.AwaitingDecision);
          H.Check("push out is only allowed once", !g.Turn.PushOutAllowed);
          var g2 = New(new RotationGame(RotationOptions.NineBall())); Shot(g2, Rep(1).WithRails(5)); Shot(g2, Rep(6, false, 0), ShotDeclaration.Push());
          var take = g2.ResolveDecision(0);
          H.Check("push out: incoming player may shoot from here", take.NextPlayer == 0 && g2.Turn.Player == 0); }
        {   // 10-ball: called shots
            var g = New(new RotationGame(RotationOptions.TenBall()));
            Shot(g, Rep(1).WithRails(5));
            H.Check("10-ball: shots must be called", g.Turn.Call == CallMode.BallAndPocket && !g.ValidateDeclaration(default, out _));
            var o = Shot(g, Rep(1, true, 0, (1, 2)), C(1, 2));
            H.Check("10-ball: called ball made, continue", o.NextPlayer == 1 && !o.Foul);
            var o2 = Shot(g, Rep(2, true, 0, (3, 4)), C(2, 1));
            H.Check("10-ball: uncalled ball made, turn passes", o2.NextPlayer == 0 && !o2.Foul);
            var o3 = Shot(g, Rep(2, true, 0, (10, 4), (2, 1)), C(2, 1));
            H.Check("10-ball: uncalled 10 is re-spotted", g.OnTable.Contains(10) && o3.Respots.Any(r => r.Ball == 10) && !o3.GameOver);
            var g2 = New(new RotationGame(RotationOptions.TenBall())); Shot(g2, Rep(1).WithRails(5));
            var o4 = Shot(g2, Rep(1, true, 0, (10, 1)), C(10, 1));
            H.Check("10-ball: called 10 pocketed legally wins", o4.GameOver && o4.Winner == 1); }
        { var g = New(new RotationGame(RotationOptions.TenBall())); var o = Shot(g, Rep(1, true, 0, (10, 2)).WithRails(5));
          H.Check("10-ball: 10 on the break is spotted, not a win", !o.GameOver && o.Respots.Any(r => r.Ball == 10)); }
    }

    // =====================================================================================================
    static StraightPool Straight(StraightPoolOptions? o = null)
    {   // safe legal break by P0 (no pocket): P1 to shoot
        var g = New(new StraightPool(o));
        var r = Rep(1, true, 0).WithRails(2); r.CueContacts.Add(new CueContact(true, -1, 1));
        Shot(g, r, C(1, 2));
        return g;
    }
    static void StraightPoolTests()
    {
        Console.WriteLine("[rules: straight pool]");
        { var g = Straight(); H.Check("break: a safe legal break passes the turn without penalty", g.Scores[0] == 0 && g.Turn.Player == 1 && !g.Turn.IsBreak); }
        { var g = New(new StraightPool()); var o = Shot(g, Rep(1, true, 0), C(1, 2));
          H.Check("break: illegal break costs 2 points and offers a decision", g.Scores[0] == -2 && o.DecisionPending && g.Turn.Decisions.Select(d => d.Id).SequenceEqual(new[] { 0, 2 })); }
        { var g = Straight(); var o = Shot(g, Rep(3, true, 0, (3, 1)), C(3, 1));
          H.Check("called ball made: +1 and shooter continues", g.Scores[1] == 1 && o.NextPlayer == 1 && !g.OnTable.Contains(3)); }
        { var g = Straight(); var o = Shot(g, Rep(3, true, 0, (3, 1), (7, 2)), C(3, 1));
          H.Check("extra ball pocketed on a made call also scores", g.Scores[1] == 2); }
        { var g = Straight(); var o = Shot(g, Rep(3, true, 0, (7, 2)), C(3, 1));
          H.Check("called ball missed, other ball dropped: no score, ball re-spotted, turn passes", g.Scores[1] == 0 && g.OnTable.Contains(7) && o.Respots.Any(r => r.Ball == 7) && o.NextPlayer == 0); }
        { var g = Straight(); var o = Shot(g, Rep(3, true, 0, (3, 1), (0, 2)), C(3, 1));
          H.Check("scratch: -1, pocketed ball re-spotted, ball in hand behind the string", g.Scores[1] == -1 && o.Respots.Any(r => r.Ball == 3) && o.BallInHand == BallInHand.BehindHeadString); }
        {   // three consecutive fouls: -1 each, then -15 and re-rack
            var g = Straight();
            Shot(g, Rep(3, false, 0), C(3, 1));   // P1 foul 1 (no rail)
            Shot(g, Rep(3, false, 0), C(3, 1));   // P0 foul 1
            Shot(g, Rep(3, false, 0), C(3, 1));   // P1 foul 2
            Shot(g, Rep(3, false, 0), C(3, 1));   // P0 foul 2
            var o = Shot(g, Rep(3, false, 0), C(3, 1)); // P1 foul 3
            H.Check("three consecutive fouls: -16 total and a full re-rack with the offender breaking", g.Scores[1] == -3 - 15 && o.Rerack != null && o.NextPlayer == 1 && g.Turn.IsBreak, $"(score {g.Scores[1]})"); }
        {   // re-rack with one ball left
            var g = Straight(); ShotOutcome? last = null;
            for (int b = 1; b <= 14; b++) last = Shot(g, Rep(b, true, 0, (b, 1)), C(b, 1));
            H.Check("score of 14", g.Scores[1] == 14);
            H.Check("one ball left: 14 balls re-racked, apex empty, play continues", last!.Rerack is { KeepOthers: true } rr && rr.Positions.Count == 14 && g.OnTable.Count == 15 && last.NextPlayer == 1); }
        { var g = Straight(new StraightPoolOptions { TargetScore = 3 }); ShotOutcome? o = null;
          for (int b = 1; b <= 3; b++) o = Shot(g, Rep(b, true, 0, (b, 1)), C(b, 1));
          H.Check("reaching the target score wins", o!.GameOver && o.Winner == 1); }
    }

    // =====================================================================================================
    static void OnePocketTests()
    {
        Console.WriteLine("[rules: one-pocket]");
        { var g = New(new OnePocket()); var o = Shot(g, Rep(1, true, 0, (4, 2)));
          H.Check("ball in own pocket scores and shooter continues", g.Scores[0] == 1 && o.NextPlayer == 0); }
        { var g = New(new OnePocket()); var o = Shot(g, Rep(1, true, 0, (4, 3)));
          H.Check("ball in the opponent's pocket scores for the opponent; turn passes", g.Scores[1] == 1 && g.Scores[0] == 0 && o.NextPlayer == 1); }
        { var g = New(new OnePocket()); var o = Shot(g, Rep(1, true, 0, (4, 0)));
          H.Check("ball in a neutral pocket is re-spotted, no score", g.Scores.All(s => s == 0) && o.Respots.Any(r => r.Ball == 4) && g.OnTable.Contains(4)); }
        { var g = New(new OnePocket()); var o = Shot(g, Rep(1, true, 0, (0, 2)));
          H.Check("scratch: -1 and ball in hand for the opponent", g.Scores[0] == -1 && o.NextPlayer == 1 && o.BallInHand == BallInHand.Anywhere); }
        { var g = New(new OnePocket(new OnePocketOptions { Target = 2 })); Shot(g, Rep(1, true, 0, (4, 2))); var o = Shot(g, Rep(1, true, 0, (5, 2)));
          H.Check("reaching the target wins", o.GameOver && o.Winner == 0); }
    }

    static void BankTests()
    {
        Console.WriteLine("[rules: bank pool]");
        SimEvent E(double t, SimEventKind k, int a, int b = -1) => new(t, k, a, b, 0, 1.0, Vec2.Zero);
        var tbl = TableSpec.NineFoot();
        { var g = New(new BankPool());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 5), E(0.3, SimEventKind.Rail, 5), E(0.5, SimEventKind.Pocket, 5, 2) }, 0);
          var o = Shot(g, r, C(5, 2));
          H.Check("legal bank scores 1 and continues", g.Scores[0] == 1 && o.NextPlayer == 0 && !g.OnTable.Contains(5)); }
        { var g = New(new BankPool());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 5), E(0.5, SimEventKind.Pocket, 5, 2) }, 0);
          var o = Shot(g, r, C(5, 2));
          H.Check("straight-in shot is not a bank: ball re-spotted, turn passes", g.Scores[0] == 0 && g.OnTable.Contains(5) && o.NextPlayer == 1); }
        { var g = New(new BankPool());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 5), E(0.2, SimEventKind.BallBall, 5, 7), E(0.3, SimEventKind.Rail, 5), E(0.5, SimEventKind.Pocket, 5, 2) }, 0);
          Shot(g, r, C(5, 2));
          H.Check("called ball touching another ball is not a legal bank", g.Scores[0] == 0); }
        { var g = New(new BankPool(new BankPoolOptions { Target = 99 })); ShotOutcome? o = null;
          for (int b = 1; b <= 15; b++)
          { var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, b), E(0.3, SimEventKind.Rail, b), E(0.5, SimEventKind.Pocket, b, 2) }, 0); o = Shot(g, r, C(b, 2)); }
          H.Check("table cleared before the target: higher score wins", o!.GameOver && o.Winner == 0 && g.Scores[0] == 15); }
        { var g = New(new BankPool());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 7) }, 0);
          var o = Shot(g, r, C(5, 2));
          H.Check("hitting a ball other than the called one first is a foul (-1)", o.Foul && g.Scores[0] == -1); }
    }

    static void ThreeCushionTests()
    {
        Console.WriteLine("[rules: three-cushion]");
        SimEvent E(double t, SimEventKind k, int a, int b = -1) => new(t, k, a, b, 0, 1.0, Vec2.Zero);
        { var g = New(new ThreeCushion());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 2), E(0.2, SimEventKind.Rail, 0), E(0.3, SimEventKind.Rail, 0), E(0.4, SimEventKind.Rail, 0), E(0.5, SimEventKind.BallBall, 0, 1) }, 0);
          var o = Shot(g, r);
          H.Check("ball, 3 cushions, ball: point, shooter continues", g.Scores[0] == 1 && o.NextPlayer == 0); }
        { var g = New(new ThreeCushion());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.Rail, 0), E(0.2, SimEventKind.Rail, 0), E(0.3, SimEventKind.Rail, 0), E(0.4, SimEventKind.BallBall, 0, 2), E(0.5, SimEventKind.BallBall, 0, 1) }, 0);
          H.Check("3 cushions before the first ball also counts", Shot(g, r).NextPlayer == 0 && g.Scores[0] == 1); }
        { var g = New(new ThreeCushion());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 2), E(0.2, SimEventKind.Rail, 0), E(0.3, SimEventKind.Rail, 0), E(0.4, SimEventKind.BallBall, 0, 1) }, 0);
          var o = Shot(g, r);
          H.Check("only 2 cushions before the second ball: no point, turn passes", g.Scores[0] == 0 && o.NextPlayer == 1); }
        { var g = New(new ThreeCushion());
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.BallBall, 0, 2), E(0.2, SimEventKind.Rail, 0), E(0.3, SimEventKind.Rail, 0), E(0.4, SimEventKind.Rail, 0), E(0.5, SimEventKind.Rail, 0) }, 0);
          H.Check("never touching the second ball: no point", Shot(g, r).NextPlayer == 1 && g.Scores[0] == 0); }
        { var g = New(new ThreeCushion()); Shot(g, ShotReport.Build(Array.Empty<SimEvent>(), 0));
          H.Check("players alternate their own cue balls (0 then 1)", g.Turn.Player == 1 && g.Turn.CueBall == 1);
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.Rail, 1), E(0.2, SimEventKind.Rail, 1), E(0.3, SimEventKind.Rail, 1), E(0.4, SimEventKind.BallBall, 1, 2), E(0.5, SimEventKind.BallBall, 1, 0) }, 1);
          Shot(g, r); H.Check("second player scores with the yellow ball", g.Scores[1] == 1); }
        { var g = New(new ThreeCushion(new ThreeCushionOptions { Target = 1 }));
          var r = ShotReport.Build(new[] { E(0.1, SimEventKind.Rail, 0), E(0.2, SimEventKind.Rail, 0), E(0.3, SimEventKind.Rail, 0), E(0.4, SimEventKind.BallBall, 0, 2), E(0.5, SimEventKind.BallBall, 0, 1) }, 0);
          var o = Shot(g, r); H.Check("reaching the target wins", o.GameOver && o.Winner == 0); }
    }

    static void RackTests()
    {
        Console.WriteLine("[rules: racks]");
        foreach (var id in new[] { "8-ball", "9-ball", "10-ball", "straight-pool", "one-pocket", "bank-pool", "three-cushion" })
        {
            var rs = RuleSets.Create(id); var t = new TableSpec(rs.CreateTableConfig()); var p = rs.CreatePhysics();
            var l = rs.NewGame(t, p, new Random(5));
            var pts = l.Positions.Values.ToList(); double R = p.BallRadius; double minD = double.MaxValue;
            for (int i = 0; i < pts.Count; i++) for (int j = i + 1; j < pts.Count; j++) minD = Math.Min(minD, (pts[i] - pts[j]).Length);
            bool inside = pts.All(q => Math.Abs(q.X) <= t.HalfL - R + 1e-9 && Math.Abs(q.Y) <= t.HalfW - R + 1e-9);
            H.Check($"{id}: rack has {rs.BallCount} balls, no overlaps, all on the table", l.Positions.Count == rs.BallCount && minD >= 2 * R - 1e-9 && inside, $"(min gap {minD * 1000:F3} mm vs {2 * R * 1000:F3})");
        }
        { var rs = new EightBall(); var l = rs.NewGame(TableSpec.NineFoot(), new PhysicsParams(), new Random(3));
          var t = TableSpec.NineFoot(); var pos = Racks.Triangle(t.FootSpot, 5, 0.028575);
          bool eightCentre = (l.Positions[8] - pos[4]).Length < 1e-12;
          bool cornersMixed = ((l.Positions.First(kv => (kv.Value - pos[10]).Length < 1e-12).Key is >= 1 and <= 7) != (l.Positions.First(kv => (kv.Value - pos[14]).Length < 1e-12).Key is >= 1 and <= 7));
          H.Check("8-ball rack: 8 in the centre, one solid and one stripe in the back corners", eightCentre && cornersMixed); }
        { var rs = new RotationGame(RotationOptions.NineBall()); var l = rs.NewGame(TableSpec.NineFoot(), new PhysicsParams(), new Random(3));
          var t = TableSpec.NineFoot();
          H.Check("9-ball rack: 1 at the apex on the foot spot, 9 in the centre", (l.Positions[1] - t.FootSpot).Length < 1e-12 && Math.Abs(l.Positions[9].Y) < 1e-12 && l.Positions[9].X > l.Positions[1].X); }
    }
}
