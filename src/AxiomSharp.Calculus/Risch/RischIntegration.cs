using System.Numerics;
using AxiomSharp.Calculus.Risch;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>Verdict of <see cref="RischIntegration.Integrate(Expression, string)"/>.</summary>
public enum RischOutcome
{
    /// <summary>An elementary antiderivative was found (<see cref="RischResult.Antiderivative"/>).</summary>
    Elementary,
    /// <summary>The integral was proven not to be elementary (no antiderivative in terms of $\exp$, $\ln$ and algebraic operations).</summary>
    NotElementary,
    /// <summary>The input is outside the implemented part of the algorithm, so nothing is claimed.</summary>
    Undecided,
}

/// <summary>Result of the Risch algorithm.</summary>
/// <param name="Outcome">Verdict.</param>
/// <param name="Antiderivative">The antiderivative (without constant) when <see cref="RischOutcome.Elementary"/>.</param>
/// <param name="Explanation">Why the integral is not elementary, or why the algorithm could not decide.</param>
public sealed record RischResult(RischOutcome Outcome, Expression? Antiderivative, string Explanation)
{
    /// <summary><c>true</c> for <see cref="RischOutcome.Elementary"/>.</summary>
    public bool IsElementary => Outcome == RischOutcome.Elementary;
}

/// <summary>
/// The Risch algorithm for transcendental elementary functions: decides whether $\int f\,dx$ is elementary when $f$ is built
/// from $x$, rational numbers, $+ - \cdot /$, integer powers, $\exp$, $\ln$ (and $\sinh$, $\cosh$, $\tanh$, … via $\exp$,
/// $u^{v} = e^{v\ln u}$), and returns the antiderivative if it is.
/// </summary>
/// <remarks>
/// <para><b>Tower.</b> The integrand is written in a field $K_n = \mathbb{Q}(x, t_2, \dots, t_n)$ where each $t_i$ is
/// $\ln u_i$ ($Dt_i = Du_i/u_i$) or $\exp\theta_i$ ($Dt_i = D\theta_i\,t_i$) with $u_i, \theta_i \in K_{i-1}$. A new
/// generator is only added when it is transcendental over the previous field: by the structure theorem, $\ln u$ is
/// algebraic over $K$ iff $Du/u = \sum r_k Du_k/u_k + \sum s_j D\theta_j$ with rational $r_k, s_j$, and similarly for
/// $\exp\theta$ with $D\theta$. The coefficients are found by exact linear algebra; dependent functions are rewritten
/// ($\ln x^2 = 2\ln x$, $e^{2x} = (e^{x})^2$, $e^{x/2}$ and $e^{x}$ share the generator $e^{x/2}$).</para>
/// <para><b>Hermite reduction.</b> For $f = a/d$ in $t = t_n$ with normal $d = \prod v_i^{\,i}$ (normal: $\gcd(d, Dd) = 1$
/// for each factor; in the exponential case $t$ itself is special) the step
/// $\dfrac{a}{u v^{j+1}} = D\!\left(\dfrac{b}{v^{j}}\right) + \dfrac{-jc - u\,Db}{u v^{j}}$ with
/// $b\,u\,Dv + c\,v = -a/j$ lowers the multiplicities until the denominator is square-free.</para>
/// <para><b>Residues (Rothstein–Trager).</b> For $h = a/d$ with square-free normal $d$ let
/// $R(z) = \operatorname{res}_t(d, a - z\,Dd)$. $\int h$ is elementary only if the monic $R$ has constant coefficients
/// (residue criterion); then $\int h = \sum_{R(c)=0} c\ln\gcd(d, a - c\,Dd) + (\text{polynomial part})$. Rational residues
/// give $c\ln|S_c|$; conjugate pairs from a quadratic factor $z^2 + pz + q$ are computed with $\gcd$ over
/// $K(\alpha)$, $S_\alpha = S_0 + \alpha S_1$, and written in real form: $\sum_\pm (u \pm w)\ln|S_0 + (u\pm w)S_1|$ for real
/// roots $u \pm w$ and $u\ln(A^2 + B^2) - 2v\arg(A + iB)$ with $A = S_0 + uS_1$, $B = vS_1$ for complex roots $u \pm iv$;
/// the argument is turned into arctangents of polynomials (Rioboo), so the result has no spurious jumps.</para>
/// <para><b>Polynomial part.</b> If $t = \ln u$, $p = \sum_{i\le m} a_i t^i$: integrate $a_m$ in $K_{n-1}$; elementarity
/// requires $a_m = Db + c\,Dt$ with $b \in K_{n-1}$, constant $c$, then
/// $p - D\bigl(\tfrac{c}{m+1}t^{m+1} + b\,t^m\bigr)$ has lower degree. If $t = \exp\theta$,
/// $p = \sum_i a_i t^i$ (Laurent): $\int a_i t^i = y_i t^i$ needs a solution $y_i \in K_{n-1}$ of the Risch differential
/// equation $Dy + i\,D\theta\,y = a_i$; $a_0$ is integrated in $K_{n-1}$.</para>
/// <para><b>Risch differential equation.</b> Over $\mathbb{Q}(x)$: the denominator of $y$ divides $\gcd(e, e')$ ($e$ the
/// denominator of $g$, times $p^n$ for simple poles of $f$ with positive integer residue $n$), so $y = z/h$ with a polynomial
/// $z$ that solves $B z' + A z = C$; its degree is bounded by comparing leading terms and the coefficients follow from a
/// linear system. In higher fields the coefficients of $z$ are determined from the top down, each from an equation in
/// $K_{n-1}$.</para>
/// <para><b>Non-elementary.</b> The algorithm proves for example that $\int e^{x^2}dx$ ($Dy + 2xy = 1$ has no rational
/// solution), $\int e^{x}/x\,dx$, $\int 1/\ln x\,dx$ (residue criterion: $R(z) = 1 - z/x$) and $\int \ln x/(x + 1)\,dx$ are
/// not elementary.</para>
/// <para><b>Trigonometric functions and square roots.</b> Integrands outside the transcendental case are tried with the parallel Risch method: an ansatz with
/// undetermined constants and a linear system. It proves $\int\frac{\sin x}{x}\,dx$ and $\int\sin x^2\,dx$ not elementary; for other integrands a failure is reported as
/// <see cref="RischOutcome.Undecided"/>.</para>
/// <para><b>Parameters.</b> Letters other than the variable are constants: the field is $\mathbb{Q}(a, \dots)(x, t_2, \dots)$ and the results hold for generic parameter
/// values (the exceptional values such as $a = 0$ in $\int x e^{ax}dx$ are not distinguished).</para>
/// <para><b>Tangent.</b> $\tan u$ ($u$ a polynomial in $x$, above at most one exponential or logarithm) is the nonlinear monomial $Dt = u'(1 + t^2)$ with the special factor $1 + t^2$; see <c>RischAlgorithm.IntegrateTangentRest</c>:
/// $\int\tan x\,dx = -\ln\cos x$ is elementary, $\int x\tan x\,dx$ is not.</para>
/// <para><b>Binomial differentials.</b> $\int x^m(a + bx^n)^p\,dx$ with rational exponents is decided by Chebyshev's theorem (see <c>BinomialDifferentials</c>):
/// $\int\frac{dx}{\sqrt{x^3 + 1}}$ and $\int\sqrt[3]{1 + x^2}\,dx$ are not elementary, $\int\frac{x^2\,dx}{\sqrt{1 + x^3}}$ is.</para>
/// <para><b>Not covered</b> (<see cref="RischOutcome.Undecided"/>): a decision for other algebraic functions (roots, non-integer powers)
/// and for trigonometric functions mixed with others, symbolic constants ($\pi$, $e^{2}$, $\ln 2$), residues that need a square root of an expression in
/// the parameters, residues that are roots of irreducible polynomials of degree $\ge 3$, limited integration with a transcendental coefficient field, and the
/// cancellation cases of the Risch differential equation over a transcendental field.</para>
/// </remarks>
public static class RischIntegration
{
    /// <summary>Decides $\int f\,dx$ for the variable named <paramref name="variable"/>.</summary>
    public static RischResult Integrate(Expression integrand, string variable)
    {
        ArgumentNullException.ThrowIfNull(integrand);
        ArgumentException.ThrowIfNullOrWhiteSpace(variable);
        var f = integrand.Tidy();
        var scales = new Dictionary<Expression, int>();
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                var builder = new RischBuilder(variable, scales, [.. f.GetVariables().Where(v => v != variable).Order(StringComparer.Ordinal)]);
                builder.PrimeMonomials(f);
                var fe = builder.Convert(f);
                var tower = builder.Tower;
                if (Steps.IsRecording)
                {
                    var gens = string.Join(", ", tower.Extensions.Skip(1).Select((e, i) => $"t_{{{i + 2}}} = {e.Generator.ToLatex()}"));
                    Steps.AddFormula("Differential field tower (Risch)", gens.Length == 0 ? $"\\mathbb{{Q}}({variable})" : $"\\mathbb{{Q}}({variable}), {gens}");
                }
                var part = new RischAlgorithm(tower).Integrate(fe, tower.Top);
                Expression F = part.G.ToExpression();
                foreach (var l in part.Logs)
                {
                    F = F + l;
                }

                F = F.Tidy();
                if (!Antiderivatives.Verify(F, f, variable))
                {
                    return new RischResult(RischOutcome.Undecided, null, "The candidate failed the check F' = f.");
                }

                Steps.AddFormula("Elementary antiderivative (Risch)", $"\\int {f.ToLatex()}\\,d{variable} = {F.ToLatex()} + C");
                return new RischResult(RischOutcome.Elementary, F, "Elementary.");
            }
            catch (RischRescaleException r)
            {
                scales[r.Argument] = scales.GetValueOrDefault(r.Argument, 1) * r.Factor;
            }
            catch (RischNonElementaryException e)
            {
                Steps.Add("The integral is not elementary (Risch algorithm)");
                return new RischResult(RischOutcome.NotElementary, null, e.Message);
            }
            catch (RischUndecidedException e)
            {
                if (BinomialDifferentials.Decide(f, variable) is { } binomial)
                {
                    return binomial;
                }

                if (ExponentialOverRoot.Decide(f, variable) is { } expRoot)
                {
                    return expRoot;
                }

                if (AlgebraicGenusZero.Decide(f, variable) is { } genusZero)
                {
                    return genusZero;
                }

                if (IntegrateBySignedParameter(f, variable) is { } signed)
                {
                    return signed;
                }

                if (EllipticIntegrals.Decide(f, variable) is { } elliptic)
                {
                    if (elliptic.Outcome == RischOutcome.NotElementary)
                    {
                        Steps.Add($"The integral is not elementary: {elliptic.Explanation}");
                    }

                    return elliptic;
                }
                if (HyperellipticReduction.Decide(f, variable) is { } hyper && hyper.Outcome != RischOutcome.Undecided)
                {
                    if (hyper.Outcome == RischOutcome.NotElementary)
                    {
                        Steps.Add($"The integral is not elementary: {hyper.Explanation}");
                    }

                    return hyper;
                }
                var parallel = ParallelRisch.Integrate(f, variable);
                if (parallel.Outcome == RischOutcome.NotElementary)
                {
                    Steps.Add($"The integral is not elementary: {parallel.Explanation}");
                }

                return parallel.Outcome == RischOutcome.Undecided ? new RischResult(RischOutcome.Undecided, null, e.Message) : parallel;
            }
            catch (Exception e) when (e is DivideByZeroException or InvalidOperationException or ArithmeticException)
            {
                return new RischResult(RischOutcome.Undecided, null, e.Message);
            }
        }
        return new RischResult(RischOutcome.Undecided, null, "Too many rescalings of exponentials.");
    }

    // A parameter p with a sign known from the declared assumptions is replaced by q^2 (p > 0) or -q^2 (p < 0), q = sqrt(±p) a fresh parameter:
    // residues that need sqrt(p) then lie in Q(q), and the result is mapped back with q = sqrt(±p).
    private static RischResult? IntegrateBySignedParameter(Expression f, string variable)
    {
        foreach (var name in f.GetVariables().Where(v => v != variable).Order(StringComparer.Ordinal))
        {
            var p = Expression.Variable(name);
            bool positive = Assumptions.IsPositive(p);
            if (!positive && !Assumptions.IsNegative(p))
            {
                continue;
            }

            var qName = name + "_root";
            while (f.GetVariables().Contains(qName))
            {
                qName += "_";
            }

            var q = Expression.Variable(qName);
            var root = positive ? Expression.Sqrt(p) : Expression.Sqrt(-p);
            var r = Integrate(f.Substitute(name, positive ? q * q : -(q * q)), variable);
            if (r.Outcome != RischOutcome.Elementary || r.Antiderivative is null)
            {
                continue;
            }

            var F = r.Antiderivative.Substitute(qName, root).Tidy();
            if (!Antiderivatives.Verify(F, f, variable))
            {
                continue;
            }

            Steps.Add($"The sign of ${p.ToLatex()}$ is known from the assumptions: substitute ${p.ToLatex()} = {(positive ? "" : "-")}q^2$ with $q = {root.ToLatex()}$");
            return new RischResult(RischOutcome.Elementary, F, "Elementary (sign of a parameter from the assumptions).");
        }
        return null;
    }

    /// <summary>Decides $\int f\,dx$ for the variable <paramref name="variable"/>.</summary>
    public static RischResult Integrate(Expression integrand, VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return SymbolIsolation.Run([integrand], variable, static (e, name) => Integrate(e[0], name),
            static (r, restore, text) => r with { Antiderivative = r.Antiderivative is null ? null : restore(r.Antiderivative), Explanation = text(r.Explanation) });
    }
}

internal sealed class RischRescaleException(Expression argument, int factor) : Exception("rescale")
{
    public Expression Argument { get; } = argument;
    public int Factor { get; } = factor;
}

/// <summary>Writes an expression as an element of a tower of logarithmic and exponential extensions.</summary>
internal sealed class RischBuilder
{
    private readonly Dictionary<Expression, TowerElement> _map = [];
    private readonly Dictionary<Expression, int> _scales;
    private readonly Dictionary<int, Expression> _expArgument = [];

    public RischBuilder(string variable, Dictionary<Expression, int> scales, IReadOnlyList<string> parameters)
    {
        Tower = new RischTower(variable, parameters);
        _scales = scales;
    }

    public RischTower Tower { get; }

    private static RischUndecidedException No(string why) => new(why);

    /// <summary>Registers the exponentials and logarithms first, so that a tangent becomes the last extension of the tower.</summary>
    public void PrimeMonomials(Expression f)
    {
        if (!f.ToString().Contains("tan(", StringComparison.Ordinal))
        {
            return;
        }

        foreach (var node in Walk(f))
        {
            if (node is FunctionExpression { FunctionName: KnownFunctions.Exp or KnownFunctions.Ln } && !node.ToString().Contains("tan(", StringComparison.Ordinal))
            {
                Convert(node);
            }
        }
    }

    private static IEnumerable<Expression> Walk(Expression e)
    {
        yield return e;
        IEnumerable<Expression> kids = e switch
        {
            AddExpression a => [a.Left, a.Right],
            SubtractExpression a => [a.Left, a.Right],
            MultiplyExpression a => [a.Left, a.Right],
            DivideExpression a => [a.Left, a.Right],
            NegateExpression a => [a.Operand],
            PowerExpression a => [a.Base, a.Exponent],
            FunctionExpression a => [a.Argument],
            _ => [],
        };
        foreach (var c in kids)
        {
            foreach (var d in Walk(c))
            {
                yield return d;
            }
        }
    }

    public TowerElement Convert(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c: return TowerElement.Constant(Tower, c.Value);
            case VariableExpression v:
                if (v.Name == Tower.Variable)
                {
                    return Tower.T(1);
                }

                if (Tower.Ring is { } ring && Tower.Parameters.Contains(v.Name))
                {
                    return TowerElement.Constant(Tower, Param.Variable(ring, v.Name));
                }

                throw No($"The integrand contains the unknown symbol {v.Name}.");
            case AddExpression a: return Convert(a.Left).Add(Convert(a.Right));
            case SubtractExpression s: return Convert(s.Left).Sub(Convert(s.Right));
            case MultiplyExpression m: return Convert(m.Left).Mul(Convert(m.Right));
            case DivideExpression d:
                {
                    var den = Convert(d.Right);
                    if (den.IsZero)
                    {
                        throw No("Division by zero.");
                    }

                    return Convert(d.Left).Div(den);
                }
            case NegateExpression n: return Convert(n.Operand).Neg();
            case PowerExpression p:
                {
                    if (p.Exponent is ConstantExpression ce)
                    {
                        if (!ce.Value.IsInteger)
                        {
                            throw No("Algebraic functions (non-integer powers) are not covered.");
                        }

                        if (BigInteger.Abs(ce.Value.Numerator) > 200)
                        {
                            throw No("Exponent too large.");
                        }

                        var b = Convert(p.Base);
                        if (b.IsZero && ce.Value.IsNegative)
                        {
                            throw No("Division by zero.");
                        }

                        return b.Pow((int)ce.Value.Numerator);
                    }
                    if (p.Base is FunctionExpression { FunctionName: "e" })
                    {
                        return Exp(p.Exponent);
                    }

                    if (p.Base.DependsOn(Tower.Variable))
                    {
                        // x^a with a letter exponent: the case a = -1 gives a logarithm instead of a power, so it is not decided generically
                        if (!p.Exponent.DependsOn(Tower.Variable))
                        {
                            throw No("A power with a symbolic exponent is not decided (the exponent -1 is special).");
                        }

                        return Exp(p.Exponent * Expression.Ln(p.Base));
                    }
                    throw No("Powers with a constant base other than e need the constant ln a.");
                }
            case FunctionExpression fn:
                {
                    var u = fn.Argument;
                    switch (fn.FunctionName)
                    {
                        case "exp": return Exp(u);
                        case "tan": return Tan(u);
                        case "ln" or "log":
                            return Log(u is FunctionExpression { FunctionName: KnownFunctions.Abs } ab ? ab.Argument : u);
                        case "sinh": return (Exp(u).Sub(Exp(-u))).Scale(new Rational(1, 2));
                        case "cosh": return (Exp(u).Add(Exp(-u))).Scale(new Rational(1, 2));
                        case "tanh" or "coth" or "sech" or "csch":
                            {
                                var ep = Exp(u);
                                var em = Exp(-u);
                                return fn.FunctionName switch
                                {
                                    "tanh" => ep.Sub(em).Div(ep.Add(em)),
                                    "coth" => ep.Add(em).Div(ep.Sub(em)),
                                    "sech" => TowerElement.Constant(Tower, 2).Div(ep.Add(em)),
                                    _ => TowerElement.Constant(Tower, 2).Div(ep.Sub(em)),
                                };
                            }
                        default:
                            if (!fn.DependsOn(Tower.Variable))
                            {
                                throw No($"The constant {fn.FunctionName} is not rational.");
                            }

                            throw No($"The function {fn.FunctionName} is not covered (only exp and ln).");
                    }
                }
            default: throw No($"Unsupported expression {e.GetType().Name}.");
        }
    }

    private List<(TowerElement Element, int Level)> Basis()
        => [.. Tower.Extensions.Select((x, i) => (x.Eta, i + 1)).Skip(1)];

    // tan u with a polynomial u in x becomes the tangent monomial t, Dt = u'(1 + t^2); it must be the only extension (K = Q(x)).
    private TowerElement Tan(Expression argument)
    {
        var key = Expression.Function("tan", argument);
        if (_map.TryGetValue(key, out var known))
        {
            return known;
        }
        // the tangent is the last extension, above at most one exponential or logarithm (see PrimeMonomials)
        if (Tower.Top > 2 || Tower.Extensions.Any(e => e.Kind == RischExtensionKind.Tangent))
        {
            throw No("The tangent can only follow a single exponential or logarithm.");
        }

        var u = Convert(argument);
        if (Tower.Top > 2 || !u.IsPolynomial || u.Level > 1 || u.IsConstant(out _))
        {
            throw No("The argument of the tangent must be a nonconstant polynomial in x.");
        }

        Tower.Add(new RischExtension(RischExtensionKind.Tangent, u, u.Derivative(), key));
        var value = Tower.T(Tower.Top);
        _map[key] = value;
        return value;
    }

    private TowerElement Log(Expression argument)
    {
        var key = Expression.Ln(argument);
        if (_map.TryGetValue(key, out var known))
        {
            return known;
        }

        var u = Convert(argument);
        if (Tower.Extensions.Any(e => e.Kind == RischExtensionKind.Tangent))
        {
            throw No("Logarithms next to the tangent are not covered.");
        }

        if (u.IsConstant(out _))
        {
            throw No("Logarithms of constants are not rational.");
        }

        var eta = u.Derivative().Div(u);
        var basis = Basis();
        var q = SolveSpan(basis.Select(b => b.Element).ToList(), eta);
        TowerElement value;
        if (q is not null)
        {
            // ln u = Σ q_k t_k (logs) + Σ q_j θ_j (exps) + constant; the constant must vanish
            value = TowerElement.Constant(Tower, 0);
            var lcm = BigInteger.One;
            foreach (var r in q)
            {
                lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, r.Denominator) * r.Denominator;
            }

            var ratio = u.Pow((int)lcm);
            for (int i = 0; i < basis.Count; i++)
            {
                if (q[i].IsZero)
                {
                    continue;
                }

                int L = basis[i].Level;
                var ext = Tower[L];
                var k = q[i] * new Rational(lcm);
                if (BigInteger.Abs(k.Numerator) > 200)
                {
                    throw No("Exponent too large.");
                }

                if (ext.Kind == RischExtensionKind.Logarithm)
                {
                    value = value.Add(Tower.T(L).Scale(q[i]));
                    ratio = ratio.Div(ext.Argument!.Pow((int)k.Numerator));
                }
                else
                {
                    value = value.Add(ext.Argument!.Scale(q[i]));
                    ratio = ratio.Div(Tower.T(L).Pow((int)k.Numerator));
                }
            }
            if (!ratio.IsRational(out var c) || Rational.Abs(c) != Rational.One)
            {
                throw No("The logarithm differs from the tower by a constant ln c.");
            }

            _map[key] = value;
            return value;
        }
        Tower.Add(new RischExtension(RischExtensionKind.Logarithm, u, eta, Expression.Ln(argument)));
        value = Tower.T(Tower.Top);
        _map[key] = value;
        return value;
    }

    private TowerElement Exp(Expression argument)
    {
        var key = Expression.Exp(argument);
        if (_map.TryGetValue(key, out var known))
        {
            return known;
        }

        var theta = Convert(argument);
        if (Tower.Extensions.Any(e => e.Kind == RischExtensionKind.Tangent))
        {
            throw No("Exponentials next to the tangent are not covered.");
        }

        if (theta.IsConstant(out var c0))
        {
            if (c0.IsZero)
            {
                return TowerElement.Constant(Tower, 1);
            }

            throw No("e to a rational power is not rational.");
        }
        var dtheta = theta.Derivative();
        var basis = Basis();
        var q = SolveSpan(basis.Select(b => b.Element).ToList(), dtheta);
        TowerElement value;
        if (q is not null)
        {
            var rest = theta;
            value = TowerElement.Constant(Tower, 1);
            for (int i = 0; i < basis.Count; i++)
            {
                if (q[i].IsZero)
                {
                    continue;
                }

                int L = basis[i].Level;
                var ext = Tower[L];
                rest = rest.Sub(ext.Kind == RischExtensionKind.Logarithm ? Tower.T(L).Scale(q[i]) : ext.Argument!.Scale(q[i]));
                if (!q[i].IsInteger)
                {
                    if (ext.Kind == RischExtensionKind.Exponential)
                    {
                        throw new RischRescaleException(_expArgument[L], (int)q[i].Denominator);
                    }

                    throw No("Algebraic dependency between exponential and logarithm.");
                }
                if (BigInteger.Abs(q[i].Numerator) > 200)
                {
                    throw No("Exponent too large.");
                }

                var b = ext.Kind == RischExtensionKind.Logarithm ? ext.Argument! : Tower.T(L);
                value = value.Mul(b.Pow((int)q[i].Numerator));
            }
            if (!rest.IsRational(out var c) || !c.IsZero)
            {
                throw No("The exponential differs from the tower by a constant factor e^c.");
            }

            _map[key] = value;
            return value;
        }
        int scale = _scales.GetValueOrDefault(argument, 1);
        var th = theta.Scale(new Rational(1, scale));
        Tower.Add(new RischExtension(RischExtensionKind.Exponential, th, dtheta.Scale(new Rational(1, scale)),
            Expression.Exp(scale == 1 ? argument : (argument / Expression.Constant(scale)).Tidy())));
        _expArgument[Tower.Top] = argument;
        value = Tower.T(Tower.Top).Pow(scale);
        _map[key] = value;
        return value;
    }

    /// <summary>Rational $q$ with $\sum q_i b_i = w$, or <c>null</c>.</summary>
    private Rational[]? SolveSpan(List<TowerElement> basis, TowerElement w)
    {
        if (basis.Count == 0)
        {
            return null;
        }

        var rows = new List<Rational[]>();
        var rhs = new List<Rational>();
        int needed = basis.Count + 3;
        for (int trial = 0; trial < 40 && rows.Count < needed; trial++)
        {
            for (int k = 0; k < Tower.ParamValues.Length; k++)
            {
                Tower.ParamValues[k] = new Rational(11 + 4 * trial + 7 * k, 3 + trial + 2 * k);
            }

            var point = new Rational[Tower.Top];
            for (int l = 0; l < point.Length; l++)
            {
                point[l] = new Rational(7 + 3 * trial + 5 * l, 5 + trial + 2 * l * l);
            }

            try
            {
                var row = basis.Select(b => b.Evaluate(point)).ToArray();
                var r = w.Evaluate(point);
                rows.Add(row);
                rhs.Add(r);
            }
            catch (DivideByZeroException) { }
        }
        if (rows.Count < needed)
        {
            throw No("Could not sample the tower.");
        }

        var sol = RischLinear.Solve(rows, rhs, basis.Count);
        if (sol is null)
        {
            return null;
        }

        var check = w.Neg();
        for (int i = 0; i < basis.Count; i++)
        {
            check = check.Add(basis[i].Scale(sol[i]));
        }

        return check.IsZero ? sol : null;
    }
}
