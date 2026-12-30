# Real Time

[`AxiomSharp.Realtime`](../modules/realtime.md) processes blocks against deadlines and counts how often they are missed. This
article describes what the runtime and the operating system add to the processing time, and which settings influence it.
It is about **soft** real time. Neither .NET nor an ordinary desktop or server operating system guarantees that a block is
finished in time; where a missed deadline does harm, this is the wrong platform.

## The deadline

A block of $N$ frames at $f_s$ frames per second lasts $N / f_s$ seconds: 64 frames at 48000 Hz are $1/750$ s, about
1.33 ms. Two things use this time and are counted separately: the **wake-up lateness** (the block is there, but the thread
does not run yet) and the **processing time**. Longer blocks tolerate longer interruptions and add delay.

## Garbage collection

The processing path of the driver allocates nothing, and neither does a
[compiled recursion](compiled-functions.md#recursions). That does not keep the collector away: a collection stops all
managed threads, so allocations anywhere in the process delay the processing thread.

- Allocate at the start, not while processing; this includes the other threads of the process.
- Background garbage collection (the default) does most of the work of a full collection while the threads run.
- `GCLatencyMode.SustainedLowLatency` asks the collector to avoid blocking full collections; collections of the young
  generations still stop all threads. The runner sets it on request (`RealtimeRunnerOptions.LatencyMode`, off by default)
  and restores the previous mode if the current one is still the one it set. It is a setting of the whole process, and the
  heap may grow.
- `GC.TryStartNoGCRegion` suppresses collections only for an allocation budget given in advance, whose size is limited. It
  applies to the whole process; if the budget is exceeded, the region ends, collections resume and `GC.EndNoGCRegion`
  throws. It suits a short phase with known allocations, not a stream without an end. The package has no API for it.

## Compilation

**Tiered compilation.** The runtime compiles a method quickly at first and optimises it after it has been called often; the
recompilation runs in the background and starts only after a quiet phase, so both the number of calls and the elapsed time
matter. `RealtimeDriver<T>.WarmUp` runs the processors by count and by time for this reason. Setting
`TieredCompilation` to false compiles fully on the first call, at the price of a slower start and without the profile-based
optimisation.

**ReadyToRun** compiles ahead of publishing and shortens the start; frequently used methods are still compiled again at run
time. It does not replace the warm-up.

**Compiled functions** become dynamic methods with fully optimised code, see [Compiled Functions](compiled-functions.md).
`Start()` of a compiled recursion prepares this before the first sample.

**NativeAOT** has no compiler at run time, so there is no tiering, but a compiled function or recursion runs on the
interpreter. Export it as C# source with [`ToCSharp`](compiled-functions.md#c-source) and compile it with the application. The
exported class has no thread-safe parameter hand-over and no ramps: it does not replace `Set` and `Ramp` of
`RunningRecursion<T>`.

## Priorities

`RealtimeRunnerOptions.Priority` sets the `ThreadPriority` of the processing thread, `Highest` by default.

- **Linux:** the priority has no effect under normal scheduling. .NET reports the value that was set, but the priority,
  nice value and scheduling policy of the thread stay the same (checked with .NET 10.0.15 and 11.0.0 on the machine below,
  as a user without extra rights). A real-time policy needs rights that the administrator has to grant and is set outside
  .NET, for example by starting the process with `chrt`, which affects all its threads.
- **Windows:** `ThreadPriority` is mapped to the priority of the operating system thread. It does not put the thread into
  the real-time priority class of the process.
- **macOS:** not checked here.

The package sets no real-time policy, locks no memory and binds no thread to a processor.

## Parameters

A control thread changes parameters with `Set` or `Ramp` of a running recursion, see
[Realtime](../modules/realtime.md#parameters). The control thread allocates a snapshot; the processing thread takes no lock
and allocates nothing. Values that change often still give the collector work.

## Measured

These numbers describe one machine and one day: AMD Ryzen Threadripper 7960X, AlmaLinux 10.2 under WSL2 with 40 logical
processors, .NET 10.0.15, workstation garbage collector, Release build. **They say nothing about a native Linux, Windows or
macOS system**: under WSL2 a virtual machine schedules the threads. The machine was also running a test suite of its own.

The program ran an eighth-order Butterworth low-pass as a compiled recursion in `float` on two channels at 48000 Hz on a
`RealtimeRunner<float>` with default priority. The device followed the system clock: it sleeps for the whole milliseconds
left until a block is due and yields for the rest. Each run lasted 20 s, after a warm-up of 1000 blocks and 500 ms unless
stated otherwise.

The first block of a new process took 1.7 ms to 2.8 ms without warm-up and 16 µs to 22 µs with it (10 starts each, blocks
of 256 frames).

Two series of runs are shown, because the load changed the results more than any setting. During series A the one-minute
load average fell from 17 to 2, during series B it rose from 2 to 55. All times are in microseconds; "late" counts blocks
that arrived more than one block duration (1333 µs for 64 frames, 5333 µs for 256) after their due time.

| Series | Run | Frames | Processing p50 / p99 / max | Lateness p50 / p99 / max | Missed / late |
|---|---|---|---|---|---|
| A | no warm-up | 256 | 9.3 / 53 / 1865 | 1.1 / 279 / 1253 | 0 / 0 of 3750 |
| A | warm-up | 256 | 9.5 / 14 / 1088 | 1.0 / 2228 / 5626 | 0 / 1 of 3750 |
| A | warm-up | 64 | 2.2 / 3.4 / 134 | 0.6 / 57 / 5152 | 0 / 28 of 15000 |
| A | allocating thread | 64 | 2.2 / 4.3 / 2695 | 0.7 / 8127 / 15703 | 1 / 2204 of 15000 |
| A | allocating thread, low latency | 64 | 2.2 / 4.3 / 5273 | 0.7 / 8258 / 19341 | 2 / 2218 of 15000 |
| A | NativeAOT, interpreter | 64 | 6.7 / 9.8 / 426 | 0.5 / 328 / 6214 | 0 / 63 of 15000 |
| A | NativeAOT, exported C# | 64 | 1.3 / 1.7 / 120 | 0.5 / 33 / 3604 | 0 / 9 of 15000 |
| B | no warm-up | 256 | 9.0 / 56 / 777 | 1.0 / 197 / 4210 | 0 / 0 of 3750 |
| B | warm-up | 256 | 9.5 / 12 / 196 | 1.0 / 22 / 1484 | 0 / 0 of 3750 |
| B | warm-up | 64 | 2.8 / 86 / 9927 | 1.4 / 7602 / 31512 | 12 / 1873 of 15000 |
| B | allocating thread | 64 | 2.7 / 36 / 21182 | 2.4 / 20447 / 58553 | 4 / 3867 of 15000 |
| B | allocating thread, low latency | 64 | 2.6 / 23 / 20100 | 1.4 / 14418 / 29200 | 6 / 3240 of 15000 |
| B | NativeAOT, interpreter | 64 | 10.8 / 189 / 6060 | 1.0 / 3605 / 12662 | 12 / 610 of 15000 |
| B | NativeAOT, exported C# | 64 | 2.2 / 25 / 1674 | 1.1 / 3801 / 11640 | 1 / 785 of 15000 |

The "allocating thread" is a second thread that keeps allocating 4 KB arrays and holds 20000 of them, which caused about
2000 to 2800 collections of the young generation and 440 to 620 full ones per run. In these runs
`SustainedLowLatency` made no clear difference. The missed deadlines are few, the late wake-ups many: on this system the
processing time was not the limit.

## Measuring a system

The numbers of another machine, operating system or load do not transfer. `RealtimeDriver<T>.Statistics` and
`RealtimeRunner<T>.Lateness` count on the target system itself: run the application with its real processors and its real
load for long enough, and look at the maximum and the missed blocks, not only at the median.
