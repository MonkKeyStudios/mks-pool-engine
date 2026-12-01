using System;
using System.Collections.Generic;
using MksPool.Core;

public static class H
{
    public static int Passed, Failed;
    public static readonly List<string> Failures = new();

    public static void Check(string name, bool ok, string detail = "")
    {
        if (ok) { Passed++; Console.WriteLine($"  PASS  {name}  {detail}"); }
        else { Failed++; Failures.Add(name); Console.WriteLine($"  FAIL  {name}  {detail}"); }
    }
    public static void Near(string name, double actual, double expected, double tol, string unit = "")
        => Check(name, Math.Abs(actual - expected) <= tol, $"(got {actual:G8}, expected {expected:G8} +/- {tol:G3}{unit})");

    public static PoolSimulator NewSim(PhysicsParams? p = null, TableSpec? t = null, bool orient = false)
    {
        var sim = new PoolSimulator(t ?? TableSpec.NineFoot(), p ?? new PhysicsParams()) { TrackOrientation = orient };
        return sim;
    }

    /// <summary>Strike so that the cue ball leaves with the requested speed (level, centre hit by default).</summary>
    public static ShotParams Shot(PhysicsParams p, double az, double ballSpeed, double ox = 0, double oy = 0)
        => new() { Azimuth = az, Speed = p.CueSpeedForBallSpeed(ballSpeed), OffsetX = ox, OffsetY = oy };

    public static List<Vec2> Rack(TableSpec t, double R, double gap = 5e-7)
    {
        var list = new List<Vec2>();
        double dx = Math.Sqrt(3) * R + gap, dy = R + gap;
        var apex = t.FootSpot;
        for (int row = 0; row < 5; row++)
            for (int k = 0; k <= row; k++)
                list.Add(new Vec2(apex.X + row * dx, (k - row / 2.0) * 2 * dy));
        return list;
    }
}
