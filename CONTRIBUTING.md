# Contributing

Thanks for helping. A few ground rules keep the engine trustworthy.

1. **Every change must keep the full suite green:** `dotnet run -c Release --project tests/MksPool.Tests`.
2. **Physics changes need a physics test.** Prefer checking against a known analytic or published result (see `tests/MksPool.Tests/SingleBallTests.cs` and `CollisionTests.cs`).
3. **Rule changes need a rule test** built from a hand-made `ShotReport` (see `RuleTests.cs`), and the bot-match tests must still finish every game.
4. **`MksPool.Core` must stay engine-independent.** No Godot, Unity or UI references. A test enforces this.
5. **Determinism matters.** No `Random`, wall-clock time or hash-order dependence inside the simulator.
6. Keep units SI (metres, kilograms, seconds, radians).

By contributing you agree your contribution is licensed under the Apache License 2.0 (see `LICENSE`).
