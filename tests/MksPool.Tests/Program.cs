using System;
using System.Diagnostics;
using MksPool.Core;

public static class Program
{
    public static int Main(string[] args)
    {
        var sw = Stopwatch.StartNew();
        if (args.Length > 2 && args[0] == "dbgmatch") { DebugMatch.Run(args[1], int.Parse(args[2])); return 0; }
        if (args.Length > 1 && args[0] == "plot") { DebugTool.Plot(args[1]); return 0; }
        string filter = args.Length > 0 ? args[0] : "";
        void Run(string name, Action a)
        {
            if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) return;
            Console.WriteLine($"[{name}]");
            try { a(); } catch (Exception ex) { H.Check(name + " threw", false, ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace); }
        }
        Run("math", MathTests.Run);
        Run("single-ball", SingleBallTests.Run);
        Run("ball-ball", CollisionTests.Run);
        Run("cushion", CushionTests.Run);
        Run("pockets", PocketTests.Run);
        Run("invariants", InvariantTests.Run);
        Run("rules", RuleTests.Run);
        Run("matches", MatchTests.Run);
        Console.WriteLine();
        Console.WriteLine($"==== {H.Passed} passed, {H.Failed} failed ({sw.Elapsed.TotalSeconds:F1}s) ====");
        foreach (var f in H.Failures) Console.WriteLine("  failed: " + f);
        return H.Failed == 0 ? 0 : 1;
    }
}
