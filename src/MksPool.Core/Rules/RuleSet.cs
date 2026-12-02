using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

/// <summary>
/// Base class for a pool game. A rule set is a small state machine: it is given a <see cref="ShotReport"/> after each
/// shot and decides fouls, scoring, who plays next, which balls to respot, re-racks, and the winner.
/// New games = new subclass; nothing else in the engine changes.
/// </summary>
public abstract class RuleSet
{
    public abstract string Id { get; }
    public abstract string Name { get; }
    public virtual int PlayerCount => 2;
    /// <summary>Total ball ids used (0..BallCount-1). Id 0 is the (first) cue ball.</summary>
    public abstract int BallCount { get; }
    public virtual TableConfig CreateTableConfig() => TableConfig.NineFoot();
    public virtual PhysicsParams CreatePhysics() => new();

    public int StartingPlayer;
    public int[] Scores { get; protected set; } = new int[2];
    public bool GameOver { get; protected set; }
    public int Winner { get; protected set; } = -1;
    public string? EndReason { get; protected set; }
    public TurnState Turn { get; protected set; } = new();
    public IReadOnlyCollection<int> OnTable => _onTable;

    protected readonly HashSet<int> _onTable = new();
    protected TableSpec _table = null!;
    protected PhysicsParams _p = null!;
    protected Random _rng = new(1);
    protected bool _break;
    protected string? _pending;
    protected int _pendingPlayer;

    protected double R => _p.BallRadius;
    protected static int Opp(int p) => 1 - p;

    // ------------------------------------------------------------------ lifecycle

    public RackLayout NewGame(TableSpec table, PhysicsParams p, Random rng)
    {
        _table = table; _p = p; _rng = rng;
        Scores = new int[PlayerCount]; GameOver = false; Winner = -1; EndReason = null; _pending = null;
        ResetGameState();
        var layout = BuildRack();
        _break = true;
        Turn = BuildTurn(StartingPlayer, BallInHand.None);
        return layout;
    }

    protected virtual void ResetGameState() { }
    /// <summary>Fresh full rack (all balls incl. cue ball(s)); must also refill _onTable.</summary>
    protected abstract RackLayout BuildRack();
    protected abstract TurnState BuildTurn(int player, BallInHand bih);
    public abstract ShotOutcome ProcessShot(ShotReport report, ShotDeclaration decl);

    // ------------------------------------------------------------------ decisions

    /// <summary>Resolve a pending decision (e.g. accept the table after an illegal break).</summary>
    public virtual ShotOutcome ResolveDecision(int id)
    {
        if (_pending != "illegal_break") throw new InvalidOperationException("No decision is pending.");
        if (!Turn.Decisions.Any(d => d.Id == id)) throw new ArgumentException("Not an available decision: " + id);
        int offender = _pendingPlayer, incoming = Opp(offender);
        _pending = null;
        var o = new ShotOutcome { Shooter = incoming };
        if (id == 0)
        {
            _break = false;
            o.Messages.Add("Table accepted.");
            return Finish(o, incoming, BallInHand.BehindHeadString);
        }
        o.Rerack = BuildRack(); _break = true;
        int breaker = id == 1 ? incoming : offender;
        o.Messages.Add(id == 1 ? "Re-rack: incoming player breaks." : "Re-rack: offending player breaks again.");
        return Finish(o, breaker, BallInHand.None);
    }

    protected ShotOutcome IllegalBreak(ShotOutcome o, int offender, IllegalBreakRule rule, string why, BallInHand bihOnFoul)
    {
        switch (rule)
        {
            case IllegalBreakRule.Foul:
                AddFoul(o, "illegal_break", why);
                return Finish(o, Opp(offender), bihOnFoul);
            case IllegalBreakRule.Rerack:
                o.Messages.Add(why + " Balls are re-racked.");
                o.Rerack = BuildRack(); _break = true;
                return Finish(o, offender, BallInHand.None);
            default:
                _pending = "illegal_break"; _pendingPlayer = offender; _break = false;
                AddFoul(o, "illegal_break", why);
                var t = BuildTurn(Opp(offender), BallInHand.None);
                t.Decisions.Add(new Decision(0, "Accept the table and shoot"));
                t.Decisions.Add(new Decision(1, "Re-rack, you break"));
                t.Decisions.Add(new Decision(2, "Re-rack, opponent breaks again"));
                t.Prompt = "Illegal break: choose how to proceed.";
                Turn = t; o.DecisionPending = true;
                return Seal(o, Opp(offender), BallInHand.None);
        }
    }

    // ------------------------------------------------------------------ declaration validation

    public virtual bool ValidateDeclaration(in ShotDeclaration d, out string error)
    {
        error = "";
        if (d.PushOut) { if (Turn.PushOutAllowed) return true; error = "Push out is not available now."; return false; }
        if (Turn.Call == CallMode.BallAndPocket)
        {
            if (!d.HasCall) { error = "This shot must be called (ball and pocket)."; return false; }
            if (!Turn.CallableBalls.Contains(d.Ball)) { error = $"Ball {d.Ball} cannot be called now."; return false; }
            if (d.Pocket < 0 || d.Pocket >= _table.Pockets.Length) { error = "Invalid pocket."; return false; }
        }
        return true;
    }

    // ------------------------------------------------------------------ helpers for subclasses

    protected static ShotOutcome Begin(int shooter) => new() { Shooter = shooter };

    protected void AddFoul(ShotOutcome o, string code, string msg) { o.Fouls.Add(new FoulInfo(code, msg)); o.Messages.Add("Foul: " + msg); }

    protected ShotOutcome Seal(ShotOutcome o, int next, BallInHand bih)
    {
        o.NextPlayer = next; o.BallInHand = bih; o.Scores = (int[])Scores.Clone();
        return o;
    }

    /// <summary>Normal end of shot: set next player and build their turn.</summary>
    protected ShotOutcome Finish(ShotOutcome o, int next, BallInHand bih)
    {
        Turn = BuildTurn(next, bih);
        return Seal(o, next, bih);
    }

    protected ShotOutcome EndGame(ShotOutcome o, int winner, string reason)
    {
        GameOver = true; Winner = winner; EndReason = reason;
        o.GameOver = true; o.Winner = winner; o.Reason = reason; o.Messages.Add(reason);
        Turn = new TurnState { Player = winner, CueBall = 0, Prompt = reason };
        return Seal(o, winner, BallInHand.None);
    }

    protected Vec2 HeadSpot => _table.HeadSpot;
    protected Vec2 FootSpot => _table.FootSpot;
}

/// <summary>Registry of built-in games.</summary>
public static class RuleSets
{
    public static readonly string[] Ids = { "8-ball", "9-ball", "10-ball", "straight-pool", "one-pocket", "bank-pool", "three-cushion" };
    public static RuleSet Create(string id) => id switch
    {
        "8-ball" => new EightBall(),
        "9-ball" => new RotationGame(RotationOptions.NineBall()),
        "10-ball" => new RotationGame(RotationOptions.TenBall()),
        "straight-pool" => new StraightPool(),
        "one-pocket" => new OnePocket(),
        "bank-pool" => new BankPool(),
        "three-cushion" => new ThreeCushion(),
        _ => throw new ArgumentException("Unknown game: " + id)
    };
}
