using System;
using System.Collections.Generic;
using System.Linq;
using MksPool.Core;
namespace MksPool.Rules;

public enum Group : byte { None, Solids, Stripes }
public enum CallRule : byte { Never, EightBallOnly, Always }
public enum EightOnBreakRule : byte { Respot, Rerack, Win }

public sealed class EightBallOptions
{
    /// <summary>Which shots must be called. Miniclip-style = EightBallOnly; strict WPA/BCA = Always.</summary>
    public CallRule CallShot = CallRule.EightBallOnly;
    public BallInHand BallInHandAfterFoul = BallInHand.Anywhere;
    public BallInHand BallInHandAfterBreakScratch = BallInHand.BehindHeadString;
    public EightOnBreakRule EightOnBreak = EightOnBreakRule.Respot;
    public IllegalBreakRule IllegalBreak = IllegalBreakRule.Decision;
    /// <summary>Legal break needs a pocketed ball or this many object balls driven to a cushion. 0 disables the requirement.</summary>
    public int BreakRails = 4;
}

public sealed class EightBall : RuleSet
{
    public readonly EightBallOptions Options;
    readonly Group[] _grp = new Group[2];
    bool _open = true;

    public EightBall(EightBallOptions? options = null) { Options = options ?? new EightBallOptions(); }
    public override string Id => "8-ball";
    public override string Name => "8-Ball";
    public override int BallCount => 16;
    public Group GroupOf(int player) => _grp[player];
    public bool TableOpen => _open;

    static Group BallGroup(int ball) => ball is >= 1 and <= 7 ? Group.Solids : ball is >= 9 and <= 15 ? Group.Stripes : Group.None;
    static Group Other(Group g) => g == Group.Solids ? Group.Stripes : Group.Solids;

    List<int> OwnOnTable(int player) => _onTable.Where(b => BallGroup(b) == _grp[player]).OrderBy(b => b).ToList();

    protected override void ResetGameState() { _grp[0] = _grp[1] = Group.None; _open = true; }

    protected override RackLayout BuildRack()
    {
        _onTable.Clear(); for (int i = 1; i <= 15; i++) _onTable.Add(i);
        var pos = Racks.Triangle(FootSpot, 5, R);
        var solids = Enumerable.Range(1, 7).ToArray(); var stripes = Enumerable.Range(9, 7).ToArray();
        Racks.Shuffle(solids, _rng); Racks.Shuffle(stripes, _rng);
        var layout = new RackLayout();
        layout.Positions[0] = HeadSpot;
        layout.Positions[8] = pos[4];
        // back corners: one solid, one stripe
        bool solidLeft = _rng.Next(2) == 0;
        layout.Positions[solidLeft ? solids[0] : stripes[0]] = pos[10];
        layout.Positions[solidLeft ? stripes[0] : solids[0]] = pos[14];
        var rest = solids.Skip(1).Concat(stripes.Skip(1)).ToArray(); Racks.Shuffle(rest, _rng);
        int[] slots = { 0, 1, 2, 3, 5, 6, 7, 8, 9, 11, 12, 13 };
        for (int i = 0; i < slots.Length; i++) layout.Positions[rest[i]] = pos[slots[i]];
        return layout;
    }

    protected override TurnState BuildTurn(int player, BallInHand bih)
    {
        var t = new TurnState { Player = player, CueBall = 0, BallInHand = bih, IsBreak = _break };
        if (_break) { t.AnyFirstContactLegal = true; t.Prompt = "Break"; return t; }
        if (_open)
        {
            t.LegalFirstContacts = _onTable.Where(b => b != 8).OrderBy(b => b).ToList();
            if (Options.CallShot == CallRule.Always) { t.Call = CallMode.BallAndPocket; t.CallableBalls = new List<int>(t.LegalFirstContacts); }
            t.Prompt = "Table is open";
            return t;
        }
        var own = OwnOnTable(player);
        if (own.Count == 0)
        {
            t.LegalFirstContacts = new List<int> { 8 };
            if (Options.CallShot != CallRule.Never) { t.Call = CallMode.BallAndPocket; t.CallableBalls = new List<int> { 8 }; }
            t.Prompt = "Shoot the 8-ball";
        }
        else
        {
            t.LegalFirstContacts = own;
            if (Options.CallShot == CallRule.Always) { t.Call = CallMode.BallAndPocket; t.CallableBalls = new List<int>(own); }
            t.Prompt = _grp[player] == Group.Solids ? "You are solids" : "You are stripes";
        }
        return t;
    }

    BallInHand FoulBih => Options.BallInHandAfterFoul;

    public override ShotOutcome ProcessShot(ShotReport r, ShotDeclaration d)
    {
        int me = Turn.Player, opp = Opp(me);
        var o = Begin(me);
        var pk = r.ObjectPocketed.ToList();
        bool scratch = r.CuePocketed, breaking = _break, eight = pk.Any(x => x.Ball == 8);
        bool ownCleared = !_open && !breaking && OwnOnTable(me).Count == 0;

        if (scratch) AddFoul(o, "scratch", "Cue ball pocketed.");
        if (r.FirstContact < 0) AddFoul(o, "no_contact", "Cue ball hit no ball.");
        else if (!breaking && !Turn.LegalFirstContacts.Contains(r.FirstContact))
            AddFoul(o, "wrong_ball", $"Wrong ball hit first ({r.FirstContact}).");
        if (!breaking && r.FirstContact >= 0 && !r.RailAfterContact && pk.Count == 0)
            AddFoul(o, "no_rail", "No ball reached a cushion after contact.");

        foreach (var x in pk) _onTable.Remove(x.Ball);

        // ---------------------------------------------------------------- break
        if (breaking)
        {
            _break = false;
            if (eight)
            {
                if (Options.EightOnBreak == EightOnBreakRule.Win && !scratch)
                    return EndGame(o, me, "8-ball pocketed on the break.");
                if (Options.EightOnBreak == EightOnBreakRule.Rerack)
                {
                    o.Messages.Add("8-ball pocketed on the break: re-rack.");
                    o.Rerack = BuildRack(); _break = true;
                    return Finish(o, me, BallInHand.None);
                }
                _onTable.Add(8); o.Respots.Add(new Respot(8, SpotKind.FootSpot));
                o.Messages.Add("8-ball pocketed on the break: re-spotted.");
                pk.RemoveAll(x => x.Ball == 8);
            }
            if (o.Foul) return Finish(o, opp, Options.BallInHandAfterBreakScratch);
            bool legal = pk.Count > 0 || Options.BreakRails == 0 || r.BallsToRail.Count >= Options.BreakRails;
            if (!legal) return IllegalBreak(o, me, Options.IllegalBreak, $"Illegal break (needs a pocketed ball or {Options.BreakRails} balls to a cushion).", FoulBih);
            return Finish(o, pk.Count > 0 ? me : opp, BallInHand.None);
        }

        // ---------------------------------------------------------------- open table
        if (_open)
        {
            if (eight) return EndGame(o, opp, "8-ball pocketed with the table open.");
            if (o.Foul) return Finish(o, opp, FoulBih);
            PocketedBall? scoring = null;
            if (Options.CallShot == CallRule.Always)
            {
                if (d.HasCall) foreach (var x in pk) if (x.Ball == d.Ball && x.Pocket == d.Pocket) { scoring = x; break; }
            }
            else if (pk.Count > 0) scoring = pk[0];
            if (scoring is { } s)
            {
                var g = BallGroup(s.Ball);
                _grp[me] = g; _grp[opp] = Other(g); _open = false;
                o.Messages.Add($"Player {me + 1} is {g}.");
                return Finish(o, me, BallInHand.None);
            }
            return Finish(o, opp, BallInHand.None);
        }

        // ---------------------------------------------------------------- groups assigned
        if (eight)
        {
            string? why = null;
            if (o.Foul) why = "8-ball pocketed on a foul.";
            else if (!ownCleared) why = "8-ball pocketed before clearing the group.";
            else if (Options.CallShot != CallRule.Never)
            {
                var e8 = pk.First(x => x.Ball == 8);
                if (!d.HasCall || d.Ball != 8 || e8.Pocket != d.Pocket) why = "8-ball pocketed in the wrong pocket.";
            }
            return why != null ? EndGame(o, opp, why) : EndGame(o, me, "8-ball pocketed legally.");
        }
        if (o.Foul) return Finish(o, opp, FoulBih);
        bool continues = Options.CallShot == CallRule.Always
            ? d.HasCall && pk.Any(x => x.Ball == d.Ball && x.Pocket == d.Pocket)
            : pk.Any(x => BallGroup(x.Ball) == _grp[me]);
        return Finish(o, continues ? me : opp, BallInHand.None);
    }
}
