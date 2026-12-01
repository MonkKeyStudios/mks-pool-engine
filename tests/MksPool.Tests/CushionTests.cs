using System;
using System.Linq;
using MksPool.Core;

public static class CushionTests
{
    public static void Run()
    {
        var p = new PhysicsParams();
        double R = p.BallRadius;
        var table = TableSpec.NineFoot();
        double railX = table.HalfL - R;   // x at which ball centre touches end cushion

        // --- head-on, essentially spin-free, into the end rail: rebound speed ratio = e(v)
        {
            var sim = H.NewSim(p, table); sim.AddBall(new Vec2(railX - 0.02, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 3.0));
            sim.RunUntil(5.0);
            var ev = sim.Events.FirstOrDefault(x => x.Kind == SimEventKind.Rail);
            H.Check("rail impact occurs", ev.Kind == SimEventKind.Rail);
            var pre = sim.Recording!.At(0, ev.Time - 1e-12);
            BallSnapshot post = default;
            foreach (var k in sim.Recording!.Keyframes(0)) if (k.T >= ev.Time - 1e-12 && k.Vel.X < 0) { post = k; break; }
            double eExp = p.CushionRestitution(pre.Vel.Length);
            double ratio = post.Vel.Length / pre.Vel.Length;
            H.Near("stun head-on rebound speed ratio = e(v)", ratio, eExp, 0.02);
            H.Near("rebound stays on the line", Math.Abs(post.Vel.Y), 0, 1e-6);
            H.Near("ball centre at cushion contact distance", pre.Pos.X, railX, 1e-6, " m");
        }
        // --- restitution rises with speed (soft slow bounces, livelier fast ones)
        {
            double Ratio(double v)
            {
                var sim = H.NewSim(p, table); sim.AddBall(new Vec2(railX - 0.02, 0)); sim.BeginRecording();
                sim.Strike(0, H.Shot(p, 0, v)); sim.RunUntil(5.0);
                var ev = sim.Events.First(x => x.Kind == SimEventKind.Rail);
                var pre = sim.Recording!.At(0, ev.Time - 1e-12);
                foreach (var k in sim.Recording!.Keyframes(0)) if (k.T >= ev.Time - 1e-12 && k.Vel.X < 0) return k.Vel.Length / pre.Vel.Length;
                return 0;
            }
            double slow = Ratio(0.4), fast = Ratio(4.0);
            H.Check("cushion restitution: fast impact livelier than slow", fast > slow + 0.1, $"(0.4 m/s: {slow:F3}, 4 m/s: {fast:F3})");
        }
        // --- natural roll into the rail: topspin lifts the rebound (contact is above centre); energy must still not rise
        {
            var sim = H.NewSim(p, table); sim.AddBall(new Vec2(0.6, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 3.0, 0, 0.4)); sim.RunUntil(5.0);
            var ev = sim.Events.First(x => x.Kind == SimEventKind.Rail);
            var pre = sim.Recording!.At(0, ev.Time - 1e-12);
            BallSnapshot post = default;
            foreach (var k in sim.Recording!.Keyframes(0)) if (k.T >= ev.Time - 1e-12 && k.Vel.X < 0) { post = k; break; }
            double ePre = 0.5 * p.BallMass * pre.Vel.LengthSq + 0.5 * p.Inertia * pre.W.LengthSq;
            double ePost = 0.5 * p.BallMass * post.Vel.LengthSq + 0.5 * p.Inertia * post.W.LengthSq;
            H.Check("rolling rail impact: total energy does not increase", ePost <= ePre + 1e-12, $"(pre {ePre:F5} J, post {ePost:F5} J, speed ratio {post.Vel.Length / pre.Vel.Length:F3})");
        }
        // --- 45 degree natural-roll bank: reflection angle close to incidence
        {
            var sim = H.NewSim(p, table); sim.AddBall(new Vec2(0, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, Math.PI / 4, 2.0, 0, 0.4));
            sim.RunUntil(3.0);
            var ev = sim.Events.FirstOrDefault(x => x.Kind == SimEventKind.Rail);
            var pre = sim.Recording!.At(0, ev.Time - 1e-12);
            BallSnapshot post = default;
            foreach (var k in sim.Recording!.Keyframes(0)) if (k.T >= ev.Time - 1e-12 && k.Vel.Y < 0) { post = k; break; }
            double inc = Math.Atan2(pre.Vel.X, pre.Vel.Y) * 180 / Math.PI, outg = Math.Atan2(post.Vel.X, -post.Vel.Y) * 180 / Math.PI;
            H.Check("45deg bank on long rail: |out - in| < 8 deg (natural english-free)", Math.Abs(inc - outg) < 8, $"(in {inc:F2}, out {outg:F2})");
        }
        // --- english changes the rebound angle: running english (reverse side) opens the angle vs check
        {
            double Out(double ox)
            {
                var sim = H.NewSim(p, table); sim.AddBall(new Vec2(0, 0.3)); sim.BeginRecording();
                sim.Strike(0, H.Shot(p, Math.PI / 4, 2.0, ox, 0.0));
                sim.RunUntil(3.0);
                var ev = sim.Events.FirstOrDefault(x => x.Kind == SimEventKind.Rail);
                foreach (var k in sim.Recording!.Keyframes(0)) if (k.T >= ev.Time - 1e-12 && k.Vel.Y < 0) return Math.Atan2(k.Vel.X, -k.Vel.Y) * 180 / Math.PI;
                return double.NaN;
            }
            double a = Out(0.5), b = Out(-0.5);
            H.Check("english changes the cushion rebound angle (left vs right differ > 3 deg)", Math.Abs(a - b) > 3, $"(left {a:F2}, right {b:F2})");
        }
        // --- very slow roll into a cushion: terminates cleanly (no Zeno loop)
        {
            var sim = H.NewSim(p, table); sim.AddBall(new Vec2(railX - 0.01, 0)); 
            sim.Strike(0, H.Shot(p, 0, 0.15, 0, 0.4)); sim.RunUntilRest();
            H.Check("slow cushion contact terminates", !sim.Aborted && sim.AtRest, $"(events {sim.ProcessedEvents})");
        }
        // --- a ball bouncing around eventually stops, stays inside, never gets lost
        {
            var sim = H.NewSim(p, table); sim.AddBall(new Vec2(0.1, 0.05));
            sim.Strike(0, H.Shot(p, 0.9, 6.0, 0.3, 0.2)); sim.RunUntilRest();
            var s = sim.StateOf(0);
            H.Check("hard shot terminates and ball is in play or pocketed", !sim.Aborted && (s.State == MotionState.Pocketed || table.InsideRect(s.Pos, 1e-6)), $"(state {s.State} at {s.Pos}, events {sim.ProcessedEvents})");
        }
    }
}
