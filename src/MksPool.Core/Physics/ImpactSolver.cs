using System;
namespace MksPool.Core;

/// <summary>
/// Coulomb-friction impulse solver in a local contact basis (x = impulse normal, y/z = tangent plane).
/// Handles both the "sticking" case (contact slip is fully arrested) and the "sliding" case (impulse sits on the
/// friction cone). Used for ball-ball and ball-cushion impacts so both share one verified implementation.
/// </summary>
public static class ImpactSolver
{
    /// <param name="M">Contact compliance matrix: velocity change of the contact point per unit impulse (basis coords).</param>
    /// <param name="vc">Contact-point velocity before impact (basis coords). vc.X &lt; 0 means approaching.</param>
    /// <returns>Impulse in basis coordinates; X is the (positive) normal impulse.</returns>
    public static Vec3 Solve(Mat3 M, Vec3 vc, double e, double mu, double minSeparation)
    {
        double vn = vc.X;
        double vnPost = Math.Max(-e * vn, minSeparation);
        double dvn = vnPost - vn;

        bool haveStick = M.TrySolve(new Vec3(dvn, -vc.Y, -vc.Z), out Vec3 stick);
        if (haveStick)
        {
            double pt = Math.Sqrt(stick.Y * stick.Y + stick.Z * stick.Z);
            if (stick.X > 0 && pt <= mu * stick.X) return stick;
        }

        double sl = Math.Sqrt(vc.Y * vc.Y + vc.Z * vc.Z);
        double sy, sz;
        if (sl > 1e-12) { sy = vc.Y / sl; sz = vc.Z / sl; }
        else if (haveStick)
        {
            double pt = Math.Sqrt(stick.Y * stick.Y + stick.Z * stick.Z);
            if (pt > 1e-18) { sy = -stick.Y / pt; sz = -stick.Z / pt; } else { sy = 1; sz = 0; }
        }
        else { sy = 1; sz = 0; }

        var dir = new Vec3(1, -mu * sy, -mu * sz);
        double denom = (M * dir).X;
        if (denom <= 1e-18) return Vec3.Zero;
        return dir * (dvn / denom);
    }
}
