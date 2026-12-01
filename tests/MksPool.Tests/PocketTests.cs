using System;
using System.Linq;
using MksPool.Core;

public static class PocketTests
{
    static (bool pocketed, int pocket) Shoot(PhysicsParams p, TableSpec t, Vec2 from, double az, double speed, double oy = 0.4)
    {
        var sim = H.NewSim(p, t); sim.AddBall(from);
        sim.Strike(0, H.Shot(p, az, speed, 0, oy)); sim.RunUntilRest();
        var s = sim.Balls[0];
        return (s.S.State == MotionState.Pocketed, s.PocketId);
    }

    public static void Run()
    {
        var p = new PhysicsParams(); var t = TableSpec.NineFoot(); double R = p.BallRadius;
        H.Check("table has 6 pockets", t.Pockets.Length == 6);
        // straight at each corner pocket, along the diagonal from 0.4m away
        var corners = new[] { (1, 1, 2), (-1, 1, 0), (1, -1, 3), (-1, -1, 5) };
        foreach (var (sx, sy, id) in corners)
        {
            var start = new Vec2(sx * (t.HalfL - 0.5), sy * (t.HalfW - 0.5));
            double az = Math.Atan2(sy, sx);
            var (ok, pk) = Shoot(p, t, start, az, 1.5);
            H.Check($"corner pocket {id}: straight shot drops", ok && pk == id, $"(pocketed={ok}, pocket={pk})");
        }
        // straight at each side pocket
        foreach (var (sy, id) in new[] { (1, 1), (-1, 4) })
        {
            var (ok, pk) = Shoot(p, t, new Vec2(0, sy * 0.3), sy > 0 ? Math.PI / 2 : -Math.PI / 2, 1.5);
            H.Check($"side pocket {id}: straight shot drops", ok && pk == id, $"(pocketed={ok}, pocket={pk})");
        }
        // aimed at the middle of the long rail: must bounce, not pocket
        {
            var (ok, _) = Shoot(p, t, new Vec2(0.6, 0.2), Math.PI / 2, 1.5);
            H.Check("aimed at plain rail: not pocketed", !ok);
        }
        // sweep: ball moving down the long rail line near a corner pocket mouth: pocketed only if inside the mouth
        {
            int dropped = 0, total = 0;
            for (double off = 0.0; off <= 0.12; off += 0.01)
            {
                var (ok, _) = Shoot(p, t, new Vec2(0.3, t.HalfW - R - off), 0.0, 2.0, 0.4);
                total++; if (ok) dropped++;
            }
            H.Check("corner mouth sweep: some balls drop, some bounce off the jaw", dropped > 0 && dropped < total, $"({dropped}/{total} dropped)");
        }
        // fast shots into pockets/jaws never abort or lose the ball
        {
            var rng = new Random(7); int bad = 0;
            for (int i = 0; i < 400; i++)
            {
                var start = new Vec2((rng.NextDouble() - 0.5) * 2.2, (rng.NextDouble() - 0.5) * 1.0);
                var sim = H.NewSim(p, t); sim.AddBall(start);
                sim.Strike(0, H.Shot(p, rng.NextDouble() * Math.PI * 2, 1 + rng.NextDouble() * 8, (rng.NextDouble() - 0.5) * 0.8, (rng.NextDouble() - 0.5) * 0.8));
                sim.RunUntilRest();
                var s = sim.StateOf(0);
                if (sim.Aborted || !(s.State == MotionState.Pocketed || t.InsideRect(s.Pos, 1e-6))) bad++;
            }
            H.Check("400 random single-ball shots: none lost / aborted", bad == 0, $"({bad} bad)");
        }
    }
}
