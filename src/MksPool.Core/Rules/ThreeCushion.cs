using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public sealed class ThreeCushionOptions
{
    public int Target = 15;
    public int RequiredCushions = 3;
}

/// <summary>Three-cushion carom: your cue ball must touch both other balls and at least 3 cushions before touching the second one.</summary>
public sealed class ThreeCushion : RuleSet
{
    public readonly ThreeCushionOptions Options;
    public ThreeCushion(ThreeCushionOptions? o = null) { Options = o ?? new ThreeCushionOptions(); }
    public override string Id => "three-cushion";
    public override string Name => "Three-Cushion Billiards";
    public override int BallCount => 3;
    public override TableConfig CreateTableConfig() => new() { Length = 2.84, Width = 1.42, HasPockets = false };
    public override PhysicsParams CreatePhysics() => PhysicsParams.Carom();

    protected override RackLayout BuildRack()
    {
        _onTable.Clear(); _onTable.Add(0); _onTable.Add(1); _onTable.Add(2);
        var l = new RackLayout();
        l.Positions[2] = FootSpot;                      // red
        l.Positions[1] = HeadSpot;                      // yellow (player 2)
        l.Positions[0] = new Vec2(HeadSpot.X, -0.21);   // white (player 1)
        return l;
    }

    protected override TurnState BuildTurn(int player, BallInHand bih) => new()
    {
        Player = player, CueBall = player, BallInHand = BallInHand.None, IsBreak = _break, AnyFirstContactLegal = true,
        Prompt = $"{Options.RequiredCushions} cushions, then both balls"
    };

    public override ShotOutcome ProcessShot(ShotReport r, ShotDeclaration d)
    {
        int me = Turn.Player, opp = Opp(me);
        var o = Begin(me);
        _break = false;
        int rails = 0; var hit = new HashSet<int>(); bool point = false;
        foreach (var c in r.CueContacts)
        {
            if (c.IsRail) { rails++; continue; }
            hit.Add(c.Ball);
            if (hit.Count == 2) { point = rails >= Options.RequiredCushions; break; }
        }
        if (point)
        {
            Scores[me]++;
            o.Messages.Add($"Point! ({Scores[me]})");
            if (Scores[me] >= Options.Target) return EndGame(Seal(o, me, BallInHand.None), me, $"Player {me + 1} reached {Options.Target} points.");
            return Finish(o, me, BallInHand.None);
        }
        return Finish(o, opp, BallInHand.None);
    }
}
