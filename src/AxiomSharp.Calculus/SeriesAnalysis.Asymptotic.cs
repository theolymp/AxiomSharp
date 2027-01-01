using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class SeriesAnalysis
{
    // the decision from one common expansion of the whole term; the reason says why there is none
    private static (SeriesTestResult? Result, string Reason) ByExpansion(Expression term, string n)
    {
        var expansion = new AsymptoticTerm.Expander(n);
        if (expansion.Expand(term) is not { } a)
        {
            return (null, expansion.Reason);
        }

        // a_n = h_n + (-1)^n g_n; terms c n^{-e} (ln n)^k with e <= 1 in h, or e <= 0 in g, make the series diverge
        var growing = a.Terms.Where(t => !t.Key.Alternating && t.Key.Exponent <= 1).ToList();
        var oscillating = a.Terms.Where(t => t.Key.Alternating && t.Key.Exponent <= 0).ToList();
        var form = $"a_n = {a.ToLatex()}";
        const string test = "asymptotic expansion";
        if (oscillating.Count > 0)
        {
            Steps.AddFormula("Asymptotic expansion: the terms do not tend to 0", form, test);
            return (new(Convergence.Divergent, false, (ConvergenceTest.AsymptoticExpansion, test)), "");
        }

        if (growing.Count > 0)
        {
            Steps.AddFormula("Asymptotic expansion: a part which does not alternate decays no faster than 1/n", form, test);
            return (new(Convergence.Divergent, false, (ConvergenceTest.AsymptoticExpansion, test)), "");
        }

        if (a.Error <= 1)
        {
            return (null, "the expansion is not known beyond the order 1/n");
        }

        // what is left: alternating terms (-1)^n n^{-e} ln^k n with 0 < e (Leibniz) and an absolutely convergent rest
        var absolute = !a.Terms.Keys.Any(k => k.Exponent <= 1);
        Steps.AddFormula(absolute
            ? "Asymptotic expansion: every term decays faster than 1/n"
            : "Asymptotic expansion: the slow terms alternate and decrease (Leibniz), the rest converges absolutely", form, test);
        return (new(Convergence.Convergent, absolute, (ConvergenceTest.AsymptoticExpansion, test)), "");
    }

    /// <summary>$\sum c\,n^{-e}(\ln n)^k(-1)^{an} + O(n^{-E})$ up to powers of $\ln n$, with rational $c$ and $e$.</summary>
    private sealed record AsymptoticTerm(Dictionary<(Rational Exponent, int Log, bool Alternating), Rational> Terms, Rational Error)
    {
        private static readonly Rational Exact = 1_000_000;
        private const int Span = 10, MaxTerms = 600, MaxOrder = 40;

        private Rational Low => Terms.Count == 0 ? Error : Terms.Keys.Min(k => k.Exponent);

        private static AsymptoticTerm Create(IEnumerable<KeyValuePair<(Rational Exponent, int Log, bool Alternating), Rational>> terms, Rational error)
        {
            var sum = new Dictionary<(Rational Exponent, int Log, bool Alternating), Rational>();
            foreach (var (key, value) in terms)
            {
                sum[key] = sum.TryGetValue(key, out var old) ? old + value : value;
            }

            var kept = sum.Where(t => !t.Value.IsZero && t.Key.Exponent < error).ToList();
            // only the first Span orders are kept; what is cut goes into the error
            if (kept.Count > 0 && kept.Min(t => t.Key.Exponent) + Span is var cut && kept.Any(t => t.Key.Exponent >= cut))
            {
                error = Rational.Min(error, cut);
                kept = [.. kept.Where(t => t.Key.Exponent < cut)];
            }

            return new(kept.ToDictionary(), error);
        }

        private static AsymptoticTerm Single(Rational c, Rational exponent, int log = 0, bool alternating = false)
            => Create([new((exponent, log, alternating), c)], Exact);

        private static AsymptoticTerm Add(AsymptoticTerm a, AsymptoticTerm b) => Create(a.Terms.Concat(b.Terms), Rational.Min(a.Error, b.Error));

        private AsymptoticTerm Scale(Rational c) => Create(Terms.Select(t => KeyValuePair.Create(t.Key, c * t.Value)), Error);

        private static AsymptoticTerm Multiply(AsymptoticTerm a, AsymptoticTerm b)
            => Create(a.Terms.SelectMany(x => b.Terms.Select(y => KeyValuePair.Create(
                (x.Key.Exponent + y.Key.Exponent, x.Key.Log + y.Key.Log, x.Key.Alternating ^ y.Key.Alternating), x.Value * y.Value))),
                Rational.Min(Exact, Rational.Min(a.Error + b.Low, b.Error + a.Low)));

        // Σ coefficient(j) u^j for u -> 0
        private static AsymptoticTerm? Compose(AsymptoticTerm u, Func<int, Rational> coefficient)
        {
            var low = u.Low;
            if (low <= 0)
            {
                return null;
            }

            var order = Rational.Ceiling(Span / low).Numerator is var needed && needed < MaxOrder ? (int)needed : MaxOrder;
            var (result, power) = (Single(coefficient(0), 0), Single(1, 0));
            var exact = u.Terms.Count == 0 && u.Error >= Exact;
            for (int j = 1; j <= order && !exact; j++)
            {
                power = Multiply(power, u);
                if (power.Terms.Count > MaxTerms)
                {
                    return null;
                }

                result = Add(result, power.Scale(coefficient(j)));
            }

            return exact ? result : Create(result.Terms, Rational.Min(result.Error, (order + 1) * low));
        }

        // the single largest term c n^{-e} (-1)^{an} and u with this = that term times (1 + u)
        private (Rational C, Rational Exponent, bool Alternating, AsymptoticTerm U)? Lead()
        {
            var low = Low;
            var leading = Terms.Where(t => t.Key.Exponent == low).ToList();
            if (leading is not [var (key, c)] || key.Log != 0)
            {
                return null;
            }

            var u = Create(Terms.Where(t => t.Key != key).Select(t => KeyValuePair.Create(
                (t.Key.Exponent - low, t.Key.Log, t.Key.Alternating ^ key.Alternating), t.Value / c)),
                Error >= Exact ? Exact : Error - low);
            return (c, low, key.Alternating, u);
        }

        public string ToLatex()
        {
            var shown = Terms.OrderBy(t => t.Key.Exponent).ThenByDescending(t => t.Key.Log).Take(4).Select(t =>
                $"{LatexFormatter.Format(t.Value)}{(t.Key.Alternating ? " (-1)^n" : "")}{(t.Key.Exponent.IsZero ? "" : $" n^{{{LatexFormatter.Format(-t.Key.Exponent)}}}")}{(t.Key.Log == 0 ? "" : $" \\ln^{{{t.Key.Log}}} n")}");
            var error = Error >= Exact ? "" : $" + O(n^{{{LatexFormatter.Format(-Error)}}})";
            return (Terms.Count == 0 ? "0" : string.Join(" + ", shown)) + (Terms.Count > 4 ? " + \\dots" : "") + error;
        }

        public sealed class Expander(string n)
        {
            public string Reason { get; private set; } = "";

            private AsymptoticTerm? Fail(string reason)
            {
                Reason = Reason.Length == 0 ? reason : Reason;
                return null;
            }

            public AsymptoticTerm? Expand(Expression e)
            {
                switch (e)
                {
                    case ConstantExpression c:
                        return Single(c.Value, 0);
                    case VariableExpression v:
                        return v.Name == n ? Single(1, -1) : Fail($"the term contains the letter {v.Name}");
                    case AddExpression a when a.GetType() == typeof(AddExpression):
                        return Expand(a.Left) is { } x && Expand(a.Right) is { } y ? Add(x, y) : null;
                    case SubtractExpression s when s.GetType() == typeof(SubtractExpression):
                        return Expand(s.Left) is { } p && Expand(s.Right) is { } q ? Add(p, q.Scale(Rational.NegativeOne)) : null;
                    case NegateExpression g:
                        return Expand(g.Operand)?.Scale(Rational.NegativeOne);
                    case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                        return Expand(m.Left) is { } f && Expand(m.Right) is { } h ? Multiply(f, h) : null;
                    case DivideExpression d when d.GetType() == typeof(DivideExpression):
                        return Expand(d.Left) is { } top && Expand(d.Right) is { } bottom && Power(bottom, Rational.NegativeOne) is { } r ? Multiply(top, r) : null;
                    case PowerExpression { Left: ConstantExpression { Value: var c }, Right: var k } when c.IsNegative && IsIntegerLinear(k, n, out var a1, out var b1):
                        return c == Rational.NegativeOne
                            ? Single(b1.IsEven ? 1 : -1, 0, 0, !a1.IsEven)
                            : Fail("a geometric factor");
                    case PowerExpression { Right: ConstantExpression { Value: var k } } w:
                        return Expand(w.Left) is { } basis ? Power(basis, k) : null;
                    case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                        return Function(fn.FunctionName.ToLowerInvariant(), fn.Argument);
                    default:
                        return Fail("the term has no expansion in powers of n and ln n");
                }
            }

            private AsymptoticTerm? Power(AsymptoticTerm s, Rational k)
            {
                if (k.IsZero)
                {
                    return Single(1, 0);
                }

                if (s.Lead() is not var (c, exponent, alternating, u))
                {
                    return Fail("a power or quotient of a sum without a single largest term (or one which cancels beyond the computed order)");
                }

                Rational factor;
                if (k.IsInteger && Rational.Abs(k) <= 32)
                {
                    factor = Rational.Pow(c, (int)k.Numerator);
                }
                else if (!alternating && c.IsPositive && Rational.Abs(k.Numerator) <= 32 && k.Denominator <= 32
                    && RationalMath.Root(c, (int)k.Denominator) is var root && Rational.Pow(root, (int)k.Denominator) == c)
                {
                    factor = Rational.Pow(root, (int)k.Numerator);
                }
                else
                {
                    return Fail("an irrational coefficient");
                }

                var binomials = new List<Rational> { 1 };
                for (int j = 1; j <= MaxOrder; j++)
                {
                    binomials.Add(binomials[j - 1] * (k - j + 1) / j);
                }

                var odd = alternating && k.IsInteger && !k.Numerator.IsEven;
                return Compose(u, j => binomials[j]) is { } series
                    ? Multiply(Single(factor, exponent * k, 0, odd), series)
                    : Fail("the expansion needs too many terms");
            }

            private AsymptoticTerm? Function(string name, Expression argument)
            {
                if (Expand(argument) is not { } s)
                {
                    return null;
                }

                if (name == "sqrt")
                {
                    return Power(s, new Rational(1, 2));
                }

                if (name == "ln")
                {
                    return s.Lead() is var (c, exponent, alternating, u) && c.IsOne && !alternating
                        && Compose(u, j => j == 0 ? Rational.Zero : new Rational(j % 2 == 0 ? -1 : 1, j)) is { } log
                        ? Add(Single(-exponent, 0, 1), log)
                        : Fail("a logarithm of something whose largest term is not a power of n");
                }

                // even and odd Taylor series at 0 with rational coefficients
                static Rational Reciprocal(int j) => Enumerable.Range(1, j).Aggregate(Rational.One, (f, i) => f / i);
                Func<int, Rational>? taylor = name switch
                {
                    "exp" => Reciprocal,
                    "sin" => j => j % 2 == 0 ? 0 : (j % 4 == 1 ? 1 : -1) * Reciprocal(j),
                    "cos" => j => j % 2 == 1 ? 0 : (j % 4 == 0 ? 1 : -1) * Reciprocal(j),
                    "sinh" => j => j % 2 == 0 ? 0 : Reciprocal(j),
                    "cosh" => j => j % 2 == 1 ? 0 : Reciprocal(j),
                    "atan" or "arctan" => j => j % 2 == 0 ? 0 : new Rational(j % 4 == 1 ? 1 : -1, j),
                    "tan" or "tanh" => null,
                    _ => null,
                };
                if (name is "tan" or "tanh")
                {
                    var (sine, cosine) = name == "tan" ? ("sin", "cos") : ("sinh", "cosh");
                    return Function(sine, argument) is { } top && Function(cosine, argument) is { } bottom && Power(bottom, Rational.NegativeOne) is { } r
                        ? Multiply(top, r) : null;
                }

                return taylor is null ? Fail($"no expansion for the function {name}")
                    : Compose(s, taylor) ?? Fail($"the argument of {name} does not tend to 0");
            }
        }
    }
}
