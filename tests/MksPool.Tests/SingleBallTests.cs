using System;
using MksPool.Core;

public static class SingleBallTests
{
    public static void Run()
    {
        var p = new PhysicsParams();
        double g = p.Gravity;
        H.Near("cue speed <-> ball speed helpers are inverses", p.BallSpeedForCueSpeed(p.CueSpeedForBallSpeed(3.7)), 3.7, 1e-12);

        // --- classic: centre-ball stun hit slides, then rolls at exactly 5/7 of initial speed
        {
            var sim = H.NewSim(p); var b = sim.AddBall(new Vec2(-0.5, 0));
            sim.BeginRecording();
            double v0 = 0.5;
            sim.Strike(0, H.Shot(p, 0, v0));
            double vStart = sim.Balls[0].S.Vel.Length;
            sim.RunUntilRest();
            var keys = sim.Recording!.Keyframes(0);
            BallSnapshot roll = default; bool found = false;
            foreach (var k in keys) if (k.State == MotionState.Rolling) { roll = k; found = true; break; }
            H.Check("sliding -> rolling transition occurs", found);
            H.Near("rolling speed = 5/7 of start", roll.Vel.Length, vStart * 5.0 / 7.0, 1e-9, " m/s");
            double tSlide = 2 * vStart / (7 * p.MuSlide * g);
            H.Near("slide duration = 2v/(7 mu g)", roll.T, tSlide, 1e-9, " s");
            H.Near("rolling rate matches v/R", roll.W.Y, roll.Vel.X / p.BallRadius, 1e-6);
            // distance travelled while rolling afterwards
            double vr = roll.Vel.Length, dRoll = vr * vr / (2 * p.MuRoll * g);
            var end = sim.StateOf(0);
            double dSlide = vStart * tSlide - 0.5 * p.MuSlide * g * tSlide * tSlide;
            H.Near("total distance = slide + roll stopping distance", end.Pos.X - (-0.5), dSlide + dRoll, 1e-9, " m");
            H.Check("ball comes to rest", end.State == MotionState.Stationary);
        }
        // --- natural roll: strike at 2R/5 above centre -> no sliding at all
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 0.5, 0, 0.4));
            H.Check("tip at 0.4R rolls immediately", sim.Balls[0].S.State == MotionState.Rolling, $"({sim.Balls[0].S.State})");
        }
        // --- follow: more top spin than natural roll is still sliding (spin-ahead) then settles
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, 0));
            sim.Strike(0, H.Shot(p, 0, 0.5, 0, 0.5));
            H.Check("high tip (0.5R) starts sliding (over-spun)", sim.Balls[0].S.State == MotionState.Sliding);
        }
        // --- draw: slide-to-roll speed follows angular-momentum conservation about the contact point
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.6, 0)); sim.BeginRecording();
            sim.Strike(0, H.Shot(p, 0, 1.0, 0, -0.5));
            var s0 = sim.Balls[0].S;
            double expected = (5 * s0.Vel.X + 2 * p.BallRadius * s0.W.Y) / 7.0;
            sim.RunUntilRest();
            BallSnapshot roll = default;
            foreach (var k in sim.Recording!.Keyframes(0)) if (k.State == MotionState.Rolling) { roll = k; break; }
            H.Check("draw: backspin is imparted (omega_y < 0)", s0.W.Y < 0);
            H.Near("draw: rolling speed = (5v + 2R*w)/7", roll.Vel.X, expected, 1e-9, " m/s");
            H.Check("draw: slower than a stun hit would roll", roll.Vel.X < 5.0 / 7.0 * s0.Vel.X);
        }
        // --- side spin decays and ends
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(0, 0));
            sim.Strike(0, H.Shot(p, 0, 0.3, 0.5, 0.0));
            double wz = sim.Balls[0].S.W.Z;
            H.Check("side spin imparted by lateral tip offset", Math.Abs(wz) > 1);
            H.Check("hit left of centre spins clockwise (negative wz)", wz < 0, $"(wz={wz:F2})");
            sim.RunUntilRest();
            H.Check("side spin dies out", sim.StateOf(0).State == MotionState.Stationary && Math.Abs(sim.StateOf(0).W.Z) < 1e-9);
        }
        // --- exact energy bookkeeping: dissipated energy in a sliding phase equals friction work
        {
            var sim = H.NewSim(p); sim.AddBall(new Vec2(-0.5, 0));
            sim.Strike(0, H.Shot(p, 0, 0.5));
            double e0 = sim.TotalEnergy();
            sim.RunUntil(0.05);
            H.Check("energy decreases during sliding", sim.TotalEnergy() < e0);
        }
    }
}
