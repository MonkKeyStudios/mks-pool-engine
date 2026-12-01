using System;
using System.Collections.Generic;
namespace MksPool.Core;

public enum SimEventKind : byte { Cue, BallBall, Rail, Jaw, Pocket }

/// <summary>Logged physical event; the interface the rules layer, audio and effects consume.</summary>
public readonly struct SimEvent
{
    public readonly double Time;
    public readonly SimEventKind Kind;
    public readonly int BallA;
    /// <summary>Second ball for BallBall; pocket id for Pocket; otherwise -1.</summary>
    public readonly int BallB;
    /// <summary>Segment / vertex / pocket index.</summary>
    public readonly int Feature;
    /// <summary>Impact speed along the contact normal (m/s); drives sound volume.</summary>
    public readonly double Speed;
    public readonly Vec2 Pos;
    public SimEvent(double time, SimEventKind kind, int a, int b, int feature, double speed, Vec2 pos)
    { Time = time; Kind = kind; BallA = a; BallB = b; Feature = feature; Speed = speed; Pos = pos; }
    public override string ToString() => $"t={Time:F4} {Kind} a={BallA} b={BallB} f={Feature} v={Speed:F3} @{Pos}";
}

/// <summary>Per-ball keyframes captured during simulation; exact state at any time can be evaluated afterwards.</summary>
public sealed class Recording
{
    readonly List<BallSnapshot>[] _keys;
    readonly bool _orientation;
    public Recording(int balls, bool orientation)
    {
        _keys = new List<BallSnapshot>[balls];
        for (int i = 0; i < balls; i++) _keys[i] = new List<BallSnapshot>();
        _orientation = orientation;
    }
    public int BallCount => _keys.Length;
    public IReadOnlyList<BallSnapshot> Keyframes(int ball) => _keys[ball];
    internal void Add(int ball, in BallSnapshot s) => _keys[ball].Add(s);
    public double EndTime
    {
        get { double t = 0; foreach (var k in _keys) if (k.Count > 0) t = Math.Max(t, k[^1].T); return t; }
    }

    /// <summary>Exact ball state at absolute time t.</summary>
    public BallSnapshot At(int ball, double t)
    {
        var k = _keys[ball];
        if (k.Count == 0) throw new InvalidOperationException("No keyframes for ball " + ball);
        int lo = 0, hi = k.Count - 1;
        while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (k[mid].T <= t) lo = mid; else hi = mid - 1; }
        var s = k[lo];
        if (t <= s.T) return s;
        double tt = Math.Min(t, s.TEnd);
        return s.AdvancedTo(tt, _orientation);
    }
}
