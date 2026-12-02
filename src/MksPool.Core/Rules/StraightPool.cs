using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public sealed class StraightPoolOptions
{
    public int TargetScore = 100;
    public int FoulPenalty = 1;
    public int BreakFoulPenalty = 2;
    public int ThreeFoulPenalty = 15;
}

/// <summary>
/// 14.1 continuous. Every shot is called (ball + pocket). Each ball pocketed on a successful called shot scores 1.
/// Fouls cost points; three consecutive fouls cost 16 and force a full re-rack. When one ball remains the other
/// fourteen are re-racked and play continues.
/// </summary>
public sealed class StraightPool : RuleSet
{
    public readonly StraightPoolOptions Options;
    readonly int[] _fouls = new int[2];
    public StraightPool(StraightPoolOptions? o = null) { Options = o ?? new StraightPoolOptions(); }
    public override string Id => "straight-pool";
    public override string Name => "Straight Pool (14.1)";
    public override int BallCount => 16;
    protected override void ResetGameState() { _fouls[0] = _fouls[1] = 0; }

    protected override RackLayout BuildRack()
    {
        _onTable.Clear(); for (int i = 1; i <= 15; i++) _onTable.Add(i);
        var pos = Racks.Triangle(FootSpot, 5, R);
        var balls = Enumerable.Range(1, 15).ToArray(); Racks.Shuffle(balls, _rng);
        var l = new RackLayout(); l.Positions[0] = HeadSpot;
        for (int i = 0; i < 15; i++) l.Positions[balls[i]] = pos[i];
        return l;
    }

    protected override TurnState BuildTurn(int player, BallInHand bih)
    {
        var t = new TurnState { Player = player, CueBall = 0, BallInHand = bih, IsBreak = _break, AnyFirstContactLegal = true };
        t.Call = CallMode.BallAndPocket; t.CallableBalls = _onTable.OrderBy(b => b).ToList();
        t.Prompt = _break ? "Break (call a ball, or play a safe break)" : "Call ball and pocket";
        return t;
    }

    /// <summary>Re-rack the balls that are not the remaining one, leaving the apex empty.</summary>
    RackLayout PartialRack()
    {
        var remaining = _onTable.ToList();
        var pos = Racks.Triangle(FootSpot, 5, R);
        var l = new RackLayout { KeepOthers = true };
        var ids = Enumerable.Range(1, 15).Where(i => !remaining.Contains(i)).ToList();
        int start = remaining.Count == 1 ? 1 : 0;
        for (int i = 0; i < ids.Count && start + i < pos.Length; i++) l.Positions[ids[i]] = pos[start + i];
        _onTable.Clear(); for (int i = 1; i <= 15; i++) _onTable.Add(i);
        return l;
    }

    public override ShotOutcome ProcessShot(ShotReport r, ShotDeclaration d)
    {
        int me = Turn.Player, opp = Opp(me);
        var o = Begin(me);
        var pk = r.ObjectPocketed.ToList();
        bool scratch = r.CuePocketed, breaking = _break;
        bool calledMade = d.HasCall && pk.Any(x => x.Ball == d.Ball && x.Pocket == d.Pocket);

        if (scratch) AddFoul(o, "scratch", "Cue ball pocketed.");
        if (r.FirstContact < 0) AddFoul(o, "no_contact", "Cue ball hit no ball.");
        if (!breaking && r.FirstContact >= 0 && !r.RailAfterContact && pk.Count == 0)
            AddFoul(o, "no_rail", "No ball reached a cushion after contact.");

        if (breaking)
        {
            _break = false;
            bool safe = r.CueContacts.Any(c => c.IsRail);
            bool legal = !o.Foul && r.BallsToRail.Count >= 2 && (calledMade || safe);
            if (!legal)
            {
                if (!o.Foul) AddFoul(o, "illegal_break", "Illegal break shot.");
                Scores[me] -= Options.BreakFoulPenalty;
                foreach (var x in pk) o.Respots.Add(new Respot(x.Ball, SpotKind.FootSpot));
                _pending = "illegal_break"; _pendingPlayer = me;
                var t = BuildTurn(opp, BallInHand.None);
                t.Decisions.Add(new Decision(0, "Accept the table and shoot"));
                t.Decisions.Add(new Decision(2, "Force the offender to break again"));
                t.Prompt = "Break foul: choose how to proceed.";
                Turn = t; o.DecisionPending = true;
                return Seal(o, opp, BallInHand.None);
            }
        }

        int next; BallInHand bih = BallInHand.None;
        if (o.Foul)
        {
            Scores[me] -= Options.FoulPenalty; _fouls[me]++;
            foreach (var x in pk) o.Respots.Add(new Respot(x.Ball, SpotKind.FootSpot));
            if (_fouls[me] >= 3)
            {
                Scores[me] -= Options.ThreeFoulPenalty; _fouls[me] = 0;
                o.Messages.Add("Three consecutive fouls: -15 and a full re-rack.");
                o.Rerack = BuildRack(); _break = true;
                return Finish(o, me, BallInHand.None);
            }
            next = opp; bih = scratch ? BallInHand.BehindHeadString : BallInHand.None;
        }
        else
        {
            _fouls[me] = 0;
            if (calledMade)
            {
                Scores[me] += pk.Count;
                foreach (var x in pk) _onTable.Remove(x.Ball);
                next = me;
            }
            else
            {
                foreach (var x in pk) o.Respots.Add(new Respot(x.Ball, SpotKind.FootSpot));
                next = opp;
            }
        }

        if (Scores[me] >= Options.TargetScore) return EndGame(Seal(o, me, BallInHand.None), me, $"Reached {Options.TargetScore} points.");
        if (_onTable.Count <= 1)
        {
            o.Rerack = PartialRack();
            o.Messages.Add("Fourteen balls re-racked.");
        }
        return Finish(o, next, bih);
    }
}
