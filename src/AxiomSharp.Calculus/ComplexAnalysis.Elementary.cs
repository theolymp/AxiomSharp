using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Quotients of entire elementary functions $g/h$ whose singularities can be located exactly: $h$ a product of powers of
/// polynomials (roots in quadratic fields), of $\sin$, $\cos$, $\sinh$, $\cosh$ of $az+b$ ($a \ne 0$ rational, $b = p + q\pi$),
/// of $s\,e^{az+b} + t$ ($s$, $t \ne 0$ rational) and of exponentials. Every point has the form algebraic number $+\,(x + iy)\pi + r\ln b$
/// with rational $x$, $y$, $r$ and a $b > 1$ that is not a perfect power; by Baker's theorem that form is unique, so equality of
/// points is decided exactly, and so is the position relative to a circle.
/// </summary>
internal sealed class ElementaryQuotient
{
    private const int MaxLatticePoints = 4000;
    private const int MaxOrder = 8;
    private const string Unsupported = "The singularities cannot be located exactly: the denominator must be a product of polynomials "
        + "(roots in quadratic fields), sin, cos, sinh, cosh of a·z+b, s·exp(a·z+b)+t and exponentials, and the numerator entire.";

    /// <summary>A point $\alpha + (x + iy)\pi + r\ln b$ with an algebraic $\alpha$; $b = 0$ and $r = 0$ without a logarithm.</summary>
    internal readonly record struct Point(AlgebraicNumber Algebraic, Rational PiReal, Rational PiImaginary,
        Rational LogBase = default, Rational LogCoefficient = default)
    {
        public bool IsReal => Algebraic.IsReal && PiImaginary.IsZero;

        public Expression Real => LogCoefficient.IsZero ? Sum(Algebraic.RealExpression(), PiReal)
            : (Sum(Algebraic.RealExpression(), PiReal) + Expression.Constant(LogCoefficient) * Expression.Log(Expression.Constant(LogBase))).Tidy();

        public Expression Imaginary => Sum(Algebraic.ImaginaryExpression(), PiImaginary);

        private static Expression Sum(Expression a, Rational pi) => (a + Expression.Constant(pi) * Expression.Pi).Tidy();
    }

    /// <summary>
    /// $\sum c\sqrt d\,\pi^k\ln^j b$ with square-free $d$. It is zero if all coefficients are (and without logarithms only then, since
    /// $\pi$ is transcendental); otherwise the sign is read from enough digits, and refused when they do not separate it from zero.
    /// </summary>
    private sealed class Exact
    {
        private readonly Dictionary<(Rational D, int K, Rational B, int J), Rational> _terms = [];

        public void Add(Rational c, Rational d, int k, Rational logBase = default, int j = 0)
        {
            var (scale, free) = SquareFreePart(d);
            var key = (free, k, j == 0 ? Rational.Zero : logBase, j);
            var value = _terms.GetValueOrDefault(key) + c * scale;
            if (value.IsZero)
            {
                _terms.Remove(key);
            }
            else
            {
                _terms[key] = value;
            }
        }

        /// <summary>Adds $(a + b\sqrt d + p\pi + r\ln l)^2$.</summary>
        public void AddSquare(Rational a, Rational b, Rational d, Rational p, Rational r = default, Rational l = default)
        {
            if (!r.IsZero)
            {
                Add(2 * a * r, 1, 0, l, 1);
                Add(2 * b * r, d, 0, l, 1);
                Add(2 * p * r, 1, 1, l, 1);
                Add(r * r, 1, 0, l, 2);
            }

            Add(a * a + b * b * d, 1, 0);
            Add(2 * a * b, d, 0);
            Add(2 * a * p, 1, 1);
            Add(2 * b * p, d, 1);
            Add(p * p, 1, 2);
        }

        public int CompareTo(Exact other)
        {
            var difference = new Exact();
            foreach (var (key, c) in _terms)
            {
                difference.Add(c, key.D, key.K, key.B, key.J);
            }

            foreach (var (key, c) in other._terms)
            {
                difference.Add(-c, key.D, key.K, key.B, key.J);
            }

            return difference.Sign();
        }

        private int Sign()
        {
            if (_terms.Count == 0)
            {
                return 0;
            }

            // the value is not zero, so enough digits separate it from zero
            for (int digits = 30; digits <= 2000; digits *= 2)
            {
                var pi = RationalMath.Pi(digits + 10);
                Rational value = 0, size = 1;
                foreach (var ((d, k, b, j), c) in _terms)
                {
                    var term = c * RationalMath.Sqrt(d, digits + 10) * Rational.Pow(pi, k);
                    if (j > 0)
                    {
                        term *= Rational.Pow(RationalMath.Ln(b, digits + 10), j);
                    }

                    value += term;
                    size += Rational.Abs(term);
                }

                if (Rational.Abs(value) > size / Rational.Pow(10, digits))
                {
                    return value.Numerator.Sign;
                }
            }

            throw new NotSupportedException("Two distances could not be told apart.");
        }

        private static (Rational Scale, Rational Free) SquareFreePart(Rational d)
        {
            if (d.IsZero || d.IsOne)
            {
                return (d, Rational.One);
            }

            // √(p/q) = √(pq)/q
            var n = d.Numerator * d.Denominator;
            if (BigInteger.Abs(n) > 1_000_000_000_000L)
            {
                throw new NotSupportedException("The radicand is too large.");
            }

            var rest = (long)n;
            long square = 1;
            for (long f = 2; f * f <= Math.Abs(rest); f++)
            {
                while (rest % (f * f) == 0)
                {
                    rest /= f * f;
                    square *= f;
                }
            }

            return (new Rational(square) / new Rational(d.Denominator), rest);
        }
    }

    /// <summary>A factor $\text{Body}^{\text{power}}$ with its zeros: finitely many roots or a lattice $z_0 + k\,s$.</summary>
    /// <param name="Body">The factor without its power.</param>
    /// <param name="Power">The absolute value of the power.</param>
    /// <param name="Roots">Finitely many zeros.</param>
    /// <param name="Lattice">Simple zeros $z_0 + k\,s$.</param>
    /// <param name="Opaque">Entire with unknown zeros (numerator only).</param>
    /// <param name="Simple">For a lattice: the first $n$ Taylor coefficients of $\text{Body}(z_0 + ks + w)/w$.</param>
    private sealed record Factor(Expression Body, int Power, IReadOnlyList<(Point At, int Multiplicity)> Roots, (Point Start, Point Step)? Lattice, bool Opaque,
        Func<BigInteger, int, ComplexExpression[]>? Simple = null)
    {
        /// <summary>The $k$ with $z = z_0 + ks$, or <c>null</c> if $z$ is not on the lattice.</summary>
        public BigInteger? Index(Point z)
        {
            if (Lattice is not var (start, step) || z.Algebraic - start.Algebraic != AlgebraicNumber.Zero
                || z.LogCoefficient != start.LogCoefficient || (!z.LogCoefficient.IsZero && z.LogBase != start.LogBase))
            {
                return null;
            }

            var (dx, dy) = (z.PiReal - start.PiReal, z.PiImaginary - start.PiImaginary);
            var k = step.PiReal.IsZero ? dy / step.PiImaginary : dx / step.PiReal;
            return k.IsInteger && dx == k * step.PiReal && dy == k * step.PiImaginary ? k.Numerator : null;
        }

        public int Order(Point z) =>
            Lattice is null ? Power * Roots.Where(r => r.At == z).Sum(r => r.Multiplicity)
            : Index(z) is null ? 0 : Power;
    }

    private readonly Expression _f;
    private readonly string _z;
    private readonly List<Factor> _numerator = [];
    private readonly List<Factor> _denominator = [];

    private ElementaryQuotient(Expression f, string z) => (_f, _z) = (f, z);

    /// <exception cref="NotSupportedException">If the singularities of <paramref name="f"/> cannot be located exactly.</exception>
    public static ElementaryQuotient Parse(Expression f, string z)
    {
        var q = new ElementaryQuotient(f, z);
        q.Collect(f, 1);
        return q;
    }

    private void Collect(Expression e, int power)
    {
        switch (e)
        {
            case MultiplyExpression m:
                Collect(m.Left, power);
                Collect(m.Right, power);
                return;
            case DivideExpression d when d.GetType() == typeof(DivideExpression):
                Collect(d.Left, power);
                Collect(d.Right, -power);
                return;
            case NegateExpression n:
                Collect(n.Operand, power);
                return;
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k.IsInteger && !k.IsZero && Rational.Abs(k) <= 16:
                Collect(p.Left, power * (int)k.Numerator);
                return;
            case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                var name = fn.FunctionName.ToLowerInvariant();
                Expression u = fn.Argument;
                switch (name)
                {
                    case "tan" or "tanh" or "cot" or "coth" or "sec" or "sech" or "csc" or "csch":
                        var h = name.EndsWith('h') ? "h" : "";
                        var (s, c) = (Expression.Function("sin" + h, u), Expression.Function("cos" + h, u));
                        var (top, bottom) = name.TrimEnd('h') switch
                        {
                            "tan" => (s, c),
                            "cot" => (c, s),
                            "sec" => (null, c),
                            _ => ((Expression?)null, s),
                        };
                        if (top is not null)
                        {
                            Collect(top, power);
                        }

                        Collect(bottom, -power);
                        return;
                }

                break;
        }

        var factor = Describe(e, power);
        (power > 0 ? _numerator : _denominator).Add(factor);
    }

    private Factor Describe(Expression e, int power)
    {
        var order = Math.Abs(power);
        Factor Plain(bool opaque = false) => new(e, order, [], null, opaque);

        if (!e.DependsOn(_z))
        {
            var constant = MeromorphicSeries.Constant(e);
            return constant is { IsZero: false } ? Plain()
                : power > 0 ? Plain(opaque: true)
                : throw new NotSupportedException(Unsupported);
        }

        if (e is FunctionExpression fn && fn.GetType() == typeof(FunctionExpression))
        {
            var name = fn.FunctionName.ToLowerInvariant();
            if (name == "exp" && Entire(fn.Argument))
            {
                return Plain();
            }

            // zeros of sin, cos, sinh, cosh at w = (offset + k·period)·π, on the real or the imaginary axis
            (Rational Offset, bool Imaginary)? zeros = name switch
            {
                "sin" => (Rational.Zero, false),
                "cos" => (new Rational(1, 2), false),
                "sinh" => (Rational.Zero, true),
                "cosh" => (new Rational(1, 2), true),
                _ => null,
            };
            if (zeros is var (offset, imaginary) && Lattice(fn.Argument, offset, 1, imaginary) is var (start, step, a))
            {
                // h(z0 + w) = K·sin(aw) or K·sinh(aw) with K = ±1, ±i
                var alternating = name is "sin" or "cos";
                return new(e, order, [], (start, step), false, (k, n) =>
                {
                    var sign = k.IsEven == (name != "cos") ? Rational.One : -Rational.One;
                    return Coefficients(n, m => m % 2 == 0 ? Rational.Zero : sign * (alternating && m % 4 == 3 ? -1 : 1) * Power(a, m),
                        times: name == "cosh");
                });
            }
        }

        // s·exp(u) + t with rational s, t ≠ 0, that is s·(e^u - target) with target = -t/s
        if (ScaledExponential(e) is { Argument: { } argument, Scale: var scale, Shift: var shift } && !scale.IsZero && !shift.IsZero)
        {
            var target = -shift / scale;
            if (Lattice(argument, target.Numerator.Sign > 0 ? 0 : 1, 2, imaginary: true) is var (start, step, a))
            {
                var modulus = Rational.Abs(target);
                if (!modulus.IsOne)
                {
                    var (logBase, exponent) = PrimitivePower(modulus);
                    start = start with { LogBase = logBase, LogCoefficient = exponent / a };
                }

                // h(z0 + w) = s·target·(e^{aw} - 1) = -t·(e^{aw} - 1)
                var factor = -shift;
                return new(e, order, [], (start, step), false, (_, n) => Coefficients(n, m => factor * Power(a, m), times: false));
            }
        }

        if (RationalFunctions.TryParse(e, _z, out var num, out var den) && den.Degree == 0)
        {
            var roots = new List<(Point, int)>();
            if (num.Degree >= 1)
            {
                using (Steps.Suppress())
                {
                    foreach (var f in PolynomialRoots.Factor(num.Coefficients).Factors)
                    {
                        if (AlgebraicRoots.Of(f.Factor) is not { } found)
                        {
                            return power > 0 && !num.IsZero ? Plain(opaque: true) : throw new NotSupportedException(Unsupported);
                        }

                        roots.AddRange(found.Select(r => (new Point(r.Value, 0, 0), r.Multiplicity * f.Multiplicity)));
                    }
                }
            }

            return num.IsZero ? throw new NotSupportedException("The expression contains a factor that is identically zero.")
                : new(e, order, roots, null, false);
        }

        return power > 0 && Entire(e) ? Plain(opaque: true) : throw new NotSupportedException(Unsupported);
    }

    /// <summary>
    /// $e = s\,e^u + t$ with rational $s$, $t$ (<c>Argument</c> is $u$, <c>null</c> for a constant); <c>null</c> if $e$ is not of this form.
    /// </summary>
    private (Rational Scale, Expression? Argument, Rational Shift)? ScaledExponential(Expression e)
    {
        if (!e.DependsOn(_z))
        {
            return MeromorphicSeries.Constant(e) is { } constant && constant.IsLinear(out var p, out var q) && q.IsZero
                ? (Rational.Zero, null, p)
                : null;
        }

        switch (e)
        {
            case FunctionExpression { FunctionName: KnownFunctions.Exp } exp:
                return (Rational.One, exp.Argument, Rational.Zero);
            case NegateExpression n:
                return ScaledExponential(n.Operand) is var (s, u, t) ? (-s, u, -t) : null;
            case AddExpression a:
                return Combine(ScaledExponential(a.Left), ScaledExponential(a.Right), Rational.One);
            case SubtractExpression d:
                return Combine(ScaledExponential(d.Left), ScaledExponential(d.Right), -Rational.One);
            case MultiplyExpression m:
                var (left, right) = (ScaledExponential(m.Left), ScaledExponential(m.Right));
                return left is { Argument: null } l ? Times(right, l.Shift) : right is { Argument: null } r ? Times(left, r.Shift) : null;
            case DivideExpression q when q.GetType() == typeof(DivideExpression):
                return ScaledExponential(q.Right) is { Argument: null, Shift: var by } && !by.IsZero ? Times(ScaledExponential(q.Left), 1 / by) : null;
            default:
                return null;
        }

        static (Rational, Expression?, Rational)? Times((Rational Scale, Expression? Argument, Rational Shift)? x, Rational c) =>
            x is var (s, u, t) ? (c * s, u, c * t) : null;

        static (Rational, Expression?, Rational)? Combine((Rational Scale, Expression? Argument, Rational Shift)? x,
            (Rational Scale, Expression? Argument, Rational Shift)? y, Rational sign) =>
            x is var (s, u, t) && y is var (s2, u2, t2) && (u is null || u2 is null || u.Equals(u2))
                ? (s + sign * s2, u ?? u2, t + sign * t2)
                : null;
    }

    /// <summary>The zeros $z$ with $az + b = (\text{offset} + k\,\text{period})\pi$, times $i$ on the imaginary axis.</summary>
    private (Point Start, Point Step, Rational A)? Lattice(Expression u, Rational offset, Rational period, bool imaginary)
    {
        using (Steps.Suppress())
        {
            if (Antiderivatives.Quiet(() => u.Differentiate(_z)).Tidy() is not ConstantExpression { Value: var a } || a.IsZero
                || MeromorphicSeries.Constant(u.Substitute(_z, Expression.Constant(Rational.Zero)).Tidy()) is not { } b
                || !b.IsLinear(out var p, out var q))
            {
                return null;
            }

            var start = new Point(AlgebraicNumber.Of(-p / a), (imaginary ? -q : offset - q) / a, imaginary ? offset / a : 0);
            var step = new Point(AlgebraicNumber.Zero, imaginary ? 0 : period / a, imaginary ? period / a : 0);
            return (start, step, a);
        }
    }

    private static Rational Power(Rational a, int m) => Rational.Pow(a, m) / Enumerable.Range(1, m).Aggregate(Rational.One, (p, i) => p * i);

    /// <summary>The coefficients $c(m)$, $m = 1, \ldots, n$, times $i$ if asked.</summary>
    private static ComplexExpression[] Coefficients(int n, Func<int, Rational> c, bool times) =>
        [.. Enumerable.Range(1, n).Select(m =>
        {
            var (value, zero) = (Expression.Constant(c(m)), Expression.Constant(Rational.Zero));
            return times ? new ComplexExpression(zero, value) : new ComplexExpression(value, zero);
        })];

    /// <summary>$x = b^m$ for $x > 0$, $x \ne 1$, with a $b > 1$ that is not a perfect power.</summary>
    private static (Rational Base, int Exponent) PrimitivePower(Rational x)
    {
        var sign = 1;
        if (x < 1)
        {
            (x, sign) = (1 / x, -1);
        }

        var (p, q) = (x.Numerator, x.Denominator);
        if (p.GetBitLength() > 64 || q.GetBitLength() > 64)
        {
            throw new NotSupportedException("The constant in exp(u) - c is too large.");
        }

        for (var m = (int)p.GetBitLength(); m >= 2; m--)
        {
            if (Root(p, m) is { } u && Root(q, m) is { } v)
            {
                return (new Rational(u) / new Rational(v), sign * m);
            }
        }

        return (x, sign);

        static BigInteger? Root(BigInteger n, int m)
        {
            BigInteger low = 1, high = BigInteger.One << (int)(n.GetBitLength() / m + 1);
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                (low, high) = BigInteger.Pow(middle, m) <= n ? (middle, high) : (low, middle - 1);
            }

            return BigInteger.Pow(low, m) == n ? low : null;
        }
    }

    private bool Entire(Expression e) => e switch
    {
        ConstantExpression => true,
        VariableExpression v => v.Name == _z,
        AddExpression a => Entire(a.Left) && Entire(a.Right),
        SubtractExpression s => Entire(s.Left) && Entire(s.Right),
        MultiplyExpression m => Entire(m.Left) && Entire(m.Right),
        NegateExpression n => Entire(n.Operand),
        DivideExpression d => Entire(d.Left) && MeromorphicSeries.Constant(d.Right) is { IsZero: false },
        PowerExpression { Right: ConstantExpression { Value: var k } } p => k.IsInteger && !k.IsNegative && Entire(p.Left),
        FunctionExpression fn => fn.FunctionName.ToLowerInvariant() switch
        {
            "pi" => true,
            "exp" or "sin" or "cos" or "sinh" or "cosh" => Entire(fn.Argument),
            _ => false,
        },
        _ => false,
    };

    private static Exact DistanceSquared(Point z, ComplexOf<Rational> center)
    {
        var a = z.Algebraic;
        var result = new Exact();
        result.AddSquare(a.A - center.Re, a.B, a.D, z.PiReal, z.LogCoefficient, z.LogBase);
        result.AddSquare(a.C - center.Im, a.E, a.D, z.PiImaginary);
        return result;
    }

    /// <summary>The zeros of the denominator with $|z - c| \le \rho$ (and possibly some a little further out).</summary>
    private IEnumerable<Point> Candidates(ComplexOf<Rational> center, Rational radius)
    {
        var found = new HashSet<Point>();
        foreach (var factor in _denominator)
        {
            found.UnionWith(factor.Roots.Select(r => r.At));
            if (factor.Lattice is var (start, step))
            {
                // |k·step| ≤ ρ + |start - c| with π > 3
                var stepPi = Rational.Abs(step.PiReal) + Rational.Abs(step.PiImaginary);
                var offset = Rational.Abs(start.Algebraic.A - center.Re) + Rational.Abs(center.Im)
                    + (Rational.Abs(start.PiReal) + Rational.Abs(start.PiImaginary)) * new Rational(22, 7);
                // ln b is below the number of bits of b
                offset += Rational.Abs(start.LogCoefficient)
                    * new Rational(start.LogBase.Numerator.GetBitLength() + start.LogBase.Denominator.GetBitLength());
                var bound = Rational.Floor((radius + offset) / (3 * stepPi)) + 1;
                if (bound > MaxLatticePoints)
                {
                    throw new NotSupportedException("The circle contains too many singularities.");
                }

                for (var k = -(int)bound.Numerator; k <= (int)bound.Numerator; k++)
                {
                    found.Add(start with { PiReal = start.PiReal + k * step.PiReal, PiImaginary = start.PiImaginary + k * step.PiImaginary });
                }
            }
        }

        return found;
    }

    /// <summary>Order of the pole at $z$: at most 0 for a removable singularity.</summary>
    private (int Order, int Cancelled, bool Opaque) OrderAt(Point z)
    {
        var below = _denominator.Sum(f => f.Order(z));
        var above = _numerator.Sum(f => f.Order(z));
        return (below - above, above, _numerator.Any(f => f.Opaque));
    }

    /// <summary>The series at a real point $p + q\pi$, or <c>null</c> where the exact expansion is not available.</summary>
    private IReadOnlyList<Expression>? Series(Point z, int order)
    {
        if (!z.IsReal || !z.Algebraic.B.IsZero || !z.LogCoefficient.IsZero)
        {
            return null;
        }

        using (Steps.Suppress())
        {
            return ComplexAnalysis.LaurentCoefficients(_f, _z, z.Real, -order, -1);
        }
    }

    /// <summary>Order and residue at a zero of the denominator; <c>null</c> for a removable singularity.</summary>
    private (int Order, ComplexExpression Residue)? PoleAt(Point z)
    {
        var (order, cancelled, _) = OrderAt(z);
        var below = order + cancelled;
        if (Series(z, below) is { } series)
        {
            var first = Enumerable.Range(0, series.Count).FirstOrDefault(i => series[i] is not ConstantExpression { Value.IsZero: true }, -1);
            return first < 0 ? null : (below - first, ComplexExpression.FromReal(series[^1]));
        }

        if (order <= 0)
        {
            return null;
        }

        // an unfactored numerator may vanish at z as well, which lowers the order of the pole
        var zeros = _numerator.Any(f => f.Opaque) ? OpaqueZeros(z, order) : 0;
        if (zeros >= order)
        {
            return null;
        }

        if (order > MaxOrder)
        {
            throw new NotSupportedException($"Poles of order above {MaxOrder} are only supported at real points.");
        }

        // the Taylor series of the unfactored factors keeps their leading zeros, so the residue needs the length before cancelling
        using (Steps.Suppress())
        {
            return (order - zeros, ResidueFromTaylorSeries(z, order));
        }
    }

    /// <summary>Whether the residue is zero: proven by simplification, disproven by its value to 50 digits.</summary>
    /// <exception cref="NotSupportedException">If neither works, so that the point can be neither listed nor left out.</exception>
    private static bool IsZero(ComplexExpression residue, Point z)
    {
        // Simplify gives sin and cos at multiples of π their exact values
        var (re, im) = (residue.Real.Simplify().Tidy(), residue.Imaginary.Simplify().Tidy());
        if (re is ConstantExpression { Value.IsZero: true } && im is ConstantExpression { Value.IsZero: true })
        {
            return true;
        }

        // the absolute error of an evaluation is below 10^-50
        var context = EvaluationContext.Empty.WithDigits(50);
        var bound = 1 / Rational.Pow(10, 30);
        return Rational.Abs(re.Evaluate(context)) > bound || Rational.Abs(im.Evaluate(context)) > bound ? false
            : throw new NotSupportedException($"It cannot be decided whether {z.Real} + i·({z.Imaginary}) is a pole or removable.");
    }

    /// <summary>
    /// With $h = w^\mu g(w)$ for every factor $h$ (the multiplicity $\mu$ of its zero at $z$ is known, so $g(0) \ne 0$ needs no test),
    /// the residue at a pole of order $m$ is the coefficient of $w^{m-1}$ in $\prod g_{\text{numerator}} / \prod g_{\text{denominator}}$.
    /// </summary>
    private ComplexExpression ResidueFromTaylorSeries(Point z, int order)
    {
        var at = new ComplexExpression(z.Real, z.Imaginary);
        ComplexExpression[] Product(List<Factor> factors)
        {
            var zero = ComplexExpression.FromReal(Expression.Constant(Rational.Zero));
            var product = Enumerable.Repeat(zero, order).ToArray();
            product[0] = ComplexExpression.FromReal(Expression.Constant(Rational.One));
            foreach (var factor in factors)
            {
                var g = Cofactor(factor, z, at, order);
                for (var p = 0; p < factor.Power; p++)
                {
                    var next = Enumerable.Repeat(zero, order).ToArray();
                    for (var i = 0; i < order; i++)
                    {
                        for (var j = 0; i + j < order; j++)
                        {
                            next[i + j] = Plus(next[i + j], Times(product[i], g[j]));
                        }
                    }

                    product = next;
                }
            }

            return product;
        }

        var (top, bottom) = (Product(_numerator), Product(_denominator));
        var quotient = new ComplexExpression[order];
        for (var k = 0; k < order; k++)
        {
            var rest = top[k];
            for (var i = 1; i <= k; i++)
            {
                var term = Times(bottom[i], quotient[k - i]);
                rest = new((rest.Real - term.Real).Tidy(), (rest.Imaginary - term.Imaginary).Tidy());
            }

            quotient[k] = Divide(rest, bottom[0]);
        }

        return quotient[order - 1];
    }

    /// <summary>The first $n$ Taylor coefficients of $h(z + w)/w^\mu$ for the factor $h$ with a zero of order $\mu$ at $z$.</summary>
    private ComplexExpression[] Cofactor(Factor factor, Point z, ComplexExpression at, int n)
    {
        var multiplicity = factor.Order(z) / factor.Power;
        if (multiplicity > 0 && factor.Simple is { } simple)
        {
            return simple(factor.Index(z)!.Value, n);
        }

        var result = new ComplexExpression[n];
        var derivative = factor.Body;
        Rational factorial = 1;
        for (var m = 0; m < multiplicity + n; m++)
        {
            if (m > 0)
            {
                var previous = derivative;
                derivative = Antiderivatives.Quiet(() => previous.Differentiate(_z)).Tidy();
                factorial *= m;
            }

            if (m >= multiplicity)
            {
                var value = Value(derivative, at);
                var scale = Expression.Constant(1 / factorial);
                result[m - multiplicity] = new((scale * value.Real).Tidy(), (scale * value.Imaginary).Tidy());
            }
        }

        return result;
    }

    private static ComplexExpression Plus(ComplexExpression p, ComplexExpression q) =>
        new((p.Real + q.Real).Tidy(), (p.Imaginary + q.Imaginary).Tidy());

    private static ComplexExpression Times(ComplexExpression p, ComplexExpression q) =>
        new((p.Real * q.Real - p.Imaginary * q.Imaginary).Tidy(), (p.Real * q.Imaginary + p.Imaginary * q.Real).Tidy());

    private static ComplexExpression Divide(ComplexExpression p, ComplexExpression q)
    {
        var norm = (q.Real * q.Real + q.Imaginary * q.Imaginary).Tidy();
        return new(((p.Real * q.Real + p.Imaginary * q.Imaginary) / norm).Tidy(),
            ((p.Imaginary * q.Real - p.Real * q.Imaginary) / norm).Tidy());
    }

    /// <summary>The value of an entire elementary expression (or a quotient of them) at $x + iy$.</summary>
    private ComplexExpression Value(Expression e, ComplexExpression at)
    {
        static ComplexExpression Make(Expression re, Expression im) => new(re.Tidy(), im.Tidy());
        switch (e)
        {
            case VariableExpression v when v.Name == _z:
                return at;
            case AddExpression a:
                var (l, r) = (Value(a.Left, at), Value(a.Right, at));
                return Make(l.Real + r.Real, l.Imaginary + r.Imaginary);
            case SubtractExpression s:
                var (m, n) = (Value(s.Left, at), Value(s.Right, at));
                return Make(m.Real - n.Real, m.Imaginary - n.Imaginary);
            case NegateExpression g:
                var o = Value(g.Operand, at);
                return Make(-o.Real, -o.Imaginary);
            case MultiplyExpression p:
                var (x, y) = (Value(p.Left, at), Value(p.Right, at));
                return Make(x.Real * y.Real - x.Imaginary * y.Imaginary, x.Real * y.Imaginary + x.Imaginary * y.Real);
            case DivideExpression d when d.GetType() == typeof(DivideExpression):
                return Divide(Value(d.Left, at), Value(d.Right, at));
            case PowerExpression { Right: ConstantExpression { Value: var k } } w when k.IsInteger && !k.IsNegative && k <= 16:
                var b = Value(w.Left, at);
                var result = ComplexExpression.FromReal(Expression.Constant(Rational.One));
                for (var i = 0; i < (int)k.Numerator; i++)
                {
                    result = Make(result.Real * b.Real - result.Imaginary * b.Imaginary, result.Real * b.Imaginary + result.Imaginary * b.Real);
                }

                return result;
            case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression) && e.DependsOn(_z):
                var u = Value(fn.Argument, at);
                var (re, im) = (u.Real, u.Imaginary);
                Expression Sinh(Expression t) => Expression.Function("sinh", t);
                Expression Cosh(Expression t) => Expression.Function("cosh", t);
                return fn.FunctionName.ToLowerInvariant() switch
                {
                    "exp" => Make(Expression.Exp(re) * Expression.Cos(im), Expression.Exp(re) * Expression.Sin(im)),
                    "sin" => Make(Expression.Sin(re) * Cosh(im), Expression.Cos(re) * Sinh(im)),
                    "cos" => Make(Expression.Cos(re) * Cosh(im), -(Expression.Sin(re) * Sinh(im))),
                    "sinh" => Make(Sinh(re) * Expression.Cos(im), Cosh(re) * Expression.Sin(im)),
                    "cosh" => Make(Cosh(re) * Expression.Cos(im), Sinh(re) * Expression.Sin(im)),
                    _ => throw new NotSupportedException(Unsupported),
                };
            default:
                return e.DependsOn(_z) ? throw new NotSupportedException(Unsupported) : ComplexExpression.FromReal(e);
        }
    }

    /// <summary>The poles inside $|z - c| \lt \rho$, nearest first.</summary>
    /// <exception cref="ArgumentException">If a singularity lies on the circle.</exception>
    public IReadOnlyList<ComplexAnalysis.ResidueCalculus.PoleResidue> Inside(ComplexOf<Rational> center, Rational radius)
    {
        var limit = new Exact();
        limit.Add(radius * radius, 1, 0);
        var inside = new List<(Point At, Exact Distance)>();
        foreach (var z in Candidates(center, radius))
        {
            var distance = DistanceSquared(z, center);
            var side = distance.CompareTo(limit);
            if (side == 0)
            {
                throw new ArgumentException($"The singularity {z.Real} + i·({z.Imaginary}) lies on the circle.");
            }

            if (side < 0)
            {
                inside.Add((z, distance));
            }
        }

        inside.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var poles = new List<ComplexAnalysis.ResidueCalculus.PoleResidue>();
        foreach (var (z, _) in inside)
        {
            if (PoleAt(z) is var (order, residue))
            {
                poles.Add(new(new ComplexExpression(z.Real, z.Imaginary), order, residue));
                Steps.AddFormula($"Pole of order {order} inside the circle",
                    $"\\operatorname{{Res}}_{{{_z} = {z.Real.ToLatex()} + i({z.Imaginary.ToLatex()})}} = {residue.Real.ToLatex()} + i({residue.Imaginary.ToLatex()})", "residue");
            }
        }

        return poles;
    }

    /// <summary>Distance from $c$ to the nearest non-removable singularity; <c>null</c> for an entire function.</summary>
    /// <exception cref="ArgumentException">If $c$ is a pole.</exception>
    public Expression? Radius(ComplexOf<Rational> center)
    {
        if (_denominator.All(f => f.Roots.Count == 0 && f.Lattice is null))
        {
            return null;
        }

        for (Rational radius = 1; radius <= 1024; radius *= 2)
        {
            var limit = new Exact();
            limit.Add(radius * radius, 1, 0);
            foreach (var (z, distance) in Candidates(center, radius)
                .Select(z => (z, Distance: DistanceSquared(z, center)))
                .Where(p => p.Distance.CompareTo(limit) <= 0)
                .OrderBy(p => p.Distance, Comparer<Exact>.Create(static (a, b) => a.CompareTo(b))))
            {
                if (IsRemovable(z))
                {
                    continue;
                }

                if (distance.CompareTo(new Exact()) == 0)
                {
                    throw new ArgumentException("The centre is a pole of the function.");
                }

                Expression dx = z.Real - Expression.Constant(center.Re), dy = z.Imaginary - Expression.Constant(center.Im);
                dx = dx.Tidy();
                dy = dy.Tidy();
                return dy is ConstantExpression { Value.IsZero: true } ? Expression.Abs(dx).Tidy()
                    : dx is ConstantExpression { Value.IsZero: true } ? Expression.Abs(dy).Tidy()
                    : Expression.Sqrt((dx * dx + dy * dy).Tidy()).Tidy();
            }
        }

        // finitely many roots, all of them removable
        return _denominator.All(f => f.Lattice is null && f.Roots.All(r => IsRemovable(r.At)))
            ? null
            : throw new NotSupportedException("No singularity within distance 1024 of the centre.");

        bool IsRemovable(Point z)
        {
            var (order, cancelled, opaque) = OrderAt(z);
            if (Series(z, order + cancelled) is { } series)
            {
                return series.All(c => c is ConstantExpression { Value.IsZero: true });
            }

            // an unfactored numerator may vanish there as well
            return order <= 0 || (opaque && OpaqueZeros(z, order) >= order);
        }
    }

    /// <summary>The order of the zero at $z$ of the numerator factors with unknown zeros, counted up to <paramref name="limit"/>.</summary>
    /// <exception cref="NotSupportedException">If a value can be neither simplified to zero nor told apart from it.</exception>
    private int OpaqueZeros(Point z, int limit)
    {
        var found = 0;
        using (Steps.Suppress())
        {
            foreach (var factor in _numerator.Where(f => f.Opaque))
            {
                for (var derivative = factor.Body; found < limit && Vanishes(derivative, z); derivative = derivative.Differentiate(_z).Simplify())
                {
                    found += factor.Power;
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Whether an entire factor is zero at $z$: polynomials with rational coefficients are decided in the number field of $z$, or by
    /// the transcendence of $\pi$; other factors are evaluated exactly and passed to <see cref="IsZero"/>.
    /// </summary>
    private bool Vanishes(Expression e, Point z)
    {
        if (RationalFunctions.TryParse(e, _z, out var num, out var den) && den.Degree == 0)
        {
            if (num.IsZero)
            {
                return true;
            }

            // an algebraic number plus a rational multiple of π or iπ is transcendental
            if (z.LogCoefficient.IsZero && !(z.PiReal.IsZero && z.PiImaginary.IsZero))
            {
                return false;
            }

            if (z.LogCoefficient.IsZero)
            {
                var value = AlgebraicNumber.Zero;
                for (var i = num.Degree; i >= 0; i--)
                {
                    value = value * z.Algebraic + num.Coefficients[i];
                }

                return value.IsZero;
            }
        }

        return IsZero(Value(e, new ComplexExpression(z.Real, z.Imaginary)), z);
    }
}
