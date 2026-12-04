# Changelog

## 0.2.1
- Add `PhysicsParams.BallSpeedForCueSpeed` (inverse of `CueSpeedForBallSpeed`), needed by front ends to display bot shots.

## 0.2.0
- Rules engine: `RuleSet` plugin interface, `ShotReport`, `ShotOutcome`, `MatchController`.
- Games: 8-ball, 9-ball, 10-ball, straight pool (14.1), one-pocket, bank pool, three-cushion.
- `ShotPlanner` and `SimpleBot` (plays full games of every rule set).
- Fix: shot time limit was absolute instead of per shot (cut long games off mid-roll).
- Fix: bank pool had no rule for a fully cleared table.
- 172 automated checks, including full bot-played matches on the real physics.

## 0.1.0
- Event-driven physics core: exact ball-ball, cushion, jaw and pocket events; spin; sliding/rolling; recording/replay; fork for look-ahead.
- Fix: moving balls did not re-plan collisions against balls that had just come to rest.
- Cushion impulse uses the physically correct contact normal.
