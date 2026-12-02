# Rule sets

Every game is one class deriving from `RuleSet`. After each shot the rules receive a `ShotReport` (first contact,
pocketed balls, cushion contacts, event log) and return a `ShotOutcome` (fouls, next player, respots, re-rack,
ball in hand, winner). Games expose their options as plain option classes.

| Id | Class | Balls | Table |
|---|---|---|---|
| `8-ball` | `EightBall` | 0-15 | pocket table |
| `9-ball` | `RotationGame(NineBall)` | 0-9 | pocket table |
| `10-ball` | `RotationGame(TenBall)` | 0-10 | pocket table |
| `straight-pool` | `StraightPool` | 0-15 | pocket table |
| `one-pocket` | `OnePocket` | 0-15 | pocket table |
| `bank-pool` | `BankPool` | 0-15 | pocket table |
| `three-cushion` | `ThreeCushion` | 0-2 | carom table (no pockets), 61.5 mm balls |

## Implemented behaviour

**8-ball** - open table until the first legally pocketed ball assigns groups; 8 may not be hit first on an open table;
break needs a pocketed ball or 4 balls to a cushion (else decision: accept / re-rack / offender re-breaks);
8 on the break: respot (default) / re-rack / win; scratch or wrong first contact or no cushion = foul, ball in hand;
8 loses if pocketed early, on a foul, with a scratch, with the last group ball, or in the wrong pocket.
Options: call rule (never / 8-ball only (default, Miniclip style) / all shots), ball-in-hand type, break rails, illegal-break policy.

**9-ball / 10-ball (WPA)** - lowest ball first; any pocket or cushion after contact; ball in hand on foul;
push out on the shot after the break (incoming player chooses to play or pass back); three consecutive fouls lose;
top ball respotted on a foul. 9-ball: 9 on the break wins, no calls. 10-ball: calls required, uncalled 10 is respotted.

**Straight pool (14.1)** - every shot called; all balls pocketed on a made call score; fouls -1, break foul -2,
three fouls -16 with full re-rack; 14 balls re-racked when one remains; first to the target (default 100).

**One-pocket** - score in your own corner pocket (balls in your opponent's pocket count for them, other pockets re-spot);
foul = -1 and ball in hand; first to 8.

**Bank pool** - call ball and pocket; called ball must be hit first, touch a cushion and no other ball; legal bank = 1 point,
foul = -1; first to 8, or higher score when the table clears.

**Three-cushion** - cue ball must touch both other balls with at least 3 cushions before the second; each player has their own cue ball.

## Known simplifications (documented, not hidden)

* Snooker, rotation, cut-throat and others are not implemented yet (the framework supports them).
* Straight pool: simplified break rule, non-called pocketed balls are respotted at the foot spot.
* One-pocket: foul penalty is a score deduction rather than returning a physical ball.
* Bank pool: "no other ball touched" is checked on the called ball only.
* Cue-ball-in-rack-zone handling in straight-pool re-racks moves the ball to the head string.
