using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public sealed class BankPoolOptions
{
    public int Target = 8;
    public int FoulPenalty = 1;
}

/// <summary>Bank pool: call ball and pocket; the called ball must hit a cushion first and touch no other ball. A legal bank scores 1.</summary>
public sealed class BankPool : RuleSet
{
    public readonly BankPoolOptions Options;
    public BankPool(BankPoolOptions? o = null) { Options = o ?? new BankPoolOptions(); }
    public override string Id => "bank-pool";
    public override string Name => "Bank Pool";
    public override int BallCount => 16;

    protected override RackLayout BuildRack()
    {
        _onTable.Clear(); for (int i = 1; i <= 15; i++) _onTable.Add(i);
        var pos = Racks.Triangle(FootSpot, 5, R);
        var balls = Enumerable.Range(1, 15).ToArray(); Racks.Shuffle(balls, _rng);
        var l = new RackLayout(); l.Positions[0] = HeadSpot;
        for (int i = 0; i < 15; i++) l.Positions[balls[i]] = pos[i];
        return l;
    }

    protected override TurnState BuildTurn(int player, BallInHand bih) => new()
    {
        Player = player, CueBall = 0, BallInHand = bih, IsBreak = _break, AnyFirstContactLegal = true,
        Call = CallMode.BallAndPocket, CallableBalls = _onTable.OrderBy(b => b).ToList(), Prompt = "Call a bank shot"
    };

    static bool IsBank(ShotReport r, int ball, double pocketTime)
    {
        int rails = 0;
        foreach (var e in r.Events)
        {
            if (e.Time > pocketTime) break;
            if ((e.Kind == SimEventKind.Rail || e.Kind == SimEventKind.Jaw) && e.BallA == ball) rails++;
            if (e.Kind == SimEventKind.BallBall && (e.BallA == ball || e.BallB == ball))
            {
                int other = e.BallA == ball ? e.BallB : e.BallA;
                if (other != r.CueBall || rails > 0) return false;
            }
        }
        return rails >= 1;
    }

    public override ShotOutcome ProcessShot(ShotReport r, ShotDeclaration d)
    {
        int me = Turn.Player, opp = Opp(me);
        var o = Begin(me);
        var pk = r.ObjectPocketed.ToList();
        bool scratch = r.CuePocketed;
        _break = false;
        if (scratch) AddFoul(o, "scratch", "Cue ball pocketed.");
        if (r.FirstContact < 0) AddFoul(o, "no_contact", "Cue ball hit no ball.");
        else if (d.HasCall && r.FirstContact != d.Ball) AddFoul(o, "wrong_ball", "The called ball must be hit first.");

        PocketedBall? made = null;
        if (d.HasCall) foreach (var x in pk) if (x.Ball == d.Ball && x.Pocket == d.Pocket) { made = x; break; }
        bool legal = made is { } m && !o.Foul && IsBank(r, d.Ball, m.Time);

        if (legal)
        {
            Scores[me]++; _onTable.Remove(d.Ball);
            foreach (var x in pk) if (x.Ball != d.Ball) o.Respots.Add(new Respot(x.Ball, SpotKind.FootSpot));
            if (Scores[me] >= Options.Target) return EndGame(Seal(o, me, BallInHand.None), me, $"Reached {Options.Target} banks.");
            if (_onTable.Count == 0)
            {
                // table cleared before anyone reached the target: higher score wins, a tie re-racks
                if (Scores[0] != Scores[1]) { int w = Scores[0] > Scores[1] ? 0 : 1; return EndGame(Seal(o, w, BallInHand.None), w, "Table cleared: higher score wins."); }
                o.Messages.Add("Table cleared with the score tied: re-racked.");
                o.Rerack = BuildRack(); _break = true;
            }
            return Finish(o, me, BallInHand.None);
        }
        foreach (var x in pk) o.Respots.Add(new Respot(x.Ball, SpotKind.FootSpot));
        if (o.Foul)
        {
            Scores[me] -= Options.FoulPenalty;
            return Finish(o, opp, scratch ? BallInHand.BehindHeadString : BallInHand.None);
        }
        if (made != null) o.Messages.Add("Called ball pocketed but it was not a bank: re-spotted.");
        return Finish(o, opp, BallInHand.None);
    }
}
