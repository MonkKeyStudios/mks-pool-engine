using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public sealed class ShotResult
{
    public bool Accepted;
    public string? Error;
    public ShotReport? Report;
    public ShotOutcome? Outcome;
    /// <summary>Per-ball keyframes of the shot; evaluate at any time for rendering/replay.</summary>
    public Recording? Recording;
    public double Duration;
}

/// <summary>
/// Runs a game: owns the simulator and the rule set, validates inputs, plays shots through the physics,
/// feeds the resulting report to the rules and applies the outcome (respots, re-racks, ball in hand).
/// This is the single entry point a UI or AI talks to.
/// </summary>
public sealed class MatchController
{
    public RuleSet Rules { get; }
    public TableSpec Table { get; }
    public PhysicsParams Physics { get; }
    public PoolSimulator Sim { get; }
    public int ShotCount { get; private set; }
    public TurnState Turn => Rules.Turn;
    public bool GameOver => Rules.GameOver;
    readonly Random _rng;
    double R => Physics.BallRadius;

    public MatchController(RuleSet rules, int seed = 1, bool trackOrientation = true, TableSpec? table = null, PhysicsParams? physics = null)
    {
        Rules = rules; _rng = new Random(seed);
        Physics = physics ?? rules.CreatePhysics();
        Table = table ?? new TableSpec(rules.CreateTableConfig());
        Sim = new PoolSimulator(Table, Physics) { TrackOrientation = trackOrientation };
        for (int i = 0; i < rules.BallCount; i++) Sim.AddBall(Vec2.Zero);
        ApplyLayout(rules.NewGame(Table, Physics, _rng));
    }

    // ------------------------------------------------------------------ cue ball placement

    public bool CanPlaceCueBall(Vec2 p)
    {
        if (Turn.BallInHand == BallInHand.None) return false;
        if (Math.Abs(p.X) > Table.HalfL - R || Math.Abs(p.Y) > Table.HalfW - R) return false;
        if (Turn.BallInHand == BallInHand.BehindHeadString && p.X > Table.HeadSpot.X) return false;
        return IsFree(p, Turn.CueBall);
    }

    public bool PlaceCueBall(Vec2 p)
    {
        if (!CanPlaceCueBall(p)) return false;
        Sim.PlaceBall(Turn.CueBall, p);
        return true;
    }

    bool IsFree(Vec2 c, int ignore)
    {
        foreach (var b in Sim.Balls)
            if (b.Id != ignore && b.Active && (b.S.Pos - c).Length < 2 * R + 1e-4) return false;
        return true;
    }

    // ------------------------------------------------------------------ playing

    public ShotResult TakeShot(ShotParams shot, ShotDeclaration decl = default)
    {
        if (GameOver) return Fail("The game is over.");
        if (Turn.AwaitingDecision) return Fail("A decision is pending.");
        int cue = Turn.CueBall;
        if (!Sim.Balls[cue].Active) return Fail("Place the cue ball first.");
        if (!Rules.ValidateDeclaration(decl, out var err)) return Fail(err);

        Sim.BeginRecording();
        int start = Sim.Events.Count;
        Sim.Strike(cue, shot);
        Sim.RunUntilRest();
        if (Sim.Aborted) return Fail("Physics aborted: " + Sim.AbortReason);

        var report = ShotReport.Build(Sim.Events.Skip(start), cue);
        var outcome = Rules.ProcessShot(report, decl);
        Apply(outcome);
        ShotCount++;
        return new ShotResult { Accepted = true, Report = report, Outcome = outcome, Recording = Sim.Recording, Duration = Sim.Recording?.EndTime ?? 0 };
    }

    public ShotResult ResolveDecision(int id)
    {
        if (!Turn.AwaitingDecision) return Fail("No decision is pending.");
        var outcome = Rules.ResolveDecision(id);
        Apply(outcome);
        return new ShotResult { Accepted = true, Outcome = outcome };
    }

    static ShotResult Fail(string why) => new() { Accepted = false, Error = why };

    // ------------------------------------------------------------------ applying outcomes

    void Apply(ShotOutcome o)
    {
        if (o.Rerack != null) ApplyLayout(o.Rerack);
        foreach (var rs in o.Respots)
            Sim.PlaceBall(rs.Ball, FindFreeSpot(SpotPos(rs.Spot), rs.Ball));
        // a pocketed cue ball always needs to be re-placed by the next shooter
        int cue = Rules.Turn.CueBall;
        if (!Sim.Balls[cue].Active && !Rules.GameOver && Rules.Turn.BallInHand == BallInHand.None && !Rules.Turn.AwaitingDecision)
            Sim.PlaceBall(cue, FindFreeSpot(Table.HeadSpot, cue));
    }

    Vec2 SpotPos(SpotKind k) => k switch { SpotKind.FootSpot => Table.FootSpot, SpotKind.HeadSpot => Table.HeadSpot, _ => Vec2.Zero };

    void ApplyLayout(RackLayout layout)
    {
        foreach (var kv in layout.Positions) Sim.PlaceBall(kv.Key, kv.Value);
        if (!layout.KeepOthers) return;
        // balls that were kept but now overlap the new rack are moved to the head spot line
        foreach (var b in Sim.Balls)
        {
            if (!b.Active || layout.Positions.ContainsKey(b.Id)) continue;
            bool clash = layout.Positions.Any(kv => (kv.Value - b.S.Pos).Length < 2 * R + 2e-3);
            if (clash) Sim.PlaceBall(b.Id, FindFreeSpot(Table.HeadSpot, b.Id));
        }
    }

    /// <summary>Nearest free spot to a spot, searching toward the foot rail first, then back.</summary>
    Vec2 FindFreeSpot(Vec2 spot, int ball)
    {
        double step = 2 * R + 1e-3;
        for (int k = 0; k < 60; k++)
            foreach (int sign in k == 0 ? new[] { 1 } : new[] { 1, -1 })
            {
                var c = new Vec2(spot.X + sign * k * step, spot.Y);
                if (Math.Abs(c.X) <= Table.HalfL - R && IsFree(c, ball)) return c;
            }
        for (double y = -Table.HalfW + R; y <= Table.HalfW - R; y += step)
            for (double x = -Table.HalfL + R; x <= Table.HalfL - R; x += step)
                if (IsFree(new Vec2(x, y), ball)) return new Vec2(x, y);
        return spot;
    }
}
