using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Optimization;

/// <summary>
/// An activity of a project: it takes a time and can start when all activities before it are finished. Since the
/// predecessors must exist first, the network has no cycles.
/// </summary>
public sealed class ProjectActivity
{
    private ProjectActivity(Rational seconds, ImmutableArray<ProjectActivity> after, string? name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, Rational.Zero, "duration");
        foreach (var predecessor in after)
        {
            ArgumentNullException.ThrowIfNull(predecessor, nameof(after));
        }

        (Duration, After, Name) = (PeriodicTask.Seconds(seconds), after, name ?? "activity");
    }

    /// <summary>The label.</summary>
    public string Name { get; }

    /// <summary>The time the activity takes.</summary>
    public Duration<Rational> Duration { get; }

    /// <summary>The activities that must be finished before.</summary>
    public ImmutableArray<ProjectActivity> After { get; }

    /// <summary>
    /// An activity: <c>var walls = ProjectActivity.New(5.Days(), after: [foundation]);</c> takes the name of the variable.
    /// </summary>
    [CapturesName]
    public static ProjectActivity New(DurationValue duration, ImmutableArray<ProjectActivity> after = default, string? name = null) =>
        new(duration.Seconds, after.IsDefault ? [] : after, name);

    /// <summary>An activity with a plain number, which means seconds.</summary>
    [CapturesName]
    public static ProjectActivity New(Rational duration, ImmutableArray<ProjectActivity> after = default, string? name = null) =>
        new(duration, after.IsDefault ? [] : after, name);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>The times of one activity in the plan.</summary>
/// <param name="Activity">The activity.</param>
/// <param name="EarliestStart">The longest chain of predecessors.</param>
/// <param name="EarliestFinish">Earliest start plus duration.</param>
/// <param name="LatestStart">The latest start that does not delay the project.</param>
/// <param name="LatestFinish">Latest start plus duration.</param>
/// <param name="TotalSlack">Latest start minus earliest start: the delay that does not delay the project.</param>
/// <param name="FreeSlack">The delay that does not delay the earliest start of any successor.</param>
public sealed record ActivityTimes(ProjectActivity Activity, Duration<Rational> EarliestStart, Duration<Rational> EarliestFinish,
    Duration<Rational> LatestStart, Duration<Rational> LatestFinish, Duration<Rational> TotalSlack, Duration<Rational> FreeSlack)
{
    /// <summary>Whether a delay of this activity delays the project.</summary>
    public bool IsCritical => TotalSlack.AsBaseUnit() == 0;
}

/// <summary>The critical path method: the earliest and latest times of all activities of a project with unlimited resources.</summary>
public sealed class ProjectPlan
{
    private ProjectPlan(ImmutableArray<ActivityTimes> activities, ImmutableArray<ProjectActivity> path, Rational length) =>
        (Activities, CriticalPath, Duration) = (activities, path, PeriodicTask.Seconds(length));

    /// <summary>All activities, predecessors before successors.</summary>
    public ImmutableArray<ActivityTimes> Activities { get; }

    /// <summary>One longest chain of activities; its length is the duration of the project.</summary>
    public ImmutableArray<ProjectActivity> CriticalPath { get; }

    /// <summary>The shortest time in which the project can be finished.</summary>
    public Duration<Rational> Duration { get; }

    /// <summary>The times of an activity.</summary>
    /// <exception cref="ArgumentException">The activity is not part of the project.</exception>
    public ActivityTimes this[ProjectActivity activity] => Activities.FirstOrDefault(a => ReferenceEquals(a.Activity, activity))
        ?? throw new ArgumentException($"The activity {activity?.Name} is not part of the project.", nameof(activity));

    /// <summary>The plan of the activities and everything they come after: <c>ProjectPlan.Of(roof, garden)</c>.</summary>
    public static ProjectPlan Of(params ReadOnlySpan<ProjectActivity> activities)
    {
        var order = new List<ProjectActivity>();
        var seen = new HashSet<ProjectActivity>();
        var stack = new Stack<(ProjectActivity Activity, bool Expanded)>();
        for (int i = activities.Length - 1; i >= 0; i--)
        {
            stack.Push((activities[i] ?? throw new ArgumentNullException(nameof(activities)), false));
        }

        while (stack.TryPop(out var item))
        {
            if (item.Expanded)
            {
                order.Add(item.Activity);
            }
            else if (seen.Add(item.Activity))
            {
                stack.Push((item.Activity, true));
                for (int i = item.Activity.After.Length - 1; i >= 0; i--)
                {
                    stack.Push((item.Activity.After[i], false));
                }
            }
        }

        if (order.Count == 0)
        {
            throw new ArgumentException("A project needs at least one activity.", nameof(activities));
        }

        var start = new Dictionary<ProjectActivity, Rational>();
        var finish = new Dictionary<ProjectActivity, Rational>();
        foreach (var a in order)
        {
            start[a] = a.After.Aggregate(Rational.Zero, (m, p) => Extremes.Larger(m, finish[p]));
            finish[a] = start[a] + a.Duration.AsBaseUnit();
        }

        var length = finish.Values.Aggregate(Rational.Zero, Extremes.Larger);
        var successors = order.ToDictionary(a => a, _ => new List<ProjectActivity>());
        foreach (var a in order)
        {
            foreach (var p in a.After)
            {
                successors[p].Add(a);
            }
        }

        var latest = new Dictionary<ProjectActivity, Rational>();
        for (int i = order.Count - 1; i >= 0; i--)
        {
            var a = order[i];
            var end = successors[a].Aggregate(length, (m, s) => Extremes.Smaller(m, latest[s]));
            latest[a] = end - a.Duration.AsBaseUnit();
        }

        static Duration<Rational> S(Rational v) => PeriodicTask.Seconds(v);
        var times = order.Select(a => new ActivityTimes(a, S(start[a]), S(finish[a]), S(latest[a]), S(latest[a] + a.Duration.AsBaseUnit()),
            S(latest[a] - start[a]), S(successors[a].Aggregate(length, (m, s) => Extremes.Smaller(m, start[s])) - finish[a]))).ToImmutableArray();

        // follow a critical chain backwards from the end
        var path = new List<ProjectActivity>();
        var last = order.Last(a => finish[a] == length);
        for (var a = last; a is not null; a = a.After.FirstOrDefault(p => finish[p] == start[a] && latest[p] == start[p]))
        {
            path.Add(a);
        }

        path.Reverse();
        return new(times, [.. path], length);
    }

    /// <summary>The Gantt chart as SVG at the earliest times, the critical activities in red.</summary>
    public string ToSvg() => ScheduleChart.Svg([.. Activities.Select(a => a.Activity.Name)],
        Activities.Select((a, i) => (i, a.EarliestStart.AsBaseUnit(), a.EarliestFinish.AsBaseUnit(), a.IsCritical, (string?)null)),
        Duration.AsBaseUnit() == 0 ? 1 : Duration.AsBaseUnit(), []);
}

/// <summary>A job that runs first on one machine and then on a second one.</summary>
public sealed class FlowShopJob
{
    private FlowShopJob(Rational first, Rational second, string? name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(first, Rational.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(second, Rational.Zero);
        (First, Second, Name) = (PeriodicTask.Seconds(first), PeriodicTask.Seconds(second), name ?? "job");
    }

    /// <summary>The label.</summary>
    public string Name { get; }

    /// <summary>The time on the first machine.</summary>
    public Duration<Rational> First { get; }

    /// <summary>The time on the second machine.</summary>
    public Duration<Rational> Second { get; }

    /// <summary>A job: <c>var lid = FlowShopJob.New(3.Minutes(), 6.Minutes());</c> takes the name of the variable.</summary>
    [CapturesName]
    public static FlowShopJob New(DurationValue first, DurationValue second, string? name = null) =>
        new(first.Seconds, second.Seconds, name);

    /// <summary>A job from plain numbers, which mean seconds.</summary>
    [CapturesName]
    public static FlowShopJob New(Rational first, Rational second, string? name = null) => new(first, second, name);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>The start times of one job on both machines.</summary>
public sealed record FlowShopSlot(FlowShopJob Job, Duration<Rational> FirstStart, Duration<Rational> SecondStart);

/// <summary>A schedule of jobs on two machines in the same order on both.</summary>
/// <param name="Slots">The jobs in their order with their start times.</param>
/// <param name="Makespan">The time at which the last job leaves the second machine.</param>
/// <param name="IdleSecond">The time the second machine waits before the last job is done.</param>
public sealed record FlowShopSchedule(ImmutableArray<FlowShopSlot> Slots, Duration<Rational> Makespan, Duration<Rational> IdleSecond)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{string.Join(", ", Order.Select(j => j.Name))}: makespan {Makespan}, second machine idle {IdleSecond}";

    /// <summary>The order of the jobs.</summary>
    public ImmutableArray<FlowShopJob> Order => [.. Slots.Select(s => s.Job)];

    /// <summary>The Gantt chart of both machines as SVG.</summary>
    /// <param name="first">The label of the first machine.</param>
    /// <param name="second">The label of the second machine.</param>
    public string ToSvg(string first = "machine 1", string second = "machine 2") => ScheduleChart.Svg([first, second],
        Slots.SelectMany(s => new[]
        {
            (0, s.FirstStart.AsBaseUnit(), s.FirstStart.AsBaseUnit() + s.Job.First.AsBaseUnit(), false, (string?)s.Job.Name),
            (1, s.SecondStart.AsBaseUnit(), s.SecondStart.AsBaseUnit() + s.Job.Second.AsBaseUnit(), false, (string?)s.Job.Name),
        }),
        Makespan.AsBaseUnit() == 0 ? 1 : Makespan.AsBaseUnit(), []);
}

/// <summary>Scheduling on two machines in series.</summary>
public static class TwoMachineFlowShop
{
    /// <summary>
    /// Johnson's rule, which gives the smallest makespan: first the jobs that are shorter on the first machine, in ascending
    /// order of that time, then the others in descending order of their time on the second machine.
    /// </summary>
    public static FlowShopSchedule Johnson(params ReadOnlySpan<FlowShopJob> jobs)
    {
        var list = Checked(jobs);
        var order = list.Where(j => j.First.AsBaseUnit() < j.Second.AsBaseUnit()).OrderBy(j => j.First.AsBaseUnit())
            .Concat(list.Where(j => j.First.AsBaseUnit() >= j.Second.AsBaseUnit()).OrderByDescending(j => j.Second.AsBaseUnit()));
        return InOrder([.. order]);
    }

    /// <summary>The schedule of the jobs in the given order, each operation as early as possible.</summary>
    public static FlowShopSchedule InOrder(params ReadOnlySpan<FlowShopJob> jobs)
    {
        Rational one = 0, two = 0, idle = 0;
        var slots = new List<FlowShopSlot>();
        foreach (var job in Checked(jobs))
        {
            var start = Extremes.Larger(two, one + job.First.AsBaseUnit());
            idle += start - two;
            slots.Add(new(job, PeriodicTask.Seconds(one), PeriodicTask.Seconds(start)));
            one += job.First.AsBaseUnit();
            two = start + job.Second.AsBaseUnit();
        }

        return new([.. slots], PeriodicTask.Seconds(two), PeriodicTask.Seconds(idle));
    }

    private static List<FlowShopJob> Checked(ReadOnlySpan<FlowShopJob> jobs)
    {
        var list = jobs.ToArray().ToList();
        return list.Count > 0 && list.All(j => j is not null) && list.Distinct().Count() == list.Count
            ? list : throw new ArgumentException("Give at least one job and every job once.", nameof(jobs));
    }
}

internal static class Extremes
{
    public static Rational Larger(Rational a, Rational b) => a < b ? b : a;

    public static Rational Smaller(Rational a, Rational b) => a < b ? a : b;
}
