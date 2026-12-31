using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class PolarisationTests
{
    private static readonly Expression Eighth = (Fn.Pi / 4).Tidy();

    private static void Same(StokesVector actual, double s0, double s1, double s2, double s3)
    {
        Close(s0, actual.S0);
        Close(s1, actual.S1);
        Close(s2, actual.S2);
        Close(s3, actual.S3);
    }

    [Fact]
    public void Malus()
    {
        var behind = JonesVector.Horizontal.Through(JonesMatrix.Polariser((Fn.Pi / 3).Tidy()));
        Close(0.25, behind.Intensity);
        var theta = Expression.Variable("t");
        var letters = JonesVector.Horizontal.Through(JonesMatrix.Polariser(theta)).Intensity;
        Assert.Equal(Math.Pow(Math.Cos(0.7), 2), D(letters, ("t", R(7, 10))), 1e-12);
    }

    [Fact]
    public void ThreePolarisers()
    {
        // crossed polarisers block everything; a third one at 45 degrees lets 1/2 * 1/2 * 1/2 through
        var crossed = MuellerMatrix.Polariser(0).Then(MuellerMatrix.Polariser((Fn.Pi / 2).Tidy()));
        Close(0, StokesVector.Unpolarised(1).Through(crossed).S0);
        var three = MuellerMatrix.Polariser(0).Then(MuellerMatrix.Polariser(Eighth)).Then(MuellerMatrix.Polariser((Fn.Pi / 2).Tidy()));
        Close(0.125, StokesVector.Unpolarised(1).Through(three).S0);
        Assert.Equal("1/8", StokesVector.Unpolarised(1).Through(three).S0.ToString());

        // 0, 30, 60 degrees: 1/2 cos^2(30) cos^2(30) = 9/32
        var steps = MuellerMatrix.Polariser(0).Then(MuellerMatrix.Polariser((Fn.Pi / 6).Tidy())).Then(MuellerMatrix.Polariser((Fn.Pi / 3).Tidy()));
        Assert.Equal("9/32", StokesVector.Unpolarised(1).Through(steps).S0.ToString());
    }

    [Fact]
    public void WavePlates()
    {
        // quarter wave plate with the fast axis horizontal turns +45 degrees into circular light
        var circular = JonesVector.Linear(Eighth).Through(JonesMatrix.QuarterWave(0)).ToStokes();
        // phase i on y: (1, i)/sqrt 2 is left circular
        Same(circular, 1, 0, 0, -1);
        Same(JonesVector.RightCircular.ToStokes(), 1, 0, 0, 1);
        Same(JonesVector.LeftCircular.ToStokes(), 1, 0, 0, -1);
        Same(JonesVector.Vertical.ToStokes(), 1, -1, 0, 0);

        // a half wave plate at theta mirrors linear light at theta: 0 -> 2 theta
        var turned = JonesVector.Horizontal.Through(JonesMatrix.HalfWave(Eighth)).ToStokes();
        Same(turned, 1, -1, 0, 0);

        var rotated = JonesVector.Horizontal.Through(JonesMatrix.Rotator(Eighth)).ToStokes();
        Same(rotated, 1, 0, 1, 0);
    }

    [Fact]
    public void JonesAndMuellerAgree()
    {
        var elements = new[]
        {
            JonesMatrix.Polariser((Fn.Pi / 6).Tidy()),
            JonesMatrix.Retarder((Fn.Pi / 3).Tidy(), Eighth),
            JonesMatrix.Rotator((Fn.Pi / 6).Tidy()),
        };
        var states = new[] { JonesVector.Linear((Fn.Pi / 3).Tidy()), JonesVector.RightCircular };
        foreach (var element in elements)
        {
            foreach (var state in states)
            {
                var direct = state.Through(element).ToStokes();
                var mueller = state.ToStokes().Through(MuellerMatrix.From(element));
                Same(mueller, D(direct.S0), D(direct.S1), D(direct.S2), D(direct.S3));
            }
        }

        // composition
        var product = MuellerMatrix.From(elements[0].Then(elements[1]));
        var chain = MuellerMatrix.From(elements[0]).Then(MuellerMatrix.From(elements[1]));
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                Close(D(product[i, j]), chain[i, j]);
            }
        }

        Assert.Equal(4, chain.ToMatrix().Rows);
    }

    [Fact]
    public void DegreeOfPolarisation()
    {
        var partly = new StokesVector(5, 3, 0, 0);
        Close(0.6, partly.DegreeOfPolarisation);
        Close(0, StokesVector.Unpolarised(2).DegreeOfPolarisation);
        Close(0.3, partly.Through(MuellerMatrix.Depolariser(E(1, 2))).DegreeOfPolarisation);

        // a polariser makes any light fully polarised
        Close(1, partly.Through(MuellerMatrix.Polariser(Eighth)).DegreeOfPolarisation);
        Assert.Throws<ArgumentException>(() => new StokesVector(1, 1, 1, 0));
        Assert.Throws<InvalidOperationException>(() => StokesVector.Unpolarised(0).DegreeOfPolarisation);
    }
}
