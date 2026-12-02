using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
using MksPool.Rules;
namespace MksPool.Ai;

/// <summary>
/// Deliberately simple player: finds a clear ghost-ball shot (direct, or bank for bank pool), adds aim noise, falls back
/// to a plain hit. Good enough to play complete games of every rule set; the foundation for the real AI.
/// </summary>
public sealed class SimpleBot
{
    readonly Random _rng;
    public double AimNoiseDeg = 0.35;
    public SimpleBot(int seed = 1) { _rng = new Random(seed); }

    double Gauss() { double u = 1 - _rng.NextDouble(), v = _rng.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }

    public int ChooseDecision(MatchController m) => m.Turn.Decisions[0].Id;

    public Vec2 ChooseCuePlacement(MatchController m)
    {
        var t = m.Table; double R = m.Physics.BallRadius; int cue = m.Turn.CueBall;
        double xMax = m.Turn.BallInHand == BallInHand.BehindHeadString ? t.HeadSpot.X : t.HalfL - R;
        (List<int> targets, List<int> pockets, bool banks) = Targets(m);
        Vec2? best = null; double bestScore = double.MaxValue;
        for (int i = 0; i < 40; i++)
        {
            var c = new Vec2(-t.HalfL + R + _rng.NextDouble() * (xMax + t.HalfL - R), (_rng.NextDouble() * 2 - 1) * (t.HalfW - R));
            if (!m.CanPlaceCueBall(c)) continue;
            var plan = ShotPlanner.Best(m.Sim, cue, targets, pockets, banks, c);
            double score = plan?.Difficulty ?? 1e6 + _rng.NextDouble();
            if (score < bestScore) { bestScore = score; best = c; }
        }
        if (best != null) return best.Value;
        for (double x = xMax; x > -t.HalfL; x -= 0.05)
            for (double y = 0; y < t.HalfW - R; y += 0.05)
                foreach (double yy in new[] { y, -y }) { var c = new Vec2(x, yy); if (m.CanPlaceCueBall(c)) return c; }
        return t.HeadSpot;
    }

    (List<int>, List<int>, bool) Targets(MatchController m)
    {
        var turn = m.Turn; int cue = turn.CueBall;
        // must hit one of LegalFirstContacts first; otherwise any ball (restricted to callable balls when a call is needed)
        List<int> targets = !turn.AnyFirstContactLegal && turn.LegalFirstContacts.Count > 0 ? turn.LegalFirstContacts.ToList()
            : turn.Call == CallMode.BallAndPocket ? turn.CallableBalls.ToList()
            : m.Rules.OnTable.Where(b => b != cue).OrderBy(b => b).ToList();
        var pockets = turn.OwnPocket >= 0 ? new List<int> { turn.OwnPocket } : Enumerable.Range(0, m.Table.Pockets.Length).ToList();
        return (targets, pockets, m.Rules.Id == "bank-pool");
    }

    public (ShotParams shot, ShotDeclaration decl) ChooseShot(MatchController m)
    {
        var turn = m.Turn; var sim = m.Sim; var p = m.Physics; int cue = turn.CueBall;
        var cuePos = sim.StateOf(cue).Pos;

        if (m.Rules.Id == "three-cushion")
        {
            var s3 = new ShotParams { Azimuth = _rng.NextDouble() * Math.PI * 2, Speed = p.CueSpeedForBallSpeed(2 + _rng.NextDouble() * 4), OffsetX = (_rng.NextDouble() - 0.5) * 0.8, OffsetY = (_rng.NextDouble() - 0.5) * 0.6 };
            return (s3, default);
        }

        var (targets, pockets, banks) = Targets(m);
        if (turn.IsBreak && m.Table.Pockets.Length > 0)
        {
            var rackApex = m.Table.FootSpot;
            double az = Math.Atan2(rackApex.Y - cuePos.Y, rackApex.X - cuePos.X) + Gauss() * 0.002;
            var d = default(ShotDeclaration);
            if (turn.Call == CallMode.BallAndPocket) d = ShotDeclaration.Call(turn.CallableBalls[_rng.Next(turn.CallableBalls.Count)], _rng.Next(6));
            return (new ShotParams { Azimuth = az, Speed = p.CueSpeedForBallSpeed(6.5) }, d);
        }

        var plan = ShotPlanner.Best(sim, cue, targets, pockets, banks);
        double aim, speed; ShotDeclaration decl = default;
        if (plan is { } pl)
        {
            aim = pl.Azimuth + Gauss() * AimNoiseDeg * Math.PI / 180; speed = pl.BallSpeed;
            if (turn.Call == CallMode.BallAndPocket) decl = ShotDeclaration.Call(pl.Ball, pl.Pocket);
        }
        else
        {
            int tb = targets.Count > 0 ? targets[_rng.Next(targets.Count)] : (turn.LegalFirstContacts.Count > 0 ? turn.LegalFirstContacts[0] : 1);
            var tp = sim.StateOf(tb).Pos;
            aim = Math.Atan2(tp.Y - cuePos.Y, tp.X - cuePos.X) + Gauss() * 0.01;
            speed = 1.5 + _rng.NextDouble() * 2.5;
            if (turn.Call == CallMode.BallAndPocket) decl = ShotDeclaration.Call(tb, pockets[_rng.Next(pockets.Count)]);
        }
        var shot = new ShotParams { Azimuth = aim, Speed = p.CueSpeedForBallSpeed(speed), OffsetY = (_rng.NextDouble() - 0.5) * 0.3 };
        return (shot, decl);
    }

    /// <summary>Plays one full turn action (decision, placement, shot). Returns the shot result.</summary>
    public ShotResult PlayTurn(MatchController m)
    {
        if (m.Turn.AwaitingDecision) return m.ResolveDecision(ChooseDecision(m));
        if (m.Turn.BallInHand != BallInHand.None || !m.Sim.Balls[m.Turn.CueBall].Active)
            m.PlaceCueBall(ChooseCuePlacement(m));
        var (shot, decl) = ChooseShot(m);
        return m.TakeShot(shot, decl);
    }
}
