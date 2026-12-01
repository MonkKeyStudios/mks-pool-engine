using System;
namespace MksPool.Core;

public enum MotionState : byte
{
    /// <summary>At rest.</summary>
    Stationary,
    /// <summary>Not translating; spinning about the vertical axis only.</summary>
    Spinning,
    /// <summary>Cloth contact point slips; kinetic friction acts.</summary>
    Sliding,
    /// <summary>Pure rolling; only rolling resistance acts.</summary>
    Rolling,
    /// <summary>Dropped into a pocket; removed from play.</summary>
    Pocketed
}

/// <summary>
/// Complete kinematic description of a ball between two events. Because friction accelerations are constant
/// within a motion state, position/velocity/spin are exact closed-form polynomials in time. This is what
/// makes event-driven simulation exact, and what makes replays/rendering free of integration error.
/// </summary>
public struct BallSnapshot
{
    public double T;
    public Vec2 Pos, Vel;
    /// <summary>Angular velocity (x,y horizontal; z vertical = english/side spin).</summary>
    public Vec3 W;
    public Quat Q;
    public MotionState State;
    public Vec2 Acc;
    /// <summary>Constant angular acceleration within the state (z is signed decay of side spin).</summary>
    public Vec3 Alpha;
    /// <summary>Absolute time at which this motion state ends.</summary>
    public double TEnd;

    public double WzAt(double dt)
    {
        double w = W.Z + Alpha.Z * dt;
        if ((W.Z > 0 && w < 0) || (W.Z < 0 && w > 0)) w = 0;
        return w;
    }

    public Vec3 WAt(double dt) => new(W.X + Alpha.X * dt, W.Y + Alpha.Y * dt, WzAt(dt));
    public Vec2 PosAt(double dt) => Pos + Vel * dt + Acc * (0.5 * dt * dt);
    public Vec2 VelAt(double dt) => Vel + Acc * dt;

    /// <summary>Exact state at absolute time t (t >= T). Orientation is integrated numerically when requested.</summary>
    public BallSnapshot AdvancedTo(double t, bool orientation)
    {
        double dt = t - T;
        if (dt <= 0) return this;
        var s = this;
        if (orientation && State != MotionState.Stationary && State != MotionState.Pocketed) s.Q = OrientationAfter(dt);
        s.Pos = PosAt(dt);
        s.Vel = VelAt(dt);
        s.W = WAt(dt);
        s.T = t;
        return s;
    }

    Quat OrientationAfter(double dt)
    {
        int steps = (int)Math.Clamp(Math.Ceiling(dt * 480.0), 1, 200000);
        double h = dt / steps;
        Quat q = Q;
        for (int k = 0; k < steps; k++)
        {
            Vec3 w = WAt((k + 0.5) * h);
            q = Quat.FromRotationVector(w * h) * q;
        }
        return q.Normalized();
    }
}

public sealed class BallState
{
    public readonly int Id;
    public BallSnapshot S;
    public int Version;
    public int PocketId = -1;
    public BallState(int id) { Id = id; }
    public bool Active => S.State != MotionState.Pocketed;
}
