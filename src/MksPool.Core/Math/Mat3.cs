using System;
namespace MksPool.Core;

public readonly struct Mat3
{
    public readonly double M00, M01, M02, M10, M11, M12, M20, M21, M22;
    public Mat3(double m00, double m01, double m02, double m10, double m11, double m12, double m20, double m21, double m22)
    { M00 = m00; M01 = m01; M02 = m02; M10 = m10; M11 = m11; M12 = m12; M20 = m20; M21 = m21; M22 = m22; }
    public static Mat3 Diagonal(double a, double b, double c) => new(a, 0, 0, 0, b, 0, 0, 0, c);
    public static Mat3 Outer(Vec3 a, Vec3 b) => new(a.X * b.X, a.X * b.Y, a.X * b.Z, a.Y * b.X, a.Y * b.Y, a.Y * b.Z, a.Z * b.X, a.Z * b.Y, a.Z * b.Z);
    public static Mat3 operator +(Mat3 a, Mat3 b) => new(a.M00 + b.M00, a.M01 + b.M01, a.M02 + b.M02, a.M10 + b.M10, a.M11 + b.M11, a.M12 + b.M12, a.M20 + b.M20, a.M21 + b.M21, a.M22 + b.M22);
    public static Mat3 operator -(Mat3 a, Mat3 b) => new(a.M00 - b.M00, a.M01 - b.M01, a.M02 - b.M02, a.M10 - b.M10, a.M11 - b.M11, a.M12 - b.M12, a.M20 - b.M20, a.M21 - b.M21, a.M22 - b.M22);
    public static Mat3 operator *(Mat3 a, double s) => new(a.M00 * s, a.M01 * s, a.M02 * s, a.M10 * s, a.M11 * s, a.M12 * s, a.M20 * s, a.M21 * s, a.M22 * s);
    public static Vec3 operator *(Mat3 m, Vec3 v) => new(
        m.M00 * v.X + m.M01 * v.Y + m.M02 * v.Z,
        m.M10 * v.X + m.M11 * v.Y + m.M12 * v.Z,
        m.M20 * v.X + m.M21 * v.Y + m.M22 * v.Z);

    /// <summary>Solve M x = rhs by Cramer's rule. Returns false if (near-)singular.</summary>
    public bool TrySolve(Vec3 rhs, out Vec3 x)
    {
        double c0 = M11 * M22 - M12 * M21, c1 = M12 * M20 - M10 * M22, c2 = M10 * M21 - M11 * M20;
        double det = M00 * c0 + M01 * c1 + M02 * c2;
        if (Math.Abs(det) < 1e-18) { x = Vec3.Zero; return false; }
        double inv = 1.0 / det;
        double x0 = (rhs.X * c0 + M01 * (M12 * rhs.Z - rhs.Y * M22) + M02 * (rhs.Y * M21 - M11 * rhs.Z)) * inv;
        double x1 = (M00 * (rhs.Y * M22 - M12 * rhs.Z) + rhs.X * c1 + M02 * (M10 * rhs.Z - rhs.Y * M20)) * inv;
        double x2 = (M00 * (M11 * rhs.Z - rhs.Y * M21) + M01 * (rhs.Y * M20 - M10 * rhs.Z) + rhs.X * c2) * inv;
        x = new Vec3(x0, x1, x2);
        return true;
    }
}
