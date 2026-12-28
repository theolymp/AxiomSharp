using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

public class OrthonormalAndStructuredTests
{
    private static Expression C(int n) => Expression.Constant(new Rational(n));

    private static Matrix Build(int rows, int columns, Func<int, int, Expression> entry)
    {
        var e = new Expression[rows, columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                e[i, j] = entry(i, j);
            }
        }

        return new Matrix(e);
    }

    private static Matrix Rationals(int[,] m) => Build(m.GetLength(0), m.GetLength(1), (i, j) => C(m[i, j]));

    // exact where the simplifier can decide it, otherwise equal to 40 digits
    private static void AssertEqual(Expression expected, Expression actual, bool exact)
    {
        var difference = (actual - expected).Expand().Simplify();
        if (exact)
        {
            Assert.Equal("0", difference.ToString());
        }
        else
        {
            var value = difference.Evaluate(EvaluationContext.Empty.WithDigits(60));
            Assert.True(Rational.Abs(value) < Rational.Pow(10, -40), difference.ToString());
        }
    }

    private static Expression Product(Matrix a, Matrix b, int i, int j)
    {
        Expression sum = C(0);
        for (int k = 0; k < a.Columns; k++)
        {
            sum += a[i, k] * b[k, j];
        }

        return sum;
    }

    private static Matrix Transposed(Matrix a) => Build(a.Columns, a.Rows, (i, j) => a[j, i]);

    private static void AssertProduct(Matrix expected, Matrix a, Matrix b, bool exact)
    {
        for (int i = 0; i < expected.Rows; i++)
        {
            for (int j = 0; j < expected.Columns; j++)
            {
                AssertEqual(expected[i, j], Product(a, b, i, j), exact);
            }
        }
    }

    private static Matrix Identity(int n) => Build(n, n, (i, j) => C(i == j ? 1 : 0));

    public static TheoryData<int[,]> QrMatrices => new()
    {
        new[,] { { 1, 1 }, { 1, 0 }, { 0, 1 } },
        new[,] { { 1, 2, 3 }, { 2, 4, 6 }, { 1, 0, 1 } },
        new[,] { { 0, 0 }, { 0, 0 } },
        new[,] { { 0, 3, 1 }, { 0, 4, 1 } },
        new[,] { { 1, 2 }, { 1, 2 }, { 1, 2 }, { 1, 2 } },
    };

    [Theory]
    [MemberData(nameof(QrMatrices))]
    public void OrthogonalQrIsExactForEveryRank(int[,] entries)
    {
        var a = Rationals(entries);
        var (q, r) = Decompositions.OrthogonalQR(a);
        AssertProduct(Identity(a.Rows), Transposed(q), q, exact: true);
        AssertProduct(a, q, r, exact: true);
        int rank = LinearSystems.Rank(a);
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                if (i >= rank || (i > j && rank == a.Columns))
                {
                    Assert.Equal("0", r[i, j].ToString());
                }
            }
        }
    }

    public static TheoryData<int[,], bool> PolarMatrices => new()
    {
        { new[,] { { 1, 2 }, { 0, 1 } }, true },
        { new[,] { { 0, 2 }, { 1, 0 } }, true },
        { new[,] { { 1, 1 }, { 1, 1 } }, true },
        { new[,] { { 1, 0 }, { 0, 2 }, { 0, 0 } }, true },
        { new[,] { { 1, 1 }, { 1, 0 }, { 0, 1 } }, true },
        { new[,] { { 1, 2, 3 }, { 2, 4, 6 }, { 1, 0, 1 } }, false },
        { new[,] { { 1, 1, 0 }, { 1, 1, 0 }, { 0, 0, 0 } }, true },
        { new[,] { { 2, 1, 0 }, { 1, 2, 0 }, { 0, 0, -3 } }, true },
    };

    [Theory]
    [MemberData(nameof(PolarMatrices))]
    public void PolarFactorsMultiplyToTheMatrix(int[,] entries, bool exact)
    {
        var a = Rationals(entries);
        var (u, h) = Decompositions.Polar(a);
        AssertProduct(a, u, h, exact);
        AssertProduct(Identity(a.Columns), Transposed(u), u, exact);
        AssertProduct(Build(a.Columns, a.Columns, (i, j) => h[j, i]), Identity(a.Columns), h, exact);
        // H is positive semidefinite
        var context = EvaluationContext.Empty.WithDigits(30);
        var values = Spectral.Eigen(Build(a.Columns, a.Columns, (i, j) => (Expression)Expression.Constant(h[i, j].Evaluate(context)))).Eigenvalues;
        Assert.All(values, v => Assert.True(v.Approximation.Re > -Rational.Pow(10, -20)));
    }

    [Fact]
    public void PolarAndOrthogonalQrRefuseWhatTheyCannotDo()
    {
        Assert.Throws<ArgumentException>(() => Decompositions.Polar(Rationals(new[,] { { 1, 2 } })));
        var symbolic = Build(1, 1, (_, _) => Expression.Variable("a"));
        Assert.Throws<NotSupportedException>(() => Decompositions.Polar(symbolic));
        Assert.Throws<NotSupportedException>(() => Decompositions.OrthogonalQR(symbolic));
        // ones on the diagonal and above it: A^T A has the eigenvalues 4 cos^2(k pi / 11), roots of an irreducible quintic
        Assert.Throws<NotSupportedException>(() => Decompositions.Polar(Build(5, 5, (i, j) => C(j == i || j == i + 1 ? 1 : 0))));
    }

    private static readonly Expression[] Letters = [.. "abcdefgh".Select(c => (Expression)Expression.Variable(c.ToString()))];

    private static readonly EvaluationContext Values = EvaluationContext.From(new Dictionary<string, Rational>
    {
        ["a"] = new(7, 3),
        ["b"] = new(2, 5),
        ["c"] = new(3),
        ["d"] = new(-5, 7),
        ["e"] = new(11, 4),
        ["f"] = new(1, 6),
        ["g"] = new(9, 2),
        ["h"] = new(4, 9),
    }).WithDigits(60);

    private static Matrix Small(int offset) => Build(2, 2, (i, j) => Letters[offset + 2 * i + j]);

    public static TheoryData<string> Shapes => new() { "circulant4", "circulant5", "circulant6", "symmetric", "tridiagonal6", "tridiagonal7", "identityPlusOnes", "rankOne", "sum", "product" };

    private static Matrix Shape(string name)
    {
        var (a, b, c) = (Letters[0], Letters[1], Letters[2]);
        Expression[] s = [a, b, c, b];
        return name switch
        {
            "symmetric" => Build(4, 4, (i, j) => s[(j - i + 4) % 4]),
            "identityPlusOnes" => Build(5, 5, (i, j) => i == j ? a + b : b),
            "rankOne" => Build(5, 5, (i, j) => (i == j ? a : C(0)) + Letters[i + 1] * Letters[(j + 2) % 5 + 1]),
            "sum" => Build(4, 4, (i, j) => (i % 2 == j % 2 ? Small(0)[i / 2, j / 2] : C(0)) + (i / 2 == j / 2 ? Small(4)[i % 2, j % 2] : C(0))),
            "product" => MatrixOperations.KroneckerProduct(Small(0), Small(4)),
            _ when name.StartsWith("circulant") => Build(name[^1] - '0', name[^1] - '0', (i, j) => Letters[(j - i + name[^1] - '0') % (name[^1] - '0')]),
            _ => Build(name[^1] - '0', name[^1] - '0', (i, j) => i == j ? a : j == i + 1 ? b : i == j + 1 ? c : C(0)),
        };
    }

    // complex values: the imaginary unit is kept as a letter and reduced by i^2 = -1 through real and imaginary parts
    private static (Rational Re, Rational Im) Value(Expression e)
    {
        var (minus, plus) = (At(new Rational(-1)), At(Rational.One));
        return ((plus + minus) / 2, (plus - minus) / 2);

        Rational At(Rational i) => e.Evaluate(Values.With("i", i));
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void StructuredEigenvaluesHaveEigenvectors(string name)
    {
        var a = Shape(name);
        var spectrum = Decompositions.SymbolicEigenvalues(a);
        Assert.True(spectrum.IsComplete);
        Assert.Equal(a.Rows, spectrum.Eigenvalues.Length);
        var decomposition = Decompositions.Eigenvalues(a);
        Assert.True(decomposition.IsComplete);
        var tolerance = Rational.Pow(10, -40);
        for (int k = 0; k < a.Rows; k++)
        {
            var lambda = Value(decomposition.Eigenvalues[k]);
            var v = Enumerable.Range(0, a.Rows).Select(i => Value(decomposition.Eigenvectors[i, k])).ToArray();
            Assert.Contains(v, x => Rational.Abs(x.Re) + Rational.Abs(x.Im) > tolerance);
            for (int i = 0; i < a.Rows; i++)
            {
                var (re, im) = (Rational.Zero, Rational.Zero);
                for (int j = 0; j < a.Rows; j++)
                {
                    var entry = Value(a[i, j]).Re;
                    (re, im) = (re + entry * v[j].Re, im + entry * v[j].Im);
                }

                Assert.True(Rational.Abs(re - (lambda.Re * v[i].Re - lambda.Im * v[i].Im)) < tolerance);
                Assert.True(Rational.Abs(im - (lambda.Re * v[i].Im + lambda.Im * v[i].Re)) < tolerance);
            }
        }

        // the values with their multiplicities: the first two power sums are the traces of A and A^2
        var values = spectrum.Eigenvalues.Select(Value).ToArray();
        var m = Build(a.Rows, a.Rows, (i, j) => (Expression)Expression.Constant(Value(a[i, j]).Re));
        var trace = Enumerable.Range(0, a.Rows).Aggregate(Rational.Zero, (t, i) => t + Value(m[i, i]).Re);
        var square = Enumerable.Range(0, a.Rows).Aggregate(Rational.Zero, (t, i) => t + Value(Product(m, m, i, i)).Re);
        Assert.True(Rational.Abs(values.Aggregate(Rational.Zero, (t, z) => t + z.Re) - trace) < tolerance);
        Assert.True(Rational.Abs(values.Aggregate(Rational.Zero, (t, z) => t + z.Re * z.Re - z.Im * z.Im) - square) < tolerance);
    }

    [Fact]
    public void ARankOneUpdateWithoutTraceKeepsOnlyTheValues()
    {
        // u = (1,1,a,a), v = (a,-a,1,-1): v^T u = 0, so 0 is the only eigenvalue of u v^T and it is defective
        var a = Letters[0];
        Expression[] u = [C(1), C(1), a, a];
        Expression[] v = [a, -a, C(1), C(-1)];
        var spectrum = Decompositions.SymbolicEigenvalues(Build(4, 4, (i, j) => (u[i] * v[j]).Simplify()));
        Assert.True(spectrum.IsComplete);
        Assert.All(spectrum.Eigenvalues, e => Assert.Equal("0", e.ToString()));
    }

    [Fact]
    public void EqualEigenvaluesOfACirculantShareOneEigenspace()
    {
        // a I + B with B = 1 at odd j - i: B has the eigenvalues 5, -5 and eight times 0
        var a = Letters[0];
        var decomposition = Decompositions.Eigenvalues(Build(10, 10, (i, j) => i == j ? a : C((i + j) % 2)));
        Assert.Equal([1, 1, 8], decomposition.Eigenspaces.Select(s => s.AlgebraicMultiplicity).Order());
        Assert.Empty(decomposition.Conditions);
    }

    [Fact]
    public void StructuredEigenvectorsNameTheirConditions()
    {
        // u v^T with u = (t,1,1,1), v = (1,1,1,1) has the eigenvalue t + 3 and, for t = -3, no basis of eigenvectors
        var t = Expression.Variable("t");
        var rankOne = Decompositions.Eigenvalues(Build(4, 4, (i, _) => i == 0 ? t : C(1)));
        var at = EvaluationContext.Empty.With("t", -3);
        Assert.Contains(rankOne.Conditions, c => c.Evaluate(at).IsZero);

        // the tridiagonal Toeplitz matrix with b above and c below the diagonal is a Jordan block for b = 0 or c = 0
        var toeplitz = Decompositions.Eigenvalues(Shape("tridiagonal6"));
        foreach (var letter in new[] { "b", "c" })
        {
            Assert.Contains(toeplitz.Conditions, c => c.ToString() == letter);
        }
    }

    [Fact]
    public void ThePseudoInverseRefusesNonRealConstants()
    {
        // for real t the pseudo-inverse of the column (t, i sqrt(2)) is (t, -i sqrt(2)) / (t^2 + 2), not (t, i sqrt(2)) / (t^2 - 2)
        Expression[] column = [Expression.Variable("t"), Expression.Sqrt(C(-2))];
        Assert.Throws<NotSupportedException>(() => Decompositions.PseudoInverse(Build(2, 1, (i, _) => column[i])));
        column[1] = Expression.Sqrt(C(2));
        Assert.Equal(new Rational(1, 3), Decompositions.PseudoInverse(Build(2, 1, (i, _) => column[i]))[0, 0].Evaluate(EvaluationContext.Empty.With("t", 1)));
    }
}
