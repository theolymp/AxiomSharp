using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Antiderivatives
{
    /// <summary>
    /// Standard elliptic forms that have no elementary antiderivative, written with the incomplete integrals
    /// $F(\varphi, k) = \int_0^\varphi \frac{d\theta}{\sqrt{1 - k^2\sin^2\theta}}$ and $E(\varphi, k) = \int_0^\varphi \sqrt{1 - k^2\sin^2\theta}\,d\theta$
    /// (modulus $k$, as in <c>EllipticK</c>):
    /// $\int\frac{dg}{\sqrt{1 - k^2\sin^2 g}}$ and $\int\sqrt{1 - k^2\sin^2 g}\,dg$ for a linear $g$,
    /// $\int\frac{dx}{\sqrt{c_4x^4 + c_2x^2 + c_0}}$ with rational roots of the quartic in $x^2$ (scaled to $(1 - t^2)(1 - K t^2)$ with $x = pt$;
    /// a negative $K = -m$ uses the imaginary-modulus transformation $F(\varphi, ik) = \frac{1}{\sqrt{1 + k^2}}F(\theta, \frac{k}{\sqrt{1 + k^2}})$) and
    /// $\int\frac{\sqrt{1 - k^2x^2}}{\sqrt{1 - x^2}}\,dx$; the modulus may be a letter. A further factor $1/(1 - n\sin^2 g)$ or $1/(1 - nx^2)$ in the first-kind forms gives the third kind $\Pi(n; \varphi, k)$ (<c>EllipticPi</c>).
    /// Other cubics and quartics with rational coefficients are reduced by <c>RootForm</c> where it applies. The result is verified like every antiderivative.
    /// </summary>
    internal static Expression? TryElliptic(Expression f, string x) => TryLegendre(f, x) ?? EllipticAtRoots(f, x) ?? LinearTrigPole(f, x);

    // the forms that are read off the integrand: Legendre integrands and quartics in x²
    private static Expression? TryLegendre(Expression f, string x)
    {
        try { return Elliptic(f, x) is { } F && VerifyElliptic(F, f, x) ? F : null; }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// $\int \frac{dx}{(a + bT)\sqrt{1 - m\sin^2 x}}$ with $T = \sin x$ or $\cos x$, rational $a, b, m$, $a^2 \gt b^2$ and $0 \le m \lt 1$, so
    /// that the integrand is smooth on the whole line. Multiplying by $a - bT$ gives a third-kind integral from the even part
    /// $a/(a^2 - b^2T^2)$; in the odd part the other function $u$ of $x$ is substituted, and then $w = u/\sqrt{1 - m\sin^2 x}$
    /// leaves $\int dw/(A + Dw^2)$ with $A = a^2 - b^2$ and $D = b^2 - a^2m$ (sine) or $D = b^2 + Am$ (cosine).
    /// </summary>
    private static Expression? LinearTrigPole(Expression f, string x)
    {
        var coef = new List<Expression>();
        var atoms = new List<(Expression Base, Rational Exp)>();
        if (!Flatten(f, Rational.One, x, coef, atoms, 0) || atoms.Count != 2
            || atoms.FindIndex(t => t.Exp == Rational.NegativeOne) is var pole && pole < 0
            || atoms[1 - pole].Exp != new Rational(-1, 2))
        {
            return null;
        }

        var X = Expression.Variable(x);
        Polynomial<Rational>? In(Expression e, string function)
        {
            var v = Expression.Variable("_t_");
            var replaced = ReplaceNode(e, n => n is FunctionExpression { Argument: VariableExpression a } call && a.Name == x && call.FunctionName == function ? v : null);
            return !replaced.DependsOn(x) && Polynomial.TryFrom(replaced, "_t_", out var p) ? p : null;
        }

        var radicand = In(atoms[1 - pole].Base, "sin");
        if (radicand is not { Degree: <= 2 } || !radicand[1].IsZero || !radicand[0].IsPositive)
        {
            return null;
        }

        var m = -radicand[2] / radicand[0];
        foreach (var function in new[] { "sin", "cos" })
        {
            if (In(atoms[pole].Base, function) is not { Degree: 1 } linear)
            {
                continue;
            }

            var (a, b) = (linear[0], linear[1]);
            var A = a * a - b * b;
            if (!A.IsPositive || m.IsNegative || m >= Rational.One)
            {
                return null;
            }

            var sine = function == "sin";
            var n = sine ? b * b / (a * a) : -b * b / A;
            var even = Expression.Constant(sine ? Rational.One / a : a / A) * EllPi(Expression.Constant(n), X, RootExpr(m));
            var D = sine ? b * b - a * a * m : b * b + A * m;
            var w = (sine ? Expression.Cos(X) : Expression.Sin(X)) / Expression.Sqrt(1 - Expression.Constant(m) * Expression.Pow(Expression.Sin(X), Expression.Constant(2)));
            Expression odd;
            if (D.IsZero)
            {
                odd = w / Expression.Constant(A);
            }
            else if (D.IsPositive)
            {
                odd = Expression.Atan(RootExpr(D / A) * w) / RootExpr(A * D);
            }
            else
            {
                var (p, q) = (RootExpr(A), RootExpr(-D));
                odd = Expression.Log((p + q * w) / (p - q * w)) / (2 * RootExpr(-A * D));
            }

            // the odd part is +b∫du/… for the sine (du = -sin x dx) and -b∫du/… for the cosine
            var scale = coef.Aggregate(radicand[0] == Rational.One ? Expression.Constant(Rational.One) : Expression.Constant(Rational.One) / RootExpr(radicand[0]), (p, c) => p * c);
            var F = (scale * (even + Expression.Constant(sine ? b : -b) * odd)).Tidy();
            return Verify(F, f, x) ? F : null;
        }

        return null;
    }

    // letters are probed inside the domain of the moduli (|k| < 1, and the letters in decreasing order a > b > ... > 0, then the reverse order)
    private static bool VerifyElliptic(Expression F, Expression f, string x)
    {
        int n = f.GetVariables().Union(F.GetVariables()).Remove(x).Count;
        if (n == 0)
        {
            return Verify(F, f, x);
        }

        return Verify(F, f, x, i => new Rational(1, 3 + i)) || Verify(F, f, x, i => new Rational(1, 3 + n - 1 - i));
    }

    private static Expression? Elliptic(Expression f, string x)
    {
        const string V = "_s_";
        var coef = new List<Expression>();
        var atoms = new List<(Expression Base, Rational Exp)>();
        if (!Flatten(f, Rational.One, x, coef, atoms, 0) || atoms.Count is 0 or > 3)
        {
            return null;
        }

        // the variable of the radicands: x itself, or s = sin g for a linear g
        Expression? g = null;
        string? trig = null;
        bool Collect(Expression e)
        {
            if (e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } s && s.Argument.DependsOn(x))
            {
                if (g is not null && (!g.Equals(s.Argument) || trig != s.FunctionName))
                {
                    return false;
                }

                g = s.Argument;
                trig = s.FunctionName;
                return true;
            }
            return e.GetChildren().All(Collect);
        }
        if (!atoms.All(a => Collect(a.Base)))
        {
            return null;
        }

        Rational slope = Rational.One;
        string v = x;
        if (g is not null)
        {
            if (!IsLinear(g, x, out slope, out _) || slope.IsZero)
            {
                return null;
            }

            v = V;
            var sin = trig == "sin" ? Expression.Sin(g) : Expression.Cos(g);
            for (int i = 0; i < atoms.Count; i++)
            {
                var r = ReplaceNode(atoms[i].Base, e => e.Equals(sin) ? Expression.Variable(V) : null);
                if (r.DependsOn(x))
                {
                    return null;
                }

                atoms[i] = (r, atoms[i].Exp);
            }
            // cos g = sin(π/2 - g): the amplitude π/2 - g runs backwards
            if (trig == "cos") { g = Expression.Pi / 2 - g; slope = -slope; }
        }

        var polys = new List<Expression[]>();
        foreach (var (b, _) in atoms)
        {
            if (Coefficients(b, v) is { } cs)
            {
                polys.Add(cs);
            }
            else
            {
                return null;
            }
        }

        // a factor 1/(1 - n s²) (exponent -1) makes the integral one of the third kind
        Expression[]? pole = null;
        int pi = atoms.FindIndex(a => a.Exp == -Rational.One);
        if (pi >= 0)
        {
            pole = polys[pi];
            polys.RemoveAt(pi);
            atoms.RemoveAt(pi);
            if (atoms.Count == 0 || !atoms.All(a => a.Exp == -new Rational(1, 2)))
            {
                return null;
            }
        }
        else if (atoms.Count > 2)
        {
            return null;
        }

        var scale = Expression.Constant(Rational.One);
        foreach (var c in coef)
        {
            scale = scale * c;
        }

        Expression? result;
        var half = new Rational(1, 2);
        if (atoms.All(a => a.Exp == -half))
        {
            var P = polys.Aggregate(Multiply);
            if (P is null)
            {
                return null;
            }

            result = g is not null ? Legendre(P, scale, g, slope, ellipticE: false, pole)
                : (atoms.Count == 2 ? LetterQuartic(polys[0], polys[1], scale, x, pole) : null) ?? AlgebraicFirstKind(P, scale, x, pole);
        }
        else if (atoms.Count == 1 && atoms[0].Exp == half && g is not null && pole is null)
        {
            result = TrigSecondKind(polys[0], scale, g, slope);
        }
        else if (atoms.Count == 2 && g is null && pole is null && atoms[0].Exp == half && atoms[1].Exp == -half)
        {
            result = AlgebraicSecondKind(polys[0], polys[1], scale, x);
        }
        else if (atoms.Count == 2 && g is null && pole is null && atoms[0].Exp == -half && atoms[1].Exp == half)
        {
            result = AlgebraicSecondKind(polys[1], polys[0], scale, x);
        }
        else
        {
            return null;
        }

        return result?.Tidy();
    }

    private static Expression Zero0 => Expression.Constant(Rational.Zero);

    private static bool IsZeroExpr(Expression e) => e.Tidy() is ConstantExpression { Value.IsZero: true };

    // F and E in the modulus convention of the project: k, not k²
    private static Expression Modulus(Expression K) => K switch
    {
        PowerExpression { Exponent: ConstantExpression { Value: var p }, Base: var b } when p == 2 => b,
        ConstantExpression { Value: var q } when q.IsPositive && RootOf(q) is { } r => Expression.Constant(r),
        ConstantExpression { Value: var q } when q.IsPositive => RootExpr(q),
        _ => Expression.Sqrt(K)
    };

    private static Rational? RootOf(Rational q)
    {
        static BigInteger? Isqrt(BigInteger n)
        {
            if (n.Sign < 0)
            {
                return null;
            }

            var r = RationalMath.IntegerSqrt(n);
            return r * r == n ? r : null;
        }
        return Isqrt(q.Numerator) is { } a && Isqrt(q.Denominator) is { } d ? new Rational(a, d) : null;
    }

    // sqrt(n/d) = sqrt(n d)/d, so a modulus 1/2 becomes the surd form (1/2) sqrt(2) that Simplify uses, not sqrt(1/2)
    private static Expression RootExpr(Rational q)
    {
        if (RootOf(q) is { } r)
        {
            return Expression.Constant(r);
        }

        if (q.Denominator.IsOne || !q.IsPositive)
        {
            return Expression.Sqrt(Expression.Constant(q));
        }

        var nd = new Rational(q.Numerator * q.Denominator);
        var root = RootOf(nd) is { } rr ? Expression.Constant(rr) : Expression.Sqrt(Expression.Constant(nd));
        return root / Expression.Constant(new Rational(q.Denominator));
    }

    private static Expression EllF(Expression phi, Expression k) => new MultiArgFunctionExpression("EllipticF", [phi, k]);
    private static Expression EllPi(Expression n, Expression phi, Expression k) => new MultiArgFunctionExpression("EllipticPi", [n, phi, k]);
    private static Expression EllE(Expression phi, Expression k) => new MultiArgFunctionExpression("EllipticE", [phi, k]);

    // 1/√(c0 + c2 s² + ...) with s = sin g: c1 = 0, c0 > 0 rational, K = -c2/c0; dx = dg/slope
    private static Expression? TrigSecondKind(Expression[] P, Expression scale, Expression g, Rational slope)
        => Legendre(P, scale, g, slope, ellipticE: true, null);

    // the third-kind pole 1/(q0 + q2 s²) = (1/q0)/(1 - n s²) with n = -q2/q0 (n = 0 and n = 1 are left to the other rules)
    private static (Expression N, Expression Q0)? PoleParameter(Expression[]? pole)
    {
        if (pole is null || !(IsZeroExpr(pole[1]) && IsZeroExpr(pole[3]) && IsZeroExpr(pole[4])))
        {
            return null;
        }

        var q0 = pole[0].Tidy();
        if (IsZeroExpr(q0))
        {
            return null;
        }

        var n = (-pole[2] / q0).Tidy();
        return n is ConstantExpression { Value: var nv } && (nv.IsZero || nv.IsOne) ? null : (n, q0);
    }

    private static Expression? Legendre(Expression[] P, Expression scale, Expression g, Rational slope, bool ellipticE, Expression[]? pole)
    {
        if (!(IsZeroExpr(P[1]) && IsZeroExpr(P[3]) && IsZeroExpr(P[4])))
        {
            return null;
        }

        var c0 = P[0].Tidy();
        // a letter c0 is taken as positive
        if (c0 is ConstantExpression { Value: var cv } && !cv.IsPositive)
        {
            return null;
        }

        var K = (-P[2] / c0).Tidy();
        if (K is ConstantExpression { Value: var kc } && (kc.IsZero || kc.IsOne))
        {
            return null;
        }

        var k = Modulus(K);
        var s = c0 is ConstantExpression { Value: var cq } ? RootExpr(cq) : Expression.Sqrt(c0);
        // ∫ c·(c0·(1 - K sin²g))^(∓1/2) dx = c·(c0^(∓1/2)/slope)·{F, E}(g, k)
        var factor = ellipticE ? s / Expression.Constant(slope) : 1 / (s * Expression.Constant(slope));
        if (pole is not null)
        {
            return PoleParameter(pole) is { } pp ? scale * factor / pp.Q0 * EllPi(pp.N, g, k) : null;
        }

        return scale * factor * (ellipticE ? EllE(g, k) : EllF(g, k));
    }

    // ∫ dx/√((α1 - β1x²)(α2 - β2x²)) with rational β_i > 0 and letters in α_i, e.g. (a² - x²)(b² - x²): with r_i = α_i/β_i the roots in x²,
    // r1 < r2 gives (1/(√(β1β2)·√r2)) F(arcsin(x/√r1), √(r1/r2)); the smaller root is decided by assumptions, else the later letter is the smaller one
    private static Expression? LetterQuartic(Expression[] A, Expression[] B, Expression scale, string x, Expression[]? pole)
    {
        foreach (var P in new[] { A, B })
        {
            if (!(IsZeroExpr(P[1]) && IsZeroExpr(P[3]) && IsZeroExpr(P[4]) && P[2].Tidy() is ConstantExpression { Value.IsNegative: true }))
            {
                return null;
            }
        }

        if (!(A[0].GetVariables().Count > 0 || B[0].GetVariables().Count > 0))
        {
            return null;
        }

        Rational b1 = -((ConstantExpression)A[2].Tidy()).Value, b2 = -((ConstantExpression)B[2].Tidy()).Value;
        Expression r1 = (A[0] / Expression.Constant(b1)).Tidy(), r2 = (B[0] / Expression.Constant(b2)).Tidy();
        bool swap;
        if (Assumptions.IsPositive(r1 - r2))
        {
            swap = true;
        }
        else if (Assumptions.IsPositive(r2 - r1))
        {
            swap = false;
        }
        else
        {
            swap = string.CompareOrdinal(ExpressionText.Key(r1), ExpressionText.Key(r2)) < 0;
        }

        if (swap)
        {
            (r1, r2) = (r2, r1);
        }

        var sigma = RootExpr(b1 * b2);
        var root1 = SqrtOfSquare(r1);
        var amplitude = Expression.Asin(Expression.Variable(x) / root1);
        var modulus = root1 / SqrtOfSquare(r2);
        if (pole is not null)
        {
            return PoleParameter(pole) is { } pp ? scale / (sigma * SqrtOfSquare(r2) * pp.Q0) * EllPi(pp.N * r1, amplitude, modulus) : null;
        }

        return scale / (sigma * SqrtOfSquare(r2)) * EllF(amplitude, modulus);
    }

    // √(b²) = b for a letter b (letters are positive here), otherwise the plain root
    private static Expression SqrtOfSquare(Expression e) => e switch
    {
        PowerExpression { Exponent: ConstantExpression { Value: var p }, Base: var b } when p == 2 => b,
        _ => Expression.Sqrt(e)
    };

    // ∫ dx/√(c4x⁴ + c2x² + c0)
    private static Expression? AlgebraicFirstKind(Expression[] P, Expression scale, string x, Expression[]? pole)
    {
        if (!IsZeroExpr(P[1]) || !IsZeroExpr(P[3]))
        {
            return null;
        }

        var X = Expression.Variable(x);
        if (P.All(c => c.Tidy() is ConstantExpression))
        {
            Rational c0 = ((ConstantExpression)P[0].Tidy()).Value, c2 = ((ConstantExpression)P[2].Tidy()).Value, c4 = ((ConstantExpression)P[4].Tidy()).Value;
            if (c4.IsZero || !c0.IsPositive)
            {
                return null;
            }

            var disc = c2 * c2 - 4 * c4 * c0;
            if (!disc.IsPositive || RootOf(disc) is not { } sd)
            {
                return null;
            }

            Rational u1 = (-c2 + sd) / (2 * c4), u2 = (-c2 - sd) / (2 * c4);
            // r1 > 0 is the root x² = p² of the substitution x = p t; both positive: the smaller one, so that K = r1/r2 < 1
            Rational r1, r2;
            if (u1.IsPositive && u2.IsPositive)
            {
                (r1, r2) = u1 < u2 ? (u1, u2) : (u2, u1);
            }
            else if (u1.IsPositive)
            {
                (r1, r2) = (u1, u2);
            }
            else if (u2.IsPositive)
            {
                (r1, r2) = (u2, u1);
            }
            else
            {
                return null;
            }

            if (RootOf(r1) is not { } p)
            {
                return null;
            }

            var K = r1 / r2;
            var pre = scale * Expression.Constant(p) / RootExpr(c0);
            var t = X / Expression.Constant(p);
            if (pole is not null)
            {
                return K.IsPositive && PoleParameter(pole) is { } pp ? pre / pp.Q0 * EllPi(pp.N * Expression.Constant(p * p), Expression.Asin(t), RootExpr(K)) : null;
            }

            if (K.IsPositive)
            {
                return pre * EllF(Expression.Asin(t), RootExpr(K));
            }
            // K < 0: imaginary modulus
            var w = 1 - K;
            var theta = Expression.Asin(RootExpr(w) * t / Expression.Sqrt(1 - Expression.Constant(K) * t * t));
            var kPrime = -K / w;
            return pre / RootExpr(w) * EllF(theta, RootExpr(kPrime));
        }
        // letters: (1 - x²)(1 - Kx²) with a rational constant term
        if (P[0].Tidy() is not ConstantExpression { Value: var a0 } || !a0.IsPositive)
        {
            return null;
        }

        var Kl = (P[4] / Expression.Constant(a0)).Tidy();
        if (!IsZeroExpr(P[2] + Expression.Constant(a0) + P[4]))
        {
            return null;
        }

        if (pole is not null)
        {
            return PoleParameter(pole) is { } pl ? scale / (RootExpr(a0) * pl.Q0) * EllPi(pl.N, Expression.Asin(X), Modulus(Kl)) : null;
        }

        return scale / RootExpr(a0) * EllF(Expression.Asin(X), Modulus(Kl));
    }

    // ∫ √(n0 + n2x²)/√(d0 + d2x²) dx with n0, d0 > 0 rational, d2 = -d0, K = -n2/n0
    private static Expression? AlgebraicSecondKind(Expression[] N, Expression[] D, Expression scale, string x)
    {
        if (!(IsZeroExpr(N[1]) && IsZeroExpr(N[3]) && IsZeroExpr(N[4]) && IsZeroExpr(D[1]) && IsZeroExpr(D[3]) && IsZeroExpr(D[4])))
        {
            return null;
        }

        if (N[0].Tidy() is not ConstantExpression { Value: var n0 } || !n0.IsPositive)
        {
            return null;
        }

        if (D[0].Tidy() is not ConstantExpression { Value: var d0 } || !d0.IsPositive || !IsZeroExpr(D[2] + Expression.Constant(d0)))
        {
            return null;
        }

        var K = (-N[2] / Expression.Constant(n0)).Tidy();
        if (K is ConstantExpression { Value: var kc } && (kc.IsZero || kc.IsOne || kc.IsNegative))
        {
            return null;
        }

        return scale * RootExpr(n0) / RootExpr(d0) * EllE(Expression.Asin(Expression.Variable(x)), Modulus(K));
    }

    // product of two polynomials given by coefficients (degree at most 4 afterwards)
    private static Expression[]? Multiply(Expression[]? a, Expression[]? b)
    {
        if (a is null || b is null)
        {
            return null;
        }

        var r = Enumerable.Repeat(Zero0, 9).ToArray();
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                r[i + j] = (r[i + j] + a[i] * b[j]).Tidy();
            }
        }

        for (int i = 5; i < 9; i++)
        {
            if (!IsZeroExpr(r[i]))
            {
                return null;
            }
        }

        return r[..5];
    }

    // c0 ... c4 of a polynomial of degree at most 4 in v (Taylor coefficients at 0), null if it is not one
    private static Expression[]? Coefficients(Expression q, string v)
    {
        var cs = new Expression[5];
        var d = q;
        BigInteger fact = 1;
        for (int j = 0; j < 5; j++)
        {
            if (j > 0)
            {
                fact *= j;
            }

            cs[j] = (d.Substitute(v, Zero0) / Expression.Constant(new Rational(fact))).Tidy();
            d = d.Differentiate(v).Tidy();
        }
        return IsZeroExpr(d) && cs.All(c => !c.DependsOn(v)) ? cs : null;
    }

    // f = (product of the collected constants) · Π base^exp, with roots resolved into half-integer exponents
    private static bool Flatten(Expression e, Rational power, string x, List<Expression> coef, List<(Expression Base, Rational Exp)> atoms, int depth)
    {
        if (depth > 8)
        {
            return false;
        }

        var (c, factors) = Factorize(e, x);
        if (!c.IsOne)
        {
            if (power.IsInteger)
            {
                coef.Add(Expression.Pow(c, Expression.Constant(power)));
            }
            else if (c is ConstantExpression { Value: var cv } && cv.IsPositive && RootOf(cv) is { } r)
            {
                coef.Add(Expression.Pow(Expression.Constant(r), Expression.Constant(power * 2)));
            }
            else
            {
                return false;
            }
        }
        foreach (var (b, ex) in factors)
        {
            var total = ex * power;
            switch (b)
            {
                case FunctionExpression { FunctionName: KnownFunctions.Sqrt } s when s.GetType() == typeof(FunctionExpression):
                    if (!Flatten(s.Argument, total / 2, x, coef, atoms, depth + 1))
                    {
                        return false;
                    }

                    break;
                case MultiplyExpression or DivideExpression or NegateExpression:
                    if (!Flatten(b, total, x, coef, atoms, depth + 1))
                    {
                        return false;
                    }

                    break;
                default:
                    int i = atoms.FindIndex(a => a.Base.Equals(b));
                    if (i >= 0)
                    {
                        atoms[i] = (b, atoms[i].Exp + total);
                    }
                    else
                    {
                        atoms.Add((b, total));
                    }

                    break;
            }
        }
        return true;
    }

    private static Expression ReplaceNode(Expression e, Func<Expression, Expression?> map)
    {
        if (map(e) is { } r)
        {
            return r;
        }

        var children = e.GetChildren();
        return children.Count == 0 ? e : e.WithChildren(children.Select(c => ReplaceNode(c, map)).ToList());
    }
}
