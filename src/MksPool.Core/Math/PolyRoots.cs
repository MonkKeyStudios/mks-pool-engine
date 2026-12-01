using System;
using System.Collections.Generic;
namespace MksPool.Core;

/// <summary>
/// Robust real-root finder for low-degree polynomials on an interval.
/// Coefficients are ascending: c[0] + c[1] x + c[2] x^2 + ...
/// Degree >= 3 uses recursive derivative root isolation + bisection, which cannot miss or duplicate
/// sign-change roots (unlike closed-form quartic formulas, which are numerically fragile).
/// </summary>
public static class PolyRoots
{
    public static double Eval(double[] c, int deg, double x)
    {
        double r = c[deg];
        for (int i = deg - 1; i >= 0; i--) r = r * x + c[i];
        return r;
    }

    public static double EvalDerivative(double[] c, int deg, double x)
    {
        double r = deg * c[deg];
        for (int i = deg - 1; i >= 1; i--) r = r * x + i * c[i];
        return r;
    }

    /// <summary>Append all real roots in [lo, hi] (ascending). Tangential (double) roots are not reported.</summary>
    public static void Find(double[] c, int deg, double lo, double hi, List<double> roots)
    {
        while (deg > 0 && c[deg] == 0.0) deg--;
        if (deg <= 0 || hi < lo) return;
        if (deg == 1)
        {
            double r = -c[0] / c[1];
            AddIfIn(roots, r, lo, hi);
            return;
        }
        if (deg == 2)
        {
            double a = c[2], b = c[1], cc = c[0];
            double disc = b * b - 4 * a * cc;
            if (disc < 0) return;
            double sq = Math.Sqrt(disc);
            double q = -0.5 * (b + (b >= 0 ? sq : -sq));
            double r1 = q / a;
            double r2 = q != 0 ? cc / q : r1;
            if (r1 > r2) { double t = r1; r1 = r2; r2 = t; }
            AddIfIn(roots, r1, lo, hi);
            if (r2 != r1) AddIfIn(roots, r2, lo, hi);
            return;
        }
        var d = new double[deg];
        for (int i = 1; i <= deg; i++) d[i - 1] = i * c[i];
        var crit = new List<double>(deg);
        Find(d, deg - 1, lo, hi, crit);

        double prev = lo, fprev = Eval(c, deg, lo);
        for (int k = 0; k <= crit.Count; k++)
        {
            double next = k < crit.Count ? crit[k] : hi;
            double fnext = Eval(c, deg, next);
            if (fprev == 0.0) AddUnique(roots, prev);
            else if (fprev * fnext < 0) AddUnique(roots, Bisect(c, deg, prev, next, fprev));
            prev = next; fprev = fnext;
        }
        if (fprev == 0.0) AddUnique(roots, prev);
    }

    static void AddIfIn(List<double> roots, double r, double lo, double hi)
    {
        const double slack = 1e-13;
        if (r < lo - slack || r > hi + slack) return;
        AddUnique(roots, Math.Clamp(r, lo, hi));
    }

    static void AddUnique(List<double> roots, double r)
    {
        if (roots.Count > 0 && Math.Abs(roots[^1] - r) < 1e-14) return;
        roots.Add(r);
    }

    static double Bisect(double[] c, int deg, double a, double b, double fa)
    {
        for (int i = 0; i < 200; i++)
        {
            double m = 0.5 * (a + b);
            double fm = Eval(c, deg, m);
            if (fm == 0.0) return m;
            if (fa * fm < 0) b = m; else { a = m; fa = fm; }
            if (b - a <= 4e-16 * Math.Max(1.0, Math.Abs(a))) break;
        }
        return 0.5 * (a + b);
    }

    /// <summary>
    /// Earliest root in [0, tmax] at which the polynomial crosses from positive to negative
    /// (i.e. two bodies begin to overlap). Returns NaN if none.
    /// </summary>
    public static double FirstEntering(double[] c, int deg, double tmax)
    {
        var roots = new List<double>(4);
        Find(c, deg, 0.0, tmax, roots);
        foreach (double r in roots)
            if (EvalDerivative(c, deg, r) < 0) return r;
        return double.NaN;
    }
}
