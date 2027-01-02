using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Optimization;

/// <summary>Which ready job of periodic tasks runs on the processor.</summary>
public enum SchedulingPolicy
{
    /// <summary>Fixed priorities, the shorter period first.</summary>
    RateMonotonic = 1,

    /// <summary>Fixed priorities, the shorter relative deadline first.</summary>
    DeadlineMonotonic = 2,

    /// <summary>The job with the earliest absolute deadline first.</summary>
    EarliestDeadlineFirst = 3,
}

/// <summary>Whether all deadlines are met, and if not, why.</summary>
public enum Schedulability
{
    /// <summary>Every job of every task meets its deadline.</summary>
    Schedulable = 1,

    /// <summary>The tasks need more than the whole processor ($U > 1$).</summary>
    Overloaded = 2,

    /// <summary>The processor suffices on average, but some job misses its deadline.</summary>
    DeadlineMissed = 3,
}

/// <summary>
/// A task that releases a job every period; the job needs the execution time and must finish within the deadline after its
/// release. All tasks release their first job at time 0.
/// </summary>
public sealed class PeriodicTask
{
    private PeriodicTask(Rational period, Rational execution, Rational deadline, string? name)
    {
        if (period <= 0 || execution <= 0 || deadline <= 0)
        {
            throw new ArgumentException($"Period, execution time and deadline of the task {name} must be positive.");
        }

        if (execution > deadline)
        {
            throw new ArgumentException($"The task {name} needs {execution} s and cannot meet its deadline of {deadline} s even alone.");
        }

        if (deadline > period)
        {
            throw new ArgumentException($"The deadline of the task {name} is longer than its period; only deadlines up to the period are analysed.");
        }

        Name = name ?? "task";
        (Period, Execution, Deadline) = (Seconds(period), Seconds(execution), Seconds(deadline));
    }

    /// <summary>The label.</summary>
    public string Name { get; }

    /// <summary>The time between two releases.</summary>
    public Duration<Rational> Period { get; }

    /// <summary>The longest time a job needs on the processor.</summary>
    public Duration<Rational> Execution { get; }

    /// <summary>The time after its release by which a job must finish.</summary>
    public Duration<Rational> Deadline { get; }

    /// <summary>$C/T$, the share of the processor.</summary>
    public Rational Utilization => Execution.AsBaseUnit() / Period.AsBaseUnit();

    /// <summary>
    /// A task from times with units: <c>var sensor = PeriodicTask.New(10.Milliseconds(), 2.Milliseconds());</c> takes the
    /// name of the variable as label. Without a deadline it is the period.
    /// </summary>
    [CapturesName]
    public static PeriodicTask New(DurationValue period, DurationValue execution, DurationValue? deadline = null, string? name = null) =>
        new(period.Seconds, execution.Seconds, (deadline ?? period).Seconds, name);

    /// <summary>A task from plain numbers, which mean seconds.</summary>
    [CapturesName]
    public static PeriodicTask New(Rational period, Rational execution, Rational? deadline = null, string? name = null) =>
        new(period, execution, deadline ?? period, name);

    /// <inheritdoc/>
    public override string ToString() => $"{Name}: {Execution.AsBaseUnit()} s every {Period.AsBaseUnit()} s, deadline {Deadline.AsBaseUnit()} s";

    internal static Duration<Rational> Seconds(Rational seconds) => Duration<Rational>.FromSeconds(seconds);
}

/// <summary>The analysis of one task.</summary>
/// <param name="Task">The task.</param>
/// <param name="ResponseTime">
/// The longest time from release to completion under fixed priorities; <c>null</c> if it exceeds the deadline, and under
/// earliest deadline first, where the analysis does not give it.
/// </param>
/// <param name="MeetsDeadline">Whether every job meets the deadline; <c>null</c> under earliest deadline first with a miss, which
/// the test does not assign to a task.</param>
public sealed record TaskResponse(PeriodicTask Task, Duration<Rational>? ResponseTime, bool? MeetsDeadline);

/// <summary>The result of a schedulability analysis.</summary>
/// <param name="Policy">The policy.</param>
/// <param name="Verdict">Schedulable or why not.</param>
/// <param name="Reason">The decisive test in words.</param>
/// <param name="Utilization">$\sum C_i/T_i$.</param>
/// <param name="Responses">The tasks, from the highest priority for fixed priorities.</param>
public sealed record SchedulingReport(
    SchedulingPolicy Policy, Schedulability Verdict, string Reason, Rational Utilization, ImmutableArray<TaskResponse> Responses)
{
    /// <summary>The analysis of one task.</summary>
    /// <exception cref="ArgumentException">The task was not analysed.</exception>
    public TaskResponse this[PeriodicTask task] => Responses.FirstOrDefault(r => ReferenceEquals(r.Task, task))
        ?? throw new ArgumentException($"The task {task?.Name} is not in the analysed set.", nameof(task));

    /// <summary>Whether every deadline is met.</summary>
    public bool IsSchedulable => Verdict == Schedulability.Schedulable;

    /// <inheritdoc/>
    public override string ToString() => $"{Verdict}: {Reason}";
}

/// <summary>A time interval in which a task runs.</summary>
public sealed record ExecutionSlice(PeriodicTask Task, Duration<Rational> Start, Duration<Rational> End);

/// <summary>One job of a task in a simulated schedule.</summary>
/// <param name="Task">The task.</param>
/// <param name="Release">The release time.</param>
/// <param name="Deadline">The absolute deadline.</param>
/// <param name="Finish">The completion time; <c>null</c> if the job is not finished at the end of the simulation.</param>
public sealed record ScheduledJob(PeriodicTask Task, Duration<Rational> Release, Duration<Rational> Deadline, Duration<Rational>? Finish)
{
    /// <summary>Finish minus release.</summary>
    public Duration<Rational>? ResponseTime => Finish is { } f ? PeriodicTask.Seconds(f.AsBaseUnit() - Release.AsBaseUnit()) : null;
}

/// <summary>A schedule simulated job by job. A job that misses its deadline runs on until it is finished.</summary>
/// <param name="Tasks">The tasks, from the highest priority for fixed priorities.</param>
/// <param name="Policy">The policy.</param>
/// <param name="Length">The simulated time.</param>
/// <param name="Slices">The intervals of execution in order.</param>
/// <param name="Jobs">The jobs released before the end, in the order of release.</param>
public sealed record TaskSchedule(ImmutableArray<PeriodicTask> Tasks, SchedulingPolicy Policy, Duration<Rational> Length,
    ImmutableArray<ExecutionSlice> Slices, ImmutableArray<ScheduledJob> Jobs)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{Policy} schedule of {Tasks.Length} tasks over {Length}: {Jobs.Length} jobs, {MissedDeadlines.Length} missed deadlines";

    /// <summary>The jobs whose deadline lies within the simulated time and is not met.</summary>
    public ImmutableArray<ScheduledJob> MissedDeadlines => [.. Jobs.Where(j => j.Deadline.AsBaseUnit() <= Length.AsBaseUnit()
        ? j.Finish is not { } f || f.AsBaseUnit() > j.Deadline.AsBaseUnit()
        : j.Finish is { } late && late.AsBaseUnit() > j.Deadline.AsBaseUnit())];

    /// <summary>The Gantt chart as SVG: a row per task, arrows up at the releases, deadlines that are missed in red.</summary>
    public string ToSvg()
    {
        var row = Tasks.Select((t, i) => (t, i)).ToDictionary(p => p.t, p => p.i);
        var missed = MissedDeadlines;
        return ScheduleChart.Svg([.. Tasks.Select(t => t.Name)],
            Slices.Select(s => (row[s.Task], s.Start.AsBaseUnit(), s.End.AsBaseUnit(), false, (string?)null)),
            Length.AsBaseUnit(),
            Jobs.Select(j => (row[j.Task], j.Release.AsBaseUnit(), true))
                .Concat(missed.Select(j => (row[j.Task], j.Deadline.AsBaseUnit(), false))));
    }
}

/// <summary>
/// Independent periodic tasks on one processor with preemption, without blocking and without switching costs:
/// <c>TaskSet set = [sensor, control, log];</c>. All first jobs are released at time 0.
/// </summary>
[CollectionBuilder(typeof(TaskSet), nameof(Create))]
public sealed class TaskSet : IEnumerable<PeriodicTask>
{
    private const int MaxSteps = 200_000;

    private TaskSet(ImmutableArray<PeriodicTask> tasks) => Tasks = tasks;

    /// <summary>The tasks in the order they were given.</summary>
    public ImmutableArray<PeriodicTask> Tasks { get; }

    /// <summary>$U = \sum C_i/T_i$, exact.</summary>
    public Rational Utilization => Tasks.Aggregate(Rational.Zero, (u, t) => u + t.Utilization);

    /// <summary>The least common multiple of the periods, after which the pattern of releases repeats.</summary>
    public Duration<Rational> Hyperperiod
    {
        get
        {
            var periods = Tasks.Select(t => t.Period.AsBaseUnit()).ToArray();
            var numerator = periods.Aggregate(BigInteger.One, (l, p) => l / BigInteger.GreatestCommonDivisor(l, p.Numerator) * p.Numerator);
            var denominator = periods.Aggregate(BigInteger.Zero, (g, p) => BigInteger.GreatestCommonDivisor(g, p.Denominator));
            return PeriodicTask.Seconds(new Rational(numerator, denominator));
        }
    }

    /// <summary>The set of the given tasks (used by collection expressions).</summary>
    /// <exception cref="ArgumentException">The set is empty or a task is listed twice.</exception>
    public static TaskSet Create(ReadOnlySpan<PeriodicTask> tasks)
    {
        var list = tasks.ToImmutableArray();
        foreach (var task in list)
        {
            ArgumentNullException.ThrowIfNull(task, nameof(tasks));
        }

        return list.Length > 0 && list.Distinct().Count() == list.Length
            ? new(list) : throw new ArgumentException("A task set needs at least one task and every task once.", nameof(tasks));
    }

    /// <summary>The set of the given tasks.</summary>
    public static TaskSet Of(params ReadOnlySpan<PeriodicTask> tasks) => Create(tasks);

    /// <summary>
    /// Decides whether all deadlines are met. Fixed priorities: the response time of every task is the smallest solution of
    /// $R = C_i + \sum_{j \in hp(i)} \lceil R/T_j \rceil C_j$; tasks of equal priority keep the given order. Earliest deadline
    /// first: $U \le 1$ if all deadlines equal the periods, otherwise the demand of the processor is compared with the time at
    /// every deadline in the first busy period.
    /// </summary>
    /// <exception cref="NotSupportedException">The test would need more than 200000 steps.</exception>
    public SchedulingReport Analyze(SchedulingPolicy policy)
    {
        var ordered = Priorities(policy);
        var u = Utilization;
        using var section = Steps.Section($"Schedulability, {policy}");
        Steps.AddFormula("Utilisation", $@"U = \sum C_i/T_i = {u}");
        return policy == SchedulingPolicy.EarliestDeadlineFirst ? Demand(ordered, u) : ResponseTimes(policy, ordered, u);
    }

    /// <summary>
    /// The sufficient test for rate monotonic priorities with deadlines equal to the periods, $U \le n(2^{1/n} - 1)$, decided
    /// exactly as $(1 + U/n)^n \le 2$. <c>false</c> does not mean that a deadline is missed.
    /// </summary>
    /// <exception cref="InvalidOperationException">A deadline is shorter than its period.</exception>
    public bool PassesUtilizationBound() => Tasks.All(t => t.Deadline.AsBaseUnit() == t.Period.AsBaseUnit())
        ? Rational.Pow(1 + (Utilization / Tasks.Length), Tasks.Length) <= 2
        : throw new InvalidOperationException("The utilisation bound holds for deadlines equal to the periods.");

    /// <summary>The schedule from time 0, over one hyperperiod if no length is given.</summary>
    /// <exception cref="NotSupportedException">The simulation would need more than 200000 jobs.</exception>
    public TaskSchedule Simulate(SchedulingPolicy policy, DurationValue? length = null)
    {
        var ordered = Priorities(policy);
        var end = length?.Seconds ?? Hyperperiod.AsBaseUnit();
        if (end <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "The simulated time must be positive.");
        }

        var count = ordered.Aggregate(Rational.Zero, (n, t) => n + Ceiling(end / t.Period.AsBaseUnit()));
        if (count > MaxSteps)
        {
            throw new NotSupportedException($"The simulation would need {count} jobs; give a shorter length.");
        }

        var jobs = new List<(int Task, Rational Release, Rational Deadline, Rational Remaining, Rational? Finish)>();
        for (int i = 0; i < ordered.Length; i++)
        {
            var t = ordered[i];
            for (Rational r = 0; r < end; r += t.Period.AsBaseUnit())
            {
                jobs.Add((i, r, r + t.Deadline.AsBaseUnit(), t.Execution.AsBaseUnit(), null));
            }
        }

        jobs.Sort((a, b) => a.Release != b.Release ? a.Release.CompareTo(b.Release) : a.Task.CompareTo(b.Task));
        var ready = new PriorityQueue<int, (Rational, int, Rational)>();
        var slices = new List<(int Task, Rational Start, Rational End)>();
        Rational now = 0;
        int next = 0;
        while (now < end)
        {
            while (next < jobs.Count && jobs[next].Release <= now)
            {
                var j = jobs[next];
                ready.Enqueue(next++, policy == SchedulingPolicy.EarliestDeadlineFirst
                    ? (j.Deadline, j.Task, j.Release) : (j.Task, j.Task, j.Release));
            }

            var until = next < jobs.Count ? jobs[next].Release : end;
            if (!ready.TryPeek(out int running, out _))
            {
                now = until;
                continue;
            }

            var job = jobs[running];
            var stop = Extremes.Smaller(Extremes.Smaller(now + job.Remaining, until), end);
            if (slices.Count > 0 && slices[^1].Task == job.Task && slices[^1].End == now && job.Remaining < ordered[job.Task].Execution.AsBaseUnit())
            {
                slices[^1] = (job.Task, slices[^1].Start, stop);
            }
            else
            {
                slices.Add((job.Task, now, stop));
            }

            job.Remaining -= stop - now;
            now = stop;
            if (job.Remaining == 0)
            {
                job.Finish = now;
                ready.Dequeue();
            }

            jobs[running] = job;
        }

        return new(ordered, policy, PeriodicTask.Seconds(end),
            [.. slices.Select(s => new ExecutionSlice(ordered[s.Task], PeriodicTask.Seconds(s.Start), PeriodicTask.Seconds(s.End)))],
            [.. jobs.Select(j => new ScheduledJob(ordered[j.Task], PeriodicTask.Seconds(j.Release), PeriodicTask.Seconds(j.Deadline),
                j.Finish is { } f ? PeriodicTask.Seconds(f) : null))]);
    }

    /// <inheritdoc/>
    public IEnumerator<PeriodicTask> GetEnumerator() => ((IEnumerable<PeriodicTask>)Tasks).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private ImmutableArray<PeriodicTask> Priorities(SchedulingPolicy policy) => policy switch
    {
        SchedulingPolicy.RateMonotonic => [.. Tasks.OrderBy(t => t.Period.AsBaseUnit())],
        SchedulingPolicy.DeadlineMonotonic => [.. Tasks.OrderBy(t => t.Deadline.AsBaseUnit())],
        SchedulingPolicy.EarliestDeadlineFirst => Tasks,
        _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown policy."),
    };

    private static Rational Ceiling(Rational value) => -Rational.Floor(-value);

    private static SchedulingReport ResponseTimes(SchedulingPolicy policy, ImmutableArray<PeriodicTask> ordered, Rational u)
    {
        var responses = ImmutableArray.CreateBuilder<TaskResponse>(ordered.Length);
        PeriodicTask? missed = null;
        int steps = 0;
        for (int i = 0; i < ordered.Length; i++)
        {
            var task = ordered[i];
            Rational deadline = task.Deadline.AsBaseUnit(), r = task.Execution.AsBaseUnit(), previous = 0;
            while (r != previous && r <= deadline)
            {
                if (++steps > MaxSteps)
                {
                    throw new NotSupportedException("The response-time iteration needs more than 200000 steps.");
                }

                previous = r;
                r = task.Execution.AsBaseUnit();
                for (int j = 0; j < i; j++)
                {
                    r += Ceiling(previous / ordered[j].Period.AsBaseUnit()) * ordered[j].Execution.AsBaseUnit();
                }
            }

            bool met = r <= deadline;
            missed ??= met ? null : task;
            Steps.AddFormula($"Response time of {task.Name}", met ? $@"R = {r} \le D = {deadline}" : $@"R \ge {r} > D = {deadline}");
            responses.Add(new(task, met ? PeriodicTask.Seconds(r) : null, met));
        }

        var (verdict, reason) = u > 1 ? (Schedulability.Overloaded, $"the utilisation {u} is larger than 1")
            : missed is null ? (Schedulability.Schedulable, "every response time is within its deadline")
            : (Schedulability.DeadlineMissed, $"the response time of {missed.Name} exceeds its deadline");
        return new(policy, verdict, reason, u, responses.ToImmutable());
    }

    private static SchedulingReport Demand(ImmutableArray<PeriodicTask> tasks, Rational u)
    {
        SchedulingReport Report(Schedulability verdict, string reason) => new(SchedulingPolicy.EarliestDeadlineFirst, verdict, reason, u,
            [.. tasks.Select(t => new TaskResponse(t, null, verdict == Schedulability.Schedulable ? true : null))]);

        if (u > 1)
        {
            return Report(Schedulability.Overloaded, $"the utilisation {u} is larger than 1");
        }

        if (tasks.All(t => t.Deadline.AsBaseUnit() == t.Period.AsBaseUnit()))
        {
            return Report(Schedulability.Schedulable, "deadlines equal the periods and the utilisation is at most 1");
        }

        // the first busy period: the smallest w = sum of ceil(w/T) C
        int steps = 0;
        Rational busy = tasks.Aggregate(Rational.Zero, (w, t) => w + t.Execution.AsBaseUnit()), previous = 0;
        while (busy != previous)
        {
            if (++steps > MaxSteps)
            {
                throw new NotSupportedException("The busy period needs more than 200000 steps.");
            }

            previous = busy;
            busy = tasks.Aggregate(Rational.Zero, (w, t) => w + (Ceiling(previous / t.Period.AsBaseUnit()) * t.Execution.AsBaseUnit()));
        }

        // demand of the jobs with release and deadline inside [0, d], collected over the deadlines in order
        var queue = new PriorityQueue<int, Rational>();
        for (int i = 0; i < tasks.Length; i++)
        {
            queue.Enqueue(i, tasks[i].Deadline.AsBaseUnit());
        }

        Rational demand = 0;
        while (queue.TryDequeue(out int i, out var d) && d <= busy)
        {
            if (++steps > MaxSteps)
            {
                throw new NotSupportedException("The demand test needs more than 200000 steps.");
            }

            demand += tasks[i].Execution.AsBaseUnit();
            queue.Enqueue(i, d + tasks[i].Period.AsBaseUnit());

            // all jobs with this deadline are counted before the comparison
            if (demand > d)
            {
                return Report(Schedulability.DeadlineMissed, $"the jobs due by {d} s need {demand} s or more");
            }
        }

        return Report(Schedulability.Schedulable, $"the demand stays below the time at every deadline up to {busy} s");
    }
}
