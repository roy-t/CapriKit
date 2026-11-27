# Deterministic lockstep - client-server delay

_Written 2026-11-27, as a follow-up to `Deterministic lockstep for a tycoon game.md`. That document proposed
a **turn watermark**: the server announces "commands for turns up to N are final" and a client never simulates
past N. The questions here: how far behind the server should a client run, how does it speed up or slow down
to stay at that distance, and what happens when a client catches up with the server, for example because the
server machine is slower than the clients and the simulation is getting heavy._

## Terms

| Symbol | Meaning |
|---|---|
| `S` | The turn the server's simulation is at. |
| `W` | The watermark: the last turn whose command list is final. The server sends it to every client. |
| `L = W - S` | The **lead**: how far ahead of its own simulation the server closes turns. OpenTTD's `frame_freq`. |
| `C + p` | The client position: last simulated turn `C` plus progress `p` (0..1) toward the next one. `p` is also the interpolation alpha. |
| `H = W - (C + p)` | **Headroom**: how many turns the client may still simulate before it has to stall. |

The client can never get ahead of `W`, so the question "how far behind should it be" is really about keeping
`H` small (low latency) without letting it reach zero (a stall).

## How far behind does a client have to be?

As seen by the client, the delay behind the server has three parts:

```
server closes turn W ──(one-way latency)──► client receives W ──(headroom)──► client simulates W ──(+1 turn)──► fully on screen
                         not controllable                       controllable          interpolation
```

The useful insight is that **the client never needs to know the latency**. It does not chase the server's
clock. It plays out the turns as they arrive, the way a video player or VoIP client plays out a stream.
Latency only shifts the whole timeline. What the client needs to size is the headroom, and the headroom
only has to cover the **variation** in when turns arrive, not their average delay.

Sources of that variation:

- **Network jitter**: varying queueing delay, retransmits after packet loss (expensive with TCP, which holds
  back everything behind a lost packet).
- **Server turn-time jitter**: if the server only closes turn `W` after simulating it, every slow turn on the
  server (month-end economy update, a large pathfinding batch, a GC pause) is a gap in the stream.
- **Client frame quantization**: the client only checks for new turns once per rendered frame. At 60 Hz that
  is up to 16.7 ms, a quarter of a turn at 15 turns per second.
- **Client hiccups**: its own slow turns, GC pauses, the window being dragged.

### Measuring it: slack at arrival

The cleanest measurement is taken **at the moment a watermark message arrives**: how much headroom was left
just before it came in?

```
slack = W_old - (C + p)       // sampled on arrival, before applying W_new
```

A slack of 0.8 turns means this message could have been 0.8 turns later without the client noticing. A slack
of 0 means the client was already stalled, waiting for this message. Take a low percentile (or simply the
minimum) of the slack over a sliding window of a few seconds. **The distance is optimal when that low
percentile sits just above a small safety margin.** Anything above it is latency you pay for nothing,
anything below it is stalls.

This avoids the sawtooth problem of measuring headroom every frame (it jumps up by one on each arrival and
drains in between) and measures exactly what you care about: how close you came to stalling.

### Alternatives for picking the target

- **Fixed delay.** Pick one number (for example 2 turns) and never adapt. Simple and predictable, wasteful on
  a LAN and stuttery on a bad connection. The Source engine's interpolation delay (`cl_interp`) works this
  way, as do the manual latency settings in older RTS games (see below).
- **Jitter estimate times a factor.** Estimate jitter with the running mean deviation of inter-arrival times
  (as RTP does in RFC 3550: `J += (|D| - J) / 16`) and set the target to `k * J` plus frame quantization.
  Cheap and smooth, but jitter distributions have long tails, so a mean-based estimate underestimates the
  rare spikes that cause stalls.
- **Percentile of a histogram.** Keep a histogram of arrival delays and target, say, the 95th or 99th
  percentile. This is roughly what WebRTC's adaptive jitter buffer (NetEq) does for audio. Most robust, a bit
  more code. The slack-at-arrival percentile above is a variant of this.
- **Underrun-driven (AIMD-like).** On every stall, raise the target by a step. After a long period without
  the slack going low, lower it by a small step. Very simple and self-tuning, and a good addition on top of
  any of the above.

For a 15 turns per second tycoon game on a normal internet connection, expect a target headroom of about one
to two turns. Add the one-way latency and the interpolation turn and a client is typically 150-200 ms behind
the server, and a player's own command takes about RTT + lead + headroom + one turn to show up. That is fine
for this genre.

## Staying at that distance: speed control

Two separate things have to be estimated, and mixing them up causes most of the trouble:

1. **How fast the server is actually producing turns.** Nominally 15 per second, but a heavy simulation or a
   deliberate game-speed change makes it slower. This is the **feed-forward** term.
2. **Whether the client is too close or too far** relative to the target. This is the **feedback** term.

```csharp
// Per rendered frame on the client.
void Advance(double frameSeconds)
{
    // Feed-forward: run at the rate the server actually closes turns, nudged by the feedback controller.
    progress += frameSeconds / rateEstimator.SecondsPerTurn * speedScale;

    var headroom = watermark - (sim.Turn + progress);
    if (headroom > BurstThresholdTurns) { RunBurst(); return; } // snip: see "Large gaps"

    while (progress >= 1.0 && sim.Turn < watermark) { StepTurn(); progress -= 1.0; }
    if (sim.Turn == watermark) { progress = Math.Min(progress, 1.0); } // stalled: hold the newest state
}

// When a watermark message arrives.
void OnWatermark(int newWatermark, double now)
{
    slackWindow.Add(now, watermark - (sim.Turn + progress));
    rateEstimator.Add(now, newWatermark);
    watermark = newWatermark;

    // Asymmetric: slow down quickly when slack runs low, speed up gently when there is too much.
    var error = slackWindow.LowPercentile() - TargetSlackTurns;
    var gain = error < 0 ? GainSlowDown : GainSpeedUp;
    speedScale = Math.Clamp(1.0 + gain * error, 0.9, 1.1);
}
```

Notes:

- **Clamp the speed change.** ±5-10% is invisible for trains and road vehicles. Overwatch modulates client
  simulation speed by small amounts in the same way (described as "time dilation" in Tim Ford's GDC 2017
  talk), and WebRTC NetEq does the audio equivalent by time-stretching ("accelerate" and "preemptive expand").
- **Feed-forward matters more than the controller.** Without it, a server running at 13 turns per second while
  the client assumes 15 shows up as a steady error that a proportional controller only partly corrects (it
  would need an integral term). With a rate estimate, a simple P controller is enough.
- **Estimating the rate.** A linear regression of (arrival time, watermark) over the last few seconds gives
  the slope (seconds per turn) and is robust to jitter. An exponential moving average of inter-arrival
  times also works. Better still, have the server **send its intended turn duration** in each message, so a
  deliberate slow-down (section "Options") is known immediately and the estimator only corrects small
  drift. Clock drift between machines is tens of parts per million and can be ignored.
- **Asymmetric gains** follow the same reasoning as TCP's AIMD: a stall is much worse than 30 ms of extra
  delay, so react quickly to slack running out and slowly to slack being plentiful.
- **Start conservatively.** After joining, begin with a target of 3-4 turns and let the controller bring it
  down.
- **Stalls with interpolation.** When the client hits the watermark, `progress` is held at 1.0, so everything
  freezes on the newest turn and continues when the next watermark arrives. That looks like a hitch but never
  like teleporting. Briefly extrapolating instead is possible but brings back the problems interpolation was
  chosen to avoid.

### Large gaps: burst or slew

The speed controller handles small corrections. After a hitch of a second or more (alt-tab, a long GC,
joining a game) the client is many turns behind and ±10% would take far too long to recover. Two options,
best used together:

- **Slew**: keep running at up to 110% until the gap closes. Smooth, but recovering 15 turns takes 10 seconds.
- **Burst**: simulate as many turns as fit in a time budget per frame (say 8 ms) and snap rendering to the
  result instead of interpolating. Fast, visibly jumpy. OpenTTD does exactly this ("quick-frames"): a client
  that is behind the server's frame runs frames back to back until it has caught up, and only then
  continues at the normal rate up to `frame_max`. Factorio shows a "catching up" phase after joining.

Use slew below a threshold (about one second behind) and burst above it. The same burst code also serves the
join-in-progress fast-forward.

## When the client catches up with the server

With a watermark, a client cannot overtake the server. "Catching up" means the headroom reaches zero and the
client stalls on every turn: the screen freezes for a moment, the turn arrives, the client runs it, and the
cycle repeats. With interpolation that looks like stuttering motion.

The usual causes, and what helps:

| Cause | What it looks like | Fix |
|---|---|---|
| The server produces turns slower than nominal (heavy sim, slow host machine) | Headroom drains steadily, stalls are regular | Feed-forward rate estimate; have the server announce its actual turn duration |
| Server turn time spikes (month end, big pathfinding batch) | Occasional gap of several turns, then a burst of arrivals | Larger target headroom, or decouple turn closing from the server sim (option B below), or amortize the periodic work |
| Network spike or packet loss | Single gap, then a burst | Percentile-based target, AIMD bump after a stall |
| Controller overshoot (sped up too much) | Stall right after a speed-up phase | Asymmetric gains, slack-at-arrival instead of instantaneous headroom |

**Amortize periodic work.** Every turn that is slow on the server is a gap in the stream that every client has
to buffer for. Monthly economy updates, yearly statistics and station rating recalculations should be spread
across turns (for example, process entity `i` when `turn % 250 == i % 250`). OpenTTD spreads several of its
periodic per-station and per-vehicle updates this way. It also helps every client, which has to run the same
expensive turns.

## Options when the server cannot keep up

A deterministic lockstep game can only advance as fast as the slowest participant that has to keep up. The
real design question is **who counts as such a participant and what happens to the others**.

### A. The server sim is the clock (OpenTTD, Factorio)

The server closes a turn after it has simulated it (`L` is zero or small). When the server gets slow, turns
arrive slower and the whole game slows down for everyone. Clients follow the arrival rate. Clients that are
slower than the server fall behind, catch up in bursts when they can, and are disconnected when they lag too
far (OpenTTD's `max_lag_time`, measured from the frame each client acknowledges).

- Plus: simplest model. The server is always up to date for validation, saves and joins.
- Minus: every server hiccup is a gap for every client, so clients need more headroom. A slow host machine
  slows the game down for everyone.

### B. Decouple closing turns from simulating them

Closing a turn only means "the server stops accepting commands for it". The server does not need to have
simulated the turn to do that, because commands are validated again when they execute (see the first
document). So the server can run a small **sequencer** that closes turns on a steady wall-clock timer, and
run its own simulation as **one more consumer** of the turn stream, with its own headroom, exactly like a
client.

```
sequencer (timer):   closes 100, 101, 102 ... at a steady 15 per second
server sim:          consumes the stream like a client, may run a few turns behind
clients:             consume the stream, never wait for server sim hiccups
```

- Plus: server turn-time spikes no longer reach the clients, so they can run with less headroom. A client can
  be ahead of the server's own simulation without any problem.
- Minus: accept-time pre-validation uses a slightly older state (harmless, since execution-time validation
  is the real check). The server sim must still keep up **on average**, so this needs a rule for when it
  does not, which leads to option C.

### C. Negotiated rate (Age of Empires "speed control")

Every participant (clients and the server sim) regularly reports how long it takes to simulate a turn and how
much headroom it has. The sequencer sets the turn rate to what the slowest required participant can sustain,
with some margin, and announces the new turn duration so feed-forward on all clients picks it up
immediately. Age of Empires did this every communication turn: each machine reported its average frame time
and the host adjusted the turn length and simulation rate for everyone, based on the slowest machine and the
worst latency.

- Plus: graceful. The game slows down a little instead of stuttering or kicking people.
- Minus: one weak machine slows the game for everyone, so it needs a floor ("below 10 turns per second, drop
  the slowest client instead").

### D. Drop or wait for the slow participant

- **Kick**: OpenTTD disconnects clients that lag too far behind. The player can rejoin, which downloads a
  fresh save.
- **Wait**: classic RTS games (Warcraft III, StarCraft) halt the game for everyone and show a "waiting for
  players" dialog, with an option to drop the lagging player after a timeout. Factorio's original
  peer-to-peer mode behaved similarly, as far as I know.

In a tycoon game, waiting is usually more acceptable than in an RTS. In a co-op session with friends, a
slow-down (C) is friendlier than a kick.

### E. Manual lead

StarCraft: Brood War exposes the lead to players as a lobby setting (the "latency" options and, in later
versions, a "turn rate" setting). A larger lead hides more jitter and server hiccups at the cost of slower
commands. It is a useful debug knob even if you also have automatic control.

### F. Move the authority

If the host is a player's machine that also renders, it is the worst place for the clock. Options: give the
simulation priority over rendering on the host, run a headless dedicated server, or let the sequencer run on
the fastest machine. Only the sequencer has to be authoritative for ordering. Any machine with a full
simulation can produce saves for joining players.

## How other games do it

| Game | Who sets the pace | Client delay | Client behind | Server/peer too slow |
|---|---|---|---|---|
| **OpenTTD** | Server sim. Sends its current frame and `frame_max` | No adaptive buffer. Lead set by `frame_freq` | Burst ("quick-frames") up to the server frame, then normal speed | Game slows for everyone. Lagging clients are kicked after `max_lag_time` |
| **Factorio** | Server sim (current client/server model) | Clients follow tick closures. Latency hiding for the player's own actions | "Catching up" phase | Game runs at the server's UPS for everyone |
| **Age of Empires** | Negotiated by the host | Communication turn length adapted to measured ping | n/a (peer-to-peer) | Turn length and sim rate lowered to the slowest machine |
| **StarCraft / Warcraft III** | Lockstep among peers / relay | Manual latency or turn rate setting | Everyone waits | "Waiting for players" dialog, drop after timeout |
| **Overwatch** | Server | Client runs *ahead* so inputs arrive just in time. Server asks the client to speed up or slow down | Client time dilation | n/a (server-authoritative) |
| **Source engine** | Server | Fixed interpolation delay (`cl_interp`) | Extrapolates briefly, then freezes | n/a |
| **WebRTC audio (NetEq)** | Sender | Adaptive jitter buffer, target from an arrival-delay histogram | Time-stretches audio ("accelerate") | Time-stretches ("expand"), conceals gaps |

(OpenTTD's behavior is from its source, `src/network/network.cpp` and `network_server.cpp`. The Factorio,
StarCraft and Warcraft III rows are from memory, verify them before relying on them.)

The pattern: games with a deterministic simulation (the first four rows) mostly rely on a fixed or simple lead
plus burst catch-up, and solve slowness with policy (slow everyone down, wait, kick). Adaptive playout with
smooth speed modulation comes from server-authoritative shooters and audio streaming. Both are compatible
with a lockstep turn stream and fill the gap that OpenTTD leaves (it stutters when turns arrive unevenly).

## Suggested combination

1. **Sequencer on a wall-clock timer (B)**, server sim as a consumer with its own headroom.
2. **Each message carries the watermark and the current turn duration.** Clients use the turn duration as
   feed-forward and a regression over arrivals to correct drift.
3. **Client controller**: slack-at-arrival low percentile against a target of ~0.25-0.5 turn, asymmetric P
   gains, speed clamped to ±10%, plus an AIMD bump of the target after every stall.
4. **Burst above ~1 second behind**, slew below. Reuse the burst for join-in-progress.
5. **Every participant reports turn time and headroom.** The sequencer lowers the turn rate when a
   required participant cannot keep up (C), and drops a client below a floor or after a long lag (D).
6. **Amortize periodic simulation work** so no single turn is much more expensive than the average.
7. **Expose the target headroom and lead as debug settings (E)** and show headroom, slack and speed scale in
   a debug overlay. These are the numbers you will want to look at when something stutters.

## References

- Bettner & Terrano, "1500 Archers on a 28.8: Network Programming in Age of Empires and Beyond", GDC 2001
  (speed control and adaptive turn length).
- Tim Ford, "Overwatch Gameplay Architecture and Netcode", GDC 2017 (client time dilation to keep the
  server's input buffer at the right size).
- RFC 3550, section 6.4.1 and appendix A.8 (interarrival jitter estimator).
- WebRTC NetEq (`modules/audio_coding/neteq` in the WebRTC source): adaptive jitter buffer, accelerate and
  preemptive expand.
- Glenn Fiedler, "Snapshot Interpolation" and "Deterministic Lockstep" (gafferongames.com): playout delay
  buffers.
- OpenTTD source: `src/network/network.cpp` (client quick-frames and `_frame_counter_max`),
  `src/network/network_server.cpp` (lag calculation and `max_lag_time`).
