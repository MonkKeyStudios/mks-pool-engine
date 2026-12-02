using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public sealed class OnePocketOptions
{
    public int Target = 8;
    /// <summary>Each player's pocket (table pocket ids). Defaults to the two foot-end corners.</summary>
    public int[] Pockets = { 2, 3 };
    public BallInHand BallInHandAfterFoul = BallInHand.Anywhere;
    public int FoulPenalty = 1;
}

/// <summary>One-pocket: score by pocketing balls in your own pocket. Balls in your opponent's pocket count for them; balls in other pockets are spotted.</summary>
public sealed class OnePocket : RuleSet
{
    public readonly OnePocketOptions Options;
    public OnePocket(OnePocketOptions? o = null) { Options = o ?? new OnePocketOptions(); }
    public override string Id => "one-pocket";
    public override string Name => "One-Pocket";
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
        OwnPocket = Options.Pockets[player], Prompt = $"Score in pocket {Options.Pockets[player]}"
    };

    public override ShotOutcome ProcessShot(ShotReport r, ShotDeclaration d)
    {
        int me = Turn.Player, opp = Opp(me);
        var o = Begin(me);
        var pk = r.ObjectPocketed.ToList();
        _break = false;
        if (r.CuePocketed) AddFoul(o, "scratch", "Cue ball pocketed.");
        if (r.FirstContact < 0) AddFoul(o, "no_contact", "Cue ball hit no ball.");
        if (r.FirstContact >= 0 && !r.RailAfterContact && pk.Count == 0) AddFoul(o, "no_rail", "No ball reached a cushion after contact.");

        bool ownMade = false;
        foreach (var x in pk)
        {
            int owner = x.Pocket == Options.Pockets[0] ? 0 : x.Pocket == Options.Pockets[1] ? 1 : -1;
            if (owner < 0) { o.Respots.Add(new Respot(x.Ball, SpotKind.FootSpot)); o.Messages.Add($"Ball {x.Ball} pocketed in a neutral pocket: re-spotted."); continue; }
            Scores[owner]++; _onTable.Remove(x.Ball);
            if (owner == me) ownMade = true;
        }
        if (o.Foul) Scores[me] -= Options.FoulPenalty;

        for (int pl = 0; pl < 2; pl++)
            if (Scores[pl] >= Options.Target) return EndGame(Seal(o, pl, BallInHand.None), pl, $"Player {pl + 1} reached {Options.Target} balls.");
        if (o.Foul) return Finish(o, opp, Options.BallInHandAfterFoul);
        return Finish(o, ownMade ? me : opp, BallInHand.None);
    }
}
