using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class MimoTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    [Fact]
    public void PlacePolesTwoInputsWithIdentityInput()
    {
        // A = [[0,1],[0,0]] (double integrator), B = I. Desired poles -1, -2: phi(s) = (s+1)(s+2) = s^2 + 3s + 2.
        // The first direction k = (1,0) gives (A, Bk) = (A, e1), which is not controllable (A e1 = 0), so the search moves on.
        var plant = new StateSpace(M("[[0,1],[0,0]]"), M("[[1,0],[0,1]]"), M("[[1,0],[0,1]]"));
        var f = plant.PlacePoles([-1, -2]);
        Assert.Equal(2, f.Rows);
        Assert.Equal(2, f.Columns);
        var closedLoop = plant.ClosedLoop(f).CharacteristicPolynomial;
        Assert.Equal(Polynomial.Of(2, 3, 1), closedLoop);
    }

    [Fact]
    public void PlacePolesSkipsDirectionsThatAreNotControllable()
    {
        // Triple integrator with B = [e1, e3]: k = (1,0) and (2,0), (3,0) give Bk = e1, which is uncontrollable;
        // k = (0,1) (counting index 4) gives Bk = e3, and (A, e3) is controllable.
        // Desired poles -1, -2, -3: phi = (s+1)(s+2)(s+3) = s^3 + 6s^2 + 11s + 6.
        var plant = new StateSpace(M("[[0,1,0],[0,0,1],[0,0,0]]"), M("[[1,0],[0,0],[0,1]]"),
            M("[[1,0,0],[0,1,0],[0,0,1]]"));
        var f = plant.PlacePoles([-1, -2, -3]);
        Assert.Equal(2, f.Rows);
        Assert.Equal(3, f.Columns);
        Assert.Equal(Polynomial.Of(6, 11, 6, 1), plant.ClosedLoop(f).CharacteristicPolynomial);
    }

    [Fact]
    public void PlacePolesRejectsUncontrollableMimoModel()
    {
        // Both inputs drive the same state direction e1 of the double integrator: (A, B) is uncontrollable.
        var plant = new StateSpace(M("[[0,1],[0,0]]"), M("[[1,1],[0,0]]"), M("[[1,0],[0,1]]"));
        Assert.Throws<InvalidOperationException>(() => plant.PlacePoles([-1, -2]));
    }

    [Fact]
    public void MimoObserverByDuality()
    {
        // Triple integrator with two outputs y = [x1, x3]: observable. Desired observer poles -1, -2, -3 give
        // A - LC with characteristic polynomial (s+1)(s+2)(s+3) = s^3 + 6s^2 + 11s + 6.
        var plant = new StateSpace(M("[[0,1,0],[0,0,1],[0,0,0]]"), M("[[0],[0],[0]]"), M("[[1,0,0],[0,0,1]]"));
        var l = plant.PlaceObserver([-1, -2, -3]);
        Assert.Equal(3, l.Rows);
        Assert.Equal(2, l.Columns);
        var observer = new StateSpace(plant.A - l * plant.C, plant.B, plant.C);
        Assert.Equal(Polynomial.Of(6, 11, 6, 1), observer.CharacteristicPolynomial);
    }

    [Fact]
    public void SymbolicZeroOrderHoldOfADiagonalModel()
    {
        // A = diag(-1, -2), B = (1, 1)^T, Ts = 1/2. Ad = diag(e^(-1/2), e^(-1)).
        // Bd_i = (e^(lambda_i Ts) - 1)/lambda_i: for -1 it is 1 - e^(-1/2) = 0.3934693403, for -2 it is (1 - e^(-1))/2 = 0.3160602794.
        var plant = new StateSpace(M("[[-1,0],[0,-2]]"), M("[[1],[1]]"), M("[[1,0]]"));
        var symbolic = plant.ZeroOrderHoldSymbolic(new Rational(1, 2));
        Assert.Equal(0.6065306597, Evaluate(symbolic.Ad[0, 0]), 9);
        Assert.Equal(0.0, Evaluate(symbolic.Ad[0, 1]), 12);
        Assert.Equal(0.3678794412, Evaluate(symbolic.Ad[1, 1]), 9);
        Assert.Equal(0.3934693403, Evaluate(symbolic.Bd[0, 0]), 9);
        Assert.Equal(0.3160602794, Evaluate(symbolic.Bd[1, 0]), 9);
    }

    [Fact]
    public void SymbolicZeroOrderHoldAgreesWithTheNumericExponential()
    {
        // A = [[1,2],[0,3]] has eigenvalues 1 and 3 with eigenvectors (1,0) and (1,1), so it is diagonalisable over Q.
        // The numeric route (scaling and squaring of the exponential of the augmented matrix) is an independent algorithm.
        var plant = new StateSpace(M("[[1,2],[0,3]]"), M("[[0],[1]]"), M("[[1,0]]"));
        var symbolic = plant.ZeroOrderHoldSymbolic(new Rational(1, 3));
        var numeric = plant.ZeroOrderHold(new Rational(1, 3));
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.Equal(Evaluate(numeric.A[i, j]), Evaluate(symbolic.Ad[i, j]), 12);
            }

            Assert.Equal(Evaluate(numeric.B[i, 0]), Evaluate(symbolic.Bd[i, 0]), 12);
        }
    }

    [Fact]
    public void SymbolicZeroOrderHoldOfADefectiveMatrix()
    {
        // Double integrator, Ts = 2: Ad = [[1, Ts], [0, 1]], Bd = [Ts^2/2, Ts] = [2, 2].
        var chain = new StateSpace(M("[[0,1],[0,0]]"), M("[[0],[1]]"), M("[[1,0]]")).ZeroOrderHoldSymbolic(2);
        Assert.Equal(2.0, Evaluate(chain.Ad[0, 1]), 12);
        Assert.Equal(2.0, Evaluate(chain.Bd[0, 0]), 12);
        Assert.Equal(2.0, Evaluate(chain.Bd[1, 0]), 12);

        // Jordan block at -1, Ts = 1: e^{At} = e^{-t}[[1, t], [0, 1]]; with B = e_2 the integrals are
        // 1 - (1+t)e^{-t} = 1 - 2/e and 1 - e^{-t} = 1 - 1/e.
        var jordan = new StateSpace(M("[[-1,1],[0,-1]]"), M("[[0],[1]]"), M("[[1,0]]")).ZeroOrderHoldSymbolic(1);
        Assert.Equal(Math.Exp(-1), Evaluate(jordan.Ad[0, 0]), 12);
        Assert.Equal(Math.Exp(-1), Evaluate(jordan.Ad[0, 1]), 12);
        Assert.Equal(0.0, Evaluate(jordan.Ad[1, 0]), 12);
        Assert.Equal(1 - 2 * Math.Exp(-1), Evaluate(jordan.Bd[0, 0]), 12);
        Assert.Equal(1 - Math.Exp(-1), Evaluate(jordan.Bd[1, 0]), 12);
    }

    [Fact]
    public void SymbolicZeroOrderHoldOfComplexAndIrrationalSpectra()
    {
        // Oscillator: e^{At} = [[cos t, sin t], [-sin t, cos t]], Bd = [1 - cos t, sin t] at t = 1/2.
        var rotation = new StateSpace(M("[[0,1],[-1,0]]"), M("[[0],[1]]"), M("[[1,0]]")).ZeroOrderHoldSymbolic(new Rational(1, 2));
        Assert.Equal(Math.Cos(0.5), Evaluate(rotation.Ad[0, 0]), 12);
        Assert.Equal(Math.Sin(0.5), Evaluate(rotation.Ad[0, 1]), 12);
        Assert.Equal(-Math.Sin(0.5), Evaluate(rotation.Ad[1, 0]), 12);
        Assert.Equal(1 - Math.Cos(0.5), Evaluate(rotation.Bd[0, 0]), 12);
        Assert.Equal(Math.Sin(0.5), Evaluate(rotation.Bd[1, 0]), 12);

        // A^2 = 2I, eigenvalues +-sqrt(2): e^{At} = cosh(r t) I + sinh(r t)/r A with r = sqrt(2).
        var hyperbolic = new StateSpace(M("[[0,1],[2,0]]"), M("[[0],[1]]"), M("[[1,0]]")).ZeroOrderHoldSymbolic(1);
        double r = Math.Sqrt(2);
        Assert.Equal(Math.Cosh(r), Evaluate(hyperbolic.Ad[0, 0]), 10);
        Assert.Equal(Math.Sinh(r) / r, Evaluate(hyperbolic.Ad[0, 1]), 10);
        Assert.Equal((Math.Cosh(r) - 1) / 2, Evaluate(hyperbolic.Bd[0, 0]), 10);
        Assert.Equal(Math.Sinh(r) / r, Evaluate(hyperbolic.Bd[1, 0]), 10);
    }

    [Fact]
    public void SymbolicZeroOrderHoldRejectsIrreducibleCubicSpectra()
    {
        // det(sI - A) = s^3 - s - 1 is irreducible over Q.
        var model = new StateSpace(M("[[0,1,0],[0,0,1],[1,1,0]]"), M("[[0],[0],[1]]"), M("[[1,0,0]]"));
        Assert.Throws<NotSupportedException>(() => model.ZeroOrderHoldSymbolic(Rational.One));
    }

    [Fact]
    public void SingularValuesOfADiagonalModel()
    {
        // G(s) = diag(1/(s+1), 1/(s+2)). At w = 1: |G11| = 1/sqrt(2) = 0.7071, |G22| = 1/sqrt(5) = 0.4472.
        var plant = new StateSpace(M("[[-1,0],[0,-2]]"), M("[[1,0],[0,1]]"), M("[[1,0],[0,1]]"), M("[[0,0],[0,0]]"));
        var sv = plant.ToTransferMatrix().SingularValuesAt(1);
        Assert.Equal(2, sv.Length);
        Assert.Equal(1 / Math.Sqrt(2), sv[0], 12);
        Assert.Equal(1 / Math.Sqrt(5), sv[1], 12);
    }

    [Fact]
    public void SingularValuesOfAConstantMatrix()
    {
        // D = [[1,1],[0,1]]: D^T D = [[1,1],[1,2]] has eigenvalues (3 +- sqrt 5)/2, so the singular values are (1 +- sqrt 5)/2 in
        // absolute value: 1.6180339887 and 0.6180339887 (product 1 = det D, sum of squares 3 = trace D^T D).
        var plant = new StateSpace(M("[[-1]]"), M("[[0,0]]"), M("[[0],[0]]"), M("[[1,1],[0,1]]"));
        var sv = plant.ToTransferMatrix().SingularValuesAt(3.7);
        Assert.Equal((1 + Math.Sqrt(5)) / 2, sv[0], 12);
        Assert.Equal((Math.Sqrt(5) - 1) / 2, sv[1], 12);
    }

    [Fact]
    public void SingularValueResponseOrdersMaxAndMin()
    {
        var plant = new StateSpace(M("[[-1,0],[0,-2]]"), M("[[1,0],[0,1]]"), M("[[1,0],[0,1]]"), M("[[0,0],[0,0]]"));
        var data = plant.ToTransferMatrix().SingularValueResponse(0.01, 100, 25);
        Assert.Equal(25, data.Omega.Length);
        Assert.Equal(0.01, data.Omega[0], 12);
        Assert.Equal(100, data.Omega[^1], 9);
        for (int k = 0; k < 25; k++)
        {
            Assert.True(data.MaxSingularValue[k] >= data.MinSingularValue[k]);
        }
        // The largest gain is at the lowest frequency, where |G11(0)| = 1 is the peak.
        Assert.Equal(1.0, data.MaxSingularValue[0], 3);
    }

    [Fact]
    public void DiscreteFrequencyResponse()
    {
        // G(z) = 1/(z - 1/2), Ts = 1: G(1) = 2 at w = 0; G(-1) = -2/3 at w = pi; G(j) = 1/(j - 1/2) = -0.4 - 0.8 j at w = pi/2.
        var g = DiscreteTransferFunction.Of([1], [1, new Rational(-1, 2)], Rational.One);
        Assert.Equal(2, g.FrequencyResponseAt(0).Real, 12);
        Assert.Equal(-2.0 / 3, g.FrequencyResponseAt(Math.PI).Real, 12);
        var mid = g.FrequencyResponseAt(Math.PI / 2);
        Assert.Equal(-0.4, mid.Real, 12);
        Assert.Equal(-0.8, mid.Imaginary, 12);
    }

    private static double Evaluate(AxiomSharp.Core.Expressions.Expression e)
        => e.EvaluateDouble();
}
