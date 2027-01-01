# Realtime

`AxiomSharp.Realtime` runs [block processors](streaming.md#block-processors) against deadlines: a driver that measures
every block, a dedicated thread for a device, and a simulated device and clock. It is soft real time on an ordinary
operating system and runtime: deadlines are observed and counted, not guaranteed. It depends on Streaming (and through it
on Core). It is a package of its own, so that users of [Audio](audio.md) do not get device and garbage collector APIs.
The article [Real time](../articles/real-time.md) describes the runtime and operating system settings.

```csharp
using AxiomSharp.Realtime;
```

## Units

The sample rate of `RealtimeDriver<T>`, `SimulatedRealtimeDevice<T>` and `BlockClock` can carry its unit; times stay
`TimeSpan`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealtimeExamples.cs#Units)]

## Driver

`RealtimeDriver<T>` takes one processor per channel. `Process(input, output)` handles one planar block: with $C$ channels
and $N$ frames, channel $k$ is the $N$ samples from index $kN$ on. It may be called from any thread, so it also works in
the callback of an audio library that owns its thread, but not from two threads at once.

Every channel must return as many samples as it gets; this is checked for each block, so resampling processors do not fit.
`Process` allocates nothing and takes no lock as long as the processors do not. If a processor fails, the output is set to
zeros and the exception is passed on; call `Reset` before going on.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealtimeExamples.cs#Driver)]

## Statistics

A block of $N$ frames at $f_s$ frames per second lasts $N / f_s$ seconds (`BlockDuration`, exact). `Statistics` returns
`TimingStatistics` of the processing times: the number of blocks, the number that took longer than they last (`Missed`,
compared exactly in integers), the median, the 99th percentile and the maximum. It may be read from any thread while
blocks are processed. The values come from a histogram of fixed size, so the two percentiles are upper bounds, at most
$1 + 1/32$ times the true value.

## Warm-up

The .NET runtime first compiles a method quickly and optimises it later, when it has been called often
([tiered compilation](../articles/real-time.md#compilation)). `WarmUp(blocks, duration)` processes noise until both the
number of blocks and the time have passed, then calls `Reset`.

The reset clears the state of the processors and the statistics. Parameters of a
[compiled recursion](../articles/compiled-functions.md#recursions) keep their values, but a ramp that the warm-up has
picked up is at its end afterwards. Start ramps after the warm-up.

## Parameters

Parameters are handed over to the processing thread by `Set` and `Ramp` of `RunningRecursion<T>`: a control thread
publishes a snapshot, the processing thread reads it once per block, without locks. `Set` and `Ramp` allocate on the
control thread and nothing on the processing thread. The package adds no second mechanism.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealtimeExamples.cs#Parameters)]

## Runner

`RealtimeRunner<T>` puts a thread of its own around a driver and an `IRealtimeDevice<T>`: it calls `Read`, processes and
calls `Write` until `Read` returns 0 or `Stop` is called. A runner runs once.

| Member | Behaviour |
|---|---|
| `Start()` | allocates the buffers, sets the latency mode if one is asked for, starts device and thread |
| `Lateness` | how long after its due time each block arrived; `Missed` counts delays above one block duration |
| `Error` | the first exception of the thread, or null |
| `WaitForEnd(timeout)` | waits for a device that ends by itself |
| `Stop()` | stops the device, waits for the thread, restores the latency mode, throws the stored exception; later calls do nothing |
| `Dispose()` | the same without throwing the stored exception |

Processing time and wake-up lateness are counted separately: the first says whether the processors are fast enough, the
second whether the system wakes the thread in time. If processing fails, the thread keeps the exception, stops calling the
processors and writes silence until the end. If the device fails, the thread ends. `Stop` waits for the thread without a
time limit, so `IRealtimeDevice<T>.Stop` has to end a waiting `Read`. `Stop` from the processing thread itself throws.

`RealtimeRunnerOptions.Priority` is `ThreadPriority.Highest` by default, which
[has no effect on Linux](../articles/real-time.md#priorities). `LatencyMode` is off by default; see
[garbage collection](../articles/real-time.md#garbage-collection).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealtimeExamples.cs#Runner)]

## Simulated device

`SimulatedRealtimeDevice<T>` delivers a signal from memory and keeps what is written. With a `SimulatedClock`, a
`TimeProvider` that moves only when told to, block $i$ is due when its last frame would have arrived, and a delay per block
simulates late wake-ups. A processor or test can advance the clock to simulate the cost of a block. This makes deadline
behaviour reproducible in tests; it says nothing about the speed of a real system.

## Limitations and known issues

- Soft real time only: no hard deadlines, no real-time scheduling policy, no memory locking, no processor affinity.
- No hardware devices: only the simulated one. An adapter implements `IRealtimeDevice<T>`.
- One thread per runner; the channels of a block are processed one after the other.
- Input and output have the same number of channels, and every processor returns as many samples as it gets: no mixing
  matrix, no sample rate conversion, no processors with several inputs.
- Statistics cannot be cleared without resetting the processors (`Reset`), and there are only the median, the 99th
  percentile and the maximum.
- A summary read while a block is recorded may already contain that block in some of its values.
- The latency mode belongs to the process. A runner cannot tell its own setting from the same mode set by someone else, so
  runners with a latency mode should stop in the reverse order of their start.
- There is no no-GC region API.
