using System;
namespace MksPool.Core;

/// <summary>
/// Every tunable physical constant of the simulation. SI units (m, kg, s, rad).
/// Defaults follow regulation 9-ft table / 57.15 mm ball, with friction values from
/// Han (2005), Mathavan et al. (2010) and Alciatore's published measurements.
/// </summary>
public sealed class PhysicsParams
{
    // ---- Ball ----
    public double BallRadius = 0.028575;
    public double BallMass = 0.170;
    public double Gravity = 9.80665;

    // ---- Cloth ----
    /// <summary>Sliding friction coefficient, ball vs cloth.</summary>
    public double MuSlide = 0.20;
    /// <summary>Rolling resistance coefficient (decel = MuRoll * g).</summary>
    public double MuRoll = 0.010;
    /// <summary>Decay of spin about the vertical axis (rad/s^2).</summary>
    public double SpinDecay = 10.0;

    // ---- Ball-ball ----
    public double BallBallRestitution = 0.95;
    /// <summary>Alciatore: mu(v) = Base + Extra * exp(-Decay * slipSpeed). Produces realistic throw.</summary>
    public double BallBallFrictionBase = 0.009951;
    public double BallBallFrictionExtra = 0.108;
    public double BallBallFrictionDecay = 1.088;

    // ---- Cushion ----
    /// <summary>Restitution rises with impact speed: e(v) = Max - (Max-Min) * exp(-v/Scale).</summary>
    public double CushionRestitutionMax = 0.85;
    public double CushionRestitutionMin = 0.50;
    public double CushionRestitutionScale = 1.5;
    public double CushionFriction = 0.15;
    /// <summary>Height of the cushion nose above the cloth. Regulation is 63.5% of ball diameter.</summary>
    public double CushionNoseHeight = 0.635 * 2 * 0.028575;

    // ---- Cue ----
    public double CueMass = 0.54;
    public double CueTipRestitution = 0.70;
    /// <summary>Max off-center strike as a fraction of the ball radius before the tip miscues (clamped).</summary>
    public double MiscueLimit = 0.55;

    // ---- Numerical tolerances ----
    public double SlipEps = 1e-6;
    public double VelEps = 1e-6;
    public double SpinEps = 1e-9;
    /// <summary>Guaranteed minimum separation speed after any impact; prevents Zeno (infinite micro-bounce) loops.</summary>
    public double MinSeparationSpeed = 1e-4;

    public double Inertia => 0.4 * BallMass * BallRadius * BallRadius;

    public double CushionRestitution(double approachSpeed)
        => CushionRestitutionMax - (CushionRestitutionMax - CushionRestitutionMin) * Math.Exp(-approachSpeed / CushionRestitutionScale);

    public double BallBallFriction(double slipSpeed)
        => BallBallFrictionBase + BallBallFrictionExtra * Math.Exp(-BallBallFrictionDecay * slipSpeed);

    /// <summary>Cue speed needed to give the cue ball a given speed with a centre, level hit.</summary>
    public double CueSpeedForBallSpeed(double ballSpeed)
        => ballSpeed * BallMass * (1.0 / CueMass + 1.0 / BallMass) / (1.0 + CueTipRestitution);

    /// <summary>Inverse of <see cref="CueSpeedForBallSpeed"/>: ball speed from a level, centre hit at a given cue speed.</summary>
    public double BallSpeedForCueSpeed(double cueSpeed)
        => cueSpeed * (1.0 + CueTipRestitution) / (BallMass * (1.0 / CueMass + 1.0 / BallMass));

    /// <summary>Carom / three-cushion balls: 61.5 mm, 205 g, slightly faster cloth.</summary>
    public static PhysicsParams Carom()
    {
        double r = 0.03075;
        return new PhysicsParams { BallRadius = r, BallMass = 0.205, CushionNoseHeight = 0.635 * 2 * r, MuRoll = 0.008 };
    }

    public PhysicsParams Clone() => (PhysicsParams)MemberwiseClone();
}
