using System;
namespace MksPool.Core;

/// <summary>Unit quaternion for ball orientation (visual only; physics does not depend on it).</summary>
public readonly struct Quat
{
    public readonly double W, X, Y, Z;
    public Quat(double w, double x, double y, double z) { W = w; X = x; Y = y; Z = z; }
    public static readonly Quat Identity = new(1, 0, 0, 0);
    public static Quat operator *(Quat a, Quat b) => new(
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
        a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
        a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);
    /// <summary>Rotation by |rv| radians about the axis rv/|rv|.</summary>
    public static Quat FromRotationVector(Vec3 rv)
    {
        double ang = rv.Length;
        if (ang < 1e-15) return new Quat(1, rv.X * 0.5, rv.Y * 0.5, rv.Z * 0.5);
        double h = ang * 0.5, s = Math.Sin(h) / ang;
        return new Quat(Math.Cos(h), rv.X * s, rv.Y * s, rv.Z * s);
    }
    public Quat Normalized()
    {
        double n = Math.Sqrt(W * W + X * X + Y * Y + Z * Z);
        return n > 0 ? new Quat(W / n, X / n, Y / n, Z / n) : Identity;
    }
    public override string ToString() => $"({W:G5}, {X:G5}, {Y:G5}, {Z:G5})";
}
