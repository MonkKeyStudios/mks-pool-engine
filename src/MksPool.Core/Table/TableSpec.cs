using System;
using System.Collections.Generic;
namespace MksPool.Core;

/// <summary>Everything that defines a table's shape. All lengths in metres. Edit freely: geometry is generated from this.</summary>
public sealed class TableConfig
{
    /// <summary>Playing surface, cushion nose to cushion nose.</summary>
    public double Length = 2.54, Width = 1.27;
    /// <summary>Distance between jaw tips of a corner / side pocket.</summary>
    public double CornerMouth = 0.1143, SideMouth = 0.127;
    /// <summary>Jaw angle measured from the rail line toward the outside (degrees).</summary>
    public double CornerJawAngleDeg = 40, SideJawAngleDeg = 75;
    public double JawLength = 0.05;
    public double JawTipRadius = 0.006;
    /// <summary>Capture circle: ball is pocketed when its centre enters it. Depth measured outward from the mouth.</summary>
    public double CornerCaptureRadius = 0.05, CornerCaptureDepth = 0.035;
    public double SideCaptureRadius = 0.045, SideCaptureDepth = 0.030;
    public bool HasPockets = true;

    public static TableConfig NineFoot() => new();
    public static TableConfig EightFoot() => new() { Length = 2.235, Width = 1.1176 };
    public static TableConfig SevenFootBar() => new() { Length = 1.9812, Width = 0.9906, CornerMouth = 0.12, SideMouth = 0.13 };
}

public sealed class Segment
{
    public Vec2 A, B, N, Dir, Min, Max;
    public double Len;
    public bool IsJaw;
}

public sealed class Vertex
{
    public Vec2 P;
    public double Radius;
}

public sealed class Pocket
{
    public int Id;
    public string Name = "";
    public Vec2 Center, Mouth;
    public double Radius;
    public bool IsSide;
}

/// <summary>Immutable table geometry: cushion segments, jaw-tip vertices and pockets.</summary>
public sealed class TableSpec
{
    public TableConfig Config { get; }
    public double HalfL { get; }
    public double HalfW { get; }
    public Segment[] Segments { get; }
    public Vertex[] Vertices { get; }
    public Pocket[] Pockets { get; }

    public Vec2 HeadSpot => new(-Config.Length / 4, 0);
    public Vec2 FootSpot => new(Config.Length / 4, 0);
    public Vec2 CenterSpot => Vec2.Zero;

    public TableSpec(TableConfig c)
    {
        Config = c;
        HalfL = c.Length / 2; HalfW = c.Width / 2;
        var segs = new List<Segment>(); var verts = new List<Vertex>(); var pockets = new List<Pocket>();

        void AddSeg(Vec2 a, Vec2 b, Vec2 n, bool jaw)
        {
            var d = b - a; double len = d.Length;
            segs.Add(new Segment { A = a, B = b, N = n, Dir = d / len, Len = len, IsJaw = jaw,
                Min = new Vec2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)), Max = new Vec2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)) });
        }
        void AddVert(Vec2 p)
        {
            foreach (var v in verts) if ((v.P - p).LengthSq < 1e-12) return;
            verts.Add(new Vertex { P = p, Radius = c.JawTipRadius });
        }

        if (!c.HasPockets)
        {
            // Carom table: four full-length rails, corner vertices keep the corners solid.
            for (int sy = -1; sy <= 1; sy += 2) AddSeg(new Vec2(-HalfL, sy * HalfW), new Vec2(HalfL, sy * HalfW), new Vec2(0, -sy), false);
            for (int sx = -1; sx <= 1; sx += 2) AddSeg(new Vec2(sx * HalfL, -HalfW), new Vec2(sx * HalfL, HalfW), new Vec2(-sx, 0), false);
            foreach (var sg in segs.ToArray()) { AddVert(sg.A); AddVert(sg.B); }
        }
        else
        {
            double s = c.CornerMouth / Math.Sqrt(2.0);
            double side = c.SideMouth / 2;
            for (int sy = -1; sy <= 1; sy += 2)
            {
                AddSeg(new Vec2(-(HalfL - s), sy * HalfW), new Vec2(-side, sy * HalfW), new Vec2(0, -sy), false);
                AddSeg(new Vec2(side, sy * HalfW), new Vec2(HalfL - s, sy * HalfW), new Vec2(0, -sy), false);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                AddSeg(new Vec2(sx * HalfL, -(HalfW - s)), new Vec2(sx * HalfL, HalfW - s), new Vec2(-sx, 0), false);
            foreach (var sg in segs.ToArray()) { AddVert(sg.A); AddVert(sg.B); }

            double phi = c.CornerJawAngleDeg * Math.PI / 180.0, th = c.SideJawAngleDeg * Math.PI / 180.0;
            int pid = 0;
            // Corner pockets, ids: 0 (-x,+y)  2 (+x,+y)  3 (+x,-y)  5 (-x,-y); side pockets 1 (0,+y), 4 (0,-y)
            var order = new (int sx, int sy, int id, string name)[] { (-1, 1, 0, "Top-Left"), (1, 1, 2, "Top-Right"), (1, -1, 3, "Bottom-Right"), (-1, -1, 5, "Bottom-Left") };
            foreach (var (sx, sy, id, name) in order)
            {
                var tipX = new Vec2(sx * (HalfL - s), sy * HalfW);
                var tipY = new Vec2(sx * HalfL, sy * (HalfW - s));
                var dX = new Vec2(sx * Math.Cos(phi), sy * Math.Sin(phi));
                var nX = new Vec2(sx * Math.Sin(phi), -sy * Math.Cos(phi));
                var dY = new Vec2(sx * Math.Sin(phi), sy * Math.Cos(phi));
                var nY = new Vec2(-sx * Math.Cos(phi), sy * Math.Sin(phi));
                var endX = tipX + dX * c.JawLength; var endY = tipY + dY * c.JawLength;
                AddSeg(tipX, endX, nX, true); AddSeg(tipY, endY, nY, true);
                AddVert(endX); AddVert(endY);
                var mouth = (tipX + tipY) * 0.5; var u = new Vec2(sx, sy) / Math.Sqrt(2.0);
                pockets.Add(new Pocket { Id = id, Name = name, Mouth = mouth, Center = mouth + u * c.CornerCaptureDepth, Radius = c.CornerCaptureRadius });
                pid++;
            }
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var tip = new Vec2(sx * side, sy * HalfW);
                    var d = new Vec2(-sx * Math.Cos(th), sy * Math.Sin(th));
                    var n = new Vec2(-sx * Math.Sin(th), -sy * Math.Cos(th));
                    var end = tip + d * c.JawLength;
                    AddSeg(tip, end, n, true); AddVert(end);
                }
                var mouth = new Vec2(0, sy * HalfW);
                pockets.Add(new Pocket { Id = sy > 0 ? 1 : 4, Name = sy > 0 ? "Top-Side" : "Bottom-Side", IsSide = true, Mouth = mouth,
                    Center = new Vec2(0, sy * (HalfW + c.SideCaptureDepth)), Radius = c.SideCaptureRadius });
            }
            pockets.Sort((a, b) => a.Id.CompareTo(b.Id));
        }
        Segments = segs.ToArray(); Vertices = verts.ToArray(); Pockets = pockets.ToArray();
    }

    public static TableSpec NineFoot() => new(TableConfig.NineFoot());

    /// <summary>True if p lies inside the playing rectangle (ignores pocket openings).</summary>
    public bool InsideRect(Vec2 p, double margin = 0) => Math.Abs(p.X) <= HalfL + margin && Math.Abs(p.Y) <= HalfW + margin;
}
