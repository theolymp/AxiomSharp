using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples on scheduling (docs/modules/optimization.md).</summary>
public class SchedulingExamples
{
    [Fact]
    public void Scheduling()
    {
        #region Scheduling
        var sensor = PeriodicTask.New(10.Milliseconds(), 2.Milliseconds());
        var control = PeriodicTask.New(15.Milliseconds(), 4.Milliseconds());
        var log = PeriodicTask.New(35.Milliseconds(), 10.Milliseconds());
        TaskSet set = [sensor, control, log];

        Rational u = set.Utilization;                                    // 79/105
        bool bound = set.PassesUtilizationBound();                       // true: u <= 3 (2^(1/3) - 1)
        var report = set.Analyze(SchedulingPolicy.RateMonotonic);        // Schedulable
        var worst = report[log].ResponseTime;                            // exact seconds
        var chart = set.Simulate(SchedulingPolicy.RateMonotonic).ToSvg();
        #endregion

        Assert.Equal(new Rational(79, 105), u);
        Assert.True(bound);
        Assert.True(report.IsSchedulable);
        Assert.Equal(new Rational(24, 1000), worst!.Value.AsBaseUnit());
        Assert.StartsWith("<svg", chart);
    }

    [Fact]
    public void Projects()
    {
        #region Projects
        var ground = ProjectActivity.New(3.Days());
        var walls = ProjectActivity.New(5.Days(), [ground]);
        var pipes = ProjectActivity.New(2.Days(), [ground]);
        var roof = ProjectActivity.New(4.Days(), [walls, pipes]);

        var plan = ProjectPlan.Of(roof);
        var length = plan.Duration;                    // 12 days
        var path = plan.CriticalPath;                  // ground, walls, roof
        var slack = plan[pipes].TotalSlack;            // 3 days

        var lid = FlowShopJob.New(3.Minutes(), 6.Minutes());
        var box = FlowShopJob.New(5.Minutes(), 2.Minutes());
        var lamp = FlowShopJob.New(1.Minutes(), 2.Minutes());
        var schedule = TwoMachineFlowShop.Johnson(box, lid, lamp);   // lamp, lid, box
        #endregion

        Assert.Equal(12 * 86400, length.AsBaseUnit());
        Assert.Equal(3, path.Length);
        Assert.Equal(3 * 86400, slack.AsBaseUnit());
        Assert.Equal(["lamp", "lid", "box"], schedule.Order.Select(j => j.Name));
        Assert.Equal(12 * 60, schedule.Makespan.AsBaseUnit());
    }
}
