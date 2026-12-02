using System;
using System.Collections.Generic;
namespace MksPool.Core;

/// <summary>
/// Event-driven pool physics.
///
/// Between events every ball follows an exact quadratic trajectory (constant friction deceleration), so the next
/// collision of any kind is found by solving polynomials, then the simulation jumps straight to it. No time step,
/// no tunnelling, fully deterministic, and fast enough to evaluate thousands of candidate shots.
/// Events: ball-ball, ball-cushion (segments and jaw tips), ball-pocket, and motion-state transitions
/// (sliding to rolling, rolling to rest, side-spin ending).
/// </summary>
public sealed class PoolSimulator
{
    public readonly PhysicsParams P;
    public readonly TableSpec Table;
    public readonly List<BallState> Balls = new();
    public readonly List<SimEvent> Events = new();
    public double Time { get; private set; }
    public Recording? Recording { get; private set; }
    /// <summary>Track ball orientation (visuals only). Disable for AI look-ahead for speed.</summary>
    public bool TrackOrientation = true;
    public bool KeepEventLog = true;
    public long ProcessedEvents { get; private set; }
    public long MaxEvents = 200_000;
    public bool Aborted { get; private set; }
    public string? AbortReason { get; private set; }

    enum QKind : byte { Transition, BallBall, Segment, Vertex, Pocket }
    readonly struct QEvent
    {
        public readonly double Time; public readonly QKind Kind; public readonly int A, B, F, VA, VB;
        public QEvent(double t, QKind k, int a, int b, int f, int va, int vb) { Time = t; Kind = k; A = a; B = b; F = f; VA = va; VB = vb; }
    }

    readonly PriorityQueue<QEvent, (double, long)> _q = new();
    long _seq;
    double _lastEventTime = double.NegativeInfinity;
    int _sameTimeCount;

    public PoolSimulator(TableSpec table, PhysicsParams p) { Table = table; P = p; }

    // ------------------------------------------------------------------ setup

    public BallState AddBall(Vec2 pos)
    {
        var b = new BallState(Balls.Count);
        b.S = new BallSnapshot { T = Time, Pos = pos, Q = Quat.Identity, State = MotionState.Stationary, TEnd = double.PositiveInfinity };
        Balls.Add(b);
        return b;
    }

    /// <summary>Put a ball (active or pocketed) at rest at a position. Only valid while the table is at rest.</summary>
    public void PlaceBall(int id, Vec2 pos)
    {
        var b = Balls[id];
        b.S = new BallSnapshot { T = Time, Pos = pos, Q = b.Active ? b.S.Q : Quat.Identity, State = MotionState.Stationary, TEnd = double.PositiveInfinity };
        b.PocketId = -1;
        b.Version++;
    }

    public void BeginRecording()
    {
        Recording = new Recording(Balls.Count, TrackOrientation);
        foreach (var b in Balls) Recording.Add(b.Id, b.S);
    }

    /// <summary>True when no ball is moving.</summary>
    public bool AtRest
    {
        get
        {
            foreach (var b in Balls)
                if (b.S.State == MotionState.Sliding || b.S.State == MotionState.Rolling || b.S.State == MotionState.Spinning) return false;
            return true;
        }
    }

    // ------------------------------------------------------------------ running

    /// <summary>Process events until all balls are at rest, or until maxDuration seconds of shot time have passed (safety limit).</summary>
    public void RunUntilRest(double maxDuration = 600)
    {
        double limit = Time + maxDuration;
        while (_q.Count > 0)
        {
            if (!ProcessNext(limit)) break;
        }
    }

    /// <summary>Process all events up to absolute time t.</summary>
    public void RunUntil(double t)
    {
        while (_q.Count > 0)
        {
            if (!ProcessNext(t)) break;
        }
        if (!Aborted && t > Time) Time = t;
    }

    bool ProcessNext(double limitTime)
    {
        if (Aborted) return false;
        while (_q.Count > 0)
        {
            _q.TryPeek(out var top, out var pri);
            if (pri.Item1 > limitTime) return false;
            _q.Dequeue();
            if (!IsValid(top)) continue;
            if (++ProcessedEvents > MaxEvents) { Abort("event limit exceeded"); return false; }
            if (Math.Abs(top.Time - _lastEventTime) < 1e-12) { if (++_sameTimeCount > 20000) { Abort("zero-time event loop"); return false; } }
            else { _sameTimeCount = 0; _lastEventTime = top.Time; }
            Time = Math.Max(Time, top.Time);
            Execute(top);
            return true;
        }
        return false;
    }

    void Abort(string why) { Aborted = true; AbortReason = why; }

    bool IsValid(in QEvent e) => Balls[e.A].Version == e.VA && (e.B < 0 || Balls[e.B].Version == e.VB);

    void Execute(in QEvent e)
    {
        var a = Balls[e.A];
        switch (e.Kind)
        {
            case QKind.Transition:
                Advance(a, Time);
                Commit(a);
                break;
            case QKind.BallBall:
            {
                var b = Balls[e.B];
                Advance(a, Time); Advance(b, Time);
                CollideBalls(a, b);
                Finish(a); Finish(b);
                Schedule(a); Schedule(b);
                break;
            }
            case QKind.Segment:
            {
                Advance(a, Time);
                var seg = Table.Segments[e.F];
                ApplyCushion(a, seg.N, e.F, seg.IsJaw ? SimEventKind.Jaw : SimEventKind.Rail);
                Commit(a);
                break;
            }
            case QKind.Vertex:
            {
                Advance(a, Time);
                var v = Table.Vertices[e.F];
                var n = (a.S.Pos - v.P).Normalized();
                ApplyCushion(a, n, e.F, SimEventKind.Jaw);
                Commit(a);
                break;
            }
            case QKind.Pocket:
            {
                Advance(a, Time);
                a.S.State = MotionState.Pocketed; a.S.Vel = Vec2.Zero; a.S.Acc = Vec2.Zero;
                a.S.W = Vec3.Zero; a.S.Alpha = Vec3.Zero; a.S.TEnd = double.PositiveInfinity;
                a.PocketId = Table.Pockets[e.F].Id;
                a.Version++;
                Recording?.Add(a.Id, a.S);
                Log(new SimEvent(Time, SimEventKind.Pocket, a.Id, a.PocketId, e.F, 0, a.S.Pos));
                break;
            }
        }
    }

    void Log(in SimEvent e) { if (KeepEventLog) Events.Add(e); }

    // ------------------------------------------------------------------ ball kinematics

    void Advance(BallState b, double t)
    {
        if (b.S.State == MotionState.Pocketed) return;
        b.S = b.S.AdvancedTo(t, TrackOrientation);
    }

    /// <summary>Classify motion state from current velocity/spin and set constant accelerations + end time.</summary>
    void Classify(BallState b)
    {
        ref var s = ref b.S;
        double R = P.BallRadius, g = P.Gravity;
        var u = new Vec2(s.Vel.X - R * s.W.Y, s.Vel.Y + R * s.W.X);
        double ul = u.Length, vl = s.Vel.Length;
        double az = Math.Abs(s.W.Z) > P.SpinEps ? -Math.Sign(s.W.Z) * P.SpinDecay : 0.0;
        s.TEnd = double.PositiveInfinity;

        if (ul > P.SlipEps)
        {
            var uh = u / ul;
            double mg = P.MuSlide * g;
            s.State = MotionState.Sliding;
            s.Acc = uh * -mg;
            double k = 5.0 * mg / (2.0 * R);
            s.Alpha = new Vec3(-k * uh.Y, k * uh.X, az);
            s.TEnd = s.T + ul / (3.5 * mg);
        }
        else if (vl > P.VelEps)
        {
            var vh = s.Vel / vl;
            double mr = P.MuRoll * g;
            s.State = MotionState.Rolling;
            s.W = new Vec3(-s.Vel.Y / R, s.Vel.X / R, s.W.Z);
            s.Acc = vh * -mr;
            s.Alpha = new Vec3(-s.Acc.Y / R, s.Acc.X / R, az);
            if (mr > 0) s.TEnd = s.T + vl / mr;
        }
        else
        {
            s.Vel = Vec2.Zero; s.Acc = Vec2.Zero;
            s.W = new Vec3(0, 0, s.W.Z);
            if (az != 0.0)
            {
                s.State = MotionState.Spinning;
                s.Alpha = new Vec3(0, 0, az);
                s.TEnd = s.T + Math.Abs(s.W.Z) / P.SpinDecay;
            }
            else
            {
                s.State = MotionState.Stationary;
                s.W = Vec3.Zero; s.Alpha = Vec3.Zero;
            }
        }
    }

    /// <summary>Re-classify after any change, bump version, record keyframe.</summary>
    void Finish(BallState b)
    {
        Classify(b);
        b.Version++;
        Recording?.Add(b.Id, b.S);
    }

    void Commit(BallState b) { Finish(b); Schedule(b); }

    // ------------------------------------------------------------------ cue

    /// <summary>Strike a ball with the cue at the current time. Returns false if the offset exceeded the miscue limit (it is clamped).</summary>
    public bool Strike(int ballId, in ShotParams shot)
    {
        var b = Balls[ballId];
        Advance(b, Time);
        double R = P.BallRadius, m = P.BallMass, I = P.Inertia;
        double ca = Math.Cos(shot.Azimuth), sa = Math.Sin(shot.Azimuth);
        double ce = Math.Cos(shot.Elevation), se = Math.Sin(shot.Elevation);
        var d = new Vec3(ca, sa, 0);
        var lat = new Vec3(-sa, ca, 0);
        var u = new Vec3(d.X * ce, d.Y * ce, -se);          // cue axis (forward and down)
        var up = new Vec3(d.X * se, d.Y * se, ce);          // perpendicular to cue axis, upward

        double a = shot.OffsetX * R, bb = shot.OffsetY * R;
        double off = Math.Sqrt(a * a + bb * bb), lim = P.MiscueLimit * R;
        bool ok = true;
        if (off > lim) { a *= lim / off; bb *= lim / off; ok = false; }
        double c = Math.Sqrt(Math.Max(R * R - a * a - bb * bb, 0));
        var r = u * -c + lat * a + up * bb;                 // contact point relative to ball centre

        double ru = Vec3.Dot(r, u);
        double effInv = (u.X * u.X + u.Y * u.Y) / m + (R * R - ru * ru) / I;
        double J = (1 + P.CueTipRestitution) * shot.Speed / (1.0 / P.CueMass + effInv);
        var imp = u * J;

        b.S.Vel = b.S.Vel + new Vec2(imp.X, imp.Y) / m;
        var dw = Vec3.Cross(r, imp) / I;
        b.S.W = b.S.W + dw;
        Log(new SimEvent(Time, SimEventKind.Cue, ballId, -1, -1, shot.Speed, b.S.Pos));
        Commit(b);
        return ok;
    }

    // ------------------------------------------------------------------ impacts

    void CollideBalls(BallState a, BallState b)
    {
        double R = P.BallRadius, m = P.BallMass, I = P.Inertia;
        var nb = (a.S.Pos - b.S.Pos).Normalized();   // from b to a: impulse normal on a
        var tb = nb.Perp;
        Vec3 Wb(BallSnapshot s) => new(s.W.X * nb.X + s.W.Y * nb.Y, s.W.X * tb.X + s.W.Y * tb.Y, s.W.Z);
        var va = new Vec3(a.S.Vel.Dot(nb), a.S.Vel.Dot(tb), 0);
        var vb = new Vec3(b.S.Vel.Dot(nb), b.S.Vel.Dot(tb), 0);
        var ra = new Vec3(-R, 0, 0);
        var rb = new Vec3(R, 0, 0);
        var vc = (va + Vec3.Cross(Wb(a.S), ra)) - (vb + Vec3.Cross(Wb(b.S), rb));
        double vn = vc.X;
        if (vn >= 0) return;

        double slip = Math.Sqrt(vc.Y * vc.Y + vc.Z * vc.Z);
        double mu = P.BallBallFriction(slip);
        double cT = 2.0 / m + 2.0 * R * R / I, cZ = 2.0 * R * R / I;
        var M = Mat3.Diagonal(2.0 / m, cT, cZ);
        var imp = ImpactSolver.Solve(M, vc, P.BallBallRestitution, mu, P.MinSeparationSpeed);

        var dvA = nb * (imp.X / m) + tb * (imp.Y / m);
        a.S.Vel = a.S.Vel + dvA;
        b.S.Vel = b.S.Vel - dvA;
        var dwA = Vec3.Cross(ra, imp) / I;
        var dwB = Vec3.Cross(rb, imp * -1.0) / I;
        a.S.W = a.S.W + new Vec3(dwA.X * nb.X + dwA.Y * tb.X, dwA.X * nb.Y + dwA.Y * tb.Y, dwA.Z);
        b.S.W = b.S.W + new Vec3(dwB.X * nb.X + dwB.Y * tb.X, dwB.X * nb.Y + dwB.Y * tb.Y, dwB.Z);
        Log(new SimEvent(Time, SimEventKind.BallBall, a.Id, b.Id, -1, -vn, (a.S.Pos + b.S.Pos) * 0.5));
    }

    void ApplyCushion(BallState b, Vec2 n, int feature, SimEventKind kind)
    {
        ref var s = ref b.S;
        double R = P.BallRadius, m = P.BallMass, I = P.Inertia;
        double vnC = s.Vel.Dot(n);
        if (vnC >= 0) return;
        var t = n.Perp;
        double h = P.CushionNoseHeight - R;
        double rho = Math.Sqrt(Math.Max(R * R - h * h, 0));
        var r = new Vec3(-rho, 0, h);
        var wb = new Vec3(s.W.X * n.X + s.W.Y * n.Y, s.W.X * t.X + s.W.Y * t.Y, s.W.Z);
        var vb = new Vec3(vnC, s.Vel.Dot(t), 0);
        var vc3 = vb + Vec3.Cross(wb, r);

        // Contact normal of a smooth sphere on a rounded nose passes through the ball centre: it points inward and
        // slightly DOWN into the cloth. Using it (instead of a horizontal normal) means no spurious torque, and the
        // restitution parameter equals the centre-of-mass rebound ratio of a spin-free head-on hit.
        var cN = new Vec3(rho / R, 0, -h / R);
        var tT = new Vec3(0, 1, 0);
        var wW = Vec3.Cross(cN, tT);
        var vc = new Vec3(Vec3.Dot(vc3, cN), Vec3.Dot(vc3, tT), Vec3.Dot(vc3, wW));
        vc = new Vec3(Math.Min(vc.X, vnC * (rho / R)), vc.Y, vc.Z);
        double speed = -vc.X;
        double e = P.CushionRestitution(speed);

        var Mw = Mat3.Diagonal(1.0 / m, 1.0 / m, 0) + (Mat3.Diagonal(R * R, R * R, R * R) - Mat3.Outer(r, r)) * (1.0 / I);
        var c0 = Mw * cN; var c1 = Mw * tT; var c2 = Mw * wW;
        var M = new Mat3(Vec3.Dot(cN, c0), Vec3.Dot(cN, c1), Vec3.Dot(cN, c2),
                         Vec3.Dot(tT, c0), Vec3.Dot(tT, c1), Vec3.Dot(tT, c2),
                         Vec3.Dot(wW, c0), Vec3.Dot(wW, c1), Vec3.Dot(wW, c2));
        var impB = ImpactSolver.Solve(M, vc, e, P.CushionFriction, P.MinSeparationSpeed);
        var imp = cN * impB.X + tT * impB.Y + wW * impB.Z;   // impulse in (n, t, z) coordinates

        s.Vel = s.Vel + n * (imp.X / m) + t * (imp.Y / m);
        var dw = Vec3.Cross(r, imp) / I;
        s.W = s.W + new Vec3(dw.X * n.X + dw.Y * t.X, dw.X * n.Y + dw.Y * t.Y, dw.Z);
        double vn2 = s.Vel.Dot(n);
        if (vn2 < P.MinSeparationSpeed) s.Vel = s.Vel + n * (P.MinSeparationSpeed - vn2);
        Log(new SimEvent(Time, kind, b.Id, -1, feature, speed, s.Pos));
    }

    // ------------------------------------------------------------------ scheduling

    void Enqueue(double time, QKind kind, int a, int b, int f)
    {
        int vb = b >= 0 ? Balls[b].Version : 0;
        _q.Enqueue(new QEvent(time, kind, a, b, f, Balls[a].Version, vb), (time, _seq++));
    }

    static void AxisRange(double p, double v, double a, double tmax, out double lo, out double hi)
    {
        double p1 = p + v * tmax + 0.5 * a * tmax * tmax;
        lo = Math.Min(p, p1); hi = Math.Max(p, p1);
        if (a != 0)
        {
            double ts = -v / a;
            if (ts > 0 && ts < tmax)
            {
                double pe = p + v * ts + 0.5 * a * ts * ts;
                if (pe < lo) lo = pe; if (pe > hi) hi = pe;
            }
        }
    }

    /// <summary>Schedule all future events of ball a, from the current simulation time. a must be advanced to Time.</summary>
    void Schedule(BallState a)
    {
        ref var sa = ref a.S;
        if (sa.State == MotionState.Pocketed) return;
        if (!double.IsPositiveInfinity(sa.TEnd)) Enqueue(Math.Max(Time, sa.TEnd), QKind.Transition, a.Id, -1, 0);
        if (sa.State != MotionState.Sliding && sa.State != MotionState.Rolling)
        {
            // A ball that is now at rest / spinning / just changed state invalidated every moving ball's planned
            // collision with it, so each moving ball must re-plan against it.
            double Rr = P.BallRadius;
            foreach (var m in Balls)
            {
                if (m.Id == a.Id || !m.Active) continue;
                if (m.S.State != MotionState.Sliding && m.S.State != MotionState.Rolling) continue;
                Advance(m, Time);
                SchedulePair(m, a, Math.Max(m.S.TEnd - Time, 0), Rr);
            }
            return;
        }

        double R = P.BallRadius;
        double tmaxA = Math.Max(sa.TEnd - Time, 0);
        AxisRange(sa.Pos.X, sa.Vel.X, sa.Acc.X, tmaxA, out double ax0, out double ax1);
        AxisRange(sa.Pos.Y, sa.Vel.Y, sa.Acc.Y, tmaxA, out double ay0, out double ay1);

        // ball-ball
        foreach (var b in Balls)
        {
            if (b.Id == a.Id || !b.Active) continue;
            SchedulePair(a, b, tmaxA, R);
        }

        // cushions (segments)
        double pad = R + 1e-6;
        var segs = Table.Segments;
        for (int i = 0; i < segs.Length; i++)
        {
            var sg = segs[i];
            if (ax1 + pad < sg.Min.X || ax0 - pad > sg.Max.X || ay1 + pad < sg.Min.Y || ay0 - pad > sg.Max.Y) continue;
            ScheduleSegment(a, i, sg, tmaxA, R);
        }
        // jaw tips
        var verts = Table.Vertices;
        for (int i = 0; i < verts.Length; i++)
        {
            var v = verts[i]; double rr = R + v.Radius + 1e-6;
            if (ax1 + rr < v.P.X || ax0 - rr > v.P.X || ay1 + rr < v.P.Y || ay0 - rr > v.P.Y) continue;
            ScheduleCircle(a, QKind.Vertex, i, v.P, R + v.Radius, tmaxA);
        }
        // pockets
        var pk = Table.Pockets;
        for (int i = 0; i < pk.Length; i++)
        {
            var p = pk[i];
            if (ax1 < p.Center.X - p.Radius || ax0 > p.Center.X + p.Radius || ay1 < p.Center.Y - p.Radius || ay0 > p.Center.Y + p.Radius) continue;
            ScheduleCircle(a, QKind.Pocket, i, p.Center, p.Radius, tmaxA);
        }
    }

    void SchedulePair(BallState a, BallState b, double tmaxA, double R)
    {
        ref var sa = ref a.S; ref var sb = ref b.S;
        double tmaxB = Math.Max(sb.TEnd - Time, 0);
        bool movingA = sa.State == MotionState.Sliding || sa.State == MotionState.Rolling;
        bool movingB = sb.State == MotionState.Sliding || sb.State == MotionState.Rolling;
        if (!movingA && !movingB) return;
        double tw = Math.Min(movingA ? tmaxA : double.PositiveInfinity, movingB ? tmaxB : double.PositiveInfinity);
        if (double.IsPositiveInfinity(tw)) return;

        double dtb = Time - sb.T;
        var pb = sb.PosAt(dtb); var vb = sb.VelAt(dtb);
        var accB = movingB ? sb.Acc : Vec2.Zero;
        var accA = movingA ? sa.Acc : Vec2.Zero;
        var vA = movingA ? sa.Vel : Vec2.Zero;
        var vB = movingB ? vb : Vec2.Zero;

        // broad phase
        AxisRange(sa.Pos.X, vA.X, accA.X, tw, out double a0, out double a1);
        AxisRange(pb.X, vB.X, accB.X, tw, out double b0, out double b1);
        double D = 2 * R + 1e-6;
        if (a1 + D < b0 || b1 + D < a0) return;
        AxisRange(sa.Pos.Y, vA.Y, accA.Y, tw, out a0, out a1);
        AxisRange(pb.Y, vB.Y, accB.Y, tw, out b0, out b1);
        if (a1 + D < b0 || b1 + D < a0) return;

        var dp = sa.Pos - pb; var dv = vA - vB; var da = accA - accB;
        double f0 = dp.LengthSq - 4 * R * R;
        double tau;
        if (f0 <= 0 && dp.Dot(dv) < 0) tau = 0;
        else
        {
            var c = new double[] { f0, 2 * dp.Dot(dv), dv.Dot(dv) + dp.Dot(da), dv.Dot(da), 0.25 * da.Dot(da) };
            tau = PolyRoots.FirstEntering(c, 4, tw);
            if (double.IsNaN(tau)) return;
        }
        Enqueue(Time + tau, QKind.BallBall, a.Id, b.Id, -1);
    }

    void ScheduleSegment(BallState a, int idx, Segment sg, double tmax, double R)
    {
        ref var sa = ref a.S;
        double g0 = sg.N.Dot(sa.Pos - sg.A) - R;
        if (g0 < -R) return;
        double g1 = sg.N.Dot(sa.Vel), g2 = 0.5 * sg.N.Dot(sa.Acc);
        double tau;
        if (g0 <= 0 && g1 < 0) tau = 0;
        else
        {
            var c = new double[] { g0, g1, g2 };
            tau = PolyRoots.FirstEntering(c, 2, tmax);
            if (double.IsNaN(tau)) return;
        }
        var pos = sa.PosAt(tau);
        double along = (pos - sg.A).Dot(sg.Dir);
        if (along < 0 || along > sg.Len) return;
        Enqueue(Time + tau, QKind.Segment, a.Id, -1, idx);
    }

    void ScheduleCircle(BallState a, QKind kind, int idx, Vec2 center, double radius, double tmax)
    {
        ref var sa = ref a.S;
        var dp = sa.Pos - center;
        double f0 = dp.LengthSq - radius * radius;
        double tau;
        if (f0 <= 0 && (kind == QKind.Pocket || dp.Dot(sa.Vel) < 0)) tau = 0;
        else
        {
            var c = new double[] { f0, 2 * dp.Dot(sa.Vel), sa.Vel.Dot(sa.Vel) + dp.Dot(sa.Acc), sa.Vel.Dot(sa.Acc), 0.25 * sa.Acc.Dot(sa.Acc) };
            tau = PolyRoots.FirstEntering(c, 4, tmax);
            if (double.IsNaN(tau)) return;
        }
        Enqueue(Time + tau, kind, a.Id, -1, idx);
    }

    // ------------------------------------------------------------------ utilities

    /// <summary>Total kinetic (translational + rotational) energy of all active balls, joules.</summary>
    public double TotalEnergy()
    {
        double e = 0, m = P.BallMass, I = P.Inertia;
        foreach (var b in Balls)
        {
            if (!b.Active) continue;
            var s = b.S.AdvancedTo(Time, false);
            e += 0.5 * m * s.Vel.LengthSq + 0.5 * I * s.W.LengthSq;
        }
        return e;
    }

    /// <summary>Current state of a ball at the simulator's time.</summary>
    public BallSnapshot StateOf(int id) => Balls[id].S.AdvancedTo(Time, false);

    /// <summary>Independent copy of the current world (no recording/log) for look-ahead and AI.</summary>
    public PoolSimulator Fork()
    {
        var f = new PoolSimulator(Table, P) { TrackOrientation = false, KeepEventLog = true, MaxEvents = MaxEvents };
        f.Time = Time;
        foreach (var b in Balls)
        {
            var nb = new BallState(b.Id) { S = b.S.AdvancedTo(Time, false), PocketId = b.PocketId };
            f.Balls.Add(nb);
        }
        foreach (var b in f.Balls)
        {
            if (b.S.State == MotionState.Pocketed) continue;
            f.Schedule(b);
        }
        return f;
    }
}
