using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using MksPool.Core;

/// <summary>Developer tool: `dotnet run --project tests/MksPool.Tests -- plot out_dir` dumps trajectories + table geometry as CSV for plotting.</summary>
public static class DebugTool
{
    public static void Plot(string dir)
    {
        Directory.CreateDirectory(dir);
        var inv = CultureInfo.InvariantCulture;
        var p = new PhysicsParams(); var t = TableSpec.NineFoot();
        var sim = H.NewSim(p, t, false);
        sim.AddBall(t.HeadSpot);
        foreach (var pos in H.Rack(t, p.BallRadius)) sim.AddBall(pos);
        sim.BeginRecording();
        sim.Strike(0, H.Shot(p, 0.0, 8.0, 0.0, 0.0));
        sim.RunUntilRest();

        using (var w = new StreamWriter(Path.Combine(dir, "paths.csv")))
        {
            w.WriteLine("ball,t,x,y,state");
            for (int i = 0; i < sim.Balls.Count; i++)
                for (double tt = 0; tt <= sim.Time + 0.01; tt += 0.01)
                { var s = sim.Recording!.At(i, tt); w.WriteLine(string.Join(",", i, tt.ToString(inv), s.Pos.X.ToString(inv), s.Pos.Y.ToString(inv), (int)s.State)); }
        }
        using (var w = new StreamWriter(Path.Combine(dir, "table.csv")))
        {
            w.WriteLine("kind,ax,ay,bx,by,r");
            foreach (var s in t.Segments) w.WriteLine(string.Join(",", s.IsJaw ? "jaw" : "rail", s.A.X.ToString(inv), s.A.Y.ToString(inv), s.B.X.ToString(inv), s.B.Y.ToString(inv), 0));
            foreach (var v in t.Vertices) w.WriteLine(string.Join(",", "tip", v.P.X.ToString(inv), v.P.Y.ToString(inv), 0, 0, v.Radius.ToString(inv)));
            foreach (var k in t.Pockets) w.WriteLine(string.Join(",", "pocket", k.Center.X.ToString(inv), k.Center.Y.ToString(inv), 0, 0, k.Radius.ToString(inv)));
        }
        using (var w = new StreamWriter(Path.Combine(dir, "events.csv")))
        {
            w.WriteLine("t,kind,a,b,x,y,speed");
            foreach (var e in sim.Events) w.WriteLine(string.Join(",", e.Time.ToString(inv), e.Kind, e.BallA, e.BallB, e.Pos.X.ToString(inv), e.Pos.Y.ToString(inv), e.Speed.ToString(inv)));
        }
        Console.WriteLine($"plot data written to {dir}: {sim.Events.Count} events, {sim.Time:F2}s");
    }
}
