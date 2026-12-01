using System;
namespace MksPool.Core;

/// <summary>2D double-precision vector. Table plane: X along the long axis, Y along the short axis.</summary>
public readonly struct Vec2
{
    public readonly double X, Y;
    public Vec2(double x, double y) { X = x; Y = y; }
    public static readonly Vec2 Zero = new(0, 0);
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(double s, Vec2 a) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, double s) => new(a.X / s, a.Y / s);
    public double Dot(Vec2 o) => X * o.X + Y * o.Y;
    public double Cross(Vec2 o) => X * o.Y - Y * o.X;
    public double LengthSq => X * X + Y * Y;
    public double Length => Math.Sqrt(X * X + Y * Y);
    public Vec2 Normalized() { double l = Length; return l > 0 ? new Vec2(X / l, Y / l) : Zero; }
    /// <summary>Rotated +90 degrees (counter-clockwise).</summary>
    public Vec2 Perp => new(-Y, X);
    public static Vec2 FromAngle(double a) => new(Math.Cos(a), Math.Sin(a));
    public override string ToString() => $"({X:G6}, {Y:G6})";
}
