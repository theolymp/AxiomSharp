namespace AxiomSharp.Calculus;

public sealed partial class FourierSeriesResult
{
    /// <summary>
    /// The conditions on the letters under which the closed forms hold (empty when no letter enters a denominator or a logarithm).
    /// </summary>
    public IReadOnlyList<string> Conditions { get; private set; } = [];

    private RationalTrig? _rational;

    /// <summary>A complex number with exact parts.</summary>
    private readonly record struct Gaussian(Expression Re, Expression Im)
    {
        public static readonly Gaussian Nothing = new(Zero, Zero);
        public static readonly Gaussian Unit = new(One, Zero);

        public bool IsZero => Re.IsZero && Im.IsZero;

        public static Gaussian operator +(Gaussian x, Gaussian y) => new((x.Re + y.Re).Tidy(), (x.Im + y.Im).Tidy());

        public static Gaussian operator *(Gaussian x, Gaussian y)
            => new((x.Re * y.Re - x.Im * y.Im).Tidy(), (x.Re * y.Im + x.Im * y.Re).Tidy());
    }

    /// <summary>
    /// $f = N(x)\,\ell$ with a trigonometric polynomial $N = \sum_{|k| \le K} N_k e^{ik\kappa x}$ and $\ell = 1/g$ or $\ln g$,
    /// $g = a + b\cos\kappa x + c\sin\kappa x$, $a \gt \sqrt{b^2 + c^2}$.
    /// </summary>
    /// <remarks>
    /// With $D = \sqrt{a^2 - b^2 - c^2}$ and $w = -\frac{b + ic}{a + D}$, $|w| \lt 1$, one has
    /// $g = \frac{a + D}{2}\,|1 - \bar w e^{i\kappa x}|^2$. The geometric series of $\frac{1}{1 - \bar w e^{i\kappa x}}$ and of its
    /// logarithm give $\frac1g = \frac1D\sum_{n} h_n e^{in\kappa x}$ with $h_n = \bar w^{\,n}$, $h_{-n} = w^n$ ($n \ge 0$), and
    /// $\ln g = \ln\frac{a + D}{2} - \sum_{n \ge 1}\frac{\bar w^{\,n}e^{in\kappa x} + w^n e^{-in\kappa x}}{n}$. Multiplying by $N$,
    /// for $n \ge K$ every index $n - k$ is non-negative, so $c_n = \bar w^{\,n}\,\frac1D\sum_k N_k\bar w^{-k}$: a geometric
    /// sequence. The finitely many $n \lt K$ are the finite sums themselves.
    /// </remarks>
    private sealed record RationalTrig(Dictionary<int, Gaussian> Numerator, bool Logarithm, Expression A, Expression D, Gaussian Conjugate)
    {
        public int Degree => Numerator.Keys.Max(Math.Abs);

        private Gaussian Power(int j)
        {
            var w = j >= 0 ? Conjugate : new Gaussian(Conjugate.Re, (-Conjugate.Im).Tidy());
            var p = Gaussian.Unit;
            for (int i = 0; i < Math.Abs(j); i++)
            {
                p *= w;
            }

            return p;
        }

        /// <summary>$c_n$ by the finite sum, $n \ge 0$.</summary>
        public Gaussian Coefficient(int n)
        {
            if (Logarithm)
            {
                var half = n == 0
                    ? Expression.Function("ln", ((A + D) / 2).Tidy())
                    : (-One / Expression.Constant(n)).Tidy();
                return new Gaussian(half, Zero) * Power(n);
            }

            var sum = Gaussian.Nothing;
            foreach (var (k, value) in Numerator)
            {
                sum += value * Power(n - k);
            }

            return sum * new Gaussian((One / D).Tidy(), Zero);
        }
    }

    /// <summary>Recognises a rational function of $\cos\kappa x$, $\sin\kappa x$ with one linear denominator, or the logarithm of one.</summary>
    private bool TryRationalTrig()
    {
        if (_pieces.Count != 1 || !PolynomialSystems.IsZero((_pieces[0].From + HalfPeriod).Tidy())
            || !PolynomialSystems.IsZero((_pieces[0].To - HalfPeriod).Tidy()))
        {
            return false;
        }

        var f = _pieces[0].Function;
        Expression? denominator;
        Dictionary<int, Gaussian>? numerator;
        bool logarithm = false;
        if (f is FunctionExpression { FunctionName: KnownFunctions.Ln or "log" } ln)
        {
            logarithm = true;
            denominator = ln.Argument;
            numerator = new() { [0] = Gaussian.Unit };
        }
        else
        {
            Expression top = One;
            denominator = null;
            if (!Factor(f, ref top, ref denominator) || denominator is null)
            {
                return false;
            }

            numerator = Laurent(top);
        }

        if (numerator is null || Laurent(denominator) is not { } g || g.Keys.Any(k => Math.Abs(k) > 1))
        {
            return false;
        }

        // g = a + b cos + c sin: g_1 = (b - ic)/2
        var a = g.GetValueOrDefault(0, Gaussian.Nothing);
        var one = g.GetValueOrDefault(1, Gaussian.Nothing);
        var other = g.GetValueOrDefault(-1, Gaussian.Nothing);
        var b = (one.Re + other.Re).Tidy();
        var c = (other.Im - one.Im).Tidy();
        if (!a.Im.IsZero || (one.Im + other.Im).Tidy() is not { IsZero: true } || (one.Re - other.Re).Tidy() is not { IsZero: true }
            || (b.IsZero && c.IsZero))
        {
            return false;
        }

        var lead = a.Re.Tidy();
        if (lead is ConstantExpression { Value.IsNegative: true } && !logarithm)
        {
            lead = (-lead).Tidy();
            b = (-b).Tidy();
            c = (-c).Tidy();
            numerator = numerator.ToDictionary(p => p.Key, p => p.Value * new Gaussian(-One, Zero));
        }

        var conditions = new List<string>();
        var squares = (b * b + c * c).Tidy();
        var discriminant = (lead * lead - squares).Tidy();
        if (lead is ConstantExpression { Value: var av } && squares is ConstantExpression { Value: var sv })
        {
            if (!av.IsPositive || !(av * av - sv).IsPositive)
            {
                if (!logarithm && numerator.All(p => p.Key == 0 || p.Value.IsZero) && av * av <= sv)
                {
                    throw new NotSupportedException($"{f} has a non-integrable pole in the interval: it has no Fourier series.");
                }

                return false;
            }
        }
        else
        {
            var radius = c.IsZero ? Expression.Abs(b) : b.IsZero ? Expression.Abs(c) : Expression.Sqrt(squares);
            conditions.Add($"{lead.ToLatex()} > {radius.Tidy().ToLatex()}");
        }

        var d = Expression.Sqrt(discriminant).Tidy();
        var bottom = (lead + d).Tidy();
        var conjugate = new Gaussian((-b / bottom).Tidy(), (c / bottom).Tidy());
        if (!conjugate.Re.IsZero && !conjugate.Im.IsZero && !(conjugate.Re.GetVariables().IsEmpty && conjugate.Im.GetVariables().IsEmpty))
        {
            return false;
        }

        var keys = numerator.Where(p => !p.Value.IsZero).ToDictionary();
        if (keys.Count == 0 || keys.Keys.Max(Math.Abs) > 24)
        {
            return false;
        }

        _rational = new RationalTrig(keys, logarithm, lead, d, conjugate);
        if (_rational.Degree > 0)
        {
            foreach (var letter in new[] { b, c }.Where(x => !x.IsZero && !x.GetVariables().IsEmpty))
            {
                conditions.Add($"{letter.ToLatex()} \\ne 0");
            }
        }

        Conditions = conditions;
        return true;
    }

    /// <summary>Splits a product into a numerator and at most one reciprocal factor $1/g$ with a $g$ depending on $x$.</summary>
    private bool Factor(Expression e, ref Expression top, ref Expression? bottom)
    {
        switch (e)
        {
            case MultiplyExpression m:
                return Factor(m.Left, ref top, ref bottom) && Factor(m.Right, ref top, ref bottom);
            case NegateExpression n:
                top = -top;
                return Factor(n.Operand, ref top, ref bottom);
            case DivideExpression q when q.GetType() == typeof(DivideExpression) && q.Right.DependsOn(Variable):
                if (bottom is not null)
                {
                    return false;
                }

                bottom = q.Right;
                return Factor(q.Left, ref top, ref bottom);
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k == Rational.NegativeOne && p.Left.DependsOn(Variable):
                if (bottom is not null)
                {
                    return false;
                }

                bottom = p.Left;
                return true;
            default:
                top *= e;
                return true;
        }
    }

    /// <summary>A trigonometric polynomial as $\sum_k N_k e^{ik\kappa x}$, or <c>null</c>.</summary>
    private Dictionary<int, Gaussian>? Laurent(Expression e)
    {
        static Dictionary<int, Gaussian> Constant(Gaussian value) => new() { [0] = value };
        if (!e.DependsOn(Variable))
        {
            return Constant(new Gaussian(e, Zero));
        }

        switch (e)
        {
            case AddExpression a:
                return Sum(Laurent(a.Left), Laurent(a.Right), 1);
            case SubtractExpression s:
                return Sum(Laurent(s.Left), Laurent(s.Right), -1);
            case NegateExpression n:
                return Sum(Constant(Gaussian.Nothing), Laurent(n.Operand), -1);
            case MultiplyExpression m:
                return Product(Laurent(m.Left), Laurent(m.Right));
            case DivideExpression q when q.GetType() == typeof(DivideExpression) && !q.Right.DependsOn(Variable):
                return Product(Laurent(q.Left), Constant(new Gaussian((One / q.Right).Tidy(), Zero)));
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k.IsInteger && k.IsPositive && k <= 12:
                var factor = Laurent(p.Left);
                var power = factor;
                for (int i = 1; i < (int)k.Numerator; i++)
                {
                    power = Product(power, factor);
                }

                return power;
            case FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } t:
                if ((t.Argument.Differentiate(Variable).Tidy() / _kappa).Tidy() is not ConstantExpression { Value: var mode }
                    || !PolynomialSystems.IsZero(t.Argument.Substitute(Variable, Zero).Tidy())
                    || !mode.IsInteger || Rational.Abs(mode) > 24)
                {
                    return null;
                }

                int j = (int)mode.Numerator;
                var half = Expression.Constant(new Rational(1, 2));
                var minus = Expression.Constant(new Rational(-1, 2));
                var up = t.FunctionName == KnownFunctions.Cos ? new Gaussian(half, Zero) : new Gaussian(Zero, minus);
                var down = t.FunctionName == KnownFunctions.Cos ? new Gaussian(half, Zero) : new Gaussian(Zero, half);
                return Sum(new() { [j] = up }, new() { [-j] = down }, 1);
            default:
                return null;
        }

        static Dictionary<int, Gaussian>? Sum(Dictionary<int, Gaussian>? x, Dictionary<int, Gaussian>? y, int sign)
        {
            if (x is null || y is null)
            {
                return null;
            }

            var r = new Dictionary<int, Gaussian>(x);
            foreach (var (k, v) in y)
            {
                r[k] = r.GetValueOrDefault(k, Gaussian.Nothing) + (sign > 0 ? v : v * new Gaussian(-One, Zero));
            }

            return r;
        }

        static Dictionary<int, Gaussian>? Product(Dictionary<int, Gaussian>? x, Dictionary<int, Gaussian>? y)
        {
            if (x is null || y is null)
            {
                return null;
            }

            var r = new Dictionary<int, Gaussian>();
            foreach (var (i, u) in x)
            {
                foreach (var (k, v) in y)
                {
                    r[i + k] = r.GetValueOrDefault(i + k, Gaussian.Nothing) + u * v;
                }
            }

            return r;
        }
    }

    /// <summary>The closed forms $a_n = 2\operatorname{Re}c_n$, $b_n = -2\operatorname{Im}c_n$ for $n \ge K$.</summary>
    private (Expression A, Expression B) RationalClosed()
    {
        var r = _rational!;
        var (u, v) = (r.Conjugate.Re, r.Conjugate.Im);
        Expression radius, angle;
        if (v.IsZero)
        {
            (radius, angle) = (u, Zero);
        }
        else if (u.IsZero)
        {
            (radius, angle) = (v, (Expression.Pi / 2).Tidy());
        }
        else
        {
            radius = Expression.Sqrt((u * u + v * v).Tidy()).Tidy();
            var atan = Expression.Function("atan", (v / u).Tidy());
            angle = LimitAlgebra.Approximate(u) is { IsNegative: true } ? (Expression.Pi + atan).Tidy() : atan;
        }

        var power = radius == One ? One : Expression.Pow(radius, N);
        var cos = angle.IsZero ? One : Expression.Cos((angle * N).Tidy());
        var sin = angle.IsZero ? Zero : Expression.Sin((angle * N).Tidy());

        Gaussian lead;
        if (r.Logarithm)
        {
            lead = new Gaussian((-One / N).Tidy(), Zero);
        }
        else
        {
            var sum = Gaussian.Nothing;
            var inverse = Inverse(r.Conjugate);
            foreach (var (k, value) in r.Numerator)
            {
                var term = value;
                var step = k >= 0 ? inverse : r.Conjugate;
                for (int i = 0; i < Math.Abs(k); i++)
                {
                    term *= step;
                }

                sum += term;
            }

            lead = sum * new Gaussian((One / r.D).Tidy(), Zero);
        }

        var an = (2 * power * (lead.Re * cos - lead.Im * sin)).Tidy();
        var bn = (-2 * power * (lead.Im * cos + lead.Re * sin)).Tidy();
        return (an, bn);

        static Gaussian Inverse(Gaussian z)
        {
            var norm = (z.Re * z.Re + z.Im * z.Im).Tidy();
            return new Gaussian((z.Re / norm).Tidy(), (-z.Im / norm).Tidy());
        }
    }

    private Expression RationalCoefficient(int n, bool cosine)
    {
        var closed = cosine ? An! : Bn!;
        if (n >= Math.Max(1, _rational!.Degree))
        {
            return Simplify(closed.Substitute(N, Expression.Constant(n)));
        }

        var c = _rational.Coefficient(n);
        return Simplify(cosine ? 2 * c.Re : -2 * c.Im);
    }
}
