# mks-pool-engine

A modular, tunable, **event-driven** pool/billiards physics engine with a Godot 4.7 (C#) front end planned on top.
One engine, many games: 8-ball is the default ruleset, others plug in.

## Status: Milestone 2 - physics core + rules engine (172/172 tests passing)

| Layer | State |
|---|---|
| `MksPool.Core` - event-driven physics (no Godot dependency) | **done** |
| Rules plugin system + 7 games (8/9/10-ball, straight pool, one-pocket, bank pool, three-cushion) | **done** |
| `MatchController` (physics + rules + respots/re-racks/ball-in-hand) | **done** |
| Shot planner + `SimpleBot` (plays full games of every rule set) | **done** (seed of the AI) |
| Godot 4.7 layer (rendering, camera, cue control, UI, audio) | next |
| Full AI, replays, multiplayer, snooker | later |

## Quick start

```bash
dotnet run --project tests/MksPool.Tests                 # full validation suite
dotnet run --project tests/MksPool.Tests -- plot out     # dump a break shot's paths to out/*.csv
python3 tools/plot_paths.py out                          # render them (needs matplotlib)
```

Requires the .NET 8 SDK. The core targets `net8.0` and references nothing, so it also runs in a server, another engine, or a console.

## Using it

```csharp
var rules = RuleSets.Create("8-ball");               // or "9-ball", "10-ball", "straight-pool", "one-pocket", "bank-pool", "three-cushion"
var match = new MatchController(rules, seed: 1);
match.PlaceCueBall(new Vec2(-0.6, 0));                // when Turn.BallInHand != None
var result = match.TakeShot(new ShotParams { Azimuth = 0, Speed = 4, OffsetY = 0.2 },
                            ShotDeclaration.Call(ball: 8, pocket: 5));   // declaration only when Turn.Call requires it
// result.Recording.At(ballId, t) -> exact state at any time (for rendering); result.Outcome -> fouls, next player, winner
```

## Architecture

```
GODOT (input, camera, 3D, audio, UI)  --ShotParams-->  MksPool.Core  --Recording + SimEvents-->  GODOT
                                                         (physics, no engine dependency)
```

* `PoolSimulator` is **event-driven**. Between events each ball follows an exact quadratic path (constant friction
  deceleration), so the next collision of any kind is found by solving polynomials, then time jumps straight to it.
  No time step, no tunnelling, bit-for-bit deterministic, ~0.3 ms per full shot (AI-friendly).
* Events: ball-ball, ball-cushion (rails and jaw tips), ball-pocket, and motion-state changes
  (sliding -> rolling -> rest, side-spin decay).
* `Recording` keeps per-ball keyframes; `Recording.At(ball, t)` returns the exact state at any time, which is what
  the renderer, replays and audio read.
* `SimEvent` log is the interface for rules, sound and effects.
* `PoolSimulator.Fork()` clones the world for AI look-ahead.

## Physics model

State per ball: position (2D), velocity (2D), **angular velocity (3D)**, orientation (visual only).

* Cloth: kinetic friction while the contact point slips (slip velocity decays at 3.5 mu g, giving the exact
  5/7 sliding-to-rolling rule), then rolling resistance. Vertical-axis spin decays separately.
* Ball-ball: restitution plus **speed-dependent friction** (Alciatore) giving realistic throw and cling.
* Cushion: nose-height contact, central contact normal, speed-dependent restitution, Coulomb friction with
  stick/slip handling (english changes the rebound angle).
* Cue: impulse model with tip offset (english, follow, draw), tip restitution, miscue limit, elevation.
* Table: generated from `TableConfig` (any size; mouths, jaws, capture zones all tunable). `HasPockets=false` gives a carom table.

Everything tunable lives in `PhysicsParams` and `TableConfig`.

## Validation (what the tests prove)

Rolling speed = 5/7 v0 and slide time 2v/(7 mu g) to 1e-9; natural-roll tip height 0.4R; draw/follow match
angular-momentum prediction; head-on ball-ball (1+e)/2 split; momentum conserved; 90-degree rule; 30-degree rule at
15/20/25 deg cuts; throw direction and size; cushion restitution rising with speed; english-dependent rebound;
pocket drops; energy never increases (checked every millisecond through a break); bit-identical determinism;
fork equivalence; 300 random 16-ball shots with no aborts, NaNs, lost balls or overlaps.

## Conventions

SI units. Table origin at centre, X along the long axis, Y along the short axis, Z up. Angles in radians.
Ball ids are indices into `PoolSimulator.Balls`.

## Known limitations / roadmap

* Jump shots, masse and ball flight (vertical motion) are designed for (3D spin, elevation parameter) but not yet simulated.
* Cue-ball squirt (cue deflection) not yet modelled.
* Pocket jaw geometry is a tunable approximation; to be refined against reference shots.
* Cushion-contact resting corner cases use a minimum separation speed to avoid infinite micro-bounces.
