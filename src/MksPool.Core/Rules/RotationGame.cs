using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public sealed class RotationOptions
{
    public int TopBall = 9;
    /// <summary>10-ball style: every shot after the break must call ball and pocket.</summary>
    public bool CallShots;
    public bool PushOut = true;
    public bool ThreeFoulRule = true;
    /// <summary>9-ball: pocketing the 9 on the break wins. 10-ball: it is spotted instead.</summary>
    public bool TopBallOnBreakWins = true;
    public IllegalBreakRule IllegalBreak = IllegalBreakRule.Decision;
    public BallInHand BallInHandAfterFoul = BallInHand.Anywhere;
    public BallInHand BallInHandAfterBreakScratch = BallInHand.Anywhere;
    public int BreakRails = 4;

    public static RotationOptions NineBall() => new();
    public static RotationOptions TenBall() => new() { TopBall = 10, CallShots = true, TopBallOnBreakWins = false };
}

/// <summary>9-ball and 10-ball (WPA rules): lowest ball first, push out, three consecutive fouls lose.</summary>
public sealed class RotationGame : RuleSet
{
    public readonly RotationOptions Options;
    readonly int[] _fouls = new int[2];
    bool _pushWindow;

    public RotationGame(RotationOptions? o = null) { Options = o ?? new RotationOptions(); }
    public override string Id => Options.TopBall == 9 ? "9-ball" : "10-ball";
    public override string Name => $"{Options.TopBall}-Ball";
    public override int BallCount => Options.TopBall + 1;
    int Top => Options.TopBall;
    public int ConsecutiveFouls(int player) => _fouls[player];

    protected override void ResetGameState() { _fouls[0] = _fouls[1] = 0; _pushWindow = false; }

    protected override RackLayout BuildRack()
    {
        _onTable.Clear(); for (int i = 1; i <= Top; i++) _onTable.Add(i);
        var layout = new RackLayout();
        layout.Positions[0] = HeadSpot;
        Vec2[] pos; int apex = 0, center;
        if (Top == 9) { pos = Racks.Diamond(FootSpot, R); center = 4; }
        else { pos = Racks.Triangle(FootSpot, 4, R); center = 4; }
        layout.Positions[1] = pos[apex]; layout.Positions[Top] = pos[center];
        var balls = Enumerable.Range(2, Top - 2).ToArray(); Racks.Shuffle(balls, _rng);
        var slots = Enumerable.Range(0, pos.Length).Where(i => i != apex && i != center).ToArray();
        for (int i = 0; i < slots.Length; i++) layout.Positions[balls[i]] = pos[slots[i]];
        return layout;
    }

    protected override TurnState BuildTurn(int player, BallInHand bih)
    {
        var t = new TurnState { Player = player, CueBall = 0, BallInHand = bih, IsBreak = _break };
        if (_onTable.Count == 0) return t;
        t.LegalFirstContacts = new List<int> { _onTable.Min() };
        if (_break) { t.Prompt = "Break"; return t; }
        if (Options.CallShots) { t.Call = CallMode.BallAndPocket; t.CallableBalls = _onTable.OrderBy(b => b).ToList(); }
        t.PushOutAllowed = Options.PushOut && _pushWindow;
        t.Prompt = $"Hit the {t.LegalFirstContacts[0]} first";
        return t;
    }

    public override ShotOutcome ProcessShot(ShotReport r, ShotDeclaration d)
    {
        int me = Turn.Player, opp = Opp(me);
        var o = Begin(me);
        var pk = r.ObjectPocketed.ToList();
        bool scratch = r.CuePocketed, breaking = _break;
        bool push = d.PushOut && Turn.PushOutAllowed;
        int lowest = _onTable.Min();
        bool topPocketed = pk.Any(x => x.Ball == Top);

        if (scratch) AddFoul(o, "scratch", "Cue ball pocketed.");
        if (r.FirstContact < 0) AddFoul(o, "no_contact", "Cue ball hit no ball.");
        else if (!push && r.FirstContact != lowest) AddFoul(o, "wrong_ball", $"Must hit the {lowest} first.");
        if (!breaking && !push && r.FirstContact >= 0 && !r.RailAfterContact && pk.Count == 0)
            AddFoul(o, "no_rail", "No ball reached a cushion after contact.");

        foreach (var x in pk) _onTable.Remove(x.Ball);
        bool windowWas = _pushWindow; _pushWindow = false;

        void SpotTop()
        {
            _onTable.Add(Top); o.Respots.Add(new Respot(Top, SpotKind.FootSpot));
            o.Messages.Add($"The {Top} is re-spotted.");
        }

        // ------------------------------------------------------------ break
        if (breaking)
        {
            _break = false;
            if (topPocketed && Options.TopBallOnBreakWins && !o.Foul) return EndGame(o, me, $"{Top}-ball pocketed on the break.");
            if (topPocketed) { SpotTop(); pk.RemoveAll(x => x.Ball == Top); }
            if (o.Foul) return FoulEnd(o, me, Options.BallInHandAfterBreakScratch);
            bool legal = pk.Count > 0 || r.BallsToRail.Count >= Options.BreakRails;
            if (!legal) return IllegalBreak(o, me, Options.IllegalBreak, $"Illegal break (needs a pocketed ball or {Options.BreakRails} balls to a cushion).", Options.BallInHandAfterFoul);
            _fouls[me] = 0;
            bool cont = pk.Count > 0;
            _pushWindow = !cont;
            return Finish(o, cont ? me : opp, BallInHand.None);
        }

        // ------------------------------------------------------------ push out
        if (push)
        {
            if (topPocketed) { SpotTop(); }
            if (o.Foul) return FoulEnd(o, me, Options.BallInHandAfterFoul);
            _fouls[me] = 0;
            _pending = "pushout"; _pendingPlayer = me;
            var t = BuildTurn(opp, BallInHand.None);
            t.PushOutAllowed = false;
            t.Decisions.Add(new Decision(0, "Play from here"));
            t.Decisions.Add(new Decision(1, "Pass the shot back"));
            t.Prompt = "Push out played: shoot or pass back?";
            Turn = t; o.DecisionPending = true;
            o.Messages.Add($"Player {me + 1} played a push out.");
            return Seal(o, opp, BallInHand.None);
        }

        // ------------------------------------------------------------ normal shot
        if (o.Foul)
        {
            if (topPocketed) SpotTop();
            return FoulEnd(o, me, Options.BallInHandAfterFoul);
        }
        _fouls[me] = 0;
        if (Options.CallShots)
        {
            bool calledMade = d.HasCall && pk.Any(x => x.Ball == d.Ball && x.Pocket == d.Pocket);
            if (calledMade && d.Ball == Top) return EndGame(o, me, $"{Top}-ball pocketed legally.");
            if (topPocketed) SpotTop();
            return Finish(o, calledMade ? me : opp, BallInHand.None);
        }
        if (topPocketed) return EndGame(o, me, $"{Top}-ball pocketed legally.");
        return Finish(o, pk.Count > 0 ? me : opp, BallInHand.None);
    }

    ShotOutcome FoulEnd(ShotOutcome o, int me, BallInHand bih)
    {
        _fouls[me]++;
        if (Options.ThreeFoulRule && _fouls[me] >= 3) return EndGame(o, Opp(me), "Three consecutive fouls.");
        if (Options.ThreeFoulRule && _fouls[me] == 2) o.Messages.Add($"Warning: player {me + 1} has two consecutive fouls.");
        return Finish(o, Opp(me), bih);
    }

    public override ShotOutcome ResolveDecision(int id)
    {
        if (_pending != "pushout") return base.ResolveDecision(id);
        if (!Turn.Decisions.Any(x => x.Id == id)) throw new ArgumentException("Not an available decision: " + id);
        int pusher = _pendingPlayer, incoming = Opp(pusher);
        _pending = null;
        var o = new ShotOutcome { Shooter = incoming };
        int next = id == 0 ? incoming : pusher;
        o.Messages.Add(id == 0 ? "Incoming player shoots from here." : "Shot passed back to the pusher.");
        return Finish(o, next, BallInHand.None);
    }
}
