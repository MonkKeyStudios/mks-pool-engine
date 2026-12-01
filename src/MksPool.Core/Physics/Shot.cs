namespace MksPool.Core;

/// <summary>A cue strike. Offsets are fractions of the ball radius on the cue-tip contact plane.</summary>
public struct ShotParams
{
    /// <summary>Aim direction in the table plane, radians (0 = +X).</summary>
    public double Azimuth;
    /// <summary>Cue tip speed at impact, m/s.</summary>
    public double Speed;
    /// <summary>Lateral tip offset: + hits left of centre (viewed from behind the cue). Gives side spin.</summary>
    public double OffsetX;
    /// <summary>Vertical tip offset: + hits above centre (follow/top spin), - below (draw/back spin).</summary>
    public double OffsetY;
    /// <summary>Cue elevation above the table, radians. 0 = level.</summary>
    public double Elevation;
}
