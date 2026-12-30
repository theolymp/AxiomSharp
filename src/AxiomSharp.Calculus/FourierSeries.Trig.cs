using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public sealed partial class FourierSeriesResult
{
    /// <summary>
    /// A term $c\,x^me^{ax}$, $c\,x^me^{ax}\cos(bx+d)$ or $c\,x^me^{ax}\sin(bx+d)$ (<see cref="Trig"/> <c>null</c>, <c>cos</c>, <c>sin</c>).
    /// </summary>
    internal readonly record struct TrigTerm(Expression C, int M, string? Trig, Expression B, Expression D, Expression A);

    private List<(FourierPiece Piece, List<TrigTerm> Terms)>? _trigTerms;

    /// <summary>
    /// The indices $n \ge 1$ at which the frequency $n\pi/L$ equals a frequency $|b|$ of a term without exponential factor. There the general formulas
    /// <see cref="An"/> and <see cref="Bn"/> divide by zero and do not hold; <see cref="A"/> and <see cref="B"/> integrate these
    /// terms separately.
    /// </summary>
    public IReadOnlyList<int> ResonantIndices { get; private set; } = [];

    /// <summary><see cref="An"/> if it holds for every $n \ge 1$, else <c>null</c>.</summary>
    internal Expression? UniformAn => ResonantIndices.Count == 0 ? An : null;

    /// <summary><see cref="Bn"/> if it holds for every $n \ge 1$, else <c>null</c>.</summary>
    internal Expression? UniformBn => ResonantIndices.Count == 0 ? Bn : null;

    /// <summary>Writes every piece as a sum of <see cref="TrigTerm"/>s and finds the resonant indices; <c>false</c> if not possible.</summary>
    private bool TryTrigTerms()
    {
        var result = new List<(FourierPiece, List<TrigTerm>)>();
        var resonant = new SortedSet<int>();
        foreach (var piece in _pieces)
        {
            var terms = new List<TrigTerm>();
            foreach (var term in Summands(piece.Function.TrigReduce().Tidy()))
            {
                if (!TryParseTrigTerm(term, Variable, out var parsed))
                {
                    return false;
                }

                var (_, _, trig, b, _, a) = parsed;
                // with a != 0 the denominators a^2 + omega^2 never vanish: only a pure frequency can be resonant
                if (trig is not null && (PolynomialSystems.IsZero(a) ? !AddResonance(b, resonant) : !IsSurelyNonzero(a)))
                {
                    return false;
                }

                terms.Add(parsed);
            }

            result.Add((piece, terms));
        }

        _trigTerms = result;
        ResonantIndices = [.. resonant];
        return true;
    }

    /// <summary>
    /// Reads a product $c\,x^me^{ax}$, possibly times one $\sin(bx+d)$ or $\cos(bx+d)$, in <paramref name="variable"/>.
    /// </summary>
    internal static bool TryParseTrigTerm(Expression term, string variable, out TrigTerm result)
    {
        result = default;
        Expression c = One, a = Zero, b = Zero, d = Zero;
        int m = 0;
        string? trig = null;
        bool Factor(Expression e, bool inverse)
        {
            if (!e.DependsOn(variable))
            {
                c = inverse ? c / e : c * e;
                return true;
            }

            if (inverse)
            {
                return false;
            }

            switch (e)
            {
                case MultiplyExpression mul:
                    return Factor(mul.Left, false) && Factor(mul.Right, false);
                case DivideExpression div:
                    return Factor(div.Left, false) && Factor(div.Right, true);
                case NegateExpression neg:
                    c = -c;
                    return Factor(neg.Operand, false);
                case VariableExpression:
                    m++;
                    return true;
                case PowerExpression { Base: VariableExpression, Exponent: ConstantExpression { Value: var k } }
                    when k.IsInteger && !k.IsNegative && k < 64:
                    m += (int)k.Numerator;
                    return true;
                case FunctionExpression { FunctionName: KnownFunctions.Exp } exp when exp.GetType() == typeof(FunctionExpression):
                    if (PolynomialSystems.CoefficientList(PolynomialSystems.Normal(exp.Argument), variable) is not { Count: <= 2 } al
                        || al.Any(x => x.DependsOn(variable)))
                    {
                        return false;
                    }

                    if (al.Count == 2)
                    {
                        a = (a + al[1]).Tidy();
                    }

                    if (al.Count >= 1 && !PolynomialSystems.IsZero(al[0]))
                    {
                        c *= Expression.Exp(al[0]);
                    }

                    return true;
                case FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } f when f.GetType() == typeof(FunctionExpression) && trig is null:
                    if (PolynomialSystems.CoefficientList(PolynomialSystems.Normal(f.Argument), variable) is not { Count: 2 } cl
                        || cl.Any(x => x.DependsOn(variable)))
                    {
                        return false;
                    }

                    (trig, b, d) = (f.FunctionName, cl[1].Tidy(), cl[0].Tidy());
                    return true;
                default:
                    return false;
            }
        }

        if (!Factor(term, false))
        {
            return false;
        }

        result = new TrigTerm(c.Tidy(), m, trig, b, d, a);
        return true;
    }

    /// <summary>A rate with letters (generic) or a constant that is clearly not zero.</summary>
    internal static bool IsSurelyNonzero(Expression a)
        => !a.GetVariables().IsEmpty || PolynomialSystems.Normal(a) is ConstantExpression
            || (LimitAlgebra.Approximate(a) is { } value && Rational.Abs(value) > new Rational(1, 1_000_000_000));

    /// <summary>Adds $n = |b|/\kappa$ if it is an integer; <c>false</c> if that cannot be decided.</summary>
    private bool AddResonance(Expression b, SortedSet<int> resonant)
    {
        var ratio = (b / _kappa).Tidy();
        if (PolynomialSystems.Normal(ratio) is ConstantExpression { Value: var r })
        {
            var abs = Rational.Abs(r);
            if (abs.IsInteger && !abs.IsZero && abs < 100_000)
            {
                resonant.Add((int)abs.Numerator);
            }

            return !abs.IsZero;
        }

        // an irrational ratio is no integer if it stays clearly away from one
        return LimitAlgebra.Approximate(ratio) is { } value
            && Rational.Abs(value - Rational.Floor(value + new Rational(1, 2))) > new Rational(1, 1_000_000_000);
    }

    /// <summary>
    /// $\int_\alpha^\beta f\cos kx\,dx$ (or $\sin$) over all pieces divided by $L$: the product-to-sum identities turn each term
    /// into $\int x^m\{\cos,\sin\}(\omega x \pm d)\,dx$ with $\omega = k \pm b$, and
    /// $\int x^m e^{i\omega x}dx = -e^{i\omega x}\sum_{j=0}^{m}\frac{m!}{(m-j)!}\frac{i^{j+1}x^{m-j}}{\omega^{j+1}}$ for
    /// $\omega \ne 0$, $x^{m+1}/(m+1)$ for $\omega = 0$ (only at a resonant $n$). With a factor $e^{ax}$, $a \ne 0$,
    /// $\lambda = a + i\omega$ takes the place of $i\omega$ and $\frac1{\lambda^{j+1}} = \frac{(a - i\omega)^{j+1}}{(a^2+\omega^2)^{j+1}}$.
    /// </summary>
    private Expression TrigProductIntegral(bool cosine, Expression n)
    {
        var k = (_kappa * n).Tidy();
        var half = Expression.Constant(new Rational(1, 2));
        Expression total = Zero;
        foreach (var (piece, terms) in _trigTerms!)
        {
            foreach (var t in terms)
            {
                // (weight, is it a sine, sign of bx + d)
                (int Weight, bool Sine, int Sigma)[] parts = (t.Trig, cosine) switch
                {
                    (null, _) => [(2, !cosine, 0)],
                    ("cos", true) => [(1, false, -1), (1, false, 1)],
                    ("sin", true) => [(1, true, 1), (-1, true, -1)],
                    ("cos", false) => [(1, true, 1), (1, true, -1)],
                    _ => [(1, false, -1), (-1, false, 1)],
                };

                foreach (var (weight, sine, sigma) in parts)
                {
                    var omega = sigma == 0 ? k : sigma > 0 ? (k + t.B).Tidy() : (k - t.B).Tidy();
                    var value = Primitive(t, sine, sigma, piece.To, n, omega) - Primitive(t, sine, sigma, piece.From, n, omega);
                    total += Expression.Constant(weight) * half * t.C * value;
                }
            }
        }

        return (One / HalfPeriod) * total;
    }

    /// <summary>An antiderivative of $x^m\{\cos,\sin\}(\omega x + \sigma d)$ at a bound.</summary>
    private Expression Primitive(TrigTerm t, bool sine, int sigma, Expression bound, Expression n, Expression omega)
    {
        var x = bound.Tidy();
        var shift = sigma == 0 ? Zero : sigma > 0 ? t.D : (-t.D).Tidy();
        var exponential = !PolynomialSystems.IsZero(t.A);
        if (!exponential && PolynomialSystems.IsZero(omega))
        {
            var constant = sine ? Expression.Sin(shift) : Expression.Cos(shift);
            return constant * Pow(x, t.M + 1) / Expression.Constant(t.M + 1);
        }

        // theta = kx + sigma (bx + d)
        var (s, c) = TrigAt(bound, n);
        if (sigma != 0)
        {
            var u = ((sigma > 0 ? t.B * x : -(t.B * x)) + shift).Tidy();
            var (su, cu) = (Expression.Sin(u), Expression.Cos(u));
            (s, c) = (s * cu + c * su, c * cu - s * su);
        }

        Expression sum = Zero;
        if (exponential)
        {
            var denominator = (t.A * t.A + omega * omega).Tidy();
            for (int j = 0; j <= t.M; j++)
            {
                var (u, v) = ConjugatePower(t.A, omega, j + 1);
                var part = sine ? c * v + s * u : c * u - s * v;
                sum += Expression.Constant((j % 2 == 0 ? 1 : -1) * Falling(t.M, j)) * Pow(x, t.M - j) * part / Pow(denominator, j + 1);
            }

            var exponent = (t.A * x).Tidy();
            return (exponent.IsZero ? One : Expression.Exp(exponent)) * sum;
        }

        for (int j = 0; j <= t.M; j++)
        {
            // -i^{j+1} e^{i theta}: real part for the cosine integral, imaginary part for the sine integral
            var trig = (j % 4, sine) switch
            {
                (0, false) => s,
                (0, true) => -c,
                (1, false) => c,
                (1, true) => s,
                (2, false) => -s,
                (2, true) => c,
                (3, false) => -c,
                _ => -s,
            };
            sum += Expression.Constant(Falling(t.M, j)) * Pow(x, t.M - j) * trig / Pow(omega, j + 1);
        }

        return sum;
    }
}
