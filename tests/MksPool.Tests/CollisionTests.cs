using System;
using System.Linq;
using MksPool.Core;

public static class CollisionTests
{
    static BallSnapshot KeyAt(PoolSimulator sim, int ball, double t)
    {
        foreach (var k in sim.Recording!.Keyframes(ball)) if (k.T >= t - 1e-12) return k;
        return sim.Recording!.Keyframes(ball)[^1];
    }

    public static void Run()
    {
        var p = new PhysicsParams();
        double R = p.BallRadius, e = p.BallBallRestitution;

        // --- head-on stun shot: object ball takes (1+e)/2 v, cue keeps (1-e)/2 v
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, 0)); sim.AddBall(new Vec2(0, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 2.0));
            sim.RunUntilRest();
            var hit = sim.Events.First(ev => ev.Kind == SimEventKind.BallBall);
            var pre = sim.Recording!.At(0, hit.Time - 1e-12);
            var c = KeyAt(sim, 0, hit.Time); var o = KeyAt(sim, 1, hit.Time);
            H.Near("head-on: object speed = (1+e)/2 v", o.Vel.X, (1 + e) / 2 * pre.Vel.X, 1e-6, " m/s");
            H.Near("head-on: cue ball keeps (1-e)/2 v", c.Vel.X, (1 - e) / 2 * pre.Vel.X, 1e-6, " m/s");
            H.Near("head-on: no sideways drift", Math.Abs(o.Vel.Y) + Math.Abs(c.Vel.Y), 0, 1e-9);
        }
        // --- momentum conserved & energy never created in a cut shot
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, R)); sim.AddBall(new Vec2(0, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 2.0));
            sim.RunUntilRest();
            var hit = sim.Events.First(ev => ev.Kind == SimEventKind.BallBall);
            var pre = sim.Recording!.At(0, hit.Time - 1e-12);
            var c = KeyAt(sim, 0, hit.Time); var o = KeyAt(sim, 1, hit.Time);
            var dm = (c.Vel + o.Vel) - pre.Vel;
            H.Near("cut shot conserves linear momentum", dm.Length, 0, 1e-9);
            double ePre = 0.5 * p.BallMass * pre.Vel.LengthSq + 0.5 * p.Inertia * pre.W.LengthSq;
            double ePost = 0.5 * p.BallMass * (c.Vel.LengthSq + o.Vel.LengthSq) + 0.5 * p.Inertia * (c.W.LengthSq + o.W.LengthSq);
            H.Check("collision does not create energy", ePost <= ePre + 1e-12, $"(pre {ePre:F6} J, post {ePost:F6} J)");
        }
        // --- 90 degree rule (stun shot, 30 degree cut): paths nearly perpendicular
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, R)); sim.AddBall(new Vec2(0, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 2.0));
            sim.RunUntilRest();
            var hit = sim.Events.First(ev => ev.Kind == SimEventKind.BallBall);
            var c = KeyAt(sim, 0, hit.Time); var o = KeyAt(sim, 1, hit.Time);
            double ang = Math.Abs(Math.Atan2(c.Vel.Cross(o.Vel), c.Vel.Dot(o.Vel))) * 180 / Math.PI;
            H.Check("90-degree rule (stun, 30deg cut): angle between paths 83-91", ang > 83 && ang < 91, $"(got {ang:F2} deg)");
            double objAng = Math.Atan2(o.Vel.Y, o.Vel.X) * 180 / Math.PI;
            H.Check("object ball goes roughly along line of centres (-30deg, within throw)", objAng < -27 && objAng > -33.5, $"(got {objAng:F2} deg)");
        }
        // --- 30 degree rule: a rolling cue ball (cut 10-30 deg) leaves ~30 deg from its ORIGINAL line of travel
        {
            foreach (double cutDeg in new[] { 15.0, 20.0, 25.0 })
            {
                var sim = H.NewSim(p); double cut = cutDeg * Math.PI / 180;
                sim.AddBall(new Vec2(-0.5, 2 * R * Math.Sin(cut))); sim.AddBall(new Vec2(0, 0)); sim.BeginRecording();
                sim.Strike(0, H.Shot(p, 0, 1.5, 0, 0.4)); // natural roll
                sim.RunUntilRest();
                var hit = sim.Events.First(ev => ev.Kind == SimEventKind.BallBall);
                BallSnapshot cRoll = default;
                foreach (var k in sim.Recording!.Keyframes(0)) if (k.T > hit.Time && k.State == MotionState.Rolling) { cRoll = k; break; }
                double ang = Math.Atan2(cRoll.Vel.Y, cRoll.Vel.X) * 180 / Math.PI;
                H.Check($"30-degree rule ({cutDeg}deg cut): rolling cue ball leaves 26-37 deg off original line", ang > 26 && ang < 37, $"(got {ang:F2} deg)");
            }
        }
        // --- draw reverses cue ball after head-on, follow pushes it forward
        {
            double Final(double oy)
            {
                var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, 0)); sim.AddBall(new Vec2(0, 0));
                sim.Strike(0, H.Shot(p, 0, 2.0, 0, oy));
                sim.RunUntilRest(); return sim.StateOf(0).Pos.X;
            }
            double draw = Final(-0.5), stun = Final(0.0), follow = Final(0.4);
            H.Check("draw: cue ball travels back", draw < stun - 0.05, $"(draw x={draw:F3}, stun x={stun:F3})");
            H.Check("follow: cue ball travels on", follow > stun + 0.05, $"(follow x={follow:F3}, stun x={stun:F3})");
        }
        // --- throw: side spin pushes object ball off the line of centres, opposite spin the other way
        {
            double ObjAngle(double ox)
            {
                var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, 0)); sim.AddBall(new Vec2(0, 0)); sim.BeginRecording();
                sim.Strike(0, H.Shot(p, 0, 1.0, ox, 0)); sim.RunUntilRest();
                var hit = sim.Events.First(ev => ev.Kind == SimEventKind.BallBall);
                var o = KeyAt(sim, 1, hit.Time); return Math.Atan2(o.Vel.Y, o.Vel.X) * 180 / Math.PI;
            }
            double left = ObjAngle(0.5), right = ObjAngle(-0.5);
            H.Check("throw: left/right english throw object ball in opposite directions", left * right < 0 && Math.Abs(left - right) > 0.5, $"(left {left:F2} deg, right {right:F2} deg)");
            H.Check("throw: magnitude is realistic (0.5-6 deg for half-tip english, straight shot)", Math.Abs(left) > 0.5 && Math.Abs(left) < 6, $"(got {left:F2} deg)");
        }
        // --- frozen balls (touching) transmit impact: Newton's cradle
        {
            var sim = H.NewSim(p);
            sim.AddBall(new Vec2(-0.5, 0)); sim.AddBall(new Vec2(0, 0)); sim.AddBall(new Vec2(2 * R + 1e-9, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 1.5)); sim.RunUntilRest();
            H.Check("cradle: not aborted", !sim.Aborted);
            H.Check("cradle: far ball receives most of the energy (travels furthest)", sim.StateOf(2).Pos.X > sim.StateOf(1).Pos.X + 0.1);
        }
    }
}
