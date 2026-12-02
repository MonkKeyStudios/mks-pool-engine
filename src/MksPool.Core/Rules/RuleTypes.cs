using System.Collections.Generic;
using MksPool.Core;
namespace MksPool.Rules;

public enum BallInHand : byte { None, Anywhere, BehindHeadString }
public enum CallMode : byte { None, BallAndPocket }
public enum SpotKind : byte { FootSpot, HeadSpot, CenterSpot }
public enum IllegalBreakRule : byte { Decision, Rerack, Foul }

/// <summary>What the shooter announces before the shot (call shot, push out).</summary>
public struct ShotDeclaration
{
    public bool HasCall;
    public int Ball;
    public int Pocket;
    public bool PushOut;
    public static ShotDeclaration Call(int ball, int pocket) => new() { HasCall = true, Ball = ball, Pocket = pocket };
    public static ShotDeclaration Push() => new() { PushOut = true };
}

public sealed record FoulInfo(string Code, string Message);
public sealed record Decision(int Id, string Label);

public sealed class Respot { public int Ball; public SpotKind Spot; public Respot(int ball, SpotKind spot) { Ball = ball; Spot = spot; } }

/// <summary>Where balls go after a (re)rack. When KeepOthers is true, balls not listed stay where they are.</summary>
public sealed class RackLayout
{
    public Dictionary<int, Vec2> Positions = new();
    public bool KeepOthers;
}

/// <summary>What the UI / AI needs to know to play the next shot.</summary>
public sealed class TurnState
{
    public int Player;
    public int CueBall;
    public BallInHand BallInHand;
    public bool IsBreak;
    /// <summary>If true, any ball may be hit first; otherwise only LegalFirstContacts.</summary>
    public bool AnyFirstContactLegal;
    public List<int> LegalFirstContacts = new();
    public CallMode Call;
    public List<int> CallableBalls = new();
    public bool PushOutAllowed;
    /// <summary>One-pocket: the pocket this player scores in (else -1).</summary>
    public int OwnPocket = -1;
    public List<Decision> Decisions = new();
    public bool AwaitingDecision => Decisions.Count > 0;
    public string Prompt = "";
}

public sealed class ShotOutcome
{
    public int Shooter;
    public List<FoulInfo> Fouls = new();
    public bool Foul => Fouls.Count > 0;
    public int NextPlayer;
    public bool TurnContinues => NextPlayer == Shooter && !GameOver && !DecisionPending;
    public List<Respot> Respots = new();
    public RackLayout? Rerack;
    public BallInHand BallInHand;
    public bool DecisionPending;
    public bool GameOver;
    public int Winner = -1;
    public string? Reason;
    public List<string> Messages = new();
    public int[] Scores = new int[2];
}
