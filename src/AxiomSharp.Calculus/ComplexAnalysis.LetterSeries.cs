namespace AxiomSharp.Calculus;

/// <summary>
/// Laurent coefficients of a quotient $N(z)/D(z)$ of entire functions with letters. With $w = z - z_0$, the Taylor coefficients $n_j$, $d_j$
/// come from derivatives; if $d_k$ is the first that is not 0, then $f = w^{-k}\sum_n s_n w^n$ with
/// $s_n = \frac{1}{d_k}\left(n_n - \sum_{j=1}^{n} d_{k+j}\,s_{n-j}\right)$.
/// </summary>
internal static class LetterSeries
{
    private const int MaxOrder = 10, MaxTerms = 16;

    /// <summary><c>null</c> if there are no letters or the function is not such a quotient.</summary>
    /// <exception cref="NotSupportedException">The order of the pole depends on letters.</exception>
    public static IReadOnlyList<Expression>? Coefficients(Expression f, string z, Expression center, int minPower, int maxPower)
    {
        if (center.DependsOn(z) || f.GetVariables().All(v => v == z) && center.GetVariables().IsEmpty)
        {
            return null;
        }

        List<Expression> numerator = [], denominator = [];
        if (!Split(f, z, numerator, denominator, inverted: false))
        {
            return null;
        }

        var d = Product(denominator);
        var derivative = d;
        var taylor = new List<Expression>();
        var factorial = Rational.One;
        int order = -1;
        for (int j = 0; j <= MaxOrder && order < 0; j++)
        {
            var value = At(derivative, z, center, factorial);
            if (value is not ConstantExpression { Value.IsZero: true })
            {
                if (value is not ConstantExpression && !Assumptions.IsNonZero(value))
                {
                    throw new NotSupportedException($"The order of the pole depends on whether {value} is 0: assume it is not (using (Assumptions.That(({value}).NotEqualTo(0)))) or insert values first.");
                }

                order = j;
            }

            taylor.Add(value);
            derivative = derivative.Differentiate(z).Tidy();
            factorial *= new Rational(j + 1);
        }

        int last = maxPower + order;
        if (order < 0 || last > MaxTerms)
        {
            return null;
        }

        for (int j = order + 1; j <= order + Math.Max(last, 0); j++)
        {
            taylor.Add(At(derivative, z, center, factorial));
            derivative = derivative.Differentiate(z).Tidy();
            factorial *= new Rational(j + 1);
        }

        // fraction-free division: coefficient n is numerators[n] / d^(n+1) with the first coefficient d, so that common factors cancel
        var series = new List<Expression>();
        var numerators = new List<Expression>();
        List<Expression> powers = [Expression.Constant(Rational.One)];
        var top = Product(numerator);
        factorial = Rational.One;
        for (int n = 0; n <= last; n++)
        {
            var sum = At(top, z, center, factorial) * powers[n];
            for (int j = 1; j <= n; j++)
            {
                sum -= taylor[order + j] * powers[j - 1] * numerators[n - j];
            }

            numerators.Add(sum.Tidy());
            powers.Add((powers[n] * taylor[order]).Tidy());
            series.Add((numerators[n] / powers[n + 1]).Simplify().Tidy());
            top = top.Differentiate(z).Tidy();
            factorial *= new Rational(n + 1);
        }

        var zero = Expression.Constant(Rational.Zero);
        Steps.Add($"The denominator vanishes to order {order}: its first coefficient that is not 0 is {taylor[order]}", null, "division of power series");
        return [.. Enumerable.Range(minPower, maxPower - minPower + 1).Select(p => p + order < 0 ? zero : series[p + order])];
    }

    private static Expression At(Expression derivative, string z, Expression center, Rational factorial)
        => (derivative.Substitute(z, center).Simplify() / Expression.Constant(factorial)).Simplify().Tidy();

    private static Expression Product(List<Expression> factors)
        => factors.Aggregate((Expression)Expression.Constant(Rational.One), (p, q) => p * q).Tidy();

    private static bool Split(Expression e, string z, List<Expression> numerator, List<Expression> denominator, bool inverted)
    {
        var (top, bottom) = inverted ? (denominator, numerator) : (numerator, denominator);
        switch (e)
        {
            case MultiplyExpression m:
                return Split(m.Left, z, numerator, denominator, inverted) && Split(m.Right, z, numerator, denominator, inverted);
            case DivideExpression q:
                return Split(q.Left, z, numerator, denominator, inverted) && Split(q.Right, z, numerator, denominator, !inverted);
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: true } k } } p when Rational.Abs(k) <= MaxOrder && IsEntire(p.Base, z):
                bottom.Add(Expression.Pow(p.Base, Expression.Constant(-k)));
                return true;
            case FunctionExpression { FunctionName: KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Tanh or KnownFunctions.Coth or KnownFunctions.Sec or KnownFunctions.Csc or KnownFunctions.Sech or KnownFunctions.Csch } g when IsEntire(g.Argument, z):
                {
                    var u = g.Argument;
                    var h = g.FunctionName.EndsWith('h');
                    var sine = h ? Expression.Function("sinh", u) : Expression.Sin(u);
                    var cosine = h ? Expression.Function("cosh", u) : Expression.Cos(u);
                    var one = (Expression)Expression.Constant(Rational.One);
                    var (n, d) = g.FunctionName.TrimEnd('h') switch
                    {
                        "tan" => (sine, cosine),
                        "cot" => (cosine, sine),
                        "sec" => (one, cosine),
                        _ => (one, sine),
                    };
                    top.Add(n);
                    bottom.Add(d);
                    return true;
                }

            default:
                if (!IsEntire(e, z))
                {
                    return false;
                }

                top.Add(e);
                return true;
        }
    }

    // finite everywhere in z; a divisor without z must be known not to vanish
    private static bool IsEntire(Expression e, string z) => e switch
    {
        ConstantExpression or VariableExpression => true,
        NegateExpression or AddExpression or SubtractExpression or MultiplyExpression => e.GetChildren().All(c => IsEntire(c, z)),
        DivideExpression q => !q.Right.DependsOn(z) && (q.Right is ConstantExpression { Value.IsZero: false } || Assumptions.IsNonZero(q.Right)) && IsEntire(q.Left, z),
        PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: false } } } p => IsEntire(p.Base, z),
        FunctionExpression g => g.FunctionName is KnownFunctions.Exp or KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Sinh or KnownFunctions.Cosh && IsEntire(g.Argument, z),
        _ => !e.DependsOn(z) && e.GetVariables().IsEmpty,
    };
}
