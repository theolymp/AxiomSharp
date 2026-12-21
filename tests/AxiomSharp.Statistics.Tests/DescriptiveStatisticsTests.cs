using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class DescriptiveStatisticsTests
{
    [Fact]
    public void Mean_SimpleDataSet_ReturnsCorrectValue()
    {
        // Arrange
        var data = new[]
        {
            new Rational(2),
            new Rational(4),
            new Rational(6),
            new Rational(8)
        };

        // Act
        var result = DescriptiveStatistics.Mean(data);
        var evaluated = result;

        // Assert
        Assert.Equal(new Rational(5), evaluated); // (2+4+6+8)/4 = 20/4 = 5
    }

    [Fact]
    public void Median_OddNumberOfElements_ReturnsMiddleValue()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(3),
            new Rational(5),
            new Rational(7),
            new Rational(9)
        };

        // Act
        var result = DescriptiveStatistics.Median(data);
        var evaluated = result;

        // Assert
        Assert.Equal(new Rational(5), evaluated);
    }

    [Fact]
    public void Median_EvenNumberOfElements_ReturnsAverage()
    {
        // Arrange
        var data = new[]
        {
            new Rational(2),
            new Rational(4),
            new Rational(6),
            new Rational(8)
        };

        // Act
        var result = DescriptiveStatistics.Median(data);
        var evaluated = result;

        // Assert
        Assert.Equal(new Rational(5), evaluated); // (4+6)/2 = 5
    }

    [Fact]
    public void Variance_SimpleDataSet_ReturnsCorrectValue()
    {
        // Arrange
        var data = new[]
        {
            new Rational(2),
            new Rational(4),
            new Rational(4),
            new Rational(4),
            new Rational(5),
            new Rational(5),
            new Rational(7),
            new Rational(9)
        };

        // Act
        var result = DescriptiveStatistics.Variance(data, sample: false);
        var evaluated = result;

        // Mean = 40/8 = 5
        // Variance = [(2-5)² + 3*(4-5)² + 2*(5-5)² + (7-5)² + (9-5)²] / 8
        //          = [9 + 3 + 0 + 4 + 16] / 8 = 32/8 = 4
        Assert.Equal(new Rational(4), evaluated);
    }

    [Fact]
    public void StandardDeviation_SimpleDataSet_ReturnsSquareRootOfVariance()
    {
        var data = new[] { new Rational(2), new Rational(4), new Rational(6), new Rational(8), new Rational(10) };

        var result = DescriptiveStatistics.StandardDeviation(data);

        Assert.True(Math.Abs(result.ToDouble() - Math.Sqrt(10)) < 1e-3);
    }

    [Fact]
    public void Mode_SingleMode_ReturnsCorrectValue()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(2),
            new Rational(3),
            new Rational(2),
            new Rational(4)
        };

        // Act
        var result = DescriptiveStatistics.Mode(data);

        // Assert
        Assert.Single(result);
        var evaluated = result.First();
        Assert.Equal(new Rational(2), evaluated);
    }

    [Fact]
    public void Mode_MultipleModes_ReturnsAllModes()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(1),
            new Rational(2),
            new Rational(2),
            new Rational(3)
        };

        // Act
        var result = DescriptiveStatistics.Mode(data);

        // Assert
        Assert.Equal(2, result.Count);
        var evaluatedModes = result.Select(m => m).ToList();
        Assert.Contains(new Rational(1), evaluatedModes);
        Assert.Contains(new Rational(2), evaluatedModes);
    }

    [Fact]
    public void Range_SimpleDataSet_ReturnsMaxMinusMix()
    {
        // Arrange
        var data = new[]
        {
            new Rational(3),
            new Rational(7),
            new Rational(1),
            new Rational(9),
            new Rational(5)
        };

        // Act
        var result = DescriptiveStatistics.Range(data);
        var evaluated = result;

        // Assert
        Assert.Equal(new Rational(8), evaluated); // 9 - 1 = 8
    }

    [Fact]
    public void Skewness_SymmetricData_ReturnsZero()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(3),
            new Rational(4),
            new Rational(5)
        };

        // Act
        var result = DescriptiveStatistics.Skewness(data);
        var evaluated = result;

        // Assert
        Assert.Equal(Rational.Zero, evaluated);
    }

    [Fact]
    public void Kurtosis_NormalDistribution_ReturnsExpectedValue()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(3),
            new Rational(4),
            new Rational(5)
        };

        // Act
        var result = DescriptiveStatistics.Kurtosis(data);

        // Assert
        // Fourth central moment of 1..5 = 6.8, population variance 2: m4/s^4 = 1.7, excess = 1.7 - 3 = -1.3
        Assert.True(Math.Abs(result.ToDouble() - (-1.3)) < 1e-3, $"got {result.ToDouble()}");
    }

    [Fact]
    public void Covariance_TwoDataSets_ReturnsCorrectValue()
    {
        // Arrange
        var dataX = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(3)
        };
        var dataY = new[]
        {
            new Rational(2),
            new Rational(4),
            new Rational(6)
        };

        // Act
        var result = DescriptiveStatistics.Covariance(dataX, dataY);
        var evaluated = result;

        // Assert
        // Perfect linear relationship y = 2x should give covariance = 2
        Assert.Equal(new Rational(2), evaluated);
    }

    [Fact]
    public void Correlation_PerfectPositiveCorrelation_ReturnsOne()
    {
        // Arrange
        var dataX = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(3),
            new Rational(4)
        };
        var dataY = new[]
        {
            new Rational(2),
            new Rational(4),
            new Rational(6),
            new Rational(8)
        };

        // Act
        var result = DescriptiveStatistics.Correlation(dataX, dataY);

        // Assert
        Assert.Equal(Rational.One, result);
    }

    [Fact]
    public void Quantile_Median_Returns50thPercentile()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(3),
            new Rational(4),
            new Rational(5)
        };

        // Act
        var result = DescriptiveStatistics.Quantile(data, new Rational(1, 2));
        var evaluated = result;

        // Assert
        Assert.Equal(new Rational(3), evaluated);
    }

    [Fact]
    public void Quartiles_SimpleDataSet_ReturnsCorrectQuartiles()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(2),
            new Rational(3),
            new Rational(4),
            new Rational(5),
            new Rational(6),
            new Rational(7),
            new Rational(8)
        };

        // Act
        var q1 = DescriptiveStatistics.FirstQuartile(data);
        var q2 = DescriptiveStatistics.Median(data);
        var q3 = DescriptiveStatistics.ThirdQuartile(data);

        // Assert
        // Library uses linear interpolation (index p*(n-1)): Q1 at 1.75 -> 2.75, Q3 at 5.25 -> 6.25
        Assert.Equal(new Rational(11, 4), q1);
        Assert.Equal(new Rational(9, 2), q2); // 4.5
        Assert.Equal(new Rational(25, 4), q3);
    }

    [Fact]
    public void InterquartileRange_SimpleDataSet_ReturnsQ3MinusQ1()
    {
        // Arrange
        var data = new[]
        {
            new Rational(1),
            new Rational(3),
            new Rational(5),
            new Rational(7),
            new Rational(9)
        };

        // Act
        var result = DescriptiveStatistics.InterquartileRange(data);
        var evaluated = result;

        // Assert
        Assert.Equal(new Rational(4), evaluated); // Q3(7) - Q1(3) = 4
    }
}
