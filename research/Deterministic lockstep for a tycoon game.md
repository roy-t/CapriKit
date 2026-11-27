# Deterministic lockstep for a tycoon game

_Written 2026-11-27, not tied to any code in this repository. The question was how to build multiplayer for a
Transport Tycoon-like game (trains, road vehicles, no directly controlled player unit) around a deterministic
simulation, an authoritative server that schedules commands into turns, undoable commands for rollback, and a
low turn rate (~15 turns per second) with interpolation for rendering._

## The idea

- Every client runs the **same deterministic simulation**. The simulation advances in discrete **turns**, at a
  low fixed rate (as low as 15 turns per second).
- Players never change the simulation directly. A client sends a **command request** ("build a station here",
  "give train 12 these orders") to the server.
- The **server decides** whether to accept the command (is it still a valid thing to do, for example is the
  tile still free) and **in which turn** it will execute. It queues the command for that turn and tells all
  clients "execute command X in turn T".
- The server **never rolls back**. A request that cannot be honoured anymore is denied.
- Clients keep the **full list of commands** and every command is **undoable**. If a command arrives for a turn
  a client has already simulated, the client undoes back to that turn, inserts the command, and re-simulates
  to "now".
- Clients deliberately run **a few turns behind the server**, so that late commands, and therefore rollbacks,
  are rare. This is optimistic concurrency: assume most commands are fine and arrive in time.
- Because 15 turns per second is too few to render directly, the simulation must be **interpolatable**. When
  the client is at turn 90 and needs a frame a few milliseconds later, it asks for an interpolated state:
  a train that knows its route is drawn slightly further along its track. The assumption is that commands
  rarely change things so radically between turn 90 and 91 that objects visibly teleport.
- Expected trade-off: more memory and CPU than a "smarter" system, in exchange for a system that is much
  easier to debug.

## What this is called

The core of the idea is **deterministic lockstep with an authoritative server that assigns turns to
commands**. That is not a niche approach. It is the standard model for this genre: OpenTTD, Simutrans,
OpenRCT2 and Factorio all use a variant of it, as did the classic RTS games (Age of Empires, StarCraft,
Warcraft III). So the base of the design is sound and well trodden.

The two parts that make it different from what those games do are the **client-side rollback via undoable
commands** and **interpolation as a sim query**. Both are worth a closer look, because the first one turns
out to be (almost) unnecessary and the second one is easier to do differently.

## Analysis

### 1. With a turn watermark, commands cannot arrive late

The rollback path only exists because a client may simulate a turn before it knows all commands for that
turn. That can be ruled out by construction. Besides the commands, the server broadcasts a **watermark**:
"all commands for turns up to and including N are known, you may simulate up to N". Then two rules:

1. The server only schedules new commands **after** the watermark it has already sent (`T > N`).
2. A client never simulates past the latest watermark it received. If it gets there, it waits.

Over an ordered, reliable channel (TCP, or a reliable-ordered UDP channel) a command for turn T always
arrives before the watermark that covers T. A client can therefore never receive a command for a turn it
already simulated, and rollback is never needed.

```
server sim:     ... 98 ── 99 ── 100 ── 101 ── 102 ...
watermark sent:          99     100    101    102      (commands for <= watermark are final)
cmd request arrives at server during turn 100 ──► scheduled for turn 101 (watermark + 1)

client sim:     ... 96 ── 97 ── 98 ── 99 ...           (RTT/2 + jitter buffer behind)
                                       └─ may never step past the last watermark it received
```

This is exactly what OpenTTD does: the server tells clients the maximum frame they may run to
(`_frame_counter_max`) and new commands are scheduled at `_frame_counter_max + 1`
(`src/network/network_command.cpp`). Clients that cannot keep up are kicked after a configurable lag time.

Your "clients run a few turns behind the server" is the **jitter buffer** in this picture. It is what keeps the
client from hitting the watermark and stalling. Size it from measured latency jitter, and let the client
run slightly faster (say 5-10%) when it is more than a couple of turns behind its target, and slightly slower
when it is too close. That smooths stalls into imperceptible speed changes.

The one knob that matters is **scheduling delay**: how far ahead of its own sim the server is willing to close
turns. Closing turns further ahead means fewer client stalls, but every command then waits longer before it
executes. Age of Empires scheduled commands two "communication turns" ahead and adapted the turn length to the
measured latency. For a tycoon game, a command-to-effect time of roughly RTT plus one or two turns
(about 150-250 ms at 15 turns per second) is fine.

### 2. Validation at accept time is not enough, the command must validate at execution time

The server accepts a command in turn 100 and schedules it for turn 102. Between those two moments other
commands execute and the simulation moves on: another player builds on the same tile in turn 101, a train
enters the tile, the company runs out of money. The state the server validated against is not the state the
command executes against.

So every command must **check its own rules when it executes**, on every peer, and fail deterministically
(leaving the state untouched) when they no longer hold. Because the simulation is deterministic, every peer
reaches the same verdict, so a failed command is not a desync, it is just a command that did nothing.

That changes what the server's accept-time check is for:

- **Permissions and anti-tamper**: is this client allowed to act for this company, is this a server-only
  command, are the arguments in range. This is the check that must happen on the server.
- **A cheap pre-filter**: reject commands that are obviously invalid so they do not cost bandwidth. Optional.

OpenTTD works this way. The client test-runs a command locally before sending it, the server mainly checks
whether the client may issue it, and the real test-and-execute happens on every peer at the scheduled frame.
The error popup ("Site unsuitable") comes from that execution on the originating client.

Also note that with a server-assigned turn a command can never be *late* at the server, only *stale*: based
on a state the player saw a few turns ago. Execution-time validation handles staleness for free.

### 3. Undoing commands does not roll back a simulation

If you still want rollback (see section 4 for when), undoable commands are not the mechanism that gets you
there. Going from turn 90 back to 88 means undoing **everything** that happened in turns 89 and 90: every
train that moved, every cargo packet that was loaded, every payment, every RNG draw. Most of that was done by
the simulation step itself, not by commands. Undoing commands 88-90 leaves all of it in place.

To roll back you need **state snapshots**: keep a ring buffer of the last K turns of state, restore the one
before the late command, re-apply commands and re-simulate forward. That is how GGPO-style rollback works in
fighting games, and it is only cheap there because their state is a few kilobytes.

Hand-written undo per command is also a bug farm. Every command needs an inverse that restores exactly
everything it touched, including side effects (bulldozing a station with waiting cargo, vehicles losing
their orders, ratings, the RNG). A mistake in an inverse is a desync that only shows up on the rarely-taken
rollback path, which is the hardest kind of bug to reproduce. Snapshot restore is uniformly correct as long
as the snapshot is complete, and a complete snapshot is something you need anyway (section 7).

Where undoable commands *are* useful: as a player-facing "undo my last action" feature. Implement it as a
new forward command (the inverse) that is scheduled like any other, never as rewinding time.

### 4. When rollback is still worth having

With the watermark from section 1, the only reason left for rollback is to let a client simulate **ahead**
of the watermark, for example to show the effect of its own command instantly. In a tycoon game that is not
worth it. The player does not control a unit that has to respond within a frame, and 150-250 ms between
clicking and the rail appearing is fine, especially with a local "pending" overlay (a ghost of the rail piece
or station that is replaced by the real thing once the command executes). Factorio solves the same problem
with "latency hiding", a visual layer on top of the confirmed state rather than a speculative copy of the
simulation.

So I would drop rollback from the design entirely. If later you want it, add it as snapshot + re-simulate,
not as command undo.

### 5. Interpolation: render behind instead of extrapolating

Asking the sim "where will this train be 20 ms after turn 90" is **extrapolation**. It works while nothing
changes, but the cases where it goes wrong are exactly the interesting ones: a signal turns red in turn 91 and
the train brakes, a train reaches the end of a platform, a road vehicle turns around, a command bulldozes the
track. The rendered train then has to snap back.

The standard alternative ("Fix Your Timestep", and the snapshot interpolation used by shooters) is to
**render between two turns you already simulated**. The client simulates turn 91 as soon as it is allowed
to, and renders `lerp(state90, state91, alpha)` with `alpha` the fraction of a turn that has passed. This is
always correct, needs no prediction code in the sim, and costs one extra turn (~67 ms) of visual latency, on
top of a client that is already a few turns behind the server.

Notes:

- The sim only has to publish a small **render view** per turn: for each visible entity an ID, a track
  segment and the distance along it, a facing, maybe a few flags. Keep the previous and the current view,
  not two copies of the whole simulation state.
- **Interpolate in track space, not world space.** Lerp the distance along the track and evaluate the curve
  at the result, otherwise wagons cut corners. Wrap-around and segment changes need care: store a "distance
  since the start of the turn" or the previous segment so you can walk the path.
- **Flag discontinuities.** Entering or leaving a depot, spawning, being sold or crashing should snap, not
  slide. A per-entity "teleported this turn" bit is enough.
- Discrete values (money, cargo counts, dates) just show the latest turn.
- Purely cosmetic animation (smoke, blinking lights, water) can run on wall-clock time outside the sim. It
  never affects the simulation, so it does not need to be deterministic.

With interpolation, 15 turns per second is plenty. OpenTTD runs at roughly 33 ticks per second without any
interpolation and vehicles move in visible steps, which nobody minds. Keep in mind that the turn rate is also
your gameplay resolution (braking distances, junction occupancy), so pick it with the sim in mind and then
leave it fixed.

### 6. Determinism in C#

This is where the real cost of lockstep lives. Every bit of simulation state must evolve identically on every
peer, forever. Things that break that in .NET:

- **Floating point.** Basic IEEE operations (`+ - * / sqrt`) on the same build and CPU architecture are
  reproducible, but `Math.Sin`/`Cos`/`Pow`/`Exp` go through platform math libraries and can differ between
  operating systems, CPUs (x64 vs. ARM64) and runtime versions. SIMD code paths with hardware-dependent widths
  (`Vector<T>`) change the order of reductions. Use **integers and fixed-point** for simulation state:
  tile coordinates, distance along a track in sub-units, money in `long`. OpenTTD is integer-only, Factorio
  stores positions as fixed-point (1/256 of a tile). Floats are fine on the render side.
- **Hash codes.** `string.GetHashCode()` is randomized per process and the default `object.GetHashCode()` is
  different per process too. Never let a hash code influence simulation logic.
- **Collection order.** `Dictionary`/`HashSet` happen to enumerate in insertion order with free-list reuse in
  current .NET, which is deterministic, but it is undocumented. Prefer arrays or lists indexed by entity ID
  in the sim. `List.Sort`/`Array.Sort` are unstable, so always sort on a total order (tie-break on ID).
- **Randomness.** Own the PRNG (PCG, xorshift). Its state must be part of the snapshot and the checksum, and
  `System.Random` does not expose its state.
- **Threads.** Anything whose result depends on scheduling (parallel loops with shared reductions, concurrent
  collections, "first one to finish") must merge results in a fixed order.
- **Time and environment.** No `DateTime.Now`, `Stopwatch`, culture-dependent formatting/parsing or file
  system order inside the sim.
- **Dirty memory.** `ArrayPool<T>.Rent` hands out arrays that are larger than requested and contain old data,
  `stackalloc` with `SkipLocalsInit` is uninitialized. Reading past what you wrote is a desync.
- **Version skew.** All peers must run the identical build. Publish self-contained so the runtime version is
  pinned too, and send a build hash during the handshake (OpenTTD refuses clients with a different revision
  or different NewGRFs).
- **AI and scripting.** Expensive or non-deterministic logic (AI companies, game scripts, map generation
  with external tools) can run **on the server only** and talk to the world through commands like a player.
  OpenTTD does this for AIs and GameScripts. It removes a whole class of determinism problems.

### 7. Snapshots, saves, joining and desyncs are one mechanism

A complete, bit-exact serialization of the simulation state gives you four features at once:

1. **Save games.**
2. **Join in progress**: the server sends a snapshot, the client loads it and then fast-forwards through the
   commands that were scheduled since. That requires the sim to run several times faster than real time on a
   late-game map, which is a performance requirement to keep in mind from day one.
3. **Desync dumps**: when checksums diverge, both sides write their snapshot so you can diff them.
4. **Rollback**, if you ever want it (section 3).

"Bit-exact" includes caches. Every derived structure (pathfinding caches, spatial indices, station
catchment lists) must either be serialized or be rebuilt deterministically after load. Caches that differ
after a load are a classic source of OpenTTD desyncs, which is why it has a debug mode that recomputes and
compares caches every tick.

Desync detection: every K turns each client sends a checksum of its state to the server, which compares it
against its own. Make it **one checksum per subsystem** (map, vehicles, economy, RNG) so a mismatch tells you
where to look. OpenTTD only compares RNG state every 100 frames by default, which is cheap but detects desyncs
late. Factorio uses CRCs and produces a desync report containing the save at the point of divergence.

### 8. Is it really more expensive?

Mostly not. Compared to the alternatives:

- **Bandwidth** is the big win. Lockstep sends only commands, so the cost is independent of the number of
  vehicles. Replicating state (what shooters do) for 5,000 trains and road vehicles 15 times per second is
  not feasible. This is the main reason the whole genre uses lockstep.
- **CPU**: every peer runs the full simulation. That is inherent to lockstep, and the server needs to run it
  anyway to validate commands. The only extra CPU in your design was re-simulation after rollback, which goes
  away with the watermark.
- **Memory**: the full command log is tiny (tens of thousands of commands of a few dozen bytes for a
  multi-hour session). Snapshots for rollback would cost real memory, which is another reason to drop
  rollback. If you do keep them, the cost depends almost entirely on how the state is laid out: arrays of
  plain structs with IDs instead of references can be snapshotted, saved and checksummed with what is
  essentially a `memcpy`. A 256×256 map at 16 bytes per tile plus 5,000 vehicles at 128 bytes is under 2 MB
  per snapshot, so a ring buffer of 8 is ~15 MB and copying one per turn is ~25 MB/s. A graph of heap objects
  is far harder to snapshot at any price.

Your intuition about debugging is right, and the reason is determinism plus the command log, not rollback.
**Initial snapshot + command log = an exact replay of the session.** You can turn a bug report into a unit test,
bisect a desync by replaying with per-turn checksums, or step through turn 31,415 in a debugger. OpenTTD has a
build option that replays a recorded command log against a save game for exactly this purpose.

## Positives and drawbacks

**Positives**

- Bandwidth scales with player activity, not with world size. Thousands of vehicles cost nothing extra.
- Perfect reproducibility: snapshot + command log replays any session, which makes bugs and desyncs
  debuggable and gives you replays and save games for free.
- The server is authoritative for ordering and permissions, without being a bottleneck that has to stream
  state.
- Commands are a clean seam: the UI, AI players, scripts, tutorials, network and tests all produce the same
  kind of object. Single player is just multiplayer with a local server.
- A conflict between players (two people building on the same tile) resolves deterministically and
  identically everywhere.
- Low turn rate plus render-behind interpolation gives smooth visuals at a modest simulation cost.
- Proven at scale by exactly the games you want to resemble.

**Drawbacks**

- **Determinism is a whole-codebase discipline.** One stray float, hash code or thread race anywhere in the
  sim is a desync, often hours into a session. This is the real cost of the approach.
- Every client runs the full simulation. A slow client either stalls everyone or gets kicked, and the map
  size is limited by the slowest machine you want to support.
- Command latency of roughly RTT plus a turn or two. Fine for a tycoon game, needs a ghost/pending overlay
  for good UX.
- Joining a running game requires transferring a full snapshot and fast-forwarding, so the sim must run
  much faster than real time.
- All clients see the full state, so there is no hidden information (not a problem for this genre).
- Version lock: every peer needs the identical build, and mods must be identical and deterministic too.
- Undoable commands as the rollback mechanism (as proposed) would be expensive to write, incomplete (they do
  not undo simulation steps) and fragile. Replaced by the watermark above.

## How other games do it

| Game | Model | Who validates | Late commands | Desync handling | Smooth rendering |
|---|---|---|---|---|---|
| **OpenTTD** | Client/server lockstep, server assigns the frame, clients may not pass `frame_max` | Server checks permissions, every peer test-and-executes at the scheduled frame | Impossible by construction, clients stall, laggards are kicked | RNG state compared every `sync_freq` frames, disconnect and rejoin with a fresh map | None, ~30 ms ticks drawn as is |
| **Simutrans** | Client/server lockstep, server orders commands into sync steps | Execution on all peers | Clients wait | Periodic checksums, desynced client is dropped and reloads the server's state | None |
| **OpenRCT2** | Client/server lockstep using "game actions" | Server-authoritative, actions re-validated on execution | Clients wait | RNG/state checks, desynced client can reconnect and re-download the map | Interpolation between ticks for some entities |
| **Factorio** | Started as peer-to-peer lockstep, moved to a server that relays and closes ticks | Execution on all peers | Clients wait for tick closures | CRC checks, desync report with save at the divergence point | Latency hiding as a visual layer, not a speculative sim |
| **Age of Empires I/II** | Peer-to-peer lockstep, commands scheduled two communication turns ahead | Execution on all peers | Turn length adapts to the slowest peer | Checksums; out-of-sync bugs called the hardest bugs of the project | Sim at a fixed rate, rendering decoupled |
| **Planetary Annihilation** | Server-authoritative, streams entity histories as curves (Chronocam) | Server only | n/a | n/a, no determinism needed | Clients evaluate curves, can scrub through time |
| **Fighting games (GGPO)** | Peer-to-peer rollback: predict remote input, snapshot every frame, re-simulate on correction | Execution on all peers | Rolled back and re-simulated | Checksums | Renders the latest (possibly predicted) frame |
| **Shooters (Quake/Source)** | Server-authoritative state snapshots, no determinism | Server only | n/a | n/a | Render ~100 ms behind, interpolate between snapshots |

(The OpenTTD details I am confident about since they are in its source. The Simutrans and OpenRCT2 rows are
from memory, verify them before relying on them.)

What to take from this:

- The tycoon/builder games all converged on **server-ordered lockstep with execution-time validation and
  stalling instead of rollback**. Your design is one step away from it.
- Rollback (GGPO) works where state is tiny and responsiveness per frame matters. A tycoon game is the
  opposite on both counts.
- State streaming (Planetary Annihilation, shooters) avoids determinism entirely, at a bandwidth cost that
  does not fit thousands of vehicles. Its rendering trick, **interpolate between two known states**, is the
  part worth borrowing.

## Suggested shape

```csharp
public interface ICommand
{
    // Runs on every peer at the scheduled turn. Checks the game rules against the current state and either
    // applies the change or returns false and leaves the state untouched. Must only use SimState.
    bool TryExecute(SimState state, CompanyId issuer);
}

// Client frame loop
accumulator += frameTime * speedAdjust;          // speedAdjust nudges toward the target jitter buffer
while (accumulator >= TurnDuration && sim.Turn < watermark)
{
    previousView.CopyFrom(sim.RenderView);       // positions along tracks, facings, teleport flags
    foreach (var c in schedule.For(sim.Turn + 1)) // fixed order: server sequence number
    {
        var ok = c.Command.TryExecute(sim.State, c.Issuer);
        if (!ok && c.IsMine) { ui.ShowError(c); }
    }
    sim.Step();
    accumulator -= TurnDuration;
}
var alpha = Math.Clamp(accumulator / TurnDuration, 0, 1);
renderer.Draw(previousView, sim.RenderView, alpha);
// snip: every K turns send per-subsystem checksums to the server
```

Decisions to pin down early:

- Commands execute **before** the sim step of their turn (or after, but pick one).
- Within a turn, commands run in the server's sequence order.
- Simulation state lives in arrays of plain structs addressed by ID, so snapshot, save, checksum and join
  are cheap and share one code path.
- Integer/fixed-point only inside the sim. A test that runs the same command log twice (and on CI on a
  different OS) and compares checksums per turn catches most determinism regressions early.

## References

- Bettner & Terrano, "1500 Archers on a 28.8: Network Programming in Age of Empires and Beyond", GDC 2001.
- Glenn Fiedler, "Fix Your Timestep!" and "Deterministic Lockstep" (gafferongames.com).
- OpenTTD source: `src/network/network_command.cpp` (command distribution and frame assignment),
  `src/network/network_client.cpp` (sync checks), `docs/desync.md` (desync debugging and command replay).
- Factorio Friday Facts posts on multiplayer, the server/client rewrite and latency hiding.
- GGPO rollback networking (ggpo.net).
- Forrest Smith / Planetary Annihilation: "The Tech of Planetary Annihilation: ChronoCam" (Uber Entertainment
  dev blog).
