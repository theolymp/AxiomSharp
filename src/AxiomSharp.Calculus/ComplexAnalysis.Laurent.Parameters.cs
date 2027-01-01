using System.Collections.Immutable;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

using Poly = MultivariatePolynomial<Rational>;

public static partial class ComplexAnalysis
{
    /// <summary>
    /// A Laurent series $\sum_n c_n (z - z_0)^n$ whose centre and coefficients contain letters. It converges in the punctured disk around $z_0$ that
    /// reaches to the nearest other pole.
    /// </summary>
    /// <param name="Center">$z_0$.</param>
    /// <param name="PoleOrder">The order of the pole at $z_0$ for general values of the letters (0: no pole); it is lower where the numerator vanishes, too.</param>
    /// <param name="MinPower">Lowest power computed.</param>
    /// <param name="MaxPower">Highest power computed.</param>
    /// <param name="Terms">The non-zero terms in increasing order of the power.</param>
    public sealed partial record ParametricLaurentSeries(ComplexExpression Center, int PoleOrder, int MinPower, int MaxPower, ImmutableArray<LaurentTerm> Terms)
    {
        /// <summary>
        /// The distances from $z_0$ to the other poles, for general values of the letters: the radius of convergence of the punctured
        /// disk is their minimum. Empty if there is no other pole (the series converges everywhere), <c>null</c> if the poles are not
        /// determined (an irreducible factor of degree three or more, or a quadratic one whose roots depend on signs of the letters).
        /// </summary>
        public ImmutableArray<Expression>? PoleDistances { get; init; }

        /// <summary>
        /// The radius of convergence (outer radius of the punctured disk) if it is a single expression: only one distance in
        /// <see cref="PoleDistances"/>, or only rational ones. <c>null</c> if it is infinite, not determined or a minimum of
        /// several expressions with letters.
        /// </summary>
        public Expression? OuterRadius => PoleDistances is not { Length: > 0 } d ? null
            : d.Length == 1 ? d[0]
            : d.All(e => e is ConstantExpression) ? d.MinBy(e => ((ConstantExpression)e).Value)
            : null;

        /// <summary>The coefficient $c_n$.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The power was not computed.</exception>
        public ComplexExpression Coefficient(int n)
        {
            if (n > MaxPower || n < MinPower && n >= -PoleOrder)
            {
                throw new ArgumentOutOfRangeException(nameof(n), "The power was not computed.");
            }

            return Terms.FirstOrDefault(t => t.Power == n)?.Coefficient ?? ComplexExpression.FromReal(Expression.Constant(Rational.Zero));
        }

        /// <summary>The truncated series as an expression in <paramref name="z"/> (with the variable <c>i</c> as imaginary unit).</summary>
        public Expression ToExpression(Expression z)
        {
            static Expression Join(ComplexExpression c) => c.Imaginary.IsZero ? c.Real : c.Real.IsZero ? c.Imaginary * Expression.Variable("i") : c.Real + c.Imaginary * Expression.Variable("i");
            var w = (z - Join(Center)).Tidy();
            return Terms.Aggregate((Expression)Expression.Constant(Rational.Zero),
                (sum, t) => sum + (t.Power == 0 ? Join(t.Coefficient) : Join(t.Coefficient) * Expression.Pow(w, Expression.Constant(t.Power)))).Tidy();
        }

        internal ParametricLaurentSeries Map(Func<Expression, Expression> f) => this with
        {
            Center = new(f(Center.Real), f(Center.Imaginary)),
            PoleDistances = PoleDistances is { } distances ? [.. distances.Select(d => f(d).Tidy())] : null,
            Terms = [.. Terms.Select(t => t with { Coefficient = new(f(t.Coefficient.Real), f(t.Coefficient.Imaginary)) }).Where(t => !(t.Coefficient.Real.IsZero && t.Coefficient.Imaginary.IsZero))],
        };
    }

    /// <summary>
    /// The Laurent series around $z_0$ of a rational function whose coefficients, like $z_0$, contain real letters, square roots and the variable <c>i</c> as
    /// imaginary unit, one series per case: $\frac{1}{z(z - a)}$ has a simple pole at 0 for $a \ne 0$ and a double one for $a = 0$.
    /// </summary>
    /// <remarks>
    /// With $w = z - z_0$ let $f = \frac{p_0 + p_1 w + \dots}{q_0 + q_1 w + \dots}$. If $q_k$ is the first coefficient of the denominator that is not 0, then
    /// $f = w^{-k}\sum_n s_n w^n$ with $s_n = \frac{1}{q_k}\left(p_n - \sum_{j=1}^{n} q_{k+j}\,s_{n-j}\right)$. Every $q_k$ that the letters can make 0 gives a case.
    /// </remarks>
    /// <param name="f">The function.</param>
    /// <param name="z">Its variable.</param>
    /// <param name="center">$z_0$, for example <c>a</c> or <c>i * a</c>.</param>
    /// <param name="minPower">Lowest power computed.</param>
    /// <param name="maxPower">Highest power computed.</param>
    /// <exception cref="NotSupportedException"><paramref name="f"/> is not a rational function of <paramref name="z"/>.</exception>
    public static ParameterCases<ParametricLaurentSeries> LaurentCases(Expression f, VariableExpression z, Expression center, int minPower, int maxPower)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(center);
        if (minPower > maxPower)
        {
            throw new ArgumentException("minPower must not exceed maxPower.");
        }

        return SymbolIsolation.Distinct([f, center], [z], (e, v) =>
        {
            if (e[1].DependsOn(v[0].Name))
            {
                throw new ArgumentException("The centre must not contain the variable.", nameof(center));
            }

            Steps.AddFormula("Function", $"f({v[0].Name}) = {e[0].ToLatex()}, \\quad z_0 = {e[1].ToLatex()}");
            ParameterCases<ParametricLaurentSeries> cases;
            using (Steps.Suppress())
            {
                cases = new(new ParametricLaurent(e[0], v[0].Name, e[1]).Run(minPower, maxPower), static (s, g) => s.Map(g));
            }

            foreach (var c in cases)
            {
                Steps.Add(c.Requirements.IsEmpty ? "Laurent series" : $"Laurent series for {string.Join(", ", c.Requirements.Select(r => r.Condition))}", c.Value.ToExpression(v[0]), "Laurent series");
            }

            return cases;
        }, static (r, back) => r.Map(back));
    }

    private sealed class ParametricLaurent : ComplexParameterField
    {
        private readonly Expression _f, _center;

        public ParametricLaurent(Expression f, string z, Expression center) : base(z, f + center)
        {
            (_f, _center) = (f.Substitute(z, Expression.Variable(Lambda)), center);
            Collect(_f);
            Collect(_center);
            Close();
        }

        public List<ParameterCase<ParametricLaurentSeries>> Run(int min, int max)
        {
            var needs = Definitions();
            Denominators(_f, needs);
            Denominators(_center, needs);

            var (whole, at) = (Parse(_f), Parse(_center));
            var z0 = Complex(at.N) / Complex(at.D);
            var (p, q) = (Shift(whole.N, z0), Shift(whole.D, z0));
            var center = new ComplexExpression(Back(z0.Re), Back(z0.Im));

            // the irreducible factors of the denominator that the numerator does not cancel, in powers of w
            var top = Factors(whole.N).ToList();
            var factors = Factors(whole.D)
                .Where(f => !top.Any(t => t.Factor.Equals(f.Factor) && t.Multiplicity >= f.Multiplicity))
                .Where(f => f.Factor.DegreeIn(0) > 0)
                .Select(f => Shift(f.Factor, z0)).ToList();

            var cases = new List<ParameterCase<ParametricLaurentSeries>>();
            for (int k = 0; k < q.Length; k++)
            {
                if (Vanishes(q[k]))
                {
                    continue;
                }

                var here = needs.ToList();
                bool open = AssumeNonZero(q[k], here);
                cases.Add(new(Series(p, q, k, min, max, center) with { PoleDistances = Distances(factors) }, [.. here]));
                if (!open || !AssumeZero(q[k], needs, ref p, ref q, ref factors))
                {
                    break;
                }
            }

            return cases;
        }

        /// <summary>The principal part for general values of the letters.</summary>
        public ParametricLaurentSeries Principal()
        {
            var (whole, at) = (Parse(_f), Parse(_center));
            var z0 = Complex(at.N) / Complex(at.D);
            var (p, q) = (Shift(whole.N, z0), Shift(whole.D, z0));
            int k = System.Array.FindIndex(q, c => !Vanishes(c));
            return Series(p, q, k, -k, -1, new(Back(z0.Re), Back(z0.Im)));
        }

        private ParametricLaurentSeries Series(Pair[] p, Pair[] q, int k, int min, int max, ComplexExpression center)
        {
            var none = new Pair(new(_ring.Zero, _ring.One), new(_ring.Zero, _ring.One));
            var s = new List<Pair>();
            for (int n = 0; n <= max + k; n++)
            {
                var sum = n < p.Length ? p[n] : none;
                for (int j = 1; j <= n && k + j < q.Length; j++)
                {
                    sum -= q[k + j] * s[n - j];
                }

                s.Add(sum / q[k]);
            }

            int first = System.Array.FindIndex(p, c => !Vanishes(c));
            var terms = s.Select((c, n) => (Power: n - k, Value: c)).Where(t => t.Power >= min && !Vanishes(t.Value))
                .Select(t => new LaurentTerm(t.Power, new ComplexExpression(Back(t.Value.Re), Back(t.Value.Im))));
            return new(center, first < 0 ? 0 : Math.Max(0, k - first), min, max, [.. terms]);
        }

        // the distances |w| of the roots w != 0 of the factors, or null if one is not determined
        private ImmutableArray<Expression>? Distances(List<Pair[]> factors)
        {
            var result = new List<Expression>();
            foreach (var f in factors)
            {
                int low = System.Array.FindIndex(f, c => !Vanishes(c)), high = System.Array.FindLastIndex(f, c => !Vanishes(c));
                if (low < 0 || high - low > 2)
                {
                    return null;
                }

                if (high - low == 1)
                {
                    result.Add(Modulus(f[low] / f[high]));
                }
                else if (high - low == 2 && Vanishes(f[low + 1]))
                {
                    result.Add(Expression.Sqrt(Modulus(f[low] / f[high])).Tidy());
                }
                else if (high - low == 2)
                {
                    // w^2 + b w + c with real numbers: conjugate roots have |w|^2 = c, real roots are (-b +- sqrt(b^2 - 4c)) / 2
                    var (b, c) = (f[low + 1] / f[high], f[low] / f[high]);
                    var discriminant = b.Re * b.Re - (c.Re + c.Re + c.Re + c.Re);
                    if (!Vanishes(b.Im) || !Vanishes(c.Im) || Sign(Back(b.Re)) is not { } bs || Sign(Back(c.Re)) is not { } cs
                        || Sign(Back(discriminant)) is not { } ds)
                    {
                        return null;
                    }

                    if (ds < 0)
                    {
                        result.Add(Expression.Sqrt(Back(c.Re)).Tidy());
                    }
                    else
                    {
                        // the root of smaller modulus
                        var small = (bs < 0 ? -Back(b.Re) : Back(b.Re)) - Expression.Sqrt(Back(discriminant));
                        result.Add(((cs < 0 ? -small : small) / 2).Tidy());
                    }
                }
            }

            return [.. result.Distinct()];
        }

        // the sign of a real number without letters (zero is decided exactly by the caller's ratios), otherwise null
        private static int? Sign(Expression e)
        {
            if (e is ConstantExpression { Value: var exact })
            {
                return exact.IsZero ? 0 : exact.IsNegative ? -1 : 1;
            }

            if (e.GetSymbols().Any())
            {
                return null;
            }

            var value = e.Evaluate(EvaluationContext.Empty.WithDigits(40));
            return Rational.Abs(value) < Rational.Pow(10, -30) ? null : value.IsNegative ? -1 : 1;
        }

        private Expression Modulus(Pair c)
        {
            if (!Vanishes(c.Im))
            {
                return Expression.Sqrt(Back(c.Re * c.Re + c.Im * c.Im)).Tidy();
            }

            var value = Back(c.Re);
            return value is ConstantExpression { Value: var v } ? Expression.Constant(Rational.Abs(v)) : Expression.Abs(value).Tidy();
        }

        // the factors that can be 0 under the conditions so far
        private List<Poly> Open(Poly p, List<Requirement> needs) => [.. Factors(p).Select(f => f.Factor).Where(f =>
        {
            var more = needs.ToList();
            Need(more, f, "denominator");
            return more.Count > needs.Count;
        })];

        // adds the condition c = 0; false if it contradicts the others. A condition linear in a letter eliminates that letter.
        private bool AssumeZero(Pair c, List<Requirement> needs, ref Pair[] p, ref Pair[] q, ref List<Pair[]> factors)
        {
            foreach (bool imaginary in new[] { false, true })
            {
                var part = imaginary ? c.Im : c.Re;
                if (Vanishes(part))
                {
                    continue;
                }

                var open = Open(part.N, needs);
                if (open.Count == 0)
                {
                    return false;
                }

                Add(needs, open.Aggregate((a, b) => a * b), RelationKind.Equal, "case");
                if (open.Count > 1 || Solve(open[0]) is not { } s)
                {
                    continue;
                }

                try
                {
                    (p, q) = ([.. p.Select(Insert)], [.. q.Select(Insert)]);
                    factors = [.. factors.Select(f => f.Select(Insert).ToArray())];
                    c = Insert(c);
                }
                catch (DivideByZeroException)
                {
                    return false;                                    // a denominator that must not be 0 is 0 here
                }

                Pair Insert(Pair x) => new(InsertRatio(x.Re), InsertRatio(x.Im));
                Ratio InsertRatio(Ratio r)
                {
                    var (n, d) = (InsertPoly(r.N), InsertPoly(r.D));
                    return d.N.IsZero ? throw new DivideByZeroException() : n / d;
                }
                Ratio InsertPoly(Poly a) => Enumerable.Range(0, a.IsZero ? 0 : a.DegreeIn(s.Variable) + 1).Aggregate(new Ratio(_ring.Zero, _ring.One),
                    (sum, k) => sum + new Ratio(Part(a, s.Variable, k) * s.Value.Power(k), _ring.One));
            }

            return true;
        }

        // the letter that p = 0 gives as a polynomial in the others
        private (int Variable, Poly Value)? Solve(Poly p)
        {
            for (int v = 1; v <= _atoms.Count; v++)
            {
                if (_atoms[v - 1].Original is VariableExpression x && p.DegreeIn(v) == 1 && Part(p, v, 1) is { IsConstant: true } slope
                    && !_atoms.Any(t => t.Original is not VariableExpression && t.Original.DependsOn(x.Name)))
                {
                    return (v, Part(p, v, 0) * (-slope.LeadingCoefficient.Reciprocal()));
                }
            }

            return null;
        }
    }
}
