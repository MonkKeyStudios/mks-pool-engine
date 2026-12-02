using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Ai;

/// <summary>A planned shot at a target ball toward a pocket (ghost-ball method), directly or via one cushion.</summary>
public readonly record struct Plan(int Ball, int Pocket, double Azimuth, double BallSpeed, double CutAngle, double Difficulty, bool Bank);

/// <summary>Geometric shot finder: ghost-ball aiming, path clearance, one-cushion banks. Seed of the full AI.</summary>
public static class ShotPlanner
{
    public static Vec2 PocketTarget(TableSpec t, int pocket)
    {
        var p = t.Pockets[pocket];
        return p.Mouth + (p.Center - p.Mouth) * 0.6;
    }

    static double DistToSegment(Vec2 p, Vec2 a, Vec2 b)
    {
        var ab = b - a; double l2 = ab.LengthSq;
        double t = l2 < 1e-12 ? 0 : Math.Clamp((p - a).Dot(ab) / l2, 0, 1);
        return (p - (a + ab * t)).Length;
    }

    static bool Clear(Vec2 a, Vec2 b, List<Vec2> others, double minDist)
    {
        foreach (var o in others) if (DistToSegment(o, a, b) < minDist) return false;
        return true;
    }

    static List<Vec2> Others(PoolSimulator sim, int cue, int ball)
        => sim.Balls.Where(b => b.Active && b.Id != cue && b.Id != ball).Select(b => b.S.Pos).ToList();

    public static Plan? Direct(PoolSimulator sim, int cue, int ball, int pocket, Vec2? cuePos = null)
    {
        double R = sim.P.BallRadius;
        var C = cuePos ?? sim.StateOf(cue).Pos; var B = sim.StateOf(ball).Pos; var P = PocketTarget(sim.Table, pocket);
        var v = (P - B); double dBP = v.Length; if (dBP < 1e-6) return null; v = v / dBP;
        var G = B - v * (2 * R);
        var dir = G - C; double dCG = dir.Length; if (dCG < 1e-6) return null; dir = dir / dCG;
        double cos = dir.Dot(v); if (cos < 0.25) return null;
        var oth = Others(sim, cue, ball);
        if (!Clear(C, G, oth, 2 * R * 0.995) || !Clear(B, P, oth, 2 * R * 0.995)) return null;
        double total = dCG + dBP;
        double speed = Math.Clamp(1.5 + 0.6 * total, 1.5, 5.0);
        return new Plan(ball, pocket, Math.Atan2(dir.Y, dir.X), speed, Math.Acos(Math.Min(cos, 1)), total * (1 + 5 * (1 - cos)), false);
    }

    /// <summary>One-cushion bank: mirror the pocket across a rail line and aim the ghost ball at the mirror image.</summary>
    public static Plan? Bank(PoolSimulator sim, int cue, int ball, int pocket, Vec2? cuePos = null)
    {
        double R = sim.P.BallRadius; var t = sim.Table;
        var C = cuePos ?? sim.StateOf(cue).Pos; var B = sim.StateOf(ball).Pos; var P = PocketTarget(t, pocket);
        double hx = t.HalfL - R, hy = t.HalfW - R;
        Plan? best = null;
        for (int rail = 0; rail < 4; rail++)
        {
            Vec2 Pm; Func<Vec2, bool> onRail;
            switch (rail)
            {
                case 0: Pm = new Vec2(P.X, 2 * hy - P.Y); onRail = q => Math.Abs(q.X) < t.HalfL - 0.15; break;
                case 1: Pm = new Vec2(P.X, -2 * hy - P.Y); onRail = q => Math.Abs(q.X) < t.HalfL - 0.15; break;
                case 2: Pm = new Vec2(2 * hx - P.X, P.Y); onRail = q => Math.Abs(q.Y) < t.HalfW - 0.15; break;
                default: Pm = new Vec2(-2 * hx - P.X, P.Y); onRail = q => Math.Abs(q.Y) < t.HalfW - 0.15; break;
            }
            var v = Pm - B; double dBP = v.Length; if (dBP < 1e-6) continue; v = v / dBP;
            // bounce point on the rail line
            Vec2 Q;
            if (rail < 2) { double ly = rail == 0 ? hy : -hy; double s = (ly - B.Y) / v.Y; if (s <= 0 || double.IsInfinity(s)) continue; Q = B + v * s; }
            else { double lx = rail == 2 ? hx : -hx; double s = (lx - B.X) / v.X; if (s <= 0 || double.IsInfinity(s)) continue; Q = B + v * s; }
            if (!onRail(Q)) continue;
            var G = B - v * (2 * R);
            var dir = G - C; double dCG = dir.Length; if (dCG < 1e-6) continue; dir = dir / dCG;
            double cos = dir.Dot(v); if (cos < 0.35) continue;
            var oth = Others(sim, cue, ball);
            if (!Clear(C, G, oth, 2 * R * 0.995) || !Clear(B, Q, oth, 2 * R * 0.995) || !Clear(Q, P, oth, 2 * R * 0.995)) continue;
            double total = dCG + dBP;
            var plan = new Plan(ball, pocket, Math.Atan2(dir.Y, dir.X), Math.Clamp(2.0 + 0.7 * total, 2.0, 5.0), Math.Acos(Math.Min(cos, 1)), total * (1 + 5 * (1 - cos)) + 2, true);
            if (best == null || plan.Difficulty < best.Value.Difficulty) best = plan;
        }
        return best;
    }

    public static Plan? Best(PoolSimulator sim, int cue, IEnumerable<int> targets, IEnumerable<int> pockets, bool banks = false, Vec2? cuePos = null)
    {
        Plan? best = null; var pl = pockets.ToList();
        foreach (int b in targets)
            foreach (int k in pl)
            {
                var p = banks ? Bank(sim, cue, b, k, cuePos) : Direct(sim, cue, b, k, cuePos);
                if (p != null && (best == null || p.Value.Difficulty < best.Value.Difficulty)) best = p;
            }
        return best;
    }
}
