#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;
using SysComplex = System.Numerics.Complex;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A root of a polynomial: exact (an <see cref="AlgebraicNumber"/> in some $\mathbb{Q}(\sqrt d, i)$) or a rational
/// approximation $x + iy$ with a guaranteed error bound: the true root lies in the disk $|z - (x + iy)| \le$ <see cref="ErrorBound"/>.
/// </summary>
/// <param name="Real">Real part (exact value or approximation).</param>
/// <param name="Imaginary">Imaginary part (exact value or approximation); exactly $0$ for a root that is proven real.</param>
/// <param name="ErrorBound">Radius of the disk around $x + iy$ that contains the root ($0$ for exact roots).</param>
/// <param name="Multiplicity">Multiplicity of the root.</param>
/// <param name="Exact">The exact value, or <c>null</c> for an approximation.</param>
public sealed record PolynomialRoot(Rational Real, Rational Imaginary, Rational ErrorBound, int Multiplicity, AlgebraicNumber? Exact)
{
    /// <summary><c>true</c> if the root is exact.</summary>
    public bool IsExact => Exact is not null;

    /// <summary><c>true</c> if the root is (proven) real.</summary>
    public bool IsReal => Exact is { } e ? e.IsReal : Imaginary.IsZero;

    /// <summary>The root as an expression: exact with square roots, or the approximation; complex values use the variable <c>i</c>.</summary>
    public Expression Value => Exact is { } e
        ? e.ToExpression()
        : AlgebraicNumber.Gaussian(Real, Imaginary).ToExpression();

    /// <summary>The (approximate) value as a rational complex number.</summary>
    public ComplexOf<Rational> Approximation => new(Real, Imaginary);
}

/// <summary>
/// Polynomials with rational coefficients of any degree: exact factorisation over $\mathbb{Q}$ and all complex roots, exact
/// where they lie in a field $\mathbb{Q}(\sqrt d, i)$ and otherwise as rational approximations with a guaranteed error bound.
/// </summary>
/// <remarks>
/// <para><b>Factorisation.</b> First the square-free decomposition $p = c\prod_i a_i^{\,i}$ (Yun's algorithm with
/// $\gcd(p, p')$). Each square-free $a_i$ is split into irreducible factors: by Gauss's lemma every factor of the primitive
/// integer polynomial $F$ (with leading coefficient $L$) can be scaled so that $L \cdot \prod_{z \in S}(x - z)$ has integer
/// coefficients, where $S$ is the set of roots of the factor. The roots are approximated with a guaranteed error so small that
/// every such product is known to within $\tfrac14$; the nearest integer polynomial is then the only candidate and is confirmed
/// by exact division. Searching all sets $S$ closed under complex conjugation with $|S| \le \deg F / 2$ (smallest first)
/// finds every factor, so the remaining factor is proven irreducible. For degree $\le 3$ a polynomial without rational root is
/// irreducible; the search is complete up to degree 16 (beyond that factors with up to 6 roots are searched and the rest is
/// marked as not proven irreducible).</para>
/// <para><b>Root bounds.</b> For a monic square-free $p$ of degree $n$ and distinct approximations $z_1, \dots, z_n$ let
/// $W_i = p(z_i)/\prod_{j \ne i}(z_i - z_j)$. By Lagrange interpolation $p(x) = \prod_j (x - z_j) + \sum_i W_i \prod_{j\ne i}(x - z_j)$,
/// which is the characteristic polynomial of $M = \operatorname{diag}(z) - W\mathbf 1^{\mathsf T}$. Gerschgorin's theorem for $M$:
/// all roots lie in the disks $|z - (z_i - W_i)| \le (n-1)|W_i|$, and a disk disjoint from the others contains exactly one root.
/// The approximations are improved by the Weierstrass (Durand–Kerner) iteration $z_i \leftarrow z_i - W_i$ in exact rational
/// arithmetic until the disks are disjoint and small enough. A disk with a real centre contains a real root (the root set is
/// symmetric to the real axis), which is checked against the number of real roots from a Sturm sequence.</para>
/// </remarks>
public static class PolynomialRoots
{
    #region Public API

    /// <summary>Factorisation over $\mathbb{Q}$ of the polynomial $\sum_k c_k x^k$ (coefficients ascending).</summary>
    /// <exception cref="ArgumentException">The polynomial is zero.</exception>
    public static Factored<Polynomial<Rational>, Rational> Factor(IReadOnlyList<Rational> coefficients)
    {
        var p = Polynomial.Of(coefficients);
        if (p.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(coefficients));
        }

        var factors = new List<FactorPower<Polynomial<Rational>>>();
        if (p.IsConstant)
        {
            return new Factored<Polynomial<Rational>, Rational>(p.LeadingCoefficient, [], true);
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Polynomial", $"p(x) = {Latex(p)}");
        }

        var squarefree = p.SquarefreeFactorization();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Square-free decomposition (Yun): $p = c\\prod_i a_i^{\\,i}$ with $\\gcd(p, p')$",
                string.Join(@"\cdot ", squarefree.Select(f => f.Multiplicity == 1 ? $"({Latex(f.Factor)})" : $"({Latex(f.Factor)})^{{{f.Multiplicity}}}")),
                "square-free decomposition");
        }

        foreach (var (a, m) in squarefree)
        {
            foreach (var (f, irreducible) in FactorSquarefree(a))
            {
                factors.Add(new FactorPower<Polynomial<Rational>>(f, m, irreducible));
            }
        }

        factors.Sort((x, y) => x.Degree != y.Degree ? x.Degree.CompareTo(y.Degree)
            : x.Multiplicity != y.Multiplicity ? x.Multiplicity.CompareTo(y.Multiplicity)
            : CompareCoefficients(x.Factor.Coefficients, y.Factor.Coefficients));
        var result = new Factored<Polynomial<Rational>, Rational>(p.LeadingCoefficient, [.. factors], factors.TrueForAll(f => f.IsIrreducible));
        if (Steps.IsRecording)
        {
            Steps.AddFormula(result.IsComplete ? "Factorisation into irreducible factors over Q" : "Factorisation over Q (some factors not proven irreducible)",
                $"p(x) = {LatexFormatter.Format(result.ToExpression(Expression.Variable("x")))}", "factorisation");
        }

        return result;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Factored<Polynomial<Rational>, Rational> Factor(Expression polynomial, VariableExpression variable)
        => SymbolIsolation.Distinct(polynomial, variable, Factor);

    /// <summary>Factorisation over $\mathbb{Q}$ of a polynomial expression in <paramref name="variable"/> with rational coefficients.</summary>
    /// <exception cref="ArgumentException">The expression is not a polynomial with rational coefficients.</exception>
    public static Factored<Polynomial<Rational>, Rational> Factor(Expression polynomial, string variable) => Factor(CoefficientsOf(polynomial, variable));

    /// <summary>
    /// All complex roots of $\sum_k c_k x^k$ with multiplicity: exact for the roots of factors of degree $1$ and $2$ and of
    /// quartic factors that split over a field $\mathbb{Q}(\sqrt d, i)$; the roots of other irreducible factors are rational
    /// approximations whose <see cref="PolynomialRoot.ErrorBound"/> is at most $10^{-\text{digits}}$
    /// (<c>context.Digits</c>). Sorted by real part, then imaginary part.
    /// </summary>
    public static ImmutableArray<PolynomialRoot> Roots(IReadOnlyList<Rational> coefficients, EvaluationContext? context = null)
    {
        var roots = new List<PolynomialRoot>();
        foreach (var f in Factor(coefficients).Factors)
        {
            roots.AddRange(RootsOfFactor(f, context));
        }

        roots.Sort((x, y) => x.Real != y.Real ? x.Real.CompareTo(y.Real) : x.Imaginary.CompareTo(y.Imaginary));
        return [.. roots];
    }

    /// <summary>
    /// The roots of one factor of a <see cref="Factored{R, U}"/> (with the factor's multiplicity): exact for degree 1, 2
    /// and for quartics that split over some $\mathbb{Q}(\sqrt d, i)$, otherwise approximations with error bound at most
    /// $10^{-\text{digits}}$. The factor must be square-free (factors of a factorisation are).
    /// </summary>
    public static ImmutableArray<PolynomialRoot> RootsOfFactor(FactorPower<Polynomial<Rational>> factor, EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var poly = Polynomial.Of(factor.Factor.Coefficients);
        var roots = new List<PolynomialRoot>();
        var exact = ExactRootsOfIrreducible(poly);
        if (exact is not null)
        {
            foreach (var z in exact)
            {
                var approx = z.Approximate(digits + 2);
                roots.Add(new PolynomialRoot(z.IsRational ? z.A : approx.Re, z.IsReal ? Rational.Zero : approx.Im, Rational.Zero, factor.Multiplicity, z));
            }
            if (Steps.IsRecording && factor.Degree >= 2)
            {
                Steps.AddFormula($"Exact roots of the factor {Latex(poly)}", string.Join(@",\; ", exact.Select(z => z.ToLatex())),
                    factor.Degree == 2 ? "quadratic formula" : "roots in Q(sqrt d, i)");
            }

            return [.. roots];
        }
        var numeric = NumericRoots(poly, digits);
        foreach (var (center, radius) in numeric)
        {
            roots.Add(new PolynomialRoot(center.Re, center.Im, radius, factor.Multiplicity, null));
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Roots of the factor {Latex(poly)} (Weierstrass iteration, Gerschgorin bound)",
                string.Join(@",\; ", numeric.Select(r => $@"{ApproxLatex(r.Center)} \pm {LatexFormatter.Format(RoundUp(r.Radius))}")),
                "Weierstrass iteration", approximate: true);
        }

        return [.. roots];
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static ImmutableArray<PolynomialRoot> Roots(Expression polynomial, VariableExpression variable, EvaluationContext? context = null)
        => SymbolIsolation.Distinct(polynomial, variable, (e, x) => Roots(e, x, context));

    /// <summary>All complex roots of a polynomial expression in <paramref name="variable"/> (see <see cref="Roots(IReadOnlyList{Rational}, EvaluationContext?)"/>).</summary>
    public static ImmutableArray<PolynomialRoot> Roots(Expression polynomial, string variable, EvaluationContext? context = null)
        => Roots(CoefficientsOf(polynomial, variable), context);

    /// <summary>
    /// All roots with multiplicity as exact algebraic numbers, if every irreducible factor has its roots in a field
    /// $\mathbb{Q}(\sqrt d, i)$ (degree $1$, $2$, or a quartic such as $x^4 + 1$); otherwise <c>false</c>.
    /// </summary>
    public static bool TryExactRoots(IReadOnlyList<Rational> coefficients, out ImmutableArray<(AlgebraicNumber Root, int Multiplicity)> roots)
    {
        roots = [];
        var p = Polynomial.Of(coefficients);
        if (p.IsZero)
        {
            return false;
        }

        var list = new List<(AlgebraicNumber, int)>();
        using (Steps.IsRecording ? Steps.Section("Exact roots") : null)
        {
            foreach (var f in Factor(coefficients).Factors)
            {
                var exact = ExactRootsOfIrreducible(Polynomial.Of(f.Factor.Coefficients));
                if (exact is null)
                {
                    return false;
                }

                foreach (var z in exact)
                {
                    list.Add((z, f.Multiplicity));
                }
            }
        }
        roots = [.. list];
        return true;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static ImmutableArray<Rational> CoefficientsOf(Expression polynomial, VariableExpression variable)
        => SymbolIsolation.Distinct(polynomial, variable, CoefficientsOf);

    /// <summary>Coefficients (ascending) of a polynomial expression with rational coefficients.</summary>
    /// <exception cref="ArgumentException">The expression is not such a polynomial.</exception>
    public static ImmutableArray<Rational> CoefficientsOf(Expression polynomial, string variable)
    {
        if (Approximation.In(polynomial))
        {
            throw new ArgumentException("The polynomial has approximate coefficients (≈); exact roots and factors need exact ones.", nameof(polynomial));
        }

        var c = PolynomialSolver.Coefficients(polynomial.Simplify(), variable) ?? PolynomialSolver.Coefficients(polynomial, variable)
            ?? throw new ArgumentException($"The expression is not a polynomial in {variable}.", nameof(polynomial));
        int degree = c.Count == 0 ? 0 : c.Keys.Max();
        var result = new Rational[degree + 1];
        for (int k = 0; k <= degree; k++)
        {
            if (!c.TryGetValue(k, out var e)) { result[k] = Rational.Zero; continue; }
            var s = e.Simplify();
            if (s is not ConstantExpression { Value: var v })
            {
                throw new ArgumentException($"The coefficient of {variable}^{k} is not a rational number.", nameof(polynomial));
            }

            result[k] = v;
        }
        return [.. result];
    }

    #endregion

    #region Factorisation of a square-free polynomial

    private static int CompareCoefficients(ImmutableArray<Rational> a, ImmutableArray<Rational> b)
    {
        for (int k = 0; k < Math.Min(a.Length, b.Length); k++)
        {
            int c = a[k].CompareTo(b[k]);
            if (c != 0)
            {
                return c;
            }
        }
        return a.Length.CompareTo(b.Length);
    }

    private const int FullSearchDegree = 16;
    private const int PartialSearchSize = 6;

    /// <summary>Monic irreducible factors of a monic square-free polynomial, each with the flag "proven irreducible".</summary>
    internal static List<(Polynomial<Rational> Factor, bool Irreducible)> FactorSquarefree(Polynomial<Rational> a)
    {
        var result = new List<(Polynomial<Rational>, bool)>();
        a = a.MakeMonic();
        if (a.Degree == 1) { result.Add((a, true)); return result; }

        // rational roots: linear factors
        var rationalSearch = a.RationalRoots();
        bool rationalComplete = rationalSearch is not null;
        var rational = rationalSearch ?? [];
        foreach (var r in rational)
        {
            result.Add((Polynomial.Linear(r), true));
            a /= Polynomial.Linear(r);
        }
        if (rational.Count > 0 && Steps.IsRecording)
        {
            Steps.AddFormula("Rational roots (every root p/q in lowest terms has p | a_0, q | a_n)",
                string.Join(@",\; ", rational.Select(r => $"x = {LatexFormatter.Format(r)}")), "rational root theorem");
        }

        if (a.Degree < 1)
        {
            return result;
        }

        if (a.Degree == 1) { result.Add((a.MakeMonic(), true)); return result; }
        if (a.Degree <= 3 && rationalComplete)
        {
            Steps.Add($"The factor of degree {a.Degree} has no rational root, so it is irreducible", rule: "irreducibility test");
            result.Add((a, true));
            return result;
        }

        // integer form F = L x^n + ... (primitive)
        var lcm = BigInteger.One;
        foreach (var c in a.Coefficients)
        {
            lcm = lcm * c.Denominator / BigInteger.GreatestCommonDivisor(lcm, c.Denominator);
        }

        var ints = a.Coefficients.Select(c => (c * new Rational(lcm)).Numerator).ToArray();
        var content = ints.Aggregate(BigInteger.Zero, BigInteger.GreatestCommonDivisor);
        var F = Polynomial.Of(ints.Select(c => new Rational(c / content)));

        // root approximations precise enough that L * prod (x - z) is known to within 1/4 for every subset
        int n = F.Degree;
        var leading = BigInteger.Abs(F.LeadingCoefficient.Numerator);
        var cauchy = a.RootBound();
        // L * prod(1 + |z| + eps) - L * prod(1 + |z|) <= L * n * eps * (2 + bound)^(n-1) < 1/4
        var scale = new Rational(leading * n * 4) * RationalPowSafe(cauchy + 2, n - 1);
        int digits = (int)Math.Ceiling(BigInteger.Log10(scale.Numerator / scale.Denominator + 1)) + 4;
        var roots = NumericRoots(a, digits);

        // units: real roots (size 1) and conjugate pairs (size 2)
        var units = new List<(ComplexOf<Rational> Z, Rational Eps, bool Pair)>();
        var used = new bool[roots.Count];
        for (int i = 0; i < roots.Count; i++)
        {
            if (used[i])
            {
                continue;
            }

            var (z, r) = roots[i];
            used[i] = true;
            if (z.Im.IsZero) { units.Add((z, r, false)); continue; }
            int partner = -1;
            var best = (Rational?)null;
            for (int j = 0; j < roots.Count; j++)
            {
                if (used[j])
                {
                    continue;
                }

                var w = roots[j].Center;
                var dist = Rational.Abs(w.Re - z.Re) + Rational.Abs(w.Im + z.Im);
                if (best is null || dist < best) { best = dist; partner = j; }
            }
            if (partner < 0)
            {
                throw new InvalidOperationException("Complex roots of a real polynomial must come in conjugate pairs.");
            }

            used[partner] = true;
            var eps = r > roots[partner].Radius ? r : roots[partner].Radius;
            units.Add((z.Im.IsPositive ? z : roots[partner].Center, eps, true));
        }

        bool complete = n <= FullSearchDegree;
        int maxSize = complete ? n / 2 : Math.Min(PartialSearchSize, n / 2);
        var remaining = Enumerable.Range(0, units.Count).ToList();
        var current = F;
        int k = rationalComplete ? 2 : 1;
        while (k <= Math.Min(maxSize, current.Degree / 2))
        {
            var found = SearchFactor(current, units, remaining, k);
            if (found is null) { k++; continue; }
            var (g, subset) = found.Value;
            result.Add((g.MakeMonic(), true));
            current /= g;
            remaining = remaining.Except(subset).ToList();
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Factor of degree {g.Degree} found (rounded product of {g.Degree} approximate roots, confirmed by exact division)",
                    Latex(g.MakeMonic()), "factor search");
            }
        }
        if (current.Degree >= 1)
        {
            bool proven = complete || current.Degree <= 2 * maxSize + 1;
            result.Add((current.MakeMonic(), proven));
            if (Steps.IsRecording)
            {
                Steps.Add(proven ? $"No factor of degree <= {current.Degree / 2} exists: the factor of degree {current.Degree} is irreducible"
                    : $"No factor with up to {maxSize} roots found; the factor of degree {current.Degree} is not proven irreducible", rule: "factor search");
            }
        }
        return result;
    }

    private static Rational RationalPowSafe(Rational x, int n)
    {
        var r = Rational.One;
        for (int i = 0; i < n; i++)
        {
            r *= x;
        }

        return r;
    }

    /// <summary>
    /// Searches a set of units (real roots, conjugate pairs) with $k$ roots in total such that the rounded integer polynomial
    /// $\operatorname{round}(L\prod(x - z))$ divides <paramref name="f"/> exactly.
    /// </summary>
    private static (Polynomial<Rational> Factor, List<int> Units)? SearchFactor(Polynomial<Rational> f, List<(ComplexOf<Rational> Z, Rational Eps, bool Pair)> units,
        List<int> candidates, int k)
    {
        var lead = f.LeadingCoefficient;
        var quarter = new Rational(1, 4);
        var chosen = new List<int>();
        (Polynomial<Rational>, List<int>)? result = null;

        var budget = WorkBudget.Current;
        bool Recurse(int start, int size, Polynomial<Rational> product)
        {
            budget?.Charge(SearchStage.Factorisation, k);
            if (size == k)
            {
                var scaled = product.Scale(lead);
                var rounded = new Rational[scaled.Degree + 1];
                for (int j = 0; j <= scaled.Degree; j++)
                {
                    var c = scaled[j];
                    var nearest = Rational.Round(c);
                    if (Rational.Abs(c - nearest) > quarter)
                    {
                        return false;
                    }

                    rounded[j] = nearest;
                }
                // L * prod has a content if the factor's leading coefficient is smaller than L; only the primitive part keeps
                // the cofactor integral (Gauss), which the search for the remaining factors relies on
                var content = rounded.Aggregate(BigInteger.Zero, (d, c) => BigInteger.GreatestCommonDivisor(d, c.Numerator));
                var g = Polynomial.Of(content > BigInteger.One ? rounded.Select(c => new Rational(c.Numerator / content)) : rounded);
                if (g.Degree != k)
                {
                    return false;
                }

                if (!(f % g).IsZero)
                {
                    return false;
                }

                result = (g, [.. chosen]);
                return true;
            }
            for (int idx = start; idx < candidates.Count; idx++)
            {
                var u = units[candidates[idx]];
                int s = u.Pair ? 2 : 1;
                if (size + s > k)
                {
                    continue;
                }

                var factor = u.Pair
                    ? Polynomial.Of([u.Z.Re * u.Z.Re + u.Z.Im * u.Z.Im, -2 * u.Z.Re, Rational.One])
                    : Polynomial.Linear(u.Z.Re);
                chosen.Add(candidates[idx]);
                if (Recurse(idx + 1, size + s, product * factor))
                {
                    return true;
                }

                chosen.RemoveAt(chosen.Count - 1);
            }
            return false;
        }

        Recurse(0, 0, Polynomial.Of(1));
        return result;
    }

    #endregion

    #region Exact roots of irreducible factors

    /// <summary>Exact roots of an irreducible monic factor of degree 1, 2 or 4 (if they lie in some $\mathbb{Q}(\sqrt d, i)$), else <c>null</c>.</summary>
    internal static List<AlgebraicNumber>? ExactRootsOfIrreducible(Polynomial<Rational> f)
    {
        f = f.MakeMonic();
        return f.Degree switch
        {
            1 => [AlgebraicNumber.Of(-f[0])],
            2 => QuadraticRoots(f[1], f[0]),
            4 => QuarticRoots(f),
            _ => null,
        };
    }

    /// <summary>Roots $-\frac b2 \pm \frac12\sqrt{b^2-4c}$ of $x^2 + bx + c$, with $\sqrt{|b^2-4c|} = k\sqrt d$ ($d$ square-free).</summary>
    public static List<AlgebraicNumber> QuadraticRoots(Rational b, Rational c)
    {
        var disc = b * b - 4 * c;
        var (k, d) = SqrtParts(Rational.Abs(disc));
        var half = k / 2;
        var re = -b / 2;
        if (disc.IsNegative)
        {
            if (d == Rational.One)
            {
                return [AlgebraicNumber.Make(re, 0, half, 0, 1), AlgebraicNumber.Make(re, 0, -half, 0, 1)];
            }

            return [AlgebraicNumber.Make(re, 0, 0, half, d), AlgebraicNumber.Make(re, 0, 0, -half, d)];
        }
        return [AlgebraicNumber.Make(re, -half, 0, 0, d), AlgebraicNumber.Make(re, half, 0, 0, d)];
    }

    /// <summary>
    /// Roots of an irreducible quartic in a field $\mathbb{Q}(\sqrt d, i)$: with a root $\alpha$ and its image $\beta$ under
    /// $\sqrt d \mapsto -\sqrt d$, $\alpha + \beta$ is in $\mathbb{Q}(i)$ and $\alpha - \beta = 2\sqrt d\,(b + ie)$.
    /// The candidate is confirmed by evaluating the quartic exactly.
    /// </summary>
    private static List<AlgebraicNumber>? QuarticRoots(Polynomial<Rational> f)
    {
        var numeric = DoubleRoots(f);
        var alpha = numeric[0];
        for (int j = 1; j < numeric.Length; j++)
        {
            var beta = numeric[j];
            var sum = (alpha + beta) / 2;
            var diff = (alpha - beta) / 2;
            if (Rationalize(sum.Real) is not { } a || Rationalize(sum.Imaginary) is not { } c)
            {
                continue;
            }

            if (Rationalize(diff.Real * diff.Real) is not { } r1 || Rationalize(diff.Imaginary * diff.Imaginary) is not { } r2)
            {
                continue;
            }

            var basis = !r1.IsZero ? r1 : r2;
            if (basis.IsZero)
            {
                continue;
            }

            var (_, d) = SqrtParts(basis);
            if (d == Rational.One)
            {
                continue;
            }

            if (!IsSquare(r1 / d, out var bAbs) || !IsSquare(r2 / d, out var eAbs))
            {
                continue;
            }

            var b = diff.Real < 0 ? -bAbs : bAbs;
            var e = diff.Imaginary < 0 ? -eAbs : eAbs;
            var root = AlgebraicNumber.Make(a, b, c, e, d);
            if (!Evaluate(f, root).IsZero)
            {
                continue;
            }

            var all = new List<AlgebraicNumber> { root, root.Conjugate(), root.FlipSurd(), root.FlipSurd().Conjugate() };
            if (all.Distinct().Count() != 4)
            {
                continue;
            }

            return all;
        }
        return null;
    }

    /// <summary>$p(z)$ evaluated exactly (Horner).</summary>
    public static AlgebraicNumber Evaluate(IReadOnlyList<Rational> coefficients, AlgebraicNumber z)
    {
        var r = AlgebraicNumber.Zero;
        for (int k = coefficients.Count - 1; k >= 0; k--)
        {
            r = r * z + AlgebraicNumber.Of(coefficients[k]);
        }

        return r;
    }

    private static AlgebraicNumber Evaluate(Polynomial<Rational> p, AlgebraicNumber z) => Evaluate(p.Coefficients, z);

    /// <summary>$\sqrt q = k\sqrt d$ for $q \ge 0$ with rational $k$ and an integer $d$ without square factors (as far as trial division up to $2\cdot 10^4$ finds them).</summary>
    public static (Rational K, Rational D) SqrtParts(Rational q)
    {
        if (q.IsZero)
        {
            return (Rational.Zero, Rational.One);
        }

        if (q.IsNegative)
        {
            throw new ArgumentException("The radicand must not be negative.", nameof(q));
        }

        var n = q.Numerator * q.Denominator;   // sqrt(n/m) = sqrt(n m)/m
        BigInteger square = 1, rest = n;
        for (BigInteger p = 2; p <= 20_000 && p * p <= rest; p++)
        {
            while (rest % (p * p) == 0) { rest /= p * p; square *= p; }
        }

        var s = RationalMath.IntegerSqrt(rest);
        if (s * s == rest) { square *= s; rest = 1; }
        return (new Rational(square, q.Denominator), new Rational(rest));
    }

    /// <summary>True if <paramref name="q"/> is the square of a rational <paramref name="root"/> $\ge 0$.</summary>
    public static bool IsSquare(Rational q, out Rational root)
    {
        root = Rational.Zero;
        if (q.IsNegative)
        {
            return false;
        }

        var a = RationalMath.IntegerSqrt(q.Numerator);
        var b = RationalMath.IntegerSqrt(q.Denominator);
        if (a * a != q.Numerator || b * b != q.Denominator)
        {
            return false;
        }

        root = new Rational(a, b);
        return true;
    }

    /// <summary>Best rational approximation with denominator up to $10^7$ within a relative error of $10^{-8}$, or <c>null</c>.</summary>
    private static Rational? Rationalize(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
        {
            return null;
        }

        double tol = 1e-8 * Math.Max(1, Math.Abs(v));
        BigInteger h0 = 0, h1 = 1, k0 = 1, k1 = 0;
        double x = v;
        for (int iter = 0; iter < 40; iter++)
        {
            var a = Math.Floor(x);
            if (Math.Abs(a) > 1e15)
            {
                return null;
            }

            var ai = new BigInteger(a);
            (h0, h1) = (h1, ai * h1 + h0);
            (k0, k1) = (k1, ai * k1 + k0);
            if (k1 > 10_000_000)
            {
                return null;
            }

            if (Math.Abs((double)h1 / (double)k1 - v) <= tol)
            {
                return new Rational(h1, k1);
            }

            var frac = x - a;
            if (frac < 1e-15)
            {
                return null;
            }

            x = 1 / frac;
        }
        return null;
    }

    #endregion

    #region Numerical roots with guaranteed bounds

    /// <summary>
    /// All roots of a square-free polynomial as disks (centre, radius) that each contain exactly one root, with radius at most
    /// $10^{-\text{digits}}$. Real roots have a real centre. Sorted by real part, then imaginary part.
    /// </summary>
    internal static List<(ComplexOf<Rational> Center, Rational Radius)> NumericRoots(Polynomial<Rational> p, int digits)
    {
        var m = p.MakeMonic();
        int n = m.Degree;
        if (n < 1)
        {
            return [];
        }

        var target = new Rational(1, BigInteger.Pow(10, digits));
        if (n == 1)
        {
            return [(new ComplexOf<Rational>(-m[0]), Rational.Zero)];
        }

        int realCount = Polynomial.CountRoots(m.SturmSequence(), -m.RootBound(), m.RootBound());
        var start = DoubleRoots(m);
        var z = start.Select(s => new ComplexOf<Rational>(Rational.FromDouble(s.Real), Rational.FromDouble(s.Imaginary))).ToArray();
        int precision = Math.Max(digits + 8, 20);

        var budget = WorkBudget.Current;
        long size = m.IntegerForm().Coefficients.Max(c => (long)c.GetBitLength()) / 64 + 1;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            ForceReal(z, realCount);
            var unit = new Rational(1, BigInteger.Pow(10, precision));
            for (int iter = 0; iter < 200; iter++)
            {
                // n^2 products of numbers that grow with the precision and the coefficients
                budget?.Charge(SearchStage.RootIsolation, (long)n * n * (precision / 16 + size));
                var w = Corrections(m, z);
                if (w is null) { Perturb(z, unit); continue; }
                var maxW = w.Max(c => Rational.Abs(c.Re) + Rational.Abs(c.Im));
                for (int i = 0; i < n; i++)
                {
                    z[i] = new ComplexOf<Rational>(RationalMath.RoundRelative(z[i].Re - w[i].Re, precision), RationalMath.RoundRelative(z[i].Im - w[i].Im, precision));
                }

                ForceReal(z, realCount);
                if (maxW < unit)
                {
                    break;
                }
            }
            var disks = Disks(m, z, target, precision, realCount);
            if (disks is not null)
            {
                disks.Sort((x, y) => x.Center.Re != y.Center.Re ? x.Center.Re.CompareTo(y.Center.Re) : x.Center.Im.CompareTo(y.Center.Im));
                return disks;
            }
            precision = precision * 3 / 2 + 10;
        }
        throw new InvalidOperationException("The roots could not be separated to the requested accuracy.");
    }

    /// <summary>The <paramref name="realCount"/> approximations closest to the real axis are made real (the polynomial has exactly that many real roots).</summary>
    /// <remarks>The other approximations are paired with their nearest conjugate and made exactly conjugate, so that the
    /// corrections of real approximations are real.</remarks>
    private static void ForceReal(ComplexOf<Rational>[] z, int realCount)
    {
        var order = Enumerable.Range(0, z.Length).OrderBy(i => Rational.Abs(z[i].Im)).ToArray();
        for (int k = 0; k < realCount; k++)
        {
            z[order[k]] = new ComplexOf<Rational>(z[order[k]].Re, Rational.Zero);
        }

        var upper = order.Skip(realCount).Where(i => !z[i].Im.IsNegative).ToList();
        var lower = order.Skip(realCount).Where(i => z[i].Im.IsNegative).ToList();
        if (upper.Count != lower.Count)
        {
            return;
        }

        foreach (var u in upper)
        {
            int best = -1;
            Rational bestDist = Rational.Zero;
            foreach (var l in lower)
            {
                var dist = Rational.Abs(z[u].Re - z[l].Re) + Rational.Abs(z[u].Im + z[l].Im);
                if (best < 0 || dist < bestDist) { best = l; bestDist = dist; }
            }
            lower.Remove(best);
            var re = (z[u].Re + z[best].Re) / 2;
            var im = (z[u].Im - z[best].Im) / 2;
            if (im.IsZero)
            {
                im = new Rational(1, BigInteger.Pow(10, 30));
            }

            z[u] = new ComplexOf<Rational>(re, im);
            z[best] = new ComplexOf<Rational>(re, -im);
        }
    }

    private static void Perturb(ComplexOf<Rational>[] z, Rational unit)
    {
        for (int i = 0; i < z.Length; i++)
        {
            z[i] = new ComplexOf<Rational>(z[i].Re + unit * (i + 1), z[i].Im);
        }
    }

    /// <summary>Weierstrass corrections $W_i = p(z_i)/\prod_{j\ne i}(z_i - z_j)$, or <c>null</c> if two approximations coincide.</summary>
    /// <remarks>
    /// Computed fraction-free: with the common denominator $D$ of all approximations, $z_j = Z_j / D$ with Gaussian integers
    /// $Z_j$, and the integer coefficients $C_k = L\,m_k$, $W_i = H_i / (L D G_i)$ where $H_i = \sum_k C_k Z_i^k D^{n-k}$
    /// (homogeneous Horner) and $G_i = \prod_{j \ne i}(Z_i - Z_j)$. Only the final quotient is reduced, instead of a GCD
    /// after every complex operation; the result is the same exact rational.
    /// </remarks>
    private static ComplexOf<Rational>[]? Corrections(Polynomial<Rational> m, ComplexOf<Rational>[] z)
    {
        int n = z.Length;
        var (c, l) = m.IntegerForm();
        var d = BigInteger.One;
        foreach (var zi in z)
        {
            d = Lcm(d, zi.Re.Denominator);
            d = Lcm(d, zi.Im.Denominator);
        }
        var x = new BigInteger[n];
        var y = new BigInteger[n];
        for (int i = 0; i < n; i++)
        {
            x[i] = z[i].Re.Numerator * (d / z[i].Re.Denominator);
            y[i] = z[i].Im.Numerator * (d / z[i].Im.Denominator);
        }
        var dPower = new BigInteger[n + 1];
        dPower[0] = BigInteger.One;
        for (int k = 1; k <= n; k++)
        {
            dPower[k] = dPower[k - 1] * d;
        }

        var w = new ComplexOf<Rational>[n];
        for (int i = 0; i < n; i++)
        {
            BigInteger hr = c[n], hi = BigInteger.Zero;
            for (int k = n - 1; k >= 0; k--)
            {
                (hr, hi) = (hr * x[i] - hi * y[i] + c[k] * dPower[n - k], hr * y[i] + hi * x[i]);
            }

            BigInteger gr = BigInteger.One, gi = BigInteger.Zero;
            for (int j = 0; j < n; j++)
            {
                if (j == i)
                {
                    continue;
                }

                var dr = x[i] - x[j];
                var di = y[i] - y[j];
                (gr, gi) = (gr * dr - gi * di, gr * di + gi * dr);
            }
            if (gr.IsZero && gi.IsZero)
            {
                return null;
            }

            var denominator = l * d * (gr * gr + gi * gi);
            w[i] = new ComplexOf<Rational>(new Rational(hr * gr + hi * gi, denominator), new Rational(hi * gr - hr * gi, denominator));
        }
        return w;
    }

    private static BigInteger Lcm(BigInteger a, BigInteger b)
        => b.IsOne || a == b ? a : a.IsOne ? b : a / BigInteger.GreatestCommonDivisor(a, b) * b;

    // a part larger than the radius is certainly not 0: keep its digits relative to its size, so that tiny roots survive
    private static Rational RoundCentre(Rational part, Rational radius, int digits)
        => Rational.Abs(part) > radius ? RationalMath.RoundRelative(part, digits) : RationalMath.Round(part, digits);

    /// <summary>Gerschgorin disks $|z - (z_i - W_i)| \le (n-1)|W_i|$ if they are pairwise disjoint, small enough and consistent with the real root count.</summary>
    private static List<(ComplexOf<Rational> Center, Rational Radius)>? Disks(Polynomial<Rational> m, ComplexOf<Rational>[] z, Rational target, int precision, int realCount)
    {
        int n = z.Length;
        var w = Corrections(m, z);
        if (w is null)
        {
            return null;
        }

        var centers = new ComplexOf<Rational>[n];
        var radii = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            centers[i] = z[i] - w[i];
            radii[i] = (n - 1) * SqrtUpper(w[i].Re * w[i].Re + w[i].Im * w[i].Im, precision + 4);
        }
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (Overlap(centers[i], radii[i], centers[j], radii[j]))
                {
                    return null;
                }
            }
        }

        if (centers.Count(c => c.Im.IsZero) != realCount)
        {
            return null;
        }

        // a tiny root needs a disk that is small relative to it, not only below the target; only a root 0 itself cannot have one
        var small = new Rational(1, BigInteger.Pow(10, 5));
        var relative = new Rational(BigInteger.Pow(10, target.Denominator.ToString().Length - 1));
        int unresolved = Enumerable.Range(0, n).Count(i => Rational.Abs(centers[i].Re) + Rational.Abs(centers[i].Im) is var size
            && size < small && radii[i] * relative > size);
        if (unresolved > (m[0].IsZero ? 1 : 0))
        {
            return null;
        }

        // round the centres; the rounding error is added to the radius
        int outDigits = Math.Max(1, (int)Math.Ceiling(BigInteger.Log10(target.Denominator)) + 4);
        var result = new List<(ComplexOf<Rational>, Rational)>();
        for (int i = 0; i < n; i++)
        {
            var re = RoundCentre(centers[i].Re, radii[i], outDigits);
            var im = RoundCentre(centers[i].Im, radii[i], outDigits);
            var r = radii[i] + Rational.Abs(re - centers[i].Re) + Rational.Abs(im - centers[i].Im);
            if (r > target)
            {
                return null;
            }

            result.Add((new ComplexOf<Rational>(re, im), r));
        }
        // the enlarged disks must still be disjoint for "exactly one root per disk"
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (Overlap(result[i].Item1, result[i].Item2, result[j].Item1, result[j].Item2))
                {
                    return null;
                }
            }
        }

        return result;
    }

    /// <summary>True if the closed disks intersect: $|c_1 - c_2|^2 \le (r_1 + r_2)^2$ (decided exactly).</summary>
    /// <remarks>
    /// A floating-point bound first: with relative conversion errors far below $10^{-12}$, a lower bound of the distance
    /// that exceeds an upper bound of the radius sum proves disjointness; only the remaining (close) pairs are decided
    /// in exact rational arithmetic. The answer is the same as the exact test in every case.
    /// </remarks>
    private static bool Overlap(ComplexOf<Rational> c1, Rational r1, ComplexOf<Rational> c2, Rational r2)
    {
        static double Lower(Rational a, Rational b)
        {
            double x = a.ToDouble(), y = b.ToDouble();
            double d = Math.Abs(x - y) - 1e-12 * (Math.Abs(x) + Math.Abs(y)) - 1e-290;
            return d > 0 ? d : 0;
        }
        double dx = Lower(c1.Re, c2.Re), dy = Lower(c1.Im, c2.Im);
        double sum = (r1.ToDouble() + r2.ToDouble()) * (1 + 1e-12) + 1e-290;
        if (double.IsFinite(dx) && double.IsFinite(dy) && double.IsFinite(sum) && dx * dx + dy * dy > sum * sum * (1 + 1e-9))
        {
            return false;
        }

        var d = c1 - c2;
        var s = r1 + r2;
        return d.Re * d.Re + d.Im * d.Im <= s * s;
    }

    /// <summary>A rational upper bound of $\sqrt x$ with about <paramref name="digits"/> correct decimals.</summary>
    private static Rational SqrtUpper(Rational x, int digits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        var s = RationalMath.Sqrt(x, digits);
        var ulp = new Rational(1, BigInteger.Pow(10, digits));
        while (s * s < x)
        {
            s += ulp;
        }

        return s;
    }

    /// <summary>Floating-point roots by the Durand–Kerner iteration with Newton polishing (starting values only).</summary>
    internal static SysComplex[] DoubleRoots(Polynomial<Rational> p)
    {
        var m = p.MakeMonic();
        int n = m.Degree;
        var c = Enumerable.Range(0, n + 1).Select(k => m[k].ToDouble()).ToArray();
        SysComplex Eval(SysComplex z)
        {
            SysComplex r = 0;
            for (int k = n; k >= 0; k--)
            {
                r = r * z + c[k];
            }

            return r;
        }
        SysComplex Deriv(SysComplex z)
        {
            SysComplex r = 0;
            for (int k = n; k >= 1; k--)
            {
                r = r * z + k * c[k];
            }

            return r;
        }
        var bound = 1 + c.Take(n).Select(Math.Abs).DefaultIfEmpty(0).Max();
        var zs = Enumerable.Range(0, n).Select(k => SysComplex.FromPolarCoordinates(Math.Min(bound, 1e6) * 0.7, 0.4 + 2 * Math.PI * k / n)).ToArray();
        for (int iter = 0; iter < 2000; iter++)
        {
            double change = 0;
            for (int i = 0; i < n; i++)
            {
                SysComplex den = 1;
                for (int j = 0; j < n; j++)
                {
                    if (j != i)
                    {
                        den *= zs[i] - zs[j];
                    }
                }

                if (den == SysComplex.Zero)
                {
                    den = 1e-12;
                }

                var delta = Eval(zs[i]) / den;
                if (double.IsNaN(delta.Real) || double.IsNaN(delta.Imaginary))
                {
                    continue;
                }

                zs[i] -= delta;
                change = Math.Max(change, delta.Magnitude);
            }
            if (change < 1e-15)
            {
                break;
            }
        }
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < 4; k++)
            {
                var d = Deriv(zs[i]);
                if (d.Magnitude < 1e-300)
                {
                    break;
                }

                var next = zs[i] - Eval(zs[i]) / d;
                if (double.IsNaN(next.Real) || double.IsNaN(next.Imaginary))
                {
                    break;
                }

                zs[i] = next;
            }
        }

        return zs;
    }

    #endregion

    #region LaTeX

    private static string Latex(Polynomial<Rational> p) => LatexFormatter.Format(p.ToExpression(Expression.Variable("x")));

    private static string ApproxLatex(ComplexOf<Rational> z)
    {
        var re = LatexFormatter.Format(RationalMath.Round(z.Re, 10));
        if (z.Im.IsZero)
        {
            return re;
        }

        var im = RationalMath.Round(z.Im, 10);
        var imText = LatexFormatter.Format(Rational.Abs(im));
        return $@"{re} {(im.IsNegative ? "-" : "+")} {imText}\,i";
    }

    private static Rational RoundUp(Rational r)
    {
        if (r.IsZero)
        {
            return r;
        }
        // one significant digit, rounded up
        // from the logarithms of both parts: r may lie below the range of double
        int exp = (int)Math.Floor(BigInteger.Log10(BigInteger.Abs(r.Numerator)) - BigInteger.Log10(r.Denominator));
        var unit = exp >= 0 ? new Rational(BigInteger.Pow(10, exp)) : new Rational(1, BigInteger.Pow(10, -exp));
        return Rational.Ceiling(r / unit) * unit;
    }

    #endregion
}
