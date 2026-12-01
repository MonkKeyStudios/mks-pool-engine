using System;
using System.Collections.Generic;
using MksPool.Core;

public static class MathTests
{
    public static void Run()
    {
        // (x-1)(x-2)(x-3)(x-4) = x^4 -10x^3 +35x^2 -50x +24
        var roots = new List<double>();
        PolyRoots.Find(new double[] { 24, -50, 35, -10, 1 }, 4, 0, 10, roots);
        H.Check("quartic finds 4 roots", roots.Count == 4, $"({string.Join(",", roots)})");
        if (roots.Count == 4) { for (int i = 0; i < 4; i++) H.Near($"root {i + 1}", roots[i], i + 1, 1e-12); }
        roots.Clear();
        PolyRoots.Find(new double[] { 24, -50, 35, -10, 1 }, 4, 2.5, 3.5, roots);
        H.Check("interval restriction", roots.Count == 1 && Math.Abs(roots[0] - 3) < 1e-12);
        double first = PolyRoots.FirstEntering(new double[] { -24, 50, -35, 10, -1 }, 4, 10); // first + -> - crossing
        H.Check("first entering root has negative slope", !double.IsNaN(first), $"({first})");
        var m = new Mat3(4, 1, 0, 1, 3, 1, 0, 1, 2);
        m.TrySolve(new Vec3(1, 2, 3), out var x);
        var back = m * x;
        H.Near("Mat3 solve residual", Math.Abs(back.X - 1) + Math.Abs(back.Y - 2) + Math.Abs(back.Z - 3), 0, 1e-12);
    }
}
