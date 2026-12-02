using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public readonly record struct PocketedBall(int Ball, int Pocket, double Time);
public readonly record struct CueContact(bool IsRail, int Ball, double Time);

/// <summary>
/// Everything a rule set needs to know about one shot, distilled from the physics event log.
/// Rule sets never look at the simulator directly: they only see this. Can be built by hand for unit tests.
/// </summary>
public sealed class ShotReport
{
    public int CueBall;
    /// <summary>First ball the striking ball touched, or -1.</summary>
    public int FirstContact = -1;
    public List<PocketedBall> Pocketed = new();
    /// <summary>After the first contact, did any ball touch a cushion?</summary>
    public bool RailAfterContact;
    /// <summary>Distinct object balls (not the striking ball) that touched a cushion at any time.</summary>
    public HashSet<int> BallsToRail = new();
    /// <summary>Ordered contacts of the striking ball: ball hits and cushion hits.</summary>
    public List<CueContact> CueContacts = new();
    public List<SimEvent> Events = new();

    public bool CuePocketed => Pocketed.Any(p => p.Ball == CueBall);
    public IEnumerable<PocketedBall> ObjectPocketed => Pocketed.Where(p => p.Ball != CueBall);

    public static ShotReport Build(IEnumerable<SimEvent> events, int cueBall)
    {
        var r = new ShotReport { CueBall = cueBall };
        foreach (var e in events)
        {
            r.Events.Add(e);
            switch (e.Kind)
            {
                case SimEventKind.BallBall:
                    if (e.BallA == cueBall || e.BallB == cueBall)
                    {
                        int other = e.BallA == cueBall ? e.BallB : e.BallA;
                        if (r.FirstContact < 0) r.FirstContact = other;
                        r.CueContacts.Add(new CueContact(false, other, e.Time));
                    }
                    break;
                case SimEventKind.Rail:
                case SimEventKind.Jaw:
                    if (e.BallA == cueBall) r.CueContacts.Add(new CueContact(true, -1, e.Time));
                    else r.BallsToRail.Add(e.BallA);
                    if (r.FirstContact >= 0) r.RailAfterContact = true;
                    break;
                case SimEventKind.Pocket:
                    r.Pocketed.Add(new PocketedBall(e.BallA, e.BallB, e.Time));
                    break;
            }
        }
        return r;
    }
}
