using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Optimization.Tests;

public class SchedulingTests
{
    [Fact]
    public void ResponseTimesAgreeWithTheSimulatedHyperperiod()
    {
        var sensor = PeriodicTask.New(10.Milliseconds(), 2.Milliseconds());
        var control = PeriodicTask.New(15.Milliseconds(), 4.Milliseconds());
        var log = PeriodicTask.New(35.Milliseconds(), 10.Milliseconds());
        TaskSet set = [log, sensor, control];

        Assert.Equal(new Rational(79, 105), set.Utilization);
        var report = set.Analyze(SchedulingPolicy.RateMonotonic);
        var schedule = set.Simulate(SchedulingPolicy.RateMonotonic);

        Assert.Equal(Schedulability.Schedulable, report.Verdict);
        Assert.Equal("sensor", sensor.Name);
        Assert.Equal(new Rational(21, 100), schedule.Length.AsBaseUnit());
        Assert.Empty(schedule.MissedDeadlines);
        foreach (var task in set)
        {
            var worst = schedule.Jobs.Where(j => j.Task == task).Select(j => j.ResponseTime!.Value.AsBaseUnit()).Max();
            Assert.Equal(worst, report[task].ResponseTime!.Value.AsBaseUnit());
        }
    }

    [Fact]
    public void RandomSetsAgreeWithSimulation()
    {
        var random = new Random(121);
        int misses = 0;
        for (int run = 0; run < 300; run++)
        {
            var tasks = Enumerable.Range(0, 3).Select(i =>
            {
                int period = new[] { 4, 6, 8, 12 }[random.Next(4)], execution = 1 + random.Next(3);
                return PeriodicTask.New(period, execution, execution + random.Next(period - execution + 1), $"t{i}");
            }).ToArray();
            var set = TaskSet.Of(tasks);
            foreach (var policy in new[] { SchedulingPolicy.RateMonotonic, SchedulingPolicy.DeadlineMonotonic, SchedulingPolicy.EarliestDeadlineFirst })
            {
                var report = set.Analyze(policy);

                // with all first releases at 0 and deadlines up to the periods a miss shows within two hyperperiods
                var schedule = set.Simulate(policy, (set.Hyperperiod.AsBaseUnit() * 2).Seconds());
                if (set.Utilization <= 1)
                {
                    Assert.True(report.IsSchedulable == schedule.MissedDeadlines.IsEmpty, $"{policy} run {run}: {string.Join("; ", tasks.Select(t => t.ToString()))}");
                }
                else
                {
                    Assert.Equal(Schedulability.Overloaded, report.Verdict);
                }

                misses += report.IsSchedulable ? 0 : 1;
            }
        }

        Assert.True(misses > 20);
    }

    [Fact]
    public void TheUtilizationBoundIsExact()
    {
        // 2 (sqrt 2 - 1) = 0.82842712474619...
        TaskSet below = [PeriodicTask.New(1, new Rational(414213562, 1000000000)), PeriodicTask.New(1, new Rational(414213562, 1000000000), name: "u")];
        TaskSet above = [PeriodicTask.New(1, new Rational(414213563, 1000000000)), PeriodicTask.New(1, new Rational(414213563, 1000000000), name: "u")];

        Assert.True(below.PassesUtilizationBound());
        Assert.False(above.PassesUtilizationBound());
    }

    [Fact]
    public void CriticalPathAndSlack()
    {
        var ground = ProjectActivity.New(3.Days());
        var walls = ProjectActivity.New(5.Days(), [ground]);
        var pipes = ProjectActivity.New(2.Days(), [ground]);
        var roof = ProjectActivity.New(4.Days(), [walls, pipes]);

        var plan = ProjectPlan.Of(roof);

        Assert.Equal(12 * 86400, plan.Duration.AsBaseUnit());
        Assert.Equal(3, plan.CriticalPath.Length);
        Assert.Same(ground, plan.CriticalPath[0]);
        Assert.Same(walls, plan.CriticalPath[1]);
        Assert.Same(roof, plan.CriticalPath[2]);
        Assert.Equal(3 * 86400, plan[pipes].TotalSlack.AsBaseUnit());
        Assert.Equal(3 * 86400, plan[pipes].FreeSlack.AsBaseUnit());
        Assert.True(plan[walls].IsCritical);
        Assert.Contains(">pipes<", plan.ToSvg());
    }

    private static IEnumerable<T[]> Orders<T>(T[] items) => items.Length <= 1 ? [items]
        : items.SelectMany(first => Orders(items.Where(i => !ReferenceEquals(i, first)).ToArray()).Select(rest => rest.Prepend(first).ToArray()));

    [Fact]
    public void JohnsonGivesTheSmallestMakespan()
    {
        var random = new Random(7);
        for (int run = 0; run < 100; run++)
        {
            var jobs = Enumerable.Range(0, 5).Select(i => FlowShopJob.New(1 + random.Next(9), 1 + random.Next(9), $"j{i}")).ToArray();

            var best = Orders(jobs).Min(o => TwoMachineFlowShop.InOrder(o).Makespan.AsBaseUnit());

            Assert.Equal(best, TwoMachineFlowShop.Johnson(jobs).Makespan.AsBaseUnit());
        }
    }

    [Fact]
    public void MisuseThrows()
    {
        Assert.Throws<ArgumentException>(() => PeriodicTask.New(1, 2));
        Assert.Throws<ArgumentException>(() => PeriodicTask.New(-1, 2));
        Assert.Throws<ArgumentException>(() => TaskSet.Of());
        var a = PeriodicTask.New(5, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => TaskSet.Of(a).Analyze(default));
    }
}
