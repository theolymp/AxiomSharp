using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>A piece $f(x)$ of a piecewise defined function on $[\text{From}, \text{To}]$.</summary>
/// <param name="From">Left end of the interval.</param>
/// <param name="To">Right end of the interval.</param>
/// <param name="Function">The function on the interval.</param>
public sealed record FourierPiece(Expression From, Expression To, Expression Function);

/// <summary>Result of the Parseval check $\frac1L\int_{-L}^{L} f^2\,dx = \frac{a_0^2}{2} + \sum_{n\ge1}(a_n^2 + b_n^2)$.</summary>
/// <param name="MeanSquare">Left-hand side $\frac1L\int_{-L}^{L} f^2\,dx$.</param>
/// <param name="PartialSum">Right-hand side truncated after <paramref name="Terms"/> terms (it increases towards the left-hand side).</param>
/// <param name="Terms">Number of harmonics in the partial sum.</param>
public sealed record ParsevalCheck(Rational MeanSquare, Rational PartialSum, int Terms)
{
    /// <summary>Left-hand side minus partial sum (the energy of the omitted harmonics, $\ge 0$).</summary>
    public Rational Remainder => MeanSquare - PartialSum;
}

/// <summary>
/// Fourier series of a function on $[-L, L]$ (period $2L$):
/// $f(x) \sim \frac{a_0}{2} + \sum_{n=1}^{\infty}\left(a_n\cos\frac{n\pi x}{L} + b_n\sin\frac{n\pi x}{L}\right)$ with
/// $a_n = \frac1L\int_{-L}^{L} f(x)\cos\frac{n\pi x}{L}\,dx$ and $b_n = \frac1L\int_{-L}^{L} f(x)\sin\frac{n\pi x}{L}\,dx$.
/// </summary>
/// <remarks>
/// For polynomial pieces the coefficients are computed in closed form in $n$ by repeated integration by parts,
/// $\int p(x)\cos kx\,dx = \sum_{j\ge0}(-1)^j p^{(j)}(x)\,V_{j+1}(x)$ with the repeated antiderivatives $V_m$ of $\cos kx$,
/// using $\sin n\pi = 0$ and $\cos n\pi = (-1)^n$. Pieces $\sum c\,x^me^{ax}$ (exponential polynomials, constants $c$, $a$ of any
/// kind) also have a closed form, from $\int x^me^{\lambda x}\,dx$ with $\lambda = a + ik$, and so have products of such terms with
/// sines and cosines of linear arguments, e.g. $x e^x\sin x$. Resonant indices (only terms without exponential factor) get their
/// own exact values. Other pieces are integrated for each
/// $n$ by the antiderivative engine (this needs $L$ to be a rational multiple of $\pi$, so that the frequencies $n\pi/L$ are
/// rational). $L$ may be any positive constant (for example $\sqrt2$); end points may be irrational.
/// <c>abs</c>, <c>sgn</c> and <c>heaviside</c> of linear arguments are split into pieces automatically.
/// </remarks>
public static class FourierSeries
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static FourierSeriesResult Compute(Expression function, VariableExpression variable, Expression halfPeriod)
        => Compute(Checked([function], variable)[0], variable.Name, halfPeriod).For(variable);

    // the coefficients are computed when they are asked for, by name: no letter may have the name of the variable
    private static Expression[] Checked(Expression[] functions, VariableExpression variable)
        => functions.SelectMany(f => f.GetSymbols()).Any(s => s != variable.Symbol && s.ToString() == variable.Name)
            ? throw new ArgumentException($"The function contains another symbol with the name {variable.Name}; rename it.", nameof(functions)) : functions;

    /// <summary>Fourier series of <paramref name="function"/> on $[-L, L]$, $L$ = <paramref name="halfPeriod"/> (a positive constant).</summary>
    public static FourierSeriesResult Compute(Expression function, string variable, Expression halfPeriod)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(halfPeriod);
        var pieces = Split(new FourierPiece(-halfPeriod, halfPeriod, function), variable).ToList();
        return Compute(pieces, variable, halfPeriod);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static FourierSeriesResult Compute(IReadOnlyList<FourierPiece> pieces, VariableExpression variable, Expression halfPeriod)
    {
        Checked([.. pieces.Select(p => p.Function)], variable);
        return ByName(pieces, variable.Name, halfPeriod).For(variable);
    }

    /// <summary>Fourier series of a piecewise defined function; the pieces must cover $[-L, L]$.</summary>
    public static FourierSeriesResult Compute(IReadOnlyList<FourierPiece> pieces, string variable, Expression halfPeriod)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        // the name means the variable of that name in the pieces, and the result gives that one back
        return ByName(pieces, variable, halfPeriod).For(SymbolIsolation.Meant([.. pieces.SelectMany(p => p.Function.GetSymbols())], variable));
    }

    private static FourierSeriesResult ByName(IReadOnlyList<FourierPiece> pieces, string variable, Expression halfPeriod)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        if (pieces.Count == 0)
        {
            throw new ArgumentException("At least one piece is required.", nameof(pieces));
        }

        var all = pieces.SelectMany(p => Split(p, variable)).ToList();
        return new FourierSeriesResult(all, variable, halfPeriod);
    }

    /// <summary>Splits at the zeros of the arguments of <c>abs</c>, <c>sgn</c>, <c>heaviside</c> and replaces them by their values.</summary>
    private static IEnumerable<FourierPiece> Split(FourierPiece piece, string x)
    {
        var node = Find(piece.Function, x);
        if (node is null) { yield return piece; yield break; }
        var (fn, u) = node.Value;
        if (!Polynomial.TryFrom(u, x, out var p) || p.Degree != 1)
        {
            if (SplitAtZeros(piece, x, fn, u) is { } parts)
            {
                foreach (var q in parts.SelectMany(part => Split(part, x)))
                {
                    yield return q;
                }

                yield break;
            }

            yield return piece;
            yield break;
        }
        var root = -p[0] / p[1];
        var lo = FourierSeriesResult.Numeric(piece.From);
        var hi = FourierSeriesResult.Numeric(piece.To);
        var original = new FunctionExpression(fn, u);
        Expression Value(int sign) => fn switch   // sign of u on the sub-interval
        {
            "abs" => sign > 0 ? u : -u,
            "heaviside" or "step" => Expression.Constant(sign > 0 ? Rational.One : Rational.Zero),
            _ => Expression.Constant(sign),
        };
        int leftSign = p[1].IsPositive ? -1 : 1;
        if (root > lo && root < hi)
        {
            var r = Expression.Constant(root);
            foreach (var q in Split(piece with { To = r, Function = Replace(piece.Function, original, Value(leftSign)) }, x))
            {
                yield return q;
            }

            foreach (var q in Split(piece with { From = r, Function = Replace(piece.Function, original, Value(-leftSign)) }, x))
            {
                yield return q;
            }
        }
        else
        {
            var mid = (lo + hi) / 2;
            int sign = (p[1] * mid + p[0]).IsPositive ? 1 : -1;
            foreach (var q in Split(piece with { Function = Replace(piece.Function, original, Value(sign)) }, x))
            {
                yield return q;
            }
        }
    }

    /// <summary>
    /// Splits <c>abs</c>, <c>sgn</c> or the step function of $\sin(bx+d)$, $\cos(bx+d)$ (rational $b$, $d$ a rational multiple
    /// of $\pi$) at the zeros inside the piece; <c>null</c> for other arguments.
    /// </summary>
    private static List<FourierPiece>? SplitAtZeros(FourierPiece piece, string x, string fn, Expression u)
    {
        if (u is not FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } trig || trig.GetType() != typeof(FunctionExpression)
            || PolynomialSystems.CoefficientList(PolynomialSystems.Normal(trig.Argument), x) is not { Count: 2 } cl
            || PolynomialSystems.Normal(cl[1]) is not ConstantExpression { Value: var b } || b.IsZero)
        {
            return null;
        }

        var shift = Rational.Zero;
        if (!PolynomialSystems.IsZero(cl[0]) && !Transforms.IsPiMultiple(cl[0].Tidy(), out shift))
        {
            return null;
        }

        // zeros: bx + d = (j + offset) pi
        var offset = (trig.FunctionName == KnownFunctions.Cos ? new Rational(1, 2) : Rational.Zero) - shift;
        var lo = FourierSeriesResult.Numeric(piece.From);
        var hi = FourierSeriesResult.Numeric(piece.To);
        var pi = FourierSeriesResult.Numeric(Expression.Pi);
        var margin = new Rational(1, 1_000_000_000);
        var first = Rational.Floor(Rational.Min(lo * b, hi * b) / pi - offset);
        var last = Rational.Ceiling(Rational.Max(lo * b, hi * b) / pi - offset);
        if (last - first > 64)
        {
            return null;
        }

        var zeros = new List<Rational>();
        for (var j = first; j <= last; j += 1)
        {
            var r = (j + offset) / b;
            if (r * pi - lo > margin && hi - r * pi > margin)
            {
                zeros.Add(r);
            }
        }

        zeros.Sort();
        var bounds = new List<Expression> { piece.From };
        bounds.AddRange(zeros.Select(r => (Expression.Constant(r) * Expression.Pi).Tidy()));
        bounds.Add(piece.To);
        var original = new FunctionExpression(fn, u);
        var result = new List<FourierPiece>();
        for (int i = 0; i + 1 < bounds.Count; i++)
        {
            var mid = (FourierSeriesResult.Numeric(bounds[i]) + FourierSeriesResult.Numeric(bounds[i + 1])) / 2;
            var positive = FourierSeriesResult.Numeric(u.Substitute(x, Expression.Constant(mid))).IsPositive;
            Expression value = fn switch
            {
                "abs" => positive ? u : -u,
                "heaviside" or "step" => Expression.Constant(positive ? Rational.One : Rational.Zero),
                _ => Expression.Constant(positive ? Rational.One : Rational.NegativeOne),
            };
            result.Add(new FourierPiece(bounds[i], bounds[i + 1], Replace(piece.Function, original, value)));
        }

        return result;
    }

    private static (string Name, Expression Argument)? Find(Expression e, string x)
    {
        if (e is FunctionExpression f && f.GetType() == typeof(FunctionExpression)
            && f.FunctionName.ToLowerInvariant() is "abs" or "sgn" or "sign" or "heaviside" or "step" && f.Argument.DependsOn(x))
        {
            return (f.FunctionName, f.Argument);
        }

        foreach (var c in e.GetChildren())
        {
            if (Find(c, x) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    internal static Expression Replace(Expression e, Expression target, Expression replacement)
    {
        if (e.Equals(target))
        {
            return replacement;
        }

        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        var replaced = children.Select(c => Replace(c, target, replacement)).ToList();
        return replaced.SequenceEqual(children) ? e : e.WithChildren(replaced);
    }
}

/// <summary>The coefficients and partial sums of a Fourier series (see <see cref="FourierSeries"/>).</summary>
public sealed partial class FourierSeriesResult
{
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);
    private static readonly Expression One = Expression.Constant(Rational.One);
    private readonly IReadOnlyList<FourierPiece> _pieces;
    private Expression _x;
    private readonly Expression _kappa;        // π/L, so that the frequency is k = κ n
    private readonly Rational? _piMultiple;    // L = c π
    private readonly bool _generalLength;      // L another positive constant (for example √2): no rational scales
    private readonly Dictionary<int, Expression> _a = [];
    private readonly Dictionary<int, Expression> _b = [];

    /// <summary>The symbol $n$ used in <see cref="An"/> and <see cref="Bn"/>.</summary>
    public static Expression N { get; } = Expression.Variable("n");

    /// <summary>Half period $L$.</summary>
    public Expression HalfPeriod { get; }

    /// <summary>The variable $x$.</summary>
    public string Variable { get; }

    /// <summary>The pieces used (after splitting <c>abs</c>, <c>sgn</c>, <c>heaviside</c>).</summary>
    public IReadOnlyList<FourierPiece> Pieces => _pieces;

    /// <summary>$a_0 = \frac1L\int_{-L}^{L} f\,dx$ (the series starts with $a_0/2$).</summary>
    public Expression A0 { get; }

    /// <summary>$a_n$ as a closed form in <see cref="N"/>, or <c>null</c> if a piece has no closed form (see <see cref="FourierSeries"/>).</summary>
    public Expression? An { get; }

    /// <summary>$b_n$ as a closed form in <see cref="N"/>, or <c>null</c> if a piece has no closed form (see <see cref="FourierSeries"/>).</summary>
    public Expression? Bn { get; }

    // the partial sums use the symbol that was passed
    internal FourierSeriesResult For(VariableExpression variable)
    {
        _x = variable;
        return this;
    }

    internal FourierSeriesResult(IReadOnlyList<FourierPiece> pieces, string variable, Expression halfPeriod)
    {
        _pieces = pieces;
        Variable = variable;
        HalfPeriod = halfPeriod.Tidy();
        _x = Expression.Variable(variable);
        if (Transforms.IsPiMultiple(HalfPeriod, out var c) && !c.IsZero && HalfPeriod is not ConstantExpression)
        {
            _piMultiple = c;
            _kappa = Expression.Constant(1 / c);
        }
        else if (HalfPeriod is ConstantExpression { Value: var l } && l.IsPositive)
        {
            _kappa = Expression.Constant(1 / l) * Expression.Pi;
        }
        else if (HalfPeriod.GetVariables().IsEmpty && LimitAlgebra.Approximate(HalfPeriod) is { IsPositive: true })
        {
            _generalLength = true;
            _kappa = (Expression.Pi / HalfPeriod).Tidy();
        }
        else
        {
            throw new ArgumentException("The half period must be a positive constant.", nameof(halfPeriod));
        }

        Steps.AddFormula("Fourier coefficients",
            $"a_n = \\frac{{1}}{{L}}\\int_{{-L}}^{{L}} f({variable})\\cos\\frac{{n\\pi {variable}}}{{L}}\\,d{variable},\\quad b_n = \\frac{{1}}{{L}}\\int_{{-L}}^{{L}} f({variable})\\sin\\frac{{n\\pi {variable}}}{{L}}\\,d{variable},\\quad L = {HalfPeriod.ToLatex()}");
        bool polynomial = _pieces.All(p => Polynomial.TryFrom(p.Function, variable, out _));
        bool exponentialPolynomial = !polynomial
            && _pieces.All(p => Polynomial.TryFrom(p.Function, variable, out _) || ExpPolyTerms(p.Function) is not null);
        bool products = !polynomial && !exponentialPolynomial && TryTrigTerms();
        // with exponential factors times sines the closed formula at n = 0 needs no antiderivative of the product
        if (!polynomial && !exponentialPolynomial && !products && TryRationalTrig())
        {
            var constant = _rational!.Coefficient(0);
            A0 = Simplify(2 * constant.Re);
            (An, Bn) = RationalClosed();
            ResonantIndices = [.. Enumerable.Range(1, Math.Max(0, _rational.Degree - 1))];
            var below = ResonantIndices.Count == 0 ? "" : $" (for n \\ge {_rational.Degree}; smaller n are finite sums)";
            var valid = Conditions.Count == 0 ? "" : $", valid for {string.Join(", ", Conditions)}";
            Steps.AddFormula("Constant term", $"a_0 = {A0.ToLatex()}", "a_0");
            Steps.AddFormula("Coefficients in closed form (geometric series in e^{ix})" + below + valid,
                $"a_n = {An.ToLatex()},\\quad b_n = {Bn.ToLatex()}", "geometric series");
            return;
        }

        A0 = polynomial && ConstantTerm(square: false) is { } a0 ? a0.ToExpression()
            : products && _trigTerms!.Any(p => p.Terms.Any(t => !PolynomialSystems.IsZero(t.A)))
                ? Simplify(TrigProductIntegral(cosine: true, Zero))
                : Simplify(Integrate(p => PolyIntegral(p.Poly, p.Piece), (f, p) => EngineIntegral(f, p)));
        Steps.AddFormula("Constant term", $"a_0 = {A0.ToLatex()}", "a_0");
        if (polynomial)
        {
            _closedA = ClosedTerms(cosine: true);
            _closedB = ClosedTerms(cosine: false);
            An = _closedA is null ? Simplify(Integrate(p => TrigPolyIntegral(p.Poly, p.Piece, cosine: true), null)) : ClosedExpression(_closedA);
            Bn = _closedB is null ? Simplify(Integrate(p => TrigPolyIntegral(p.Poly, p.Piece, cosine: false), null)) : ClosedExpression(_closedB);
            Steps.AddFormula("Coefficients in closed form (integration by parts, sin nπ = 0, cos nπ = (-1)^n)",
                $"a_n = {An.ToLatex()},\\quad b_n = {Bn.ToLatex()}", "integration by parts");
        }
        else if (exponentialPolynomial)
        {
            An = Simplify(Integrate(p => TrigPolyIntegral(p.Poly, p.Piece, cosine: true), (f, piece) => ExpTrigIntegral(f, piece, cosine: true)));
            Bn = Simplify(Integrate(p => TrigPolyIntegral(p.Poly, p.Piece, cosine: false), (f, piece) => ExpTrigIntegral(f, piece, cosine: false)));
            Steps.AddFormula("Coefficients in closed form (pieces c x^m e^{ax}, λ = a + ik)",
                $"a_n = {An.ToLatex()},\\quad b_n = {Bn.ToLatex()}", "complex exponential");
        }
        else if (products)
        {
            An = Simplify(TrigProductIntegral(cosine: true, N));
            Bn = Simplify(TrigProductIntegral(cosine: false, N));
            var resonances = ResonantIndices.Count == 0 ? "" : $" (not for n = {string.Join(", ", ResonantIndices)})";
            Steps.AddFormula("Coefficients in closed form (product-to-sum identities, then integration by parts)" + resonances,
                $"a_n = {An.ToLatex()},\\quad b_n = {Bn.ToLatex()}", "product to sum");
        }
        else
        {
            Steps.Add("A piece is not a polynomial: the coefficients are integrated for each n separately");
        }
    }

    #region Closed forms with rational coefficients in powers of π

    /// <summary>$\sum_e r_e\pi^{e}$ with rational $r_e$.</summary>
    private sealed class PiPoly
    {
        public readonly SortedDictionary<int, Rational> Terms = [];

        public static PiPoly Of(Rational r, int e = 0)
        {
            var p = new PiPoly();
            if (!r.IsZero)
            {
                p.Terms[e] = r;
            }

            return p;
        }

        public void Add(PiPoly o, Rational scale, int shift)
        {
            foreach (var (e, r) in o.Terms)
            {
                var v = (Terms.TryGetValue(e + shift, out var old) ? old : Rational.Zero) + scale * r;
                if (v.IsZero)
                {
                    Terms.Remove(e + shift);
                }
                else
                {
                    Terms[e + shift] = v;
                }
            }
        }

        public bool IsZero => Terms.Count == 0;

        public Expression ToExpression()
        {
            Expression? acc = null;
            foreach (var (e, r) in Terms.Reverse())
            {
                var mag = Magnitude(Rational.Abs(r), e);
                acc = acc is null ? (r.IsNegative ? -mag : mag) : r.IsNegative ? acc - mag : acc + mag;
            }
            return acc ?? Zero;
        }

        /// <summary>$\frac{p}{q}\pi^{e}\cdot$factor written as a fraction.</summary>
        public static Expression Magnitude(Rational r, int e, Expression? factor = null)
        {
            Expression? top = factor;
            if (!r.Numerator.IsOne || (top is null && e <= 0))
            {
                top = top is null ? Expression.Constant(new Rational(r.Numerator)) : Expression.Constant(new Rational(r.Numerator)) * top;
            }

            if (e > 0)
            {
                top = top is null ? PiPow(e) : top * PiPow(e);
            }

            Expression? den = r.Denominator.IsOne ? null : Expression.Constant(new Rational(r.Denominator));
            if (e < 0)
            {
                den = den is null ? PiPow(-e) : den * PiPow(-e);
            }

            top ??= One;
            return den is null ? top : top / den;
        }

        private static Expression PiPow(int e) => e == 1 ? Expression.Pi : Expression.Pow(Expression.Pi, Expression.Constant(e));
    }

    /// <summary>A bound as $c$ (power 0) or $c\pi$ (power 1).</summary>
    private static bool TryPiValue(Expression bound, out Rational c, out int power)
    {
        var b = bound.Tidy();
        power = 0;
        if (b is ConstantExpression { Value: var v }) { c = v; return true; }
        if (Transforms.IsPiMultiple(b, out c)) { power = 1; return true; }
        return false;
    }

    /// <summary>$p(b)$ as a polynomial in $\pi$ (or <c>null</c>).</summary>
    private static PiPoly? ValueAt(Polynomial<Rational> p, Expression bound)
    {
        if (!TryPiValue(bound, out var c, out var power))
        {
            return null;
        }

        var r = new PiPoly();
        for (int i = 0; i <= p.Degree; i++)
        {
            r.Add(PiPoly.Of(p[i] * Rational.Pow(c, i)), Rational.One, i * power);
        }

        return r;
    }

    /// <summary>$1/L$ and $1/\kappa$ as (rational, power of π).</summary>
    private (Rational InvL, int InvLPower, Rational InvKappa, int InvKappaPower) Scales()
        => _piMultiple is { } c ? (1 / c, -1, c, 0) : (1 / ((ConstantExpression)HalfPeriod).Value, 0, ((ConstantExpression)HalfPeriod).Value, -1);

    private PiPoly? ConstantTerm(bool square)
    {
        if (_generalLength)
        {
            return null;
        }

        var (invL, invLPower, _, _) = Scales();
        var total = new PiPoly();
        foreach (var piece in _pieces)
        {
            if (!Polynomial.TryFrom(piece.Function, Variable, out var p))
            {
                return null;
            }

            var P = (square ? p * p : p).Integral();
            if (ValueAt(P, piece.To) is not { } hi || ValueAt(P, piece.From) is not { } lo)
            {
                return null;
            }

            total.Add(hi, invL, invLPower);
            total.Add(lo, -invL, invLPower);
        }
        return total;
    }

    private readonly List<(PiPoly Coefficient, Expression? Trig, int M)>? _closedA;
    private readonly List<(PiPoly Coefficient, Expression? Trig, int M)>? _closedB;

    /// <summary>
    /// The terms $c\cdot T/n^{m}$ of $a_n$ (or $b_n$): tabular integration by parts, $T \in \{1, (-1)^n, \sin n\pi r, \cos n\pi r\}$.
    /// </summary>
    private List<(PiPoly Coefficient, Expression? Trig, int M)>? ClosedTerms(bool cosine)
    {
        if (_generalLength)
        {
            return null;
        }

        var (invL, invLPower, invKappa, invKappaPower) = Scales();
        var list = new List<(PiPoly Coefficient, Expression? Trig, int M)>();
        void Add(PiPoly c, Rational scale, int shift, Expression? trig, int m)
        {
            int i = list.FindIndex(t => t.M == m && Equals(t.Trig, trig));
            if (i < 0) { list.Add((new PiPoly(), trig, m)); i = list.Count - 1; }
            list[i].Coefficient.Add(c, scale, shift);
        }
        foreach (var piece in _pieces)
        {
            if (!Polynomial.TryFrom(piece.Function, Variable, out var p))
            {
                return null;
            }

            foreach (var (bound, side) in new[] { (piece.To, 1), (piece.From, -1) })
            {
                var (s, c) = TrigAt(bound, N);
                var d = p;
                for (int j = 0; !d.IsZero; j++, d = d.Derivative())
                {
                    int m = j + 1;
                    int phase = (m + (cosine ? 0 : 1)) % 4;
                    var (trig, sign) = phase switch { 1 => (s, 1), 2 => (c, -1), 3 => (s, -1), _ => (c, 1) };
                    if (trig.IsZero)
                    {
                        continue;
                    }

                    if (ValueAt(d, bound) is not { } value)
                    {
                        return null;
                    }

                    if (value.IsZero)
                    {
                        continue;
                    }

                    int total = side * sign * (j % 2 == 0 ? 1 : -1);
                    // value · trig / k^m · (1/L), k = κ n
                    Add(value, total * invL * Rational.Pow(invKappa, m), invLPower + m * invKappaPower, trig.IsOne ? null : trig, m);
                }
            }
        }
        list.RemoveAll(t => t.Coefficient.IsZero);
        return list;
    }

    /// <summary>The closed form $\sum_m \frac{g_m\,(\sum_T r_T\,T)\,\pi^{e}}{n^m}$ with the rational content $g_m$ pulled out.</summary>
    private static Expression ClosedExpression(List<(PiPoly Coefficient, Expression? Trig, int M)> terms)
    {
        Expression? acc = null;
        foreach (var group in terms.GroupBy(t => t.M).OrderBy(g => g.Key))
        {
            int m = group.Key;
            var items = group.ToList();
            var nPow = m == 1 ? N : Expression.Pow(N, Expression.Constant(m));
            Expression term;
            bool negative = false;
            var exponents = items.SelectMany(i => i.Coefficient.Terms.Keys).Distinct().ToList();
            if (exponents.Count == 1 && items.All(i => i.Coefficient.Terms.Count == 1))
            {
                int e = exponents[0];
                var rs = items.Select(i => i.Coefficient.Terms[e]).ToList();
                var g = Content(rs);
                if (rs[0].IsNegative)
                {
                    g = -g;
                }

                var inner = Transforms.Combination(items.Select((it, k) => (rs[k] / g, Rational.Zero, Rational.One, it.Trig)));
                negative = g.IsNegative;
                term = PiPoly.Magnitude(Rational.Abs(g), e, inner.IsOne ? null : inner);
                term = term is DivideExpression dv ? dv.Left / (dv.Right * nPow) : term / nPow;
            }
            else
            {
                Expression inner = Zero;
                foreach (var it in items)
                {
                    var c = it.Coefficient.ToExpression();
                    var part = it.Trig is null ? c : c * it.Trig;
                    inner = inner.IsZero ? part : inner + part;
                }
                term = inner / nPow;
            }
            acc = acc is null ? (negative ? -term : term) : negative ? acc - term : acc + term;
        }
        return acc ?? Zero;
    }

    private static Rational Content(List<Rational> rs)
    {
        System.Numerics.BigInteger num = 0, den = 1;
        foreach (var r in rs)
        {
            num = System.Numerics.BigInteger.GreatestCommonDivisor(num, r.Numerator);
            den = den / System.Numerics.BigInteger.GreatestCommonDivisor(den, r.Denominator) * r.Denominator;
        }
        return num.IsZero ? Rational.One : new Rational(num, den);
    }

    /// <summary>Evaluates closed-form terms at an integer $n$, exactly.</summary>
    private static Expression EvaluateClosed(List<(PiPoly Coefficient, Expression? Trig, int M)> terms, int n)
    {
        var total = new PiPoly();
        Expression? symbolic = null;
        foreach (var (coef, trig, m) in terms)
        {
            var scale = 1 / Rational.Pow(n, m);
            if (trig is null) { total.Add(coef, scale, 0); continue; }
            var v = Exact(trig.Substitute(N, Expression.Constant(n))).Tidy();
            if (v is ConstantExpression { Value: var tv }) { total.Add(coef, scale * tv, 0); continue; }
            var part = Expression.Constant(scale) * coef.ToExpression() * v;
            symbolic = symbolic is null ? part : symbolic + part;
        }
        var r = total.ToExpression();
        return symbolic is null ? r : (r.IsZero ? symbolic : r + symbolic);
    }

    #endregion

    #region Exponential-polynomial pieces

    /// <summary>The summands of a sum, signs moved into the terms.</summary>
    internal static IEnumerable<Expression> Summands(Expression e) => e switch
    {
        AddExpression a => Summands(a.Left).Concat(Summands(a.Right)),
        SubtractExpression s => Summands(s.Left).Concat(Summands(s.Right).Select(t => -t)),
        NegateExpression n => Summands(n.Operand).Select(t => -t),
        _ => [e],
    };

    /// <summary>
    /// Splits $f$ into terms $c\,x^m e^{ax}$ ($c$, $a$ constants, possibly irrational or symbolic), or <c>null</c> if some term has
    /// another shape.
    /// </summary>
    private List<(Expression C, int M, Expression A)>? ExpPolyTerms(Expression f)
    {
        var result = new List<(Expression, int, Expression)>();
        foreach (var term in Summands(f.Tidy()))
        {
            Expression c = One, a = Zero;
            int m = 0;
            bool Factor(Expression e, bool inverse)
            {
                if (!e.DependsOn(Variable)) { c = inverse ? c / e : c * e; return true; }
                if (inverse)
                {
                    return false;
                }

                switch (e)
                {
                    case MultiplyExpression mul: return Factor(mul.Left, false) && Factor(mul.Right, false);
                    case DivideExpression div: return Factor(div.Left, false) && Factor(div.Right, true);
                    case NegateExpression neg: c = -c; return Factor(neg.Operand, false);
                    case VariableExpression: m++; return true;
                    case PowerExpression { Base: VariableExpression, Exponent: ConstantExpression { Value: var k } } when k.IsInteger && !k.IsNegative && k < 64:
                        m += (int)k.Numerator; return true;
                    case FunctionExpression { FunctionName: KnownFunctions.Exp } exp when exp.GetType() == typeof(FunctionExpression):
                        if (PolynomialSystems.CoefficientList(PolynomialSystems.Normal(exp.Argument), Variable) is not { Count: <= 2 } cl
                            || cl.Any(x => x.DependsOn(Variable)))
                        {
                            return false;
                        }

                        if (cl.Count == 2)
                        {
                            a = (a + cl[1]).Tidy();
                        }

                        if (cl.Count >= 1 && !PolynomialSystems.IsZero(cl[0]))
                        {
                            c = c * Expression.Exp(cl[0]);
                        }

                        return true;
                    default: return false;
                }
            }
            if (!Factor(term, false))
            {
                return null;
            }

            result.Add((c.Tidy(), m, a));
        }
        return result;
    }

    /// <summary>
    /// $\int_\alpha^\beta f(x)\cos kx\,dx$ (or $\sin$) for $f = \sum c\,x^me^{ax}$ in closed form in $n$ ($k = \kappa n$): with
    /// $\lambda = a + ik$, $\int x^me^{\lambda x}dx = e^{\lambda x}\sum_{j=0}^{m}(-1)^j\frac{m!}{(m-j)!}\frac{x^{m-j}}{\lambda^{j+1}}$ and
    /// $\frac{1}{\lambda^{j+1}} = \frac{(a - ik)^{j+1}}{(a^2 + k^2)^{j+1}}$; the real (imaginary) part is the cosine (sine) integral.
    /// </summary>
    private Expression ExpTrigIntegral(Expression f, FourierPiece piece, bool cosine, Expression? nValue = null)
    {
        var terms = ExpPolyTerms(f) ?? throw new NotSupportedException($"No closed form for the Fourier coefficients of {f}.");
        var n = nValue ?? N;
        var k = (_kappa * n).Tidy();
        Expression Bound(Expression b)
        {
            var (s, cs) = TrigAt(b, n);
            Expression total = Zero;
            foreach (var (c, m, a) in terms)
            {
                var denominator = (a * a + k * k).Tidy();
                var ab = (a * b).Tidy();
                Expression growth = ab.IsZero ? One : Expression.Exp(ab);
                Expression sum = Zero;
                for (int j = 0; j <= m; j++)
                {
                    var (u, v) = ConjugatePower(a, k, j + 1);
                    var trig = cosine ? cs * u - s * v : cs * v + s * u;
                    var factor = Expression.Constant((j % 2 == 0 ? 1 : -1) * Falling(m, j)) * Pow(b, m - j);
                    sum += factor * trig / Pow(denominator, j + 1);
                }
                total += c * growth * sum;
            }
            return total;
        }
        return Bound(piece.To) - Bound(piece.From);
    }

    /// <summary>The real and imaginary part $U$, $V$ of $(a - ik)^p = U + iV$.</summary>
    internal static (Expression U, Expression V) ConjugatePower(Expression a, Expression k, int p)
    {
        Expression u = Zero, v = Zero;
        for (int r = 0; r <= p; r++)
        {
            var part = Expression.Constant(Binomial(p, r)) * Pow(a, p - r) * Pow(k, r);
            switch (r % 4)
            {
                case 0: u += part; break;
                case 1: v -= part; break;
                case 2: u -= part; break;
                default: v += part; break;
            }
        }

        return (u, v);
    }

    private static Expression Pow(Expression b, int e) => e == 0 ? One : e == 1 ? b : Expression.Pow(b, Expression.Constant(e));

    private static Rational Binomial(int n, int r)
    {
        Rational v = Rational.One;
        for (int i = 1; i <= r; i++)
        {
            v = v * (n - r + i) / i;
        }

        return v;
    }

    internal static Rational Falling(int m, int j)
    {
        Rational v = Rational.One;
        for (int i = 0; i < j; i++)
        {
            v *= m - i;
        }

        return v;
    }

    #endregion

    #region Integration

    private readonly record struct PieceInfo(FourierPiece Piece, Polynomial<Rational> Poly, Expression Function);

    private Expression Integrate(Func<PieceInfo, Expression> polynomial, Func<Expression, FourierPiece, Expression>? other)
    {
        Expression? sum = null;
        foreach (var piece in _pieces)
        {
            Expression part;
            if (Polynomial.TryFrom(piece.Function, Variable, out var p))
            {
                part = polynomial(new PieceInfo(piece, p, piece.Function));
            }
            else if (other is not null)
            {
                part = other(piece.Function, piece);
            }
            else
            {
                throw new InvalidOperationException("Closed form requires polynomial pieces.");
            }

            sum = sum is null ? part : sum + part;
        }
        return (One / HalfPeriod) * (sum ?? Zero);
    }

    private static Expression AtBound(Polynomial<Rational> p, Expression bound, Expression x)
        => bound is ConstantExpression { Value: var v } ? Expression.Constant(p.Evaluate(v)) : p.ToExpression(x).Substitute(((VariableExpression)x).Name, bound).Tidy();

    private static Expression PolyIntegral(Polynomial<Rational> p, FourierPiece piece)
    {
        var P = p.Integral();
        var x = Expression.Variable("x");
        return AtBound(P, piece.To.Tidy(), x) - AtBound(P, piece.From.Tidy(), x);
    }

    private Expression EngineIntegral(Expression integrand, FourierPiece piece)
    {
        var F = Antiderivatives.TryIntegrate(integrand, Variable)
            ?? throw new NotSupportedException($"No antiderivative found for {integrand}.");
        return F.Substitute(Variable, piece.To) - F.Substitute(Variable, piece.From);
    }

    /// <summary>$k\,b$ for the frequency $k = \kappa n$ at a bound $b$: $n\pi r$ with $r = b/L$ when it is rational.</summary>
    private (Expression Sin, Expression Cos) TrigAt(Expression bound, Expression n)
    {
        Rational? r = null;
        if (bound.Tidy() is ConstantExpression { Value: var bv })
        {
            if (_piMultiple is null && HalfPeriod is ConstantExpression { Value: var l })
            {
                r = bv / l;
            }
            else if (bv.IsZero)
            {
                r = Rational.Zero;
            }
        }
        else if (_piMultiple is { } c && Transforms.IsPiMultiple(bound.Tidy(), out var bc))
        {
            r = bc / c;
        }
        else if (_generalLength && PolynomialSystems.Normal(bound / HalfPeriod) is ConstantExpression { Value: var ratio })
        {
            r = ratio;
        }

        if (r is { } q)
        {
            if (q.IsInteger)
            {
                var parity = (q.Numerator % 2).IsZero;
                return (Zero, parity ? One : Expression.Pow(Expression.Constant(-1), n));
            }
            var arg = Expression.Constant(q) * Expression.Pi * n;
            return (Expression.Sin(arg), Expression.Cos(arg));
        }
        var a = (_kappa * n * bound).Tidy();
        return (Expression.Sin(a), Expression.Cos(a));
    }

    /// <summary>$\int_\alpha^\beta p(x)\cos kx\,dx$ (or $\sin$) in closed form, $k = \kappa n$.</summary>
    private Expression TrigPolyIntegral(Polynomial<Rational> p, FourierPiece piece, bool cosine, Expression? nValue = null)
    {
        var n = nValue ?? N;
        var k = (_kappa * n).Tidy();
        Expression Bound(Expression b)
        {
            var (s, c) = TrigAt(b, n);
            Expression? sum = null;
            var d = p;
            for (int j = 0; !d.IsZero; j++, d = d.Derivative())
            {
                // V_{m}: cos -> sin/k, -cos/k², -sin/k³, cos/k⁴ ; sin -> -cos/k, -sin/k², cos/k³, sin/k⁴
                int m = j + 1;
                int phase = (m + (cosine ? 0 : 1)) % 4;   // cos: m=1 sin, m=2 -cos, m=3 -sin, m=0 cos
                var (trig, sign) = phase switch { 1 => (s, 1), 2 => (c, -1), 3 => (s, -1), _ => (c, 1) };
                if (trig.IsZero)
                {
                    continue;
                }

                var value = AtBound(d, b.Tidy(), _x);
                if (value.IsZero)
                {
                    continue;
                }

                int total = sign * (j % 2 == 0 ? 1 : -1);
                var term = value * trig / (m == 1 ? k : Expression.Pow(k, Expression.Constant(m)));
                sum = sum is null ? (total > 0 ? term : -term) : total > 0 ? sum + term : sum - term;
            }
            return sum ?? Zero;
        }
        return Bound(piece.To) - Bound(piece.From);
    }

    #endregion

    /// <summary>Exact values of $\sin$, $\cos$ at rational multiples of $\pi$ and of $(-1)^n$, then tidied.</summary>
    private static Expression Simplify(Expression e) => Exact(e).Tidy();

    private static Expression Exact(Expression e)
    {
        var children = e.GetChildren();
        if (children.Count > 0)
        {
            var c = children.Select(Exact).ToList();
            if (!c.SequenceEqual(children))
            {
                e = e.WithChildren(c);
            }
        }
        if (e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } f && f.GetType() == typeof(FunctionExpression)
            && f.Argument.GetVariables().IsEmpty)
        {
            return Transforms.TrigValue(f.FunctionName, f.Argument);
        }

        return e;
    }

    /// <summary>$a_n$ for a given $n \ge 1$ (exact; $\pi$ stays symbolic).</summary>
    public Expression A(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        if (n == 0)
        {
            return A0;
        }

        if (_a.TryGetValue(n, out var v))
        {
            return v;
        }

        return _a[n] = Coefficient(n, cosine: true);
    }

    /// <summary>$b_n$ for a given $n \ge 1$.</summary>
    public Expression B(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(n);
        if (_b.TryGetValue(n, out var v))
        {
            return v;
        }

        return _b[n] = Coefficient(n, cosine: false);
    }

    private Expression Coefficient(int n, bool cosine)
    {
        if (_rational is not null)
        {
            return Antiderivatives.Quiet(() => RationalCoefficient(n, cosine));
        }

        if ((cosine ? _closedA : _closedB) is { } terms)
        {
            return EvaluateClosed(terms, n);
        }

        if (_trigTerms is not null)
        {
            // exact for every n, including the resonant ones
            return Antiderivatives.Quiet(() => Simplify(TrigProductIntegral(cosine, Expression.Constant(n))));
        }

        var closed = cosine ? An : Bn;
        if (closed is not null)
        {
            return Antiderivatives.Quiet(() => Simplify(closed.Substitute(N, Expression.Constant(n))));
        }

        if (_piMultiple is null)
        {
            throw new NotSupportedException("Non-polynomial pieces need a half period that is a rational multiple of π.");
        }

        var arg = (Expression.Constant(n * (1 / _piMultiple.Value)) * _x).Tidy();
        var trig = cosine ? Expression.Cos(arg) : Expression.Sin(arg);
        var value = Antiderivatives.Quiet(() => Integrate(p => TrigPolyIntegral(p.Poly, p.Piece, cosine, Expression.Constant(n)),
            (f, piece) => EngineIntegral(f * trig, piece)));
        return Simplify(value);
    }

    /// <summary>Complex coefficient $c_n = \frac{a_n - i b_n}{2}$ ($c_0 = a_0/2$, $c_{-n} = \overline{c_n}$) of $f \sim \sum c_n e^{in\pi x/L}$.</summary>
    public ComplexExpression C(int n)
    {
        if (n == 0)
        {
            return ComplexExpression.FromReal(Simplify(A0 / 2));
        }

        int m = Math.Abs(n);
        var half = Expression.Constant(new Rational(1, 2));
        var re = Simplify(half * A(m));
        var im = Simplify(half * B(m));
        return new ComplexExpression(re, n > 0 ? Simplify(-im) : im);
    }

    /// <summary>Partial sum $S_N(x) = \frac{a_0}{2} + \sum_{n=1}^{N}(a_n\cos\frac{n\pi x}{L} + b_n\sin\frac{n\pi x}{L})$.</summary>
    public Expression PartialSum(int terms)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(terms);
        var list = new List<Expression>();
        var a0 = Simplify(A0 / 2);
        if (!a0.IsZero)
        {
            list.Add(a0);
        }

        for (int n = 1; n <= terms; n++)
        {
            var arg = (_kappa * Expression.Constant(n) * _x).Tidy();
            var a = A(n);
            var b = B(n);
            if (!a.IsZero)
            {
                list.Add((a * Expression.Cos(arg)).Tidy());
            }

            if (!b.IsZero)
            {
                list.Add((b * Expression.Sin(arg)).Tidy());
            }
        }
        var sum = list.Count == 0 ? Zero : list.Aggregate((p, q) => p + q);
        Steps.AddFormula($"Partial sum S_{{{terms}}}", sum.ToLatex());
        return sum;
    }

    /// <summary>
    /// Parseval's identity: $\frac1L\int_{-L}^{L} f^2\,dx$ against $\frac{a_0^2}{2} + \sum_{n=1}^{N}(a_n^2 + b_n^2)$ (numerical values
    /// with <c>context.Digits</c> digits; the left side is exact for polynomial pieces).
    /// </summary>
    public ParsevalCheck Parseval(int terms, EvaluationContext? context = null)
    {
        var ctx = context ?? EvaluationContext.Empty;
        var lhsExpr = ConstantTerm(square: true)?.ToExpression() ?? Antiderivatives.Quiet(() => Simplify(Integrate(
            p => PolyIntegral(p.Poly * p.Poly, p.Piece),
            (f, piece) => EngineIntegral(f * f, piece))));
        var lhs = lhsExpr.Evaluate(ctx);
        var a0 = A0.Evaluate(ctx);
        var rhs = a0 * a0 / 2;
        for (int n = 1; n <= terms; n++)
        {
            var a = A(n).Evaluate(ctx);
            var b = B(n).Evaluate(ctx);
            rhs += a * a + b * b;
        }
        Steps.AddFormula("Parseval's identity", $"\\frac{{1}}{{L}}\\int_{{-L}}^{{L}} f^2\\,dx = {lhsExpr.ToLatex()} \\approx {LatexFormatter.Format(Rational.Round(lhs * 1_000_000) / 1_000_000)},\\quad \\frac{{a_0^2}}{{2}} + \\sum_{{n=1}}^{{{terms}}}(a_n^2 + b_n^2) \\approx {LatexFormatter.Format(Rational.Round(rhs * 1_000_000) / 1_000_000)}", approximate: true);
        return new ParsevalCheck(lhs, rhs, terms);
    }

    internal static Rational Numeric(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30));
}
