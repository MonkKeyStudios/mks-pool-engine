# mks-pool-engine

An event-driven **pool / billiards physics engine** with pluggable rule sets, written in plain C# (.NET 8) with no
game-engine dependency. Use it from Godot, Unity, a server, or a console program.

* **Exact physics.** Balls follow closed-form paths between events; collisions are solved, not stepped. No tunnelling,
  bit-for-bit deterministic, about 0.3 ms per full shot (fast enough for AI look-ahead).
* **Real pool behaviour.** Full 3D spin (english, follow, draw), sliding-to-rolling transition, throw, cushion physics
  with nose height and friction, jaws and pockets.
* **Seven games included:** 8-ball, 9-ball, 10-ball, straight pool (14.1), one-pocket, bank pool, three-cushion carom.
  New games are one small class each.
* **Everything tunable:** `PhysicsParams`, `TableConfig` and each game's option class.
* **Well tested:** 170+ automated checks, including full games played by bots through the real physics.

## Quick start

```bash
dotnet run -c Release --project tests/MksPool.Tests      # run the validation suite
```

```csharp
using MksPool.Core; using MksPool.Rules;

var rules = RuleSets.Create("8-ball");      // "9-ball", "10-ball", "straight-pool", "one-pocket", "bank-pool", "three-cushion"
var match = new MatchController(rules, seed: 1);

if (match.Turn.BallInHand != BallInHand.None) match.PlaceCueBall(new Vec2(-0.6, 0));

var result = match.TakeShot(
    new ShotParams { Azimuth = 0, Speed = 4.0, OffsetX = 0.0, OffsetY = 0.2 },   // aim, cue speed, tip offsets
    ShotDeclaration.Call(ball: 8, pocket: 5));      // only when match.Turn.Call requires it

// Render/replay: exact state of any ball at any time during the shot
var state = result.Recording!.At(ballId: 0, t: 0.5);   // state.Pos, state.Vel, state.W (spin), state.Q (orientation)
// Rules result: fouls, next player, respots, ball in hand, winner
var outcome = result.Outcome!;
```

## Layout

```
src/MksPool.Core/
  Math/       Vec2, Vec3, Quat, Mat3, PolyRoots (robust real-root finder)
  Physics/    PoolSimulator (event-driven), PhysicsParams, ImpactSolver, BallState, Shot, SimEvent/Recording
  Table/      TableConfig, TableSpec (rails, jaw tips, pockets generated from config)
  Rules/      RuleSet base, ShotReport, MatchController, one class per game
  Ai/         ShotPlanner (ghost ball, banks), SimpleBot
tests/MksPool.Tests/   validation suite (physics, rules, bot-played matches)
docs/RULES.md          what each game implements, and its documented simplifications
tools/plot_paths.py    plot a shot's paths (needs matplotlib)
```

## How it works

```
your front end (input, camera, rendering, audio, UI)
        |  ShotParams (+ ShotDeclaration)              ^  Recording.At(ball, t) + SimEvents + ShotOutcome
        v                                              |
                       MatchController
                  PoolSimulator  +  RuleSet
```

* `PoolSimulator` jumps from event to event (ball-ball, cushion, jaw tip, pocket, sliding to rolling to rest).
  `Recording.At(ball, t)` returns the exact state at any time, which is what a renderer or replay reads.
* A `RuleSet` receives a `ShotReport` after each shot and returns a `ShotOutcome`. Rule sets never touch the simulator.
* `PoolSimulator.Fork()` clones the world for AI look-ahead.

## Physics model

Per ball: 2D position and velocity, **3D angular velocity**, orientation (visual only). SI units; origin at the table
centre, X along the long axis, Y along the short axis, Z up.

* Cloth: sliding friction while the contact point slips (slip decays at 3.5 mu g, giving the exact 5/7 sliding-to-rolling
  rule), then rolling resistance. Vertical-axis spin decays separately.
* Ball-ball: restitution plus speed-dependent friction (Alciatore), giving realistic throw.
* Cushion: nose-height contact, central contact normal, speed-dependent restitution, Coulomb friction with stick/slip.
* Cue: impulse model with tip offset (english, follow, draw), tip restitution, miscue limit, elevation.

## Limitations

* No jump shots, masse or ball flight yet (the model carries 3D spin and cue elevation, but balls stay on the cloth).
* No cue-ball squirt (cue deflection) model yet.
* Pocket jaw shapes are tunable approximations.
* Snooker and some other games are not included yet; see `docs/RULES.md` for per-game simplifications.

## License

Apache License 2.0, see `LICENSE`. You may use this engine in any project, including commercial ones, **provided you keep
the copyright and attribution in `NOTICE`**: credit "mks-pool-engine" in your game's credits or licenses screen
(for example: *Uses mks-pool-engine, Copyright 2026 <name> (Apache License 2.0)*).

Contributions are welcome, see `CONTRIBUTING.md`.
