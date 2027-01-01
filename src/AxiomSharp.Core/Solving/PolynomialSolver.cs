#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Exact solution of polynomial equations $f(x) = 0$: linear, quadratic (solution formula), cubic (Cardano's formula or the
/// trigonometric method) and quartic (biquadratic substitution or Ferrari's method) equations, plus rational roots of any degree.
/// Irrational roots are returned as symbolic expressions (<c>sqrt</c>, <c>cbrt</c>, <c>arccos</c>); complex roots use the
/// variable <c>i</c> for the imaginary unit.
/// </summary>
internal static class PolynomialSolver
{
    internal sealed record Outcome(ImmutableArray<Expression> Roots, SolutionMethod Method, bool IsExact, ImmutableArray<string> Steps);

    private sealed class StepLog
    {
        public readonly List<string> Lines = [];

        public void Add(string description, Expression? expression = null, string? rule = null)
        {
            Lines.Add(new DerivationStep(description, expression, rule).ToString());
            Steps.Add(description, expression, rule);
        }
    }

    private static Expression C(Rational r) => new ConstantExpression(r);
    private static Expression C(long r) => new ConstantExpression(new Rational(r));
    private static readonly Expression Imaginary = Expression.Variable("i");

    // ---- polynomial coefficients ------------------------------------------------------------------

    /// <summary>Coefficients $c_k$ of $\sum c_k x^k$ (coefficients may contain other variables), or <c>null</c> if the expression is not a polynomial in the variable.</summary>
    internal static Dictionary<int, Expression>? Coefficients(Expression e, string variable)
    {
        var poly = ToPoly(e, variable);
        if (poly is null)
        {
            return null;
        }

        return poly.Where(kv => !kv.Value.IsZero).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    /// <summary>Degree of the polynomial in the variable; 0 for expressions without it, <c>int.MaxValue</c> if it is not a polynomial.</summary>
    internal static int Degree(Expression e, string variable)
    {
        var c = Coefficients(e, variable);
        if (c is null)
        {
            return int.MaxValue;
        }

        return c.Count == 0 ? 0 : c.Keys.Max();
    }

    private static Dictionary<int, Expression> Constant(Expression e) => new() { [0] = e };

    private static Dictionary<int, Expression>? ToPoly(Expression e, string v)
    {
        if (!e.GetVariables().Contains(v))
        {
            return Constant(e);
        }

        switch (e)
        {
            case VariableExpression:
                return new() { [1] = C(1) };
            case NegateExpression n:
                return ToPoly(n.Operand, v) is { } p ? Scale(p, C(-1)) : null;
            case AddExpression a:
                return Combine(ToPoly(a.Left, v), ToPoly(a.Right, v), 1);
            case SubtractExpression s:
                return Combine(ToPoly(s.Left, v), ToPoly(s.Right, v), -1);
            case MultiplyExpression m:
                return Multiply(ToPoly(m.Left, v), ToPoly(m.Right, v));
            case DivideExpression d when !d.Right.GetVariables().Contains(v):
                return ToPoly(d.Left, v) is { } pl ? Scale(pl, C(1) / d.Right, divide: true) : null;
            case PowerExpression { Exponent: ConstantExpression { Value: var ex } } pw when ex.IsInteger && ex.Numerator >= 0 && ex.Numerator <= 32:
                {
                    var b = ToPoly(pw.Base, v);
                    if (b is null)
                    {
                        return null;
                    }

                    var result = Constant(C(1));
                    for (int i = 0; i < (int)ex.Numerator; i++)
                    {
                        result = Multiply(result, b);
                        if (result is null)
                        {
                            return null;
                        }
                    }
                    return result;
                }
            default:
                return null;
        }
    }

    private static Dictionary<int, Expression> Scale(Dictionary<int, Expression> p, Expression factor, bool divide = false) =>
        p.ToDictionary(kv => kv.Key, kv => (divide ? kv.Value * factor : kv.Value * factor).Simplify());

    private static Dictionary<int, Expression>? Combine(Dictionary<int, Expression>? p, Dictionary<int, Expression>? q, int sign)
    {
        if (p is null || q is null)
        {
            return null;
        }

        var r = new Dictionary<int, Expression>(p);
        foreach (var (k, c) in q)
        {
            r[k] = r.TryGetValue(k, out var old) ? (sign > 0 ? old + c : old - c).Simplify() : (sign > 0 ? c : -c).Simplify();
        }

        return r;
    }

    private static Dictionary<int, Expression>? Multiply(Dictionary<int, Expression>? p, Dictionary<int, Expression>? q)
    {
        if (p is null || q is null)
        {
            return null;
        }

        var r = new Dictionary<int, Expression>();
        foreach (var (i, a) in p)
        {
            foreach (var (j, b) in q)
            {
                var term = (a * b).Simplify();
                r[i + j] = r.TryGetValue(i + j, out var old) ? (old + term).Simplify() : term;
            }
        }

        return r;
    }

    // ---- driver -----------------------------------------------------------------------------------

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Outcome? Solve(Expression equation, VariableExpression variable)
        => Solve(equation, variable.Name);

    /// <summary>Solves $f = 0$ for the variable, or returns <c>null</c> if $f$ is not a polynomial in it (or the degree is out of reach).</summary>
    public static Outcome? Solve(Expression equation, string variable)
    {
        var poly = Coefficients(equation.Simplify(), variable) ?? Coefficients(equation, variable);
        if (poly is null)
        {
            return null;
        }

        var log = new StepLog();
        int degree = poly.Count == 0 ? 0 : poly.Keys.Max();
        var coeffs = Enumerable.Range(0, degree + 1).Select(k => poly.GetValueOrDefault(k) ?? C(0)).ToList();
        log.Add($"Write the equation as a polynomial of degree {degree} in {variable}", equation, "normal form");

        if (degree == 0)
        {
            if (coeffs[0].IsZero) { log.Add("Every value solves the equation", null, "identity"); return new Outcome([], SolutionMethod.Identity, true, [.. log.Lines]); }
            log.Add("A non-zero constant is never zero", coeffs[0], "contradiction");
            return new Outcome([], SolutionMethod.Contradiction, true, [.. log.Lines]);
        }

        if (coeffs.All(c => c is ConstantExpression))
        {
            return SolveRational(coeffs.Select(c => ((ConstantExpression)c).Value).ToList(), log);
        }

        // Symbolic coefficients: linear and quadratic formulas only.
        if (degree == 1)
        {
            var root = (-coeffs[0] / coeffs[1]).Simplify();
            log.Add("Solve a x + b = 0", root, "linear equation");
            return new Outcome([root], SolutionMethod.LinearEquation, true, [.. log.Lines]);
        }
        if (degree == 2)
        {
            var (a, b, c) = (coeffs[2], coeffs[1], coeffs[0]);
            var disc = (b * b - C(4) * a * c).Simplify();
            log.Add("Discriminant D = b^2 - 4ac", disc, "quadratic formula");
            // A discriminant without letters and certainly negative, such as -4 ln(2)^2: its root is written with i.
            var sq = disc.GetVariables().Count == 0 && EquationSolver.SignAt(disc, variable, disc) is < 0
                ? Imaginary * Expression.Sqrt((-disc).Simplify())
                : Expression.Sqrt(disc);
            var r1 = ((-b + sq) / (C(2) * a)).Simplify();
            var r2 = ((-b - sq) / (C(2) * a)).Simplify();
            log.Add("x = (-b ± sqrt(D)) / (2a)", null, "quadratic formula");
            return new Outcome([r1, r2], SolutionMethod.QuadraticFormula, true, [.. log.Lines]);
        }
        return null;
    }

    private static Outcome? SolveRational(List<Rational> c, StepLog log)
    {
        var roots = new List<Expression>();
        var exact = true;
        SolutionMethod method;

        void Trim() { while (c.Count > 1 && c[^1].IsZero) { c.RemoveAt(c.Count - 1); } }
        void AddRoot(Rational r)
        {
            if (!roots.Any(e => e is ConstantExpression { Value: var v } && v == r))
            {
                roots.Add(C(r));
            }
        }

        Trim();
        int originalDegree = c.Count - 1;
        method = originalDegree switch { 1 => SolutionMethod.LinearEquation, 2 => SolutionMethod.QuadraticFormula, 3 => SolutionMethod.CubicFormula, 4 => SolutionMethod.QuarticFormula, _ => SolutionMethod.RationalRoots };

        // x^k divides the polynomial: root 0.
        int zeros = 0;
        while (c.Count > 1 && c[0].IsZero) { c.RemoveAt(0); zeros++; }
        if (zeros > 0) { AddRoot(Rational.Zero); log.Add($"Factor out x^{zeros}: x = 0 is a root", C(0), "factor out x"); }

        // Rational root theorem for degree >= 3.
        while (c.Count - 1 >= 3 && FindRationalRoot(c) is { } root)
        {
            log.Add($"Rational root {root} found with the rational root theorem; divide by (x - {root})", C(root), "rational root theorem");
            AddRoot(root);
            c = DivideByLinear(c, root);
            Trim();
        }

        int deg = c.Count - 1;
        // after dividing out rational roots (or x) the formula of the original degree is not what solves the rest
        if (originalDegree >= 3 && deg < originalDegree)
        {
            method = deg <= 2 ? SolutionMethod.RationalRoots : SolutionMethod.Factorisation;
        }

        switch (deg)
        {
            case 0:
                break;
            case 1:
                {
                    var r = -c[0] / c[1];
                    log.Add("Solve a x + b = 0: x = -b / a", C(r), "linear equation");
                    AddRoot(r);
                    break;
                }
            case 2:
                foreach (var r in Quadratic(c[2], c[1], c[0], log))
                {
                    AddExpression(roots, r);
                }

                break;
            case 3:
                foreach (var r in Cubic(c[3], c[2], c[1], c[0], log))
                {
                    AddExpression(roots, r);
                }

                break;
            case 4:
                foreach (var r in Quartic(c, log))
                {
                    AddExpression(roots, r);
                }

                break;
            default:
                {
                    // Degree >= 5: factor over Q, solve factors of degree <= 4 by formulas, keep irreducible factors of degree >= 5 as RootOf.
                    log.Add($"The remaining factor has degree {deg}: factor it over Q", null, "factorisation");
                    var factorization = PolynomialRoots.Factor(c);
                    method = SolutionMethod.Factorisation;
                    foreach (var factor in factorization.Factors)
                    {
                        var f = factor.Factor.Coefficients;
                        switch (factor.Degree)
                        {
                            case 1: AddRoot(-f[0] / f[1]); break;
                            case 2: foreach (var r in Quadratic(f[2], f[1], f[0], log)) { AddExpression(roots, r); } break;
                            case 3: foreach (var r in Cubic(f[3], f[2], f[1], f[0], log)) { AddExpression(roots, r); } break;
                            case 4: foreach (var r in Quartic([.. f], log)) { AddExpression(roots, r); } break;
                            case >= 5 when factor.IsIrreducible:
                                method = SolutionMethod.FactorisationWithRootOf;
                                log.Add($"The factor of degree {factor.Degree} is irreducible; there is no general solution in radicals, " +
                                    "so its roots are kept exactly as RootOf(f, k), the generators of Q[x]/(f)", null, "Abel-Ruffini");
                                foreach (var r in RootOfExpression.AllRoots(f))
                                {
                                    AddExpression(roots, r);
                                }

                                break;
                            default:
                                exact = false;
                                method = SolutionMethod.FactorisationWithNumericalRoots;
                                log.Add($"The factor of degree {factor.Degree} is {(factor.IsIrreducible ? "irreducible" : "not factored further")}; " +
                                    "there is no general solution in radicals, so its roots are approximated with a guaranteed error bound", null, "Abel-Ruffini");
                                foreach (var r in PolynomialRoots.Roots(f))
                                {
                                    // a real root without a closed form is written as the approximation it is
                                    AddExpression(roots, r.IsExact ? r.Value : Approximation.MarkAll(r.Value));
                                }

                                break;
                        }
                    }
                    break;
                }
        }

        return new Outcome([.. roots], method, exact, [.. log.Lines]);
    }

    private static void AddExpression(List<Expression> roots, Expression r)
    {
        if (!roots.Contains(r))
        {
            roots.Add(r);
        }
    }

    // ---- rational roots ---------------------------------------------------------------------------

    private static Rational? FindRationalRoot(List<Rational> c)
    {
        // integer coefficients
        var lcm = System.Numerics.BigInteger.One;
        foreach (var r in c)
        {
            lcm = lcm * r.Denominator / System.Numerics.BigInteger.GreatestCommonDivisor(lcm, r.Denominator);
        }

        var a = c.Select(r => (r * new Rational(lcm)).Numerator).ToList();
        var constant = System.Numerics.BigInteger.Abs(a[0]);
        var lead = System.Numerics.BigInteger.Abs(a[^1]);
        var ps = Divisors(constant);
        var qs = Divisors(lead);
        if (ps is null || qs is null)
        {
            return null;
        }

        foreach (var p in ps)
        {
            foreach (var q in qs)
            {
                foreach (var sign in new[] { 1, -1 })
                {
                    var cand = new Rational(sign * p, q);
                    if (EvaluatePoly(c, cand).IsZero)
                    {
                        return cand;
                    }
                }
            }
        }

        return null;
    }

    private static List<System.Numerics.BigInteger>? Divisors(System.Numerics.BigInteger n)
    {
        if (n > 1_000_000_000_000L)
        {
            return null;
        }

        long m = (long)n;
        var result = new List<System.Numerics.BigInteger>();
        for (long i = 1; i * i <= m; i++)
        {
            if (m % i != 0)
            {
                continue;
            }

            result.Add(i);
            if (i != m / i)
            {
                result.Add(m / i);
            }
        }
        return result;
    }

    private static Rational EvaluatePoly(List<Rational> c, Rational x)
    {
        var acc = Rational.Zero;
        for (int k = c.Count - 1; k >= 0; k--)
        {
            acc = acc * x + c[k];
        }

        return acc;
    }

    private static List<Rational> DivideByLinear(List<Rational> c, Rational root)
    {
        // Horner / synthetic division by (x - root).
        int n = c.Count - 1;
        var q = new Rational[n];
        var carry = Rational.Zero;
        for (int k = n; k >= 1; k--)
        {
            carry = c[k] + carry * root;
            q[k - 1] = carry;
        }
        return [.. q];
    }

    // ---- square roots of rationals ----------------------------------------------------------------

    /// <summary>Writes $d = k^2 m$ with squarefree integer $m$ (as far as trial division reaches).</summary>
    private static (Rational K, System.Numerics.BigInteger M) SquareFree(Rational d)
    {
        // d = p/q = p q / q^2
        var n = d.Numerator * d.Denominator;
        var k = new Rational(System.Numerics.BigInteger.One, d.Denominator);
        var m = System.Numerics.BigInteger.One;
        for (long f = 2; f < 1_000_000 && f * f <= n; f++)
        {
            while (n % (f * f) == 0) { n /= f * f; k *= f; }
            if (n % f == 0) { n /= f; m *= f; }
        }
        return (k, m * n);
    }

    /// <summary>$\sqrt{d}$ for rational $d \ge 0$ as $k \sqrt{m}$ with squarefree $m$: <c>(k, m)</c>; $m = 1$ means a rational result.</summary>
    private static (Rational K, System.Numerics.BigInteger M) SqrtParts(Rational d) => SquareFree(d);

    private static Expression RealPlusMultipleOfRoot(Rational re, Rational coefficient, System.Numerics.BigInteger m, bool imaginary)
    {
        // re + coefficient * sqrt(m) [* i]
        if (m.IsOne && !imaginary)
        {
            return C(re + coefficient);
        }

        Expression root = m.IsOne ? C(1) : Expression.Sqrt(C(new Rational(m)));
        if (imaginary)
        {
            root = m.IsOne ? Imaginary : root * Imaginary;
        }

        var abs = Rational.Abs(coefficient);
        Expression term = abs.IsOne ? root : C(abs) * root;
        if (re.IsZero)
        {
            return coefficient < Rational.Zero ? -term : term;
        }

        return coefficient < Rational.Zero ? C(re) - term : C(re) + term;
    }

    // ---- quadratic --------------------------------------------------------------------------------

    private static IEnumerable<Expression> Quadratic(Rational a, Rational b, Rational c, StepLog log)
    {
        var d = b * b - 4 * a * c;
        log.Add("Discriminant D = b^2 - 4ac", C(d), "quadratic formula");
        var re = -b / (2 * a);
        if (d.IsZero)
        {
            log.Add("D = 0: one double root x = -b / (2a)", C(re), "quadratic formula");
            return [C(re)];
        }
        var (k, m) = SqrtParts(Rational.Abs(d));
        var coeff = k / (2 * a);
        if (d > Rational.Zero)
        {
            log.Add(m.IsOne ? "D > 0 is a perfect square: two rational roots" : "D > 0: two real roots x = (-b ± sqrt(D)) / (2a)", null, "quadratic formula");
            return [RealPlusMultipleOfRoot(re, coeff, m, false), RealPlusMultipleOfRoot(re, -coeff, m, false)];
        }
        log.Add("D < 0: two complex conjugate roots (i is the imaginary unit)", null, "quadratic formula");
        return [RealPlusMultipleOfRoot(re, coeff, m, true), RealPlusMultipleOfRoot(re, -coeff, m, true)];
    }

    // ---- cubic ------------------------------------------------------------------------------------

    private static IEnumerable<Expression> Cubic(Rational a, Rational b, Rational c, Rational d, StepLog log)
    {
        // x = t - b/(3a): t^3 + p t + q = 0
        var shift = -b / (3 * a);
        var p = (3 * a * c - b * b) / (3 * a * a);
        var q = (2 * b * b * b - 9 * a * b * c + 27 * a * a * d) / (27 * a * a * a);
        log.Add($"Depress the cubic with x = t - b/(3a): t^3 + ({p}) t + ({q}) = 0", null, "depressed cubic");
        var delta = q * q / 4 + p * p * p / 27;

        IEnumerable<Expression> Shifted(IEnumerable<Expression> ts) => ts.Select(t => (t + C(shift)).Simplify());

        if (delta > Rational.Zero)
        {
            log.Add("q^2/4 + p^3/27 > 0: one real root (Cardano's formula)", null, "Cardano's formula");
            var s = Expression.Sqrt(C(delta));
            // for p = 0 one radicand is 0, and its cube root is not written
            Expression CubeRoot(Expression radicand) => radicand.Simplify() is ConstantExpression { Value.IsZero: true }
                ? C(Rational.Zero) : Expression.Function("cbrt", radicand);
            var u = CubeRoot(C(-q / 2) + s);
            var v = CubeRoot(C(-q / 2) - s);
            var re = -(u + v) / C(2);
            var im = Expression.Sqrt(C(3)) / C(2) * (u - v);
            return Shifted([u + v, re + Imaginary * im, re - Imaginary * im]);
        }
        if (delta.IsZero)
        {
            log.Add("q^2/4 + p^3/27 = 0: a double root", null, "Cardano's formula");
            return Shifted([C(3 * q / p), C(-3 * q / (2 * p))]);
        }
        log.Add("q^2/4 + p^3/27 < 0: three real roots (trigonometric method)", null, "trigonometric method");
        var radius = C(2) * Expression.Sqrt(C(-p / 3));
        var arg = C(3 * q / (2 * p)) * Expression.Sqrt(C(-3 / p));
        var phi = Expression.Function("arccos", arg) / C(3);
        return Shifted(Enumerable.Range(0, 3).Select(k => radius * Expression.Cos(phi - C(2 * k) * Expression.Pi / C(3))));
    }

    // ---- quartic ----------------------------------------------------------------------------------

    private static double Numeric(Expression e) => e.Evaluate(new Dictionary<string, Rational>()).ToDouble();

    private static Expression SignedSqrt(Expression radicand)
    {
        var value = Numeric(radicand);
        if (Math.Abs(value) < 1e-25)
        {
            return C(0);
        }

        return value > 0 ? Expression.Sqrt(radicand) : Imaginary * Expression.Sqrt((-radicand).Simplify());
    }

    private static IEnumerable<Expression> Quartic(List<Rational> c, StepLog log)
    {
        var (e, d, cc, b, a) = (c[0], c[1], c[2], c[3], c[4]);
        // normalise to a = 1, then x = y - b/4
        (b, cc, d, e) = (b / a, cc / a, d / a, e / a);
        var shift = -b / 4;
        var p = cc - 3 * b * b / 8;
        var q = d - b * cc / 2 + b * b * b / 8;
        var r = e - b * d / 4 + b * b * cc / 16 - 3 * b * b * b * b / 256;
        log.Add($"Depress the quartic with x = y - b/4: y^4 + ({p}) y^2 + ({q}) y + ({r}) = 0", null, "depressed quartic");

        IEnumerable<Expression> Shifted(IEnumerable<Expression> ys) => ys.Select(y => (y + C(shift)).Simplify());

        if (q.IsZero)
        {
            log.Add("q = 0: biquadratic equation, substitute z = y^2 and solve z^2 + p z + r = 0", null, "biquadratic substitution");
            var disc = p * p - 4 * r;
            if (disc >= Rational.Zero)
            {
                var (k, m) = SqrtParts(disc);
                var zs = new[] { RealPlusMultipleOfRoot(-p / 2, k / 2, m, false), RealPlusMultipleOfRoot(-p / 2, -k / 2, m, false) };
                var ys = new List<Expression>();
                foreach (var z in zs)
                {
                    var root = SignedSqrt(z);
                    if (root.IsZero) { ys.Add(C(0)); continue; }
                    ys.Add(root);
                    ys.Add(-root);
                }
                return Shifted(ys.Select(y => y.Simplify()).Distinct());
            }
            // complex z: |z| = sqrt(r), Re z = -p/2; y = ±(sqrt((|z| - p/2)/2) ± i sqrt((|z| + p/2)/2))
            var modulus = Expression.Sqrt(C(r));
            var aa = Expression.Sqrt((modulus - C(p / 2)) / C(2));
            var bb = Expression.Sqrt((modulus + C(p / 2)) / C(2));
            return Shifted([aa + Imaginary * bb, aa - Imaginary * bb, -aa + Imaginary * bb, -aa - Imaginary * bb]);
        }

        // Ferrari: resolvent cubic 8 m^3 + 8 p m^2 + (2 p^2 - 8 r) m - q^2 = 0 has a positive real root m.
        log.Add("Ferrari's method: find a positive root m of the resolvent cubic 8m^3 + 8p m^2 + (2p^2 - 8r) m - q^2 = 0", null, "Ferrari's method");
        var resolvent = new List<Rational> { -q * q, 2 * p * p - 8 * r, 8 * p, 8 };
        Expression mExpr;
        if (FindPositiveRationalRoot(resolvent) is { } rm)
        {
            mExpr = C(rm);
        }
        else
        {
            var rootsOfResolvent = Cubic(8, 8 * p, 2 * p * p - 8 * r, -q * q, new StepLog()).ToList();
            mExpr = rootsOfResolvent.Where(x => !x.GetVariables().Contains("i")).OrderByDescending(Numeric).First();
        }
        var s = Expression.Sqrt((C(2) * mExpr).Simplify());
        var pe = C(p);
        var qe = C(q);
        var results = new List<Expression>();
        foreach (var sign in new[] { 1, -1 })
        {
            // y = [ sign*S ± sqrt( -(2m + 2p + sign*2q/S) ) ] / 2
            var radicand = (-(C(2) * mExpr + C(2) * pe + C(sign) * C(2) * qe / s)).Simplify();
            var root = SignedSqrt(radicand);
            var lead = C(sign) * s;
            if (root.IsZero)
            {
                results.Add(lead / C(2));
            }
            else
            {
                results.Add((lead + root) / C(2));
                results.Add((lead - root) / C(2));
            }
        }
        return Shifted(results);
    }

    private static Rational? FindPositiveRationalRoot(List<Rational> c)
    {
        var lcm = System.Numerics.BigInteger.One;
        foreach (var r in c)
        {
            lcm = lcm * r.Denominator / System.Numerics.BigInteger.GreatestCommonDivisor(lcm, r.Denominator);
        }

        var a = c.Select(r => (r * new Rational(lcm)).Numerator).ToList();
        var ps = Divisors(System.Numerics.BigInteger.Abs(a[0]));
        var qs = Divisors(System.Numerics.BigInteger.Abs(a[^1]));
        if (ps is null || qs is null)
        {
            return null;
        }

        foreach (var pv in ps)
        {
            foreach (var qv in qs)
            {
                var cand = new Rational(pv, qv);
                if (EvaluatePoly(c, cand).IsZero)
                {
                    return cand;
                }
            }
        }

        return null;
    }
}
