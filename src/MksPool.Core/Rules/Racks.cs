using System;
using MksPool.Core;
namespace MksPool.Rules;

public static class Racks
{
    /// <summary>Triangle with apex at `apex`, rows extending toward +X (the foot rail). Index is row-major.</summary>
    public static Vec2[] Triangle(Vec2 apex, int rows, double R, double gap = 5e-7)
    {
        var list = new System.Collections.Generic.List<Vec2>();
        double dx = Math.Sqrt(3) * R + gap, dy = R + gap;
        for (int row = 0; row < rows; row++)
            for (int k = 0; k <= row; k++)
                list.Add(new Vec2(apex.X + row * dx, (k - row / 2.0) * 2 * dy));
        return list.ToArray();
    }

    /// <summary>Diamond rows 1,2,3,2,1 (9-ball).</summary>
    public static Vec2[] Diamond(Vec2 apex, double R, double gap = 5e-7)
    {
        int[] counts = { 1, 2, 3, 2, 1 };
        var list = new System.Collections.Generic.List<Vec2>();
        double dx = Math.Sqrt(3) * R + gap, dy = R + gap;
        for (int row = 0; row < counts.Length; row++)
            for (int k = 0; k < counts[row]; k++)
                list.Add(new Vec2(apex.X + row * dx, (k - (counts[row] - 1) / 2.0) * 2 * dy));
        return list.ToArray();
    }

    public static void Shuffle<T>(T[] a, Random rng)
    {
        for (int i = a.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
    }
}
