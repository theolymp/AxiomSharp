using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// A moment or probability generating function together with the set of arguments where the expectation is finite and
/// the formula applies.
/// </summary>
/// <param name="Value">The function as an expression in the given argument.</param>
/// <param name="Domain">
/// Condition on the argument. A formula with a removable singularity excludes that point; the function has the value $1$
/// at $t=0$ (moment generating functions) there.
/// </param>
public sealed record GeneratingFunction(Expression Value, Condition Domain);

/// <summary>Exact moment formulas shared by the distributions.</summary>
internal static class Moments
{
    public static Expression Const(Rational value) => Expression.Constant(value);

    // Stirling numbers of the second kind S(k, 0..k)
    private static BigInteger[] Stirling(int k)
    {
        var row = new BigInteger[k + 1];
        row[0] = BigInteger.One;
        for (int n = 1; n <= k; n++)
        {
            for (int j = n; j >= 1; j--)
            {
                row[j] = j * row[j] + row[j - 1];
            }

            row[0] = BigInteger.Zero;
        }

        return row;
    }

    // E[X^k] = sum_j S(k, j) E[X (X-1) ... (X-j+1)]
    public static Rational FromFactorial(int k, Func<int, Rational> factorialMoment)
    {
        var s = Stirling(k);
        var sum = Rational.Zero;
        for (int j = 0; j <= k; j++)
        {
            if (!s[j].IsZero)
            {
                sum += new Rational(s[j]) * factorialMoment(j);
            }
        }

        return sum;
    }

    public static Rational Falling(Rational x, int count)
    {
        var result = Rational.One;
        for (int i = 0; i < count; i++)
        {
            result *= x - i;
        }

        return result;
    }

    public static Rational Rising(Rational x, int count)
    {
        var result = Rational.One;
        for (int i = 0; i < count; i++)
        {
            result *= x + i;
        }

        return result;
    }

    // trials until the r-th success: X = r + Y, Y the failures with factorial moments r^(j rising) (q/p)^j
    public static Rational NegativeBinomial(int k, int r, Rational p)
    {
        var odds = (Rational.One - p) / p;
        var sum = Rational.Zero;
        for (int i = 0; i <= k; i++)
        {
            var failures = FromFactorial(i, j => Rising(r, j) * Counting.Pow(odds, j));
            sum += new Rational(Counting.Choose(k, i)) * Counting.Pow(r, k - i) * failures;
        }

        return sum;
    }

    // E[(c + Y)^k] for Y symmetric around 0 with even moments even(j)
    public static Expression Shifted(int k, Rational centre, Func<int, Expression> even)
    {
        Expression sum = Const(centre.IsZero ? (k == 0 ? Rational.One : Rational.Zero) : Counting.Pow(centre, k));
        for (int j = 2; j <= k; j += 2)
        {
            var factor = new Rational(Counting.Choose(k, j)) * Counting.Pow(centre, k - j);
            if (!factor.IsZero)
            {
                sum += Const(factor) * even(j);
            }
        }

        return sum.Simplify();
    }

    public static GeneratingFunction NegativeBinomialMgf(Expression t, int r, Rational p)
    {
        var e = Expression.Exp(t);
        var q = Rational.One - p;
        var value = Const(p) * e / (Const(1) - Const(q) * e);
        var domain = q.IsZero ? Condition.True : t < -Expression.Log(Const(q));
        return new GeneratingFunction(Expression.Pow(value, Const(r)).Simplify(), domain);
    }

    public static GeneratingFunction NegativeBinomialPgf(Expression s, int r, Rational p)
    {
        var q = Rational.One - p;
        var value = Const(p) * s / (Const(1) - Const(q) * s);
        var domain = q.IsZero ? Condition.True : (s > Const(-Rational.One / q)) & (s < Const(Rational.One / q));
        return new GeneratingFunction(Expression.Pow(value, Const(r)).Simplify(), domain);
    }
}

public abstract partial class ProbabilityDistribution
{
    private protected static void CheckOrder(int k)
    {
        if (k < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "The order of a moment must not be negative.");
        }
    }

    /// <summary>The $k$-th raw moment $E[X^k]$, exact.</summary>
    /// <exception cref="InvalidOperationException">The moment does not exist.</exception>
    /// <exception cref="NotSupportedException">No formula is implemented.</exception>
    public virtual Expression RawMoment(int k)
        => throw new NotSupportedException($"{GetType().Name} does not provide moments.");

    /// <summary>The $k$-th central moment $E[(X-E[X])^k]$, exact.</summary>
    /// <exception cref="InvalidOperationException">The moment does not exist.</exception>
    public virtual Expression CentralMoment(int k)
    {
        CheckOrder(k);
        if (k == 0)
        {
            return Moments.Const(1);
        }

        var mean = RawMoment(1);
        if (k == 1)
        {
            return Moments.Const(0);
        }

        Expression sum = Moments.Const(0);
        for (int j = 0; j <= k; j++)
        {
            var term = Moments.Const(new Rational(Counting.Choose(k, j))) * RawMoment(j);
            if (k > j)
            {
                term *= Expression.Pow(-mean, Moments.Const(k - j));
            }

            sum += term;
        }

        return sum.Simplify();
    }

    // the central moment divided by the matching power of the standard deviation
    private Expression Standardized(int k)
    {
        var variance = CentralMoment(2);
        if (variance is ConstantExpression { Value.IsZero: true })
        {
            throw new InvalidOperationException("A constant random variable has no skewness and no kurtosis.");
        }

        var moment = CentralMoment(k);
        return moment is ConstantExpression { Value.IsZero: true }
            ? moment
            : (moment * Expression.Pow(variance, Moments.Const(new Rational(-k, 2)))).Simplify();
    }

    /// <summary>Skewness $\mu_3/\sigma^3$.</summary>
    /// <exception cref="InvalidOperationException">The third moment does not exist or the variance is $0$.</exception>
    public Expression Skewness => Standardized(3);

    /// <summary>Excess kurtosis $\mu_4/\sigma^4-3$.</summary>
    /// <exception cref="InvalidOperationException">The fourth moment does not exist or the variance is $0$.</exception>
    public Expression ExcessKurtosis => (Standardized(4) - Moments.Const(3)).Simplify();

    /// <summary>Moment generating function $E[e^{tX}]$ with its domain.</summary>
    /// <exception cref="InvalidOperationException">$E[e^{tX}]$ is infinite for every $t \gt 0$ or for every $t \lt 0$.</exception>
    /// <exception cref="NotSupportedException">No closed form is implemented.</exception>
    public virtual GeneratingFunction MomentGeneratingFunction(Expression t)
        => throw new NotSupportedException($"{GetType().Name} does not provide a moment generating function.");

    private protected InvalidOperationException NoMgf()
        => new($"The moment generating function of {GetType().Name} does not exist in a neighbourhood of 0.");
}

public abstract partial class DiscreteDistribution
{
    /// <summary>Probability generating function $E[s^X]$ with its domain.</summary>
    public virtual GeneratingFunction ProbabilityGeneratingFunction(Expression s)
        => throw new NotSupportedException($"{GetType().Name} does not provide a probability generating function.");

    // sum of mass(k) * term(k) over a finite support of at most 10000 values
    private protected Expression FiniteSum(long from, long to, Func<long, Expression> term)
    {
        if ((decimal)to - from >= 10_000)
        {
            throw new NotSupportedException("The support is too large for a finite generating function.");
        }

        Expression sum = Moments.Const(0);
        for (long k = from; k <= to; k++)
        {
            var mass = ProbabilityMass(k);
            if (!mass.IsZero)
            {
                sum += Moments.Const(mass) * term(k);
            }
        }

        return sum.Simplify();
    }
}

public partial class BernoulliDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(k == 0 ? Rational.One : P);
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new((Moments.Const(Rational.One - P) + Moments.Const(P) * Expression.Exp(t)).Simplify(), Condition.True);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s)
        => new((Moments.Const(Rational.One - P) + Moments.Const(P) * s).Simplify(), Condition.True);
}

public partial class BinomialDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.FromFactorial(k, j => j > N ? Rational.Zero : Moments.Falling(N, j) * Counting.Pow(P, j)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(Expression.Pow(Moments.Const(Rational.One - P) + Moments.Const(P) * Expression.Exp(t), Moments.Const(N)).Simplify(), Condition.True);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s)
        => new(Expression.Pow(Moments.Const(Rational.One - P) + Moments.Const(P) * s, Moments.Const(N)).Simplify(), Condition.True);
}

public partial class PoissonDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.FromFactorial(k, j => Counting.Pow(Lambda, j)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(Expression.Exp(Moments.Const(Lambda) * (Expression.Exp(t) - Moments.Const(1))), Condition.True);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s)
        => new(Expression.Exp(Moments.Const(Lambda) * (s - Moments.Const(1))), Condition.True);
}

public partial class GeometricDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.NegativeBinomial(k, 1, P));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => Moments.NegativeBinomialMgf(t, 1, P);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s) => Moments.NegativeBinomialPgf(s, 1, P);
}

public partial class NegativeBinomialDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.NegativeBinomial(k, Successes, P));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => Moments.NegativeBinomialMgf(t, Successes, P);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s) => Moments.NegativeBinomialPgf(s, Successes, P);
}

public partial class HypergeometricDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.FromFactorial(k, j => j > PopulationSize ? Rational.Zero
            : Moments.Falling(SampleSize, j) * Moments.Falling(Marked, j) / Moments.Falling(PopulationSize, j)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(FiniteSum(0, Math.Min(SampleSize, Marked), k => Expression.Exp(Moments.Const(k) * t)), Condition.True);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s)
        => new(FiniteSum(0, Math.Min(SampleSize, Marked), k => Expression.Pow(s, Moments.Const(k))), Condition.True);
}

public partial class DiscreteUniformDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        // the sum of the falling factorials x^(j) over a..b telescopes
        return Moments.Const(Moments.FromFactorial(k, j =>
            (Moments.Falling(new Rational(B) + 1, j + 1) - Moments.Falling(A, j + 1)) / (j + 1) / new Rational(Count)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(FiniteSum(A, B, k => Expression.Exp(Moments.Const(k) * t)), Condition.True);

    /// <inheritdoc/>
    public override GeneratingFunction ProbabilityGeneratingFunction(Expression s)
        => new(FiniteSum(A, B, k => Expression.Pow(s, Moments.Const(k))), A < 0 ? s.NotEqualTo(0) : Condition.True);
}

public partial class UniformDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const((Counting.Pow(B, k + 1) - Counting.Pow(A, k + 1)) / ((k + 1) * (B - A)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(((Expression.Exp(Moments.Const(B) * t) - Expression.Exp(Moments.Const(A) * t)) / (Moments.Const(B - A) * t)).Simplify(),
            t.NotEqualTo(0));
}

public partial class TriangularDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        // 2 / ((k+1)(k+2)) times the complete homogeneous symmetric polynomial of a, b, c
        var sum = Rational.Zero;
        for (int i = 0; i <= k; i++)
        {
            for (int j = 0; i + j <= k; j++)
            {
                sum += Counting.Pow(A, i) * Counting.Pow(B, j) * Counting.Pow(Mode, k - i - j);
            }
        }

        return Moments.Const(2 * sum / ((k + 1) * (k + 2)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
    {
        Expression E(Rational x) => Expression.Exp(Moments.Const(x) * t);
        var width = B - A;
        Expression value;
        if (Mode == A || Mode == B)
        {
            var (near, far) = Mode == A ? (A, B) : (B, A);
            value = Moments.Const(2 / (width * width)) * (E(far) - E(near) - Moments.Const(far - near) * t * E(near));
        }
        else
        {
            value = Moments.Const(2 / (width * (Mode - A) * (B - Mode)))
                    * (Moments.Const(B - Mode) * E(A) - Moments.Const(width) * E(Mode) + Moments.Const(Mode - A) * E(B));
        }

        return new GeneratingFunction((value / Expression.Pow(t, Moments.Const(2))).Simplify(), t.NotEqualTo(0));
    }
}

public partial class ExponentialDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(new Rational(Counting.Factorial(k)) / Counting.Pow(Lambda, k));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new((Moments.Const(Lambda) / (Moments.Const(Lambda) - t)).Simplify(), t < Moments.Const(Lambda));
}

public partial class GammaDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.Rising(Shape, k) / Counting.Pow(Rate, k));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(Expression.Pow(Moments.Const(Rate) / (Moments.Const(Rate) - t), Moments.Const(Shape)).Simplify(), t < Moments.Const(Rate));
}

public partial class ChiSquaredDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Counting.Pow(2, k) * Moments.Rising(new Rational(DegreesOfFreedom, 2), k));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(Expression.Pow(Moments.Const(1) - Moments.Const(2) * t, Moments.Const(new Rational(-DegreesOfFreedom, 2))).Simplify(),
            t < Moments.Const(new Rational(1, 2)));
}

public partial class BetaDistribution
{
    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Moments.Rising(A, k) / Moments.Rising(A + B, k));
    }
}

public partial class NormalDistribution
{
    private Expression Even(int j)
    {
        // sigma^j (j - 1)!!
        var value = Counting.Pow(Sigma, j);
        for (int i = j - 1; i > 1; i -= 2)
        {
            value *= i;
        }

        return Moments.Const(value);
    }

    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Shifted(k, Mu, Even);
    }

    /// <inheritdoc/>
    public override Expression CentralMoment(int k)
    {
        CheckOrder(k);
        return Moments.Shifted(k, Rational.Zero, Even);
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
        => new(Expression.Exp((Moments.Const(Mu) * t + Moments.Const(Sigma * Sigma / 2) * Expression.Pow(t, Moments.Const(2))).Simplify()), Condition.True);
}

public partial class LaplaceDistribution
{
    private Expression Even(int j) => Moments.Const(new Rational(Counting.Factorial(j)) * Counting.Pow(Scale, j));

    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Shifted(k, Location, Even);
    }

    /// <inheritdoc/>
    public override Expression CentralMoment(int k)
    {
        CheckOrder(k);
        return Moments.Shifted(k, Rational.Zero, Even);
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
    {
        var bound = Rational.One / Scale;
        var value = Expression.Exp(Moments.Const(Location) * t) / (Moments.Const(1) - Moments.Const(Scale * Scale) * Expression.Pow(t, Moments.Const(2)));
        return new GeneratingFunction(value.Simplify(), (t > Moments.Const(-bound)) & (t < Moments.Const(bound)));
    }
}

public partial class LogisticDistribution
{
    private Expression Even(int j)
    {
        // (s pi)^j (2^j - 2) |B_j|
        var factor = Counting.Pow(Scale, j) * (Counting.Pow(2, j) - 2) * Rational.Abs(SpecialFunctions.Bernoulli2k(j / 2));
        return Moments.Const(factor) * Expression.Pow(Expression.Pi, Moments.Const(j));
    }

    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Shifted(k, Location, Even);
    }

    /// <inheritdoc/>
    public override Expression CentralMoment(int k)
    {
        CheckOrder(k);
        return Moments.Shifted(k, Rational.Zero, Even);
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
    {
        var u = Expression.Pi * Moments.Const(Scale) * t;
        var value = Expression.Exp(Moments.Const(Location) * t) * u / Expression.Function("sin", u);
        var bound = Rational.One / Scale;
        return new GeneratingFunction(value.Simplify(), (t > Moments.Const(-bound)) & (t < Moments.Const(bound)) & t.NotEqualTo(0));
    }
}

public partial class StudentTDistribution
{
    /// <summary>$0$ for odd $k$, $\nu^{k/2}\prod_{i=1}^{k/2}\frac{2i-1}{\nu-2i}$ for even $k$; needs $k \lt \nu$.</summary>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        if (k > 0 && new Rational(k) >= Nu)
        {
            throw new InvalidOperationException($"The moment of order {k} of the t distribution does not exist for ν = {Nu} ≤ {k}.");
        }

        if (k % 2 != 0)
        {
            return Moments.Const(0);
        }

        var value = Rational.One;
        for (int i = 1; i <= k / 2; i++)
        {
            value *= Nu * (2 * i - 1) / (Nu - 2 * i);
        }

        return Moments.Const(value);
    }

    /// <inheritdoc/>
    public override Expression CentralMoment(int k)
    {
        CheckOrder(k);
        if (k > 0)
        {
            _ = RawMoment(1);
        }

        return RawMoment(k);
    }

    /// <summary>Always throws: the moment generating function does not exist.</summary>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => throw NoMgf();
}

public partial class FDistribution
{
    /// <summary>$(d_2/d_1)^k\prod_{i=0}^{k-1}\frac{d_1/2+i}{d_2/2-1-i}$; needs $2k \lt d_2$.</summary>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        if (k > 0 && 2 * (long)k >= D2)
        {
            throw new InvalidOperationException($"The moment of order {k} of the F distribution does not exist for d2 = {D2}.");
        }

        var value = Counting.Pow(new Rational(D2, D1), k);
        for (int i = 0; i < k; i++)
        {
            value *= (new Rational(D1, 2) + i) / (new Rational(D2, 2) - 1 - i);
        }

        return Moments.Const(value);
    }

    /// <summary>Always throws: the moment generating function does not exist.</summary>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => throw NoMgf();
}

public partial class WeibullDistribution
{
    /// <summary>
    /// $\lambda^k\,\Gamma(1+k/\text{shape})$. Integral and half-integral Gamma values are resolved; other values stay as the
    /// function <c>gamma</c>.
    /// </summary>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        var argument = Rational.One + new Rational(k) / Shape;
        Expression gamma;
        if (argument.IsInteger && argument.Numerator <= 1000)
        {
            gamma = Moments.Const(new Rational(Counting.Factorial((int)argument.Numerator - 1)));
        }
        else if (argument.Denominator == 2 && argument.Numerator <= 2000)
        {
            // Gamma(n + 1/2) = (1/2)(3/2)...(n - 1/2) sqrt(pi)
            int n = (int)(argument.Numerator / 2);
            gamma = Moments.Const(Moments.Rising(new Rational(1, 2), n)) * Expression.Sqrt(Expression.Pi);
        }
        else
        {
            gamma = Expression.Function("gamma", Moments.Const(argument));
        }

        return (Moments.Const(Counting.Pow(Scale, k)) * gamma).Simplify();
    }
}

public partial class ParetoDistribution
{
    /// <summary>$\frac{\alpha x_m^k}{\alpha-k}$ for $k \lt \alpha$.</summary>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        if (k > 0 && new Rational(k) >= Shape)
        {
            throw new InvalidOperationException($"The moment of order {k} of the Pareto distribution is infinite for α = {Shape}.");
        }

        return Moments.Const(Shape * Counting.Pow(Minimum, k) / (Shape - k));
    }

    /// <summary>Always throws: the moment generating function is infinite for $t \gt 0$.</summary>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => throw NoMgf();
}

public partial class LogNormalDistribution
{
    /// <summary>$e^{k\mu+k^2\sigma^2/2}$.</summary>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Expression.Exp(Moments.Const(k * Mu + new Rational(k) * k * Sigma * Sigma / 2)).Simplify();
    }

    /// <summary>Always throws: the moment generating function is infinite for $t \gt 0$.</summary>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => throw NoMgf();
}

public partial class CauchyDistribution
{
    /// <summary>Only $E[X^0]=1$ exists.</summary>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return k == 0 ? Moments.Const(1) : throw new InvalidOperationException("The Cauchy distribution has no moments.");
    }

    /// <summary>Always throws: the moment generating function does not exist.</summary>
    public override GeneratingFunction MomentGeneratingFunction(Expression t) => throw NoMgf();
}
