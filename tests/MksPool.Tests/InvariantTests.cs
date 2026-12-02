using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MksPool.Core;

public static class InvariantTests
{
    static PoolSimulator BreakSim(PhysicsParams p, bool orient, double speed, double oy = 0, double ox = 0, double az = 0.0)
    {
        var t = TableSpec.NineFoot();
        var sim = H.NewSim(p, t, orient);
        sim.AddBall(t.HeadSpot);
        foreach (var pos in H.Rack(t, p.BallRadius)) sim.AddBall(pos);
        sim.BeginRecording();
        sim.Strike(0, H.Shot(p, az, speed, ox, oy));
        return sim;
    }

    public static void Run()
    {
        var p = new PhysicsParams(); var t = TableSpec.NineFoot(); double R = p.BallRadius;

        // --- the core must never depend on a game engine
        {
            var refs = typeof(Vec2).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToList();
            bool pure = refs.All(n => n.StartsWith("System") || n == "netstandard" || n == "mscorlib");
            H.Check("MksPool.Core references only the .NET base library (no Godot/Unity/UI)", pure, $"({string.Join(", ", refs)})");
        }
        // --- break shot terminates
        {
            var sw = Stopwatch.StartNew();
            var sim = BreakSim(p, true, 8.0);
            sim.RunUntilRest();
            H.Check("break: completes without abort", !sim.Aborted, $"({sim.AbortReason}, {sim.ProcessedEvents} events, {sw.ElapsedMilliseconds} ms)");
            H.Check("break: all balls at rest", sim.AtRest);
            int pocketed = sim.Balls.Count(b => b.S.State == MotionState.Pocketed);
            int onTable = sim.Balls.Count(b => b.Active && t.InsideRect(b.S.Pos, 1e-6));
            int active = sim.Balls.Count(b => b.Active);
            H.Check("break: every unpocketed ball is inside the table", onTable == active, $"({pocketed} pocketed, {active} on table)");
            Console.WriteLine($"        break: {sim.ProcessedEvents} events, ends at t={sim.Time:F2}s, {pocketed} balls pocketed");
        }
        // --- determinism: identical inputs give bit-identical keyframes
        {
            var a = BreakSim(p, true, 8.0, 0.1, 0.1, 0.01); a.RunUntilRest();
            var b = BreakSim(p, true, 8.0, 0.1, 0.1, 0.01); b.RunUntilRest();
            bool same = a.ProcessedEvents == b.ProcessedEvents;
            for (int i = 0; i < a.Balls.Count && same; i++)
            {
                var ka = a.Recording!.Keyframes(i); var kb = b.Recording!.Keyframes(i);
                if (ka.Count != kb.Count) { same = false; break; }
                for (int j = 0; j < ka.Count; j++)
                    if (ka[j].T != kb[j].T || ka[j].Pos.X != kb[j].Pos.X || ka[j].Pos.Y != kb[j].Pos.Y || ka[j].W.Z != kb[j].W.Z) { same = false; break; }
            }
            H.Check("determinism: two identical break runs are bit-identical", same);
        }
        // --- energy never increases (checked every millisecond through a full break)
        {
            var sim = BreakSim(p, false, 8.0, -0.2, 0.2, 0.02);
            double prev = sim.TotalEnergy(), maxRise = 0; int rises = 0;
            for (double tt = 0.001; tt < 20 && !sim.AtRest; tt += 0.001)
            {
                sim.RunUntil(tt);
                double e = sim.TotalEnergy();
                if (e > prev + 1e-9) { rises++; maxRise = Math.Max(maxRise, e - prev); }
                prev = e;
            }
            H.Check("energy is monotonically non-increasing through the break", rises == 0, $"({rises} rises, worst {maxRise:E2} J)");
        }
        // --- recording evaluates smoothly: position is continuous across all keyframes
        {
            var sim = BreakSim(p, false, 6.0); sim.RunUntilRest();
            double worst = 0;
            for (int i = 0; i < sim.Balls.Count; i++)
            {
                var k = sim.Recording!.Keyframes(i);
                for (int j = 1; j < k.Count; j++)
                {
                    var before = k[j - 1].AdvancedTo(k[j].T, false);
                    worst = Math.Max(worst, (before.Pos - k[j].Pos).Length);
                }
            }
            H.Check("recording: positions continuous across keyframes", worst < 1e-9, $"(worst jump {worst:E2} m)");
        }
        // --- fork() gives an identical outcome to continuing the original (calm scenario: tight; chaotic break: loose)
        {
            var sim = H.NewSim(p, t); sim.AddBall(new Vec2(-0.8, 0.1)); sim.AddBall(new Vec2(0.2, 0)); sim.AddBall(new Vec2(0.5, -0.2));
            sim.Strike(0, H.Shot(p, 0.05, 3.0, 0.2, 0.1));
            sim.RunUntil(0.2);
            var f = sim.Fork();
            sim.RunUntilRest(); f.RunUntilRest();
            double worst = 0;
            for (int i = 0; i < sim.Balls.Count; i++) worst = Math.Max(worst, (sim.StateOf(i).Pos - f.StateOf(i).Pos).Length);
            H.Check("fork: forked world ends identically (3-ball shot)", worst < 1e-12, $"(worst diff {worst:E2} m)");

            var a2 = BreakSim(p, false, 7.0, 0, 0, 0.005);
            a2.RunUntil(0.05);
            var f2 = a2.Fork();
            a2.RunUntilRest(); f2.RunUntilRest();
            double w2 = 0;
            for (int i = 0; i < a2.Balls.Count; i++) w2 = Math.Max(w2, (a2.StateOf(i).Pos - f2.StateOf(i).Pos).Length);
            H.Check("fork: chaotic break stays within rounding-amplification bounds", w2 < 1e-5, $"(worst diff {w2:E2} m)");
        }
        // --- fuzz: random 16-ball layouts, random shots
        {
            var sw = Stopwatch.StartNew();
            int n = 300, aborted = 0, lost = 0, overlap = 0, nan = 0; long events = 0; double worstOverlap = 0;
            for (int seed = 0; seed < n; seed++)
            {
                var rng = new Random(1000 + seed);
                var sim = H.NewSim(p, t, false);
                var pos = new List<Vec2>();
                while (pos.Count < 16)
                {
                    var c = new Vec2((rng.NextDouble() - 0.5) * 2.3, (rng.NextDouble() - 0.5) * 1.1);
                    if (pos.All(q => (q - c).Length > 2 * R + 1e-3)) pos.Add(c);
                }
                foreach (var c in pos) sim.AddBall(c);
                sim.Strike(0, H.Shot(p, rng.NextDouble() * Math.PI * 2, 0.5 + rng.NextDouble() * 9, (rng.NextDouble() - 0.5) * 0.9, (rng.NextDouble() - 0.5) * 0.9));
                sim.RunUntilRest(); events += sim.ProcessedEvents;
                if (sim.Aborted) { aborted++; Console.WriteLine($"        seed {seed} aborted: {sim.AbortReason}"); continue; }
                foreach (var b in sim.Balls)
                {
                    if (double.IsNaN(b.S.Pos.X) || double.IsNaN(b.S.Pos.Y) || double.IsNaN(b.S.W.Z)) { nan++; continue; }
                    if (b.Active && !t.InsideRect(b.S.Pos, 1e-6)) lost++;
                }
                for (int i = 0; i < 16; i++) for (int j = i + 1; j < 16; j++)
                {
                    if (!sim.Balls[i].Active || !sim.Balls[j].Active) continue;
                    double pen = 2 * R - (sim.Balls[i].S.Pos - sim.Balls[j].S.Pos).Length;
                    if (pen > worstOverlap) worstOverlap = pen;
                    if (pen > 1e-4) overlap++;
                }
            }
            H.Check($"fuzz {n} random shots: none aborted", aborted == 0, $"({aborted})");
            H.Check("fuzz: no NaN", nan == 0, $"({nan})");
            H.Check("fuzz: no ball escapes the table", lost == 0, $"({lost})");
            H.Check("fuzz: no resting overlaps > 0.1 mm", overlap == 0, $"({overlap} pairs, worst {worstOverlap * 1000:F4} mm)");
            Console.WriteLine($"        fuzz: {events} events in {sw.ElapsedMilliseconds} ms  ({(double)sw.ElapsedMilliseconds / n:F1} ms/shot, {events / (double)n:F0} events/shot)");
        }
    }
}
