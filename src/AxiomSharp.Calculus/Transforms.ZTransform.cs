using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    /// <summary>Kronecker delta $\delta[n]$: $1$ for $n = 0$, else $0$ (the unit impulse of sequences).</summary>
    public static Expression KroneckerDelta(Expression argument) => new FunctionExpression(KnownFunctions.Kronecker, argument);

    #region Exact values at rational multiples of π

    /// <summary>Reads $e = r\pi$ with rational $r$.</summary>
    internal static bool IsPiMultiple(Expression e, out Rational r)
    {
        r = Rational.Zero;
        switch (e)
        {
            case FunctionExpression { FunctionName: "pi" }: r = Rational.One; return true;
            case NegateExpression n when IsPiMultiple(n.Operand, out var r1): r = -r1; return true;
            case MultiplyExpression { Left: ConstantExpression c, Right: var p } when IsPiMultiple(p, out var r2): r = c.Value * r2; return true;
            case MultiplyExpression { Left: var p, Right: ConstantExpression c } when IsPiMultiple(p, out var r3): r = c.Value * r3; return true;
            case DivideExpression { Left: var p, Right: ConstantExpression c } when !c.Value.IsZero && IsPiMultiple(p, out var r4): r = r4 / c.Value; return true;
            case ConstantExpression { Value.IsZero: true }: return true;
        }
        return false;
    }

    /// <summary>$\cos r\pi$ exactly for denominators $1, 2, 3, 4, 6$ (as $x + y\sqrt d$), otherwise <c>null</c>.</summary>
    internal static (Rational X, Rational Y, Rational D)? ExactCos(Rational r)
    {
        var two = new Rational(2);
        r -= two * Rational.Floor(r / two);                       // r in [0, 2)
        if (r > Rational.One)
        {
            r = two - r;                      // cos((2 - r)π) = cos(rπ)
        }

        int sign = 1;
        if (r > new Rational(1, 2)) { r = Rational.One - r; sign = -1; }   // cos(rπ) = -cos((1 - r)π)
        (Rational, Rational, Rational)? v = r == Rational.Zero ? (1, 0, 1)
            : r == new Rational(1, 6) ? (0, new Rational(1, 2), 3)
            : r == new Rational(1, 4) ? (0, new Rational(1, 2), 2)
            : r == new Rational(1, 3) ? (new Rational(1, 2), 0, 1)
            : r == new Rational(1, 2) ? (0, 0, 1)
            : null;
        if (v is not { } w)
        {
            return null;
        }

        return (sign * w.Item1, sign * w.Item2, w.Item3);
    }

    /// <summary>$\sin r\pi = \cos(\frac12 - r)\pi$ exactly (see <see cref="ExactCos"/>).</summary>
    internal static (Rational X, Rational Y, Rational D)? ExactSin(Rational r) => ExactCos(new Rational(1, 2) - r);

    /// <summary>$\sin$ or $\cos$ of an expression, exact at rational multiples of $\pi$ with small denominators.</summary>
    internal static Expression TrigValue(string name, Expression argument)
    {
        if (IsPiMultiple(argument.Tidy(), out var r) && (name == "sin" ? ExactSin(r) : ExactCos(r)) is { } v)
        {
            return AlgebraicNumber.SurdExpression(v.X, v.Y, v.D);
        }

        return name == "sin" ? Expression.Sin(argument) : Expression.Cos(argument);
    }

    #endregion

    /// <summary>
    /// Z-transform of sequences $\mathcal{Z}\{f[n]\} = F(z) = \sum_{n=0}^{\infty} f[n]\,z^{-n}$, its inverse for rational
    /// functions (partial fractions of $F(z)/z$) and the solution of linear difference equations with constant coefficients.
    /// </summary>
    /// <remarks>
    /// Rules: linearity; table $\delta[n-k] \mapsto z^{-k}$, $1 \mapsto \frac{z}{z-1}$, $a^n \mapsto \frac{z}{z-a}$,
    /// $\sin\omega n \mapsto \frac{z\sin\omega}{z^2 - 2z\cos\omega + 1}$, $\cos\omega n \mapsto \frac{z(z-\cos\omega)}{z^2 - 2z\cos\omega + 1}$;
    /// damping $\mathcal{Z}\{a^n f[n]\} = F(z/a)$; multiplication by $n$: $\mathcal{Z}\{n f[n]\} = -z F'(z)$;
    /// delay $\mathcal{Z}\{u[n-k] f[n-k]\} = z^{-k}F(z)$. $\sin$ and $\cos$ of rational multiples of $\pi$ with denominators
    /// $1, 2, 3, 4, 6$ are evaluated exactly.
    /// </remarks>
    public static partial class ZTransform
    {
        /// <summary>Computes $\mathcal{Z}\{f[n]\}(z)$; without an applicable rule the symbolic function <c>ZTransform(f)</c> is returned.</summary>
        public static Expression Transform(Expression sequence, VariableExpression n, VariableExpression z)
        {
            ArgumentNullException.ThrowIfNull(sequence);
            ArgumentNullException.ThrowIfNull(z);
            return SymbolIsolation.Run([sequence, z], n, static (e, name) => TransformByName(e[0], new VariableExpression(name), (VariableExpression)e[1]),
                static (r, restore, _) => restore(r));
        }

        private static Expression TransformByName(Expression sequence, VariableExpression n, VariableExpression z)
        {
            Steps.AddFormula("Z-transform", $"\\mathcal{{Z}}\\{{{sequence.ToLatex()}\\}} = \\sum_{{{n.Name}=0}}^\\infty \\left({sequence.ToLatex()}\\right) {z.Name}^{{-{n.Name}}}");
            var r = Forward(sequence.Tidy(), n.Name, z, 0);
            if (r is null)
            {
                Steps.Add("No transform rule applies");
                return new FunctionExpression("ZTransform", sequence);
            }
            r = Normalize(r.Tidy(), z.Name);
            Steps.AddFormula("Result", $"\\mathcal{{Z}}\\{{{sequence.ToLatex()}\\}} = {r.ToLatex()}");
            return r;
        }

        /// <summary>Computes $\mathcal{Z}\{f[n]\}$ with the variables given by name.</summary>
        public static Expression Transform(Expression sequence, string n, string z)
            => Transform(sequence, new VariableExpression(n), new VariableExpression(z));

        private static void Rule(string rule, Expression f, Expression F)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula(rule, $"\\mathcal{{Z}}\\{{{f.ToLatex()}\\}} = {F.Tidy().ToLatex()}", rule);
            }
        }

        private static Expression? Forward(Expression f, string n, VariableExpression z, int depth)
        {
            if (depth > 16)
            {
                return null;
            }

            if (!f.DependsOn(n))
            {
                var r0 = f * z / (z - 1);
                Rule("Table: constant sequence", f, r0);
                return r0;
            }
            switch (f)
            {
                case AddExpression a:
                    return Forward(a.Left, n, z, depth + 1) is { } l1 && Forward(a.Right, n, z, depth + 1) is { } r1 ? l1 + r1 : null;
                case SubtractExpression d:
                    return Forward(d.Left, n, z, depth + 1) is { } l2 && Forward(d.Right, n, z, depth + 1) is { } r2 ? l2 - r2 : null;
                case NegateExpression ng:
                    return Forward(ng.Operand, n, z, depth + 1) is { } o ? -o : null;
            }

            var factors = Factors(f, n);
            var constants = factors.Where(x => !x.DependsOn(n)).ToList();
            var others = factors.Where(x => x.DependsOn(n)).ToList();
            if (constants.Count > 0)
            {
                var inner = Forward(Product(others), n, z, depth + 1);
                if (inner is null)
                {
                    return null;
                }

                var r = Product(constants).Tidy() * inner;
                Rule("Linearity (constant factor)", f, r);
                return r;
            }

            // impulses and delays
            for (int i = 0; i < others.Count; i++)
            {
                if (!IsFunction(others[i], out var name, out var arg) || !TryLinear(arg, n, out var a, out var b))
                {
                    continue;
                }

                if (!IsRational(a, out var av) || av != Rational.One || !IsRational(b, out var bv) || !bv.IsInteger)
                {
                    continue;
                }

                var k = -bv;   // argument n - k
                var rest = Product(others.Where((_, j) => j != i));
                if (name is "delta" or "kronecker")
                {
                    if (k.IsNegative)
                    {
                        return Zero;
                    }

                    var res = rest.Substitute(n, C(k)).Tidy() * (k.IsZero ? One : Expression.Pow(z, C(-k)));
                    Rule("Table: δ[n-k] ↦ z^{-k}", f, res);
                    return res;
                }
                if (name is "heaviside" or "step")
                {
                    if (!k.IsPositive)
                    {
                        return Forward(rest, n, z, depth + 1);
                    }

                    var g = Forward(rest.Substitute(n, Expression.Variable(n) + C(k)).Tidy(), n, z, depth + 1);
                    if (g is null)
                    {
                        return null;
                    }

                    var res = Expression.Pow(z, C(-k)) * g;
                    Rule("Delay theorem: Z{u[n-k] f[n-k]} = z^{-k} F(z)", f, res);
                    return res;
                }
            }

            // geometric factors a^n and e^{bn}: damping theorem F(z/a)
            Expression? ratio = null;
            var nonGeometric = new List<Expression>();
            foreach (var x in others)
            {
                if (x is PowerExpression { Left: var bse, Right: var ex } && !bse.DependsOn(n) && TryLinear(ex, n, out var ea, out var eb))
                {
                    // a^{αn+β} = a^β (a^α)^n
                    var q = Expression.Pow(bse, ea).Tidy();
                    ratio = ratio is null ? q : (ratio * q).Tidy();
                    if (!eb.IsZero)
                    {
                        nonGeometric.Add(Expression.Pow(bse, eb).Tidy());
                    }
                }
                else if (IsFunction(x, out var nm, out var ag) && nm == "exp" && TryLinear(ag, n, out var xa, out var xb))
                {
                    var q = Expression.Exp(xa).Tidy();
                    ratio = ratio is null ? q : (ratio * q).Tidy();
                    if (!xb.IsZero)
                    {
                        nonGeometric.Add(Expression.Exp(xb));
                    }
                }
                else
                {
                    nonGeometric.Add(x);
                }
            }
            if (ratio is not null)
            {
                var inner = Forward(Product(nonGeometric), n, z, depth + 1);
                if (inner is null)
                {
                    return null;
                }

                var res = inner.Substitute(z.Name, z / ratio);
                Rule("Damping theorem: Z{a^n f[n]} = F(z/a)", f, res);
                return res;
            }

            // multiplication by n^k
            for (int i = 0; i < others.Count; i++)
            {
                int k;
                if (others[i] is VariableExpression v && v.Name == n)
                {
                    k = 1;
                }
                else if (others[i] is PowerExpression { Left: VariableExpression b2, Right: ConstantExpression { Value: var e } } && b2.Name == n && e.IsInteger && e.IsPositive && e <= 12)
                {
                    k = (int)e.Numerator;
                }
                else
                {
                    continue;
                }

                var rest = Product(others.Where((_, j) => j != i));
                var F = Forward(rest, n, z, depth + 1);
                if (F is null)
                {
                    return null;
                }

                for (int j = 0; j < k; j++)
                {
                    var current = F;
                    F = (-(Expression)z * Antiderivatives.Quiet(() => current.Differentiate(z.Name))).Tidy();
                }
                Rule("Multiplication by n: Z{n f[n]} = -z F'(z)", f, F);
                return F;
            }

            // products of trigonometric functions, hyperbolic functions
            if (others.Count >= 2)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    if (!IsFunction(others[i], out var n1, out var a1))
                    {
                        continue;
                    }

                    if (HyperbolicAsExp(n1, a1) is { } asExp)
                    {
                        return Forward((asExp * Product(others.Where((_, j) => j != i))).Tidy(), n, z, depth + 1);
                    }

                    for (int j = i + 1; j < others.Count; j++)
                    {
                        if (!IsFunction(others[j], out var n2, out var a2) || ProductToSum(n1, a1, n2, a2) is not { } sum)
                        {
                            continue;
                        }

                        var rest = Product(others.Where((_, k) => k != i && k != j));
                        return Forward((sum * rest).Tidy(), n, z, depth + 1);
                    }
                }
                return null;
            }

            if (IsFunction(others[0], out var fn, out var u) && TryLinear(u, n, out var w, out var phase))
            {
                var N = Expression.Variable(n);
                if (fn is "sinh" or "cosh")
                {
                    return Forward(HyperbolicAsExp(fn, u)!.Tidy(), n, z, depth + 1);
                }

                if (fn is not ("sin" or "cos"))
                {
                    return null;
                }

                if (!phase.IsZero)
                {
                    Expression expanded = fn == "sin"
                        ? Expression.Sin(w * N) * TrigValue("cos", phase) + Expression.Cos(w * N) * TrigValue("sin", phase)
                        : Expression.Cos(w * N) * TrigValue("cos", phase) - Expression.Sin(w * N) * TrigValue("sin", phase);
                    return Forward(expanded.Tidy(), n, z, depth + 1);
                }
                var sw = TrigValue("sin", w).Tidy();
                var cw = TrigValue("cos", w).Tidy();
                var den = (z * z - 2 * cw * z + 1).Tidy();
                var res = fn == "sin" ? (sw * z) / den : (z * (z - cw)).Tidy() / den;
                Rule(fn == "sin" ? "Table: sin ωn ↦ z sin ω/(z² - 2z cos ω + 1)" : "Table: cos ωn ↦ z(z - cos ω)/(z² - 2z cos ω + 1)", f, res);
                return res;
            }
            return null;
        }

        /// <summary>Delay theorem $\mathcal{Z}\{f[n-k]\,u[n-k]\} = z^{-k}F(z)$.</summary>
        public static Expression ShiftBackward(Expression transform, VariableExpression z, int k)
            => (Expression.Pow(z, C(-k)) * transform).Tidy();

        /// <summary>Advance theorem $\mathcal{Z}\{f[n+k]\} = z^{k}F(z) - \sum_{j=0}^{k-1} f[j]\,z^{k-j}$ with $f[0], \dots, f[k-1]$.</summary>
        public static Expression ShiftForward(Expression transform, VariableExpression z, int k, params Expression[] initialValues)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(k);
            Expression r = k == 0 ? transform : Expression.Pow(z, C(k)) * transform;
            for (int j = 0; j < k; j++)
            {
                var v = j < initialValues.Length ? initialValues[j] : Zero;
                if (v.IsZero)
                {
                    continue;
                }

                r = r - v * Expression.Pow(z, C(k - j));
            }
            return r.Tidy();
        }

        /// <summary>
        /// Inverse Z-transform of a rational function $F(z)$ with rational coefficients (or coefficients in $\mathbb{Q}(\sqrt d)$, split
        /// into $R_1 + \sqrt d\,R_2$ by the conjugate denominator): $F(z)/z$ is decomposed into partial
        /// fractions $\sum A_{j}/(z - p)^{j}$, and each term gives $A_j\binom{n}{j-1}p^{\,n-j+1}$ (for $p = 0$: $A_j\,\delta[n-j+1]$);
        /// complex conjugate poles $p = \rho e^{\pm i\theta}$ combine to $\rho^{n}(\dots\cos n\theta + \dots\sin n\theta)$.
        /// Unsupported inputs give the symbolic function <c>InverseZTransform(F)</c>.
        /// </summary>
        public static Expression InverseTransform(Expression transform, VariableExpression z, VariableExpression n)
            => SymbolIsolation.Distinct([transform], [z, n], static (e, v) => InverseTransformDistinct(e[0], v[0], v[1]), static (r, back) => back(r));

        private static Expression InverseTransformDistinct(Expression transform, VariableExpression z, VariableExpression n)
        {
            ArgumentNullException.ThrowIfNull(transform);
            Steps.AddFormula("Inverse Z-transform", $"\\mathcal{{Z}}^{{-1}}\\left\\{{{transform.ToLatex()}\\right\\}}");
            Expression? r = null;
            if (RationalFunctions.TryParse(transform, z.Name, out var num, out var den))
            {
                r = InverseRational(num, den, z.Name, n);
            }
            else if (QuadraticFieldFunctions.TrySplit(transform, z.Name, out var n1, out var n2, out var nd, out var radical))
            {
                // F = R₁ + √d R₂ with rational R₁, R₂ (linearity)
                var f1 = InverseRational(n1, nd, z.Name, n);
                var f2 = n2.IsZero ? Expression.Constant(Rational.Zero) : InverseRational(n2, nd, z.Name, n);
                r = f1 is null || f2 is null ? null : (f1 + radical * f2).Tidy();
            }
            else if (InverseParametric(transform, z.Name, n) is { } cases)
            {
                if (cases is [var only])
                {
                    r = only.Value;
                    if (!only.Requirements.IsEmpty)
                    {
                        Steps.Add($"Valid for {string.Join(", ", only.Requirements.Select(c => c.Condition))}");
                    }
                }
                else
                {
                    Steps.Add($"The form depends on the signs of the parameters ({cases.Count} cases): use InverseCases or give the letters a domain");
                }
            }
            if (r is null)
            {
                Steps.Add("F(z) is not a rational function with supported poles; the inverse stays symbolic");
                return new FunctionExpression("InverseZTransform", transform);
            }
            Steps.AddFormula("Result", $"f[{n.Name}] = {r.ToLatex()}");
            return r;
        }

        /// <summary>Inverse transform with the variables given by name.</summary>
        public static Expression InverseTransform(Expression transform, string z, string n)
            => InverseTransform(transform, new VariableExpression(z), new VariableExpression(n));

        internal static Expression? InverseRational(Polynomial<Rational> num, Polynomial<Rational> den, string z, Expression n)
        {
            // F(z)/z
            var (p, q) = RationalFunctions.Reduce(num, den * Polynomial.X);
            if (p.IsZero)
            {
                return Zero;
            }

            var (quo, rem) = p.DivRem(q);
            if (!quo.IsZero)
            {
                Steps.Add("F(z)/z has a polynomial part: F is not the transform of a causal sequence");
                return null;
            }
            var Z = Expression.Variable(z);
            if (SplitCubicFactors(rem, q, higher: true) is not { } split)
            {
                return null;
            }

            Expression? cubicTerms = null;
            foreach (var part in split.Cubics)
            {
                // A/(z - ρ) in F(z)/z gives Aρⁿ; a pair σ ± iω = R e^{±iθ} gives 2Rⁿ(Re A cos nθ - Im A sin nθ)
                // for a repeated factor A/(z - ρ)^l gives A·binom(n, l-1)·ρ^{n-l+1}
                if (part.IsRootSum)
                {
                    var sum = part.RootSum((rho, l) =>
                    {
                        Expression choose = C(1);
                        for (int k = 0; k < l - 1; k++)
                        {
                            choose = choose * (n - C(k));
                        }

                        return choose / C(Factorial(l - 1)) * Expression.Pow(rho, l == 1 ? n : n - C(l - 1));
                    });
                    Steps.AddFormula("Sum over the roots of the irreducible factor: A/(z-ρ) ↦ A·ρⁿ", sum.ToLatex(), "inverse table");
                    cubicTerms = cubicTerms is null ? sum : cubicTerms + sum;
                    continue;
                }
                Expression term = Zero;
                for (int l = 1; l <= part.Multiplicity; l++)
                {
                    var a = part.PrincipalPart[l - 1];
                    if (a.IsZero)
                    {
                        continue;
                    }

                    Expression binom = C(1);
                    for (int k = 0; k < l - 1; k++)
                    {
                        binom = binom * (n - C(k));
                    }

                    if (l > 2)
                    {
                        binom = binom / C(Factorial(l - 1));
                    }

                    Expression exponent = l == 1 ? n : (n - C(l - 1));
                    var piece = CubicResidueSum(part.WithResidue(a), rho => binom * Expression.Pow(rho, exponent), (sigma, omega) =>
                    {
                        var radius = Expression.Sqrt((Expression.Pow(sigma, C(2)) + Expression.Pow(omega, C(2))).Tidy());
                        var theta = new FunctionExpression("arccos", (sigma / radius).Tidy());
                        var power = binom * Expression.Pow(radius, exponent);
                        return (power * Expression.Cos(theta * exponent), power * Expression.Sin(theta * exponent));
                    });
                    term = term.IsZero ? piece : term + piece;
                }
                if (Steps.IsRecording)
                {
                    Steps.AddFormula("Roots of the irreducible cubic factor: A/(z-ρ) ↦ A·ρⁿ", term.ToLatex(), "inverse table");
                }

                cubicTerms = cubicTerms is null ? term : cubicTerms + term;
            }
            (rem, q) = (split.Num, split.Den);
            if (rem.IsZero)
            {
                return cubicTerms ?? Zero;
            }

            var poles = Poles(rem, q, z, $"\\frac{{F({z})}}{{{z}}}");
            if (poles is null)
            {
                return null;
            }

            var terms = new List<(Rational, Rational, Rational, Expression?)>();
            foreach (var pole in poles)
            {
                if (pole.Pole.ImaginarySign < 0)
                {
                    continue;
                }

                int m = pole.Order;
                for (int j = 1; j <= m; j++)
                {
                    var A = pole.Taylor[m - j];
                    if (A.IsZero)
                    {
                        continue;
                    }
                    // binomial (n choose j-1) = n(n-1)...(n-j+2)/(j-1)!
                    Expression? binom = null;
                    for (int i = 0; i < j - 1; i++)
                    {
                        binom = Basis(binom, i == 0 ? n : n - C(i));
                    }

                    var f = 1 / Factorial(j - 1);
                    if (pole.Pole.IsZero)
                    {
                        var impulse = KroneckerDelta(j == 1 ? n : n - C(j - 1));
                        terms.Add((A.A, A.B, A.D, impulse));
                        continue;
                    }
                    var exponent = j == 1 ? n : n - C(j - 1);
                    if (pole.Pole.IsReal)
                    {
                        var baseExpr = pole.Pole.RealExpression();
                        var power = pole.Pole.IsRational && pole.Pole.A.IsOne ? null : Expression.Pow(baseExpr, exponent);
                        terms.Add((f * A.A, f * A.B, A.D, Basis(binom, power)));
                    }
                    else
                    {
                        var (rho, theta) = Polar(pole.Pole);
                        var power = rho is null ? null : Expression.Pow(rho, exponent);
                        var angle = (theta * exponent);
                        terms.Add((2 * f * A.A, 2 * f * A.B, A.D, Basis(binom, power, Expression.Cos(angle))));
                        terms.Add((-2 * f * A.C, -2 * f * A.E, A.D, Basis(binom, power, Expression.Sin(angle))));
                    }
                }
            }
            var result = Combination(terms);
            Steps.AddFormula("Terms of the poles: A/(z-p)^j ↦ A·C(n, j-1)·p^{n-j+1}", result.ToLatex(), "inverse table");
            return WithCubic(result, cubicTerms);
        }

        /// <summary>$p = \rho e^{i\theta}$ for a pole with positive imaginary part: $\rho$ (<c>null</c> for $\rho = 1$) and $\theta$ exactly
        /// ($\theta = 2\pi k/N$ when $p^N$ is a positive real number for some $N \le 24$, otherwise $\arccos(\operatorname{Re}p/\rho)$).</summary>
        private static (Expression? Rho, Expression Theta) Polar(AlgebraicNumber p)
        {
            var r2 = p.AbsSquared;
            Expression? rho;
            Rational rhoRational = Rational.Zero;
            bool rationalRho = r2.IsRational && AlgebraicRoots.IsSquare(r2.A, out rhoRational);
            if (rationalRho)
            {
                rho = rhoRational.IsOne ? null : C(rhoRational);
            }
            else
            {
                rho = Expression.Sqrt(r2.RealExpression());
            }

            var power = p;
            for (int N = 1; N <= 24; N++)
            {
                if (N > 1)
                {
                    power *= p;
                }

                if (!power.IsReal || power.RealSign <= 0)
                {
                    continue;
                }

                var c = p.ToComplex();
                var k = (int)Math.Round(Math.Atan2(c.Imaginary, c.Real) * N / (2 * Math.PI));
                var frac = new Rational(2 * k, N);
                return (rho, frac.IsOne ? Expression.Pi : C(frac) * Expression.Pi);
            }
            var cos = rationalRho ? (Expression)p.RealExpression() / C(rhoRational) : p.RealExpression() / rho!;
            return (rho, new FunctionExpression("arccos", cos.Tidy()));
        }

        /// <summary>
        /// Solves $a_K y[n+K] + \dots + a_1 y[n+1] + a_0 y[n] = f[n]$ with $y[0], \dots, y[K-1]$ by the Z-transform:
        /// $P(z)Y(z) = F(z) + \sum_k a_k\sum_{j\lt k} y[j]\,z^{k-j}$, then the inverse transform. The solution is checked against the
        /// recurrence for $n = 0, \dots, 12$.
        /// </summary>
        /// <exception cref="NotSupportedException">If $Y(z)$ cannot be inverted exactly.</exception>
        public static ZSolution SolveDifferenceEquation(IReadOnlyList<Rational> coefficients, Expression rightHandSide,
            IReadOnlyList<Rational> initialValues, VariableExpression n, VariableExpression? z = null)
        {
            ArgumentNullException.ThrowIfNull(coefficients);
            ArgumentNullException.ThrowIfNull(rightHandSide);
            ArgumentNullException.ThrowIfNull(initialValues);
            int K = coefficients.Count - 1;
            if (K < 1 || coefficients[K].IsZero)
            {
                throw new ArgumentException("The highest coefficient must be non-zero and the order at least 1.", nameof(coefficients));
            }

            if (initialValues.Count != K)
            {
                throw new ArgumentException($"An equation of order {K} needs {K} initial values.", nameof(initialValues));
            }

            z ??= new VariableExpression("z");
            var Z = z;

            var P = Polynomial.Of(coefficients);
            var initial = Polynomial.Of();
            for (int k = 1; k <= K; k++)
            {
                for (int j = 0; j < k; j++)
                {
                    initial += coefficients[k] * Polynomial.Monomial(initialValues[j], k - j);
                }
            }

            if (Steps.IsRecording)
            {
                var lhs = string.Join(" + ", Enumerable.Range(0, K + 1).Reverse().Where(k => !coefficients[k].IsZero)
                    .Select(k => $"{(coefficients[k].IsOne ? "" : LatexFormatter.Format(coefficients[k]))}y[{n.Name}{(k == 0 ? "" : $"+{k}")}]"));
                Steps.AddFormula("Difference equation", $"{lhs} = {rightHandSide.ToLatex()}");
                Steps.AddFormula("Advance theorem", "\\mathcal{Z}\\{y[n+k]\\} = z^k Y(z) - \\sum_{j=0}^{k-1} y[j]\\,z^{k-j}", "advance theorem");
            }
            Expression F;
            using (Steps.Section("Transform the right-hand side"))
            {
                F = rightHandSide.IsZero ? Zero : Transform(rightHandSide, n, z);
            }

            if (F is FunctionExpression { FunctionName: "ZTransform" })
            {
                throw new NotSupportedException("The right-hand side has no tabulated Z-transform.");
            }

            var Pexpr = P.ToExpression(Z);
            var Y = initial.IsZero ? F / Pexpr : (F + initial.ToExpression(Z)) / Pexpr;
            if (!RationalFunctions.TryParse(Y, z.Name, out var yn, out var yd))
            {
                throw new NotSupportedException("Y(z) is not a rational function with rational coefficients.");
            }

            Steps.AddFormula("Solve for Y(z)", $"Y(z) = \\frac{{{yn.ToExpression(Z).ToLatex()}}}{{{yd.ToExpression(Z).ToLatex()}}}", "algebraic equation");
            Expression? y;
            using (Steps.Section("Invert Y(z)"))
            {
                y = InverseRational(yn, yd, z.Name, n);
            }

            if (y is null)
            {
                throw new NotSupportedException("Y(z) could not be inverted exactly.");
            }

            var verified = Verify(coefficients, rightHandSide, initialValues, y, n.Name);
            Steps.AddFormula(verified ? "Solution (check: it satisfies the recurrence for n = 0…12)" : "Solution (the check failed)", $"y[{n.Name}] = {y.ToLatex()}");
            return new ZSolution(y, Y, verified);
        }

        private static bool Verify(IReadOnlyList<Rational> a, Expression f, IReadOnlyList<Rational> init, Expression y, string n)
        {
            var tol = new Rational(1, BigInteger.Pow(10, 15));
            Rational Y(int k) => y.Evaluate(EvaluationContext.Empty.WithDigits(30).With(n, k));
            try
            {
                for (int j = 0; j < init.Count; j++)
                {
                    if (Rational.Abs(Y(j) - init[j]) > tol)
                    {
                        return false;
                    }
                }

                for (int k = 0; k <= 12; k++)
                {
                    Rational lhs = Rational.Zero;
                    for (int i = 0; i < a.Count; i++)
                    {
                        lhs += a[i] * Y(k + i);
                    }

                    var rhs = f.Evaluate(EvaluationContext.Empty.WithDigits(30).With(n, k));
                    if (Rational.Abs(lhs - rhs) > tol * (1 + Rational.Abs(rhs) + Rational.Abs(lhs)))
                    {
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException)
            {
                return false;
            }
        }
    }
}

/// <summary>Result of <see cref="Transforms.ZTransform.SolveDifferenceEquation"/>.</summary>
/// <param name="Solution">$y[n]$.</param>
/// <param name="Transform">$Y(z)$.</param>
/// <param name="Verified">True if the solution satisfies the recurrence and the initial values for $n = 0, \dots, 12$.</param>
public sealed record ZSolution(Expression Solution, Expression Transform, bool Verified);
