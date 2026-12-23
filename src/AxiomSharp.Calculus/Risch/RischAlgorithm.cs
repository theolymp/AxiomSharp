using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus.Risch;

/// <summary>Result of integrating in $K_L$: $\int f = G + \sum(\text{log/atan terms})$ with $D(\text{terms}) = \Psi$.</summary>
internal sealed class RischPart(TowerElement g, TowerElement psi)
{
    public TowerElement G { get; set; } = g;
    public TowerElement Psi { get; set; } = psi;
    public List<Expression> Logs { get; } = [];

    public void Absorb(RischPart other)
    {
        G = G.Add(other.G);
        Psi = Psi.Add(other.Psi);
        Logs.AddRange(other.Logs);
    }
}

/// <summary>The transcendental Risch algorithm on a <see cref="RischTower"/>.</summary>
internal sealed partial class RischAlgorithm(RischTower tower)
{
    private readonly RischTower T = tower;

    private static Expression C(Rational v) => Expression.Constant(v);

    private TowerElement Rat(Rational q, int level) => TowerElement.Constant(T, q).ToLevel(level);

    private TowerElement RatP(Param q, int level) => TowerElement.Constant(T, q).ToLevel(level);

    private Polynomial<TowerElement> PolyOne(int level) => RischPoly.Const(T.One(level - 1));

    private Expression E(Polynomial<TowerElement> p, int level) => TowerElement.PolyToExpression(p, T[level].Generator);

    private string Tex(TowerElement e) => e.ToExpression().Tidy().ToLatex();

    #region Integration

    /// <summary>Integrates $f \in K_L$. Throws <see cref="RischNonElementaryException"/> or <see cref="RischUndecidedException"/>.</summary>
    public RischPart Integrate(TowerElement f, int L)
    {
        f = f.ToLevel(L);
        var result = new RischPart(T.Zero(L), T.Zero(L));
        if (f.IsZero)
        {
            return result;
        }

        var ext = T[L];
        bool isExp = ext.Kind == RischExtensionKind.Exponential;
        bool isTan = ext.Kind == RischExtensionKind.Tangent;
        if (isTan && L != T.Top)
        {
            throw new RischUndecidedException("The tangent must be the last extension.");
        }

        // canonical split: f = (polynomial or Laurent part) + An/Dn with Dn normal
        var den = f.Den!;
        int s = isExp ? den.Order : 0;
        var dn = den.Unshift(s);
        Polynomial<TowerElement>? special = null;
        if (isTan)
        {
            (special, dn) = SplitSpecial(den, L);
        }

        var an = dn.Zero;
        if (dn.Degree > 0)
        {
            var ts = isTan ? special! : RischPoly.Monomial(T.One(L - 1), s);
            var (inv, _, _) = RischPoly.ExtGcd((ts % dn), dn);
            an = ((f.Num! * inv) % dn);
        }

        // Hermite reduction of the normal part
        var (g, a, d) = Hermite(an, dn, L);
        result.G = g;
        if (!g.IsZero && Steps.IsRecording)
        {
            Steps.AddFormula($"Hermite reduction in $t_{{{L}}}$ (rational part)", Tex(g), "Hermite reduction");
        }

        // residue reduction (Rothstein–Trager) of the simple part a/d
        if (d.Degree > 0 && !a.IsZero)
        {
            var r = (a % d);
            if (!r.IsZero)
            {
                ResidueReduce(r, d, L, result);
            }
        }

        var rest = f.Sub(g.Derivative()).Sub(result.Psi);
        if (rest.IsZero)
        {
            return result;
        }

        if (isTan)
        {
            IntegrateTangentRest(rest, L, result);
            return result;
        }
        if (rest.Den!.Degree != rest.Den.Order)
        {
            throw new RischUndecidedException("The reduction left a normal denominator.");
        }

        if (!isExp && rest.Den.Degree > 0)
        {
            throw new RischUndecidedException("The reduction left a denominator.");
        }

        switch (ext.Kind)
        {
            case RischExtensionKind.Variable:
                {
                    var poly = rest.Num!;
                    var integral = RischPoly.Of(T.Zero(0),
                        new[] { T.Zero(0) }.Concat(poly.Coefficients.Select((c, k) => c.Scale(new Rational(1, k + 1)))));
                    result.G = result.G.Add(TowerElement.FromPoly(integral, 1, T));
                    break;
                }
            case RischExtensionKind.Logarithm:
                IntegratePrimitivePolynomial(rest.Num!, L, result);
                break;
            default:
                IntegrateExponentialPolynomial(rest, L, result);
                break;
        }
        return result;
    }

    private (TowerElement G, Polynomial<TowerElement> A, Polynomial<TowerElement> D) Hermite(Polynomial<TowerElement> a, Polynomial<TowerElement> d, int L)
    {
        var g = T.Zero(L);
        if (d.Degree <= 0)
        {
            return (g, a, d);
        }

        d = d.MakeMonic();
        while (true)
        {
            var sqf = d.SquareFree();
            var top = sqf.Where(f => f.Factor.Degree > 0).OrderByDescending(f => f.Multiplicity).FirstOrDefault();
            if (top is null || top.Multiplicity <= 1)
            {
                break;
            }

            int m = top.Multiplicity, j = m - 1;
            var v = top.Factor.MakeMonic();
            var u = (d / v.Pow(m));
            var dv = T.D(v, L);
            var rhs = a.Scale(Rat(new Rational(-1, j), L - 1));
            var (b, c) = RischPoly.Diophantine((u * dv), v, rhs);
            g = g.Add(TowerElement.Make(T, L, b, v.Pow(j)));
            a = (c.Scale(Rat(-j, L - 1)) - (u * T.D(b, L)));
            d = (u * v.Pow(j));
        }
        return (g, a, d);
    }

    private void ResidueReduce(Polynomial<TowerElement> a, Polynomial<TowerElement> d, int L, RischPart result)
    {
        int n = d.Degree;
        var dd = T.D(d, L);
        var values = new List<TowerElement>();
        for (int i = 0; i <= n; i++)
        {
            values.Add(RischPoly.Resultant(d, (a - dd.Scale(Rat(i, L - 1)))));
        }
        // Newton interpolation in z at the nodes 0, 1, ..., n
        var dif = values.ToArray();
        for (int k = 1; k <= n; k++)
        {
            for (int i = n; i >= k; i--)
            {
                dif[i] = dif[i].Sub(dif[i - 1]).Scale(new Rational(1, k));
            }
        }

        var zero = T.Zero(L - 1);
        var R = RischPoly.Const(dif[n]);
        for (int k = n - 1; k >= 0; k--)
        {
            R = ((R * RischPoly.Of(zero, [Rat(-k, L - 1), T.One(L - 1)])) + RischPoly.Const(dif[k]));
        }

        R = R.MakeMonic();
        var rz = new Rational[R.Degree + 1];
        var pz = new Param[R.Degree + 1];
        bool parametric = false;
        for (int k = 0; k <= R.Degree; k++)
        {
            if (!R[k].IsConstant(out pz[k]))
            {
                var msg = $"Residue criterion: the resultant $R(z) = \\operatorname{{res}}_t(d, a - z\\,Dd)$ has the non-constant coefficient ${Tex(R[k])}$, so not all residues are constants";
                Steps.Add(msg);
                throw new RischNonElementaryException(msg);
            }
            if (pz[k].IsRational(out var v))
            {
                rz[k] = v;
            }
            else
            {
                parametric = true;
            }
        }
        if (parametric)
        {
            ParametricResidues(a, d, dd, pz, L, result);
            return;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Rothstein–Trager resultant (residues are its roots)",
                $"R(z) = {Polynomial.Of(rz).ToExpression(Expression.Variable("z")).ToLatex()}", "Rothstein–Trager");
        }

        var factorization = Antiderivatives.Quiet(() => PolynomialRoots.Factor(rz));
        foreach (var factor in factorization.Factors)
        {
            var fc = factor.Factor.Coefficients;
            if (factor.Degree == 1)
            {
                var c = -fc[0] / fc[1];
                var S = RischPoly.Gcd(d, (a - dd.Scale(Rat(c, L - 1))));
                if (S.Degree < 1)
                {
                    continue;
                }

                result.Logs.Add(C(c) * Expression.Ln(Expression.Abs(E(S, L))));
                result.Psi = result.Psi.Add(TowerElement.Make(T, L, T.D(S, L), S).Scale(c));
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Residue {LatexFormatter.Format(c)}: logarithmic term with $\\gcd(d, a - c\\,Dd)$",
                        (C(c) * Expression.Ln(Expression.Abs(E(S, L)))).Tidy().ToLatex());
                }
            }
            else if (factor.Degree == 2)
            {
                QuadraticResidues(a, d, dd, fc[1] / fc[2], fc[0] / fc[2], L, result);
            }
            else if (factor.Degree == 4 && T[L].Kind != RischExtensionKind.Tangent && (L > 1 || Antiderivatives.Quiet(() => PolynomialRoots.TryExactRoots(fc, out _))))
            {
                QuarticResidues(a, d, dd, factor, L, result);
            }
            else if (L == 1 && T[L].Kind == RischExtensionKind.Variable)
            {
                RootSumResidues(a, d, factor.Factor, result);
            }
            else if (L > 1 && TowerRootSumResidues(a, d, factor.Factor, L, result)) { }
            else
            {
                throw new RischUndecidedException($"The residues are roots of an irreducible polynomial of degree {factor.Degree}.");
            }
        }
    }

    /// <summary>
    /// Residues without a closed form in a logarithmic or exponential tower over $\mathbb{Q}$, for an integrand $k(t)\,Dt / d(t)$ with
    /// $k, d \in \mathbb{Q}[t]$: with $u = t$ this is the rational integral $\int k(u)/d(u)\,du$, so the logarithmic part is
    /// $\sum_\beta k(\beta)/d'(\beta)\,\ln(t - \beta)$ over the roots of the factors of $d$ of degree $\ge 3$ whose residues are roots of $R$.
    /// Returns <c>false</c> if the integrand does not have this form.
    /// </summary>
    private bool TowerRootSumResidues(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<Rational> R, int L, RischPart result)
    {
        if (T.Parameters.Count > 0)
        {
            return false;
        }

        var kind = T[L].Kind;
        if (kind == RischExtensionKind.Tangent)
        {
            return false;
        }

        var eta = T[L].Eta;
        if (eta.IsZero)
        {
            return false;
        }

        var den = new Rational[d.Degree + 1];
        for (int i = 0; i <= d.Degree; i++)
        {
            if (!d[i].IsRational(out den[i]))
            {
                return false;
            }
        }
        // a = k(t) * Dt, Dt = eta (logarithm) or eta * t (exponential)
        int shift = kind == RischExtensionKind.Exponential ? 1 : 0;
        if (shift == 1 && !a[0].IsZero)
        {
            return false;
        }

        var kc = new List<Rational>();
        for (int i = shift; i <= a.Degree; i++)
        {
            if (!a[i].Div(eta).IsRational(out var v))
            {
                return false;
            }

            kc.Add(v);
        }
        if (kc.Count == 0)
        {
            return false;
        }

        var num = Polynomial.Of([.. kc]);
        var dpoly = Polynomial.Of(den);
        bool done = false;
        foreach (var f in Antiderivatives.Quiet(() => PolynomialRoots.Factor(dpoly.Coefficients)).Factors)
        {
            var p = f.Factor.MakeMonic();
            if (p.Degree < 3)
            {
                continue;
            }

            var field = new NumberField(p.Coefficients);
            var residue = field.FromPolynomial(num.Coefficients) / field.FromPolynomial(dpoly.Derivative().Coefficients);
            var value = field.Zero;
            for (int k = R.Degree; k >= 0; k--)
            {
                value = value * residue + field.FromRational(R[k]);
            }

            if (!value.IsZero)
            {
                continue;
            }

            var rest = dpoly.DivRem(p).Quotient;
            var n = Polynomial.Of([.. (field.FromPolynomial(num.Coefficients) / field.FromPolynomial(rest.Coefficients)).Coefficients]);
            var t = T[L].Generator;
            var sum = new RootSumExpression(p.Coefficients, root => (n.ToExpression(root) * Expression.Ln(t - root) / p.Derivative().ToExpression(root)).Tidy());
            result.Logs.Add(sum);
            // the part n(t) Dt / p(t) of a/d
            var z = T.Zero(L - 1);
            var psiNum = RischPoly.Of(z, Enumerable.Repeat(z, shift).Concat(n.Coefficients.Select(v => Rat(v, L - 1).Mul(eta))));
            var psiDen = RischPoly.Of(z, p.Coefficients.Select(v => Rat(v, L - 1)));
            result.Psi = result.Psi.Add(TowerElement.Make(T, L, psiNum, psiDen));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Residues without a simple closed form: sum over the roots of ${p.ToExpression(t).ToLatex()}$", sum.ToLatex(), "Rothstein–Trager");
            }

            done = true;
        }
        return done;
    }

    /// <summary>
    /// Residues over $\mathbb{Q}(\text{parameters})$: the roots of $R(z)$ that lie in the constant field (degree 1, or degree 2 with a
    /// square discriminant); an irreducible factor of $R$ over the parameter field is not decided.
    /// </summary>
    private void ParametricResidues(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<TowerElement> dd, Param[] pz, int L, RischPart result)
    {
        var roots = new List<Param>();
        int deg = pz.Length - 1;
        while (deg > 0 && pz[deg].IsZero)
        {
            deg--;
        }

        if (deg == 1)
        {
            roots.Add(pz[0].Neg().Div(pz[1]));
        }
        else if (deg == 2)
        {
            var disc = pz[1].Mul(pz[1]).Sub(Param.Of(4).Mul(pz[0]).Mul(pz[2]));
            var sq = disc.Sqrt();
            if (sq is null)
            {
                // Δ = -s²: conjugate residues u ± i v in Q(params)(i), real form with a logarithm and arctangents
                if (disc.Neg().Sqrt() is { } s2)
                {
                    ComplexParametricResidues(a, d, dd, pz[1].Neg().Div(Param.Of(2).Mul(pz[2])), s2.Div(Param.Of(2).Mul(pz[2])), L, result);
                    return;
                }
                throw new RischUndecidedException("The residues involve a square root of an expression in the parameters whose sign is not decided.");
            }
            var den = Param.Of(2).Mul(pz[2]);
            roots.Add(pz[1].Neg().Add(sq).Div(den));
            if (!sq.IsZero)
            {
                roots.Add(pz[1].Neg().Sub(sq).Div(den));
            }
        }
        else if (deg > 2)
        {
            if (ParametricRootSum(a, d, dd, L, result))
            {
                return;
            }

            throw new RischUndecidedException($"The residues are roots of a polynomial of degree {deg} with parameters.");
        }
        foreach (var c in roots)
        {
            var S = RischPoly.Gcd(d, (a - dd.Scale(RatP(c, L - 1))));
            if (S.Degree < 1)
            {
                continue;
            }

            var term = c.ToExpression() * Expression.Ln(Expression.Abs(E(S, L)));
            result.Logs.Add(term);
            result.Psi = result.Psi.Add(TowerElement.Make(T, L, T.D(S, L), S).Scale(c));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Residue {c.ToExpression().ToLatex()}: logarithmic term with $\\gcd(d, a - c\\,Dd)$", term.Tidy().ToLatex());
            }
        }
    }

    /// <summary>
    /// Residues of degree $\ge 3$ over $\mathbb{Q}(\text{parameters})$ for a rational function of the variable: the denominator $d$ is square-free
    /// (checked by $\gcd(d, d') = 1$ over the parameter field), so $a/d = \sum_{d(\beta) = 0} \frac{a(\beta)}{d'(\beta)}\frac{1}{x - \beta}$ and
    /// the logarithmic part is $\sum_\beta \frac{a(\beta)}{d'(\beta)} \ln(x - \beta)$, a <see cref="RootSumExpression"/> with parameter coefficients.
    /// </summary>
    private bool ParametricRootSum(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<TowerElement> dd, int L, RischPart result)
    {
        if (L != 1 || T[L].Kind != RischExtensionKind.Variable || d.Degree < 3)
        {
            return false;
        }

        if (RischPoly.Gcd(d, dd).Degree > 0)
        {
            return false;
        }

        Expression[] Coefficients(Polynomial<TowerElement> p)
        {
            var c = new Expression[p.Degree + 1];
            for (int i = 0; i <= p.Degree; i++)
            {
                c[i] = p[i].IsConstant(out var q) ? q.ToExpression() : throw new RischUndecidedException("A coefficient is not a constant.");
            }

            return c;
        }
        var (num, den) = (Coefficients(a), Coefficients(d));
        var denDerivative = den.Skip(1).Select((c, i) => (i + 1) * c).ToArray();
        static Expression Horner(Expression[] c, Expression r) => c.Reverse().Aggregate((acc, k) => (acc * r + k).Tidy());
        var x = Expression.Variable(T.Variable);
        var sum = RootSumExpression.Of(den, root => (Horner(num, root) * Expression.Ln(x - root) / Horner(denDerivative, root)).Tidy());
        result.Logs.Add(sum);
        result.Psi = result.Psi.Add(TowerElement.Make(T, L, a, d));
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Residues without a closed form over the parameters: sum over the roots of the denominator", sum.ToLatex(), "Rothstein–Trager");
        }

        return true;
    }

    /// <summary>
    /// Conjugate residues $u \pm iv$ with $u, v \in \mathbb{Q}(\text{parameters})$: $\gcd$ over $K(i)$ gives $S = S_0 + i S_1$, and
    /// $(u + iv)\ln S + (u - iv)\ln\bar S = u \ln(S_0^2 + S_1^2) - 2v \arg(S_0 + i S_1)$ with the argument converted to arctangents.
    /// </summary>
    private void ComplexParametricResidues(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<TowerElement> dd, Param u, Param v, int L, RischPart result)
    {
        var z0 = T.Zero(L - 1);
        var qz = new QuadraticElement(z0, z0, 0, 1);
        var dq = d.Map(qz, c => new QuadraticElement(c, z0, 0, 1));
        int n = Math.Max(a.Degree, dd.Degree);
        var uT = RatP(u, L - 1);
        var vT = RatP(v, L - 1);
        var bq = RischPoly.Of(qz, Enumerable.Range(0, n + 1).Select(i => new QuadraticElement(a[i].Sub(dd[i].Mul(uT)), dd[i].Mul(vT).Neg(), 0, 1)));
        var sq = RischPoly.Gcd(dq, bq);
        if (sq.Degree < 1)
        {
            return;
        }

        var s0 = sq.Map(z0, c => c.C0);
        var s1 = sq.Map(z0, c => c.C1);
        var ds0 = T.D(s0, L);
        var ds1 = T.D(s1, L);
        var norm = (s0 * s0) + (s1 * s1);
        // 2 Re(c S'/S) = 2 (u (S0' S0 + S1' S1) - v (S1' S0 - S0' S1)) / |S|^2
        var re = ((ds0 * s0) + (ds1 * s1)).Scale(uT) - ((ds1 * s0) - (ds0 * s1)).Scale(vT);
        result.Psi = result.Psi.Add(TowerElement.Make(T, L, re.Scale(Rat(2, L - 1)), norm));
        Expression term = u.IsZero ? C(0) : u.ToExpression() * Expression.Ln(E(norm, L));
        foreach (var (num, den) in LogToAtan(s0, s1, 0))
        {
            term = term + v.ToExpression() * C(2) * Expression.Atan(E(num, L) / E(den, L));
        }

        result.Logs.Add(term);
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Residues {u.ToExpression().ToLatex()} \\pm i\\,({v.ToExpression().ToLatex()}) (real form)", term.Tidy().ToLatex());
        }
    }

    // Residues that are roots of R, a factor of the resultant without simple roots: for a/d over Q(x) with a square-free d the logarithmic part
    // is Σ a(β)/d'(β) ln(x - β) over the roots β of d. This adds the irreducible factors p of d whose residues are roots of R.
    private void RootSumResidues(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<Rational> R, RischPart result)
    {
        static Polynomial<Rational> Constants(Polynomial<TowerElement> p)
            => Polynomial.Of([.. p.Coefficients.Select(c => c.IsRational(out var v) ? v : throw new RischUndecidedException("A coefficient is not rational."))]);
        Polynomial<TowerElement> Lift(Polynomial<Rational> p) => RischPoly.Of(T.Zero(0), p.Coefficients.Select(v => Rat(v, 0)));
        var (num, den) = (Constants(a), Constants(d));
        foreach (var f in Antiderivatives.Quiet(() => PolynomialRoots.Factor(den.Coefficients)).Factors)
        {
            var p = f.Factor.MakeMonic();
            if (p.Degree < 3)
            {
                continue;
            }

            var field = new NumberField(p.Coefficients);
            var residue = field.FromPolynomial(num.Coefficients) / field.FromPolynomial(den.Derivative().Coefficients);
            var value = field.Zero;
            for (int k = R.Degree; k >= 0; k--)
            {
                value = value * residue + field.FromRational(R[k]);
            }

            if (!value.IsZero)
            {
                continue;
            }
            // the part n/p of a/d: residues n(β)/p'(β)
            var rest = den.DivRem(p).Quotient;
            var n = Polynomial.Of([.. (field.FromPolynomial(num.Coefficients) / field.FromPolynomial(rest.Coefficients)).Coefficients]);
            var x = Expression.Variable(T.Variable);
            var sum = new RootSumExpression(p.Coefficients, root => (n.ToExpression(root) * Expression.Ln(x - root) / p.Derivative().ToExpression(root)).Tidy());
            result.Logs.Add(sum);
            result.Psi = result.Psi.Add(TowerElement.Make(T, 1, Lift(n), Lift(p)));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Residues without a simple closed form: sum over the roots of ${p.ToExpression(x).ToLatex()}$", sum.ToLatex(), "Rothstein–Trager");
            }
        }
    }

    private void QuadraticResidues(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<TowerElement> dd, Rational p, Rational q, int L, RischPart result)
    {
        var z0 = T.Zero(L - 1);
        var qz = new QuadraticElement(z0, z0, p, q);
        var dq = d.Map(qz, c => new QuadraticElement(c, z0, p, q));
        int n = Math.Max(a.Degree, dd.Degree);
        var bq = RischPoly.Of(qz, Enumerable.Range(0, n + 1).Select(i => new QuadraticElement(a[i], dd[i].Neg(), p, q)));
        var sq = RischPoly.Gcd(dq, bq);
        if (sq.Degree < 1)
        {
            return;
        }

        var s0 = sq.Map(z0, c => c.C0);
        var s1 = sq.Map(z0, c => c.C1);
        var ds0 = T.D(s0, L);
        var ds1 = T.D(s1, L);
        Polynomial<TowerElement> Sc(Polynomial<TowerElement> x, Rational k) => x.Scale(Rat(k, L - 1));
        var norm = (((s0 * s0) - Sc((s0 * s1), p)) + Sc((s1 * s1), q));
        var numer = ((Sc(((ds0 * s0) + Sc((ds1 * s1), q)), -p) + Sc((ds0 * s1), 2 * q)) + Sc((ds1 * s0), p * p - 2 * q));
        result.Psi = result.Psi.Add(TowerElement.Make(T, L, numer, norm));

        var disc = p * p - 4 * q;
        var u = -p / 2;
        Expression term;
        if (disc.IsPositive)
        {
            var w = Expression.Sqrt(C(disc)) / C(2);
            var plus = C(u) + w;
            var minus = C(u) - w;
            term = plus * Expression.Ln(Expression.Abs(E(s0, L) + plus * E(s1, L)))
                 + minus * Expression.Ln(Expression.Abs(E(s0, L) + minus * E(s1, L)));
        }
        else
        {
            // α = u ± i v: α log S + ᾱ log S̄ = u log(A² + B²) - 2v arg(A + iB), A = S0 + u S1, B = v S1
            var A = (s0 + Sc(s1, u));
            var sumSq = ((A * A) + Sc((s1 * s1), -disc / 4));
            term = u.IsZero ? C(0) : C(u) * Expression.Ln(E(sumSq, L));
            // arctangent part through Rioboo's conversion over Q(β), β = √(-Δ)
            var bz = new QuadraticElement(z0, z0, 0, disc);
            var aq = A.Map(bz, c => new QuadraticElement(c, z0, 0, disc));
            var bqq = s1.Map(bz, c => new QuadraticElement(z0, c.Scale(new Rational(1, 2)), 0, disc));
            var beta = Expression.Sqrt(C(-disc));
            Expression Eq(Polynomial<QuadraticElement> x)
            {
                var c0 = E(x.Map(z0, c => c.C0), L);
                var c1 = E(x.Map(z0, c => c.C1), L);
                return c0 + c1 * beta;
            }
            var v = beta / C(2);
            foreach (var (num, den) in LogToAtan(aq, bqq, 0))
            {
                term = term + v * C(2) * Expression.Atan(Eq(num) / Eq(den));
            }
        }
        result.Logs.Add(term);
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Residues: roots of $z^2 {(p.IsNegative ? "-" : "+")} {LatexFormatter.Format(Rational.Abs(p))} z {(q.IsNegative ? "-" : "+")} {LatexFormatter.Format(Rational.Abs(q))}$ (real form)",
                term.Tidy().ToLatex());
        }
    }

    /// <summary>
    /// Rioboo's conversion: arctangents of polynomials $f = \sum 2\arctan(P_k/Q_k)$ with
    /// $Df = D\bigl(i\ln\frac{A + iB}{A - iB}\bigr) = -2\,D\arctan(B/A)$.
    /// </summary>
    private static List<(Polynomial<TF>, Polynomial<TF>)> LogToAtan<TF>(Polynomial<TF> A, Polynomial<TF> B, int depth) where TF : class, IRischField<TF>
    {
        if (depth > 40)
        {
            throw new RischUndecidedException("Arctangent conversion did not terminate.");
        }

        if (B.IsZero)
        {
            return [];
        }

        var (_, rem) = A.DivRem(B);
        if (rem.IsZero)
        {
            return [(A, B)];
        }

        if (A.Degree < B.Degree)
        {
            return LogToAtan((-B), A, depth + 1);
        }

        var (dd, cc, g) = RischPoly.ExtGcd(B, (-A));   // B D - A C = G
        var list = new List<(Polynomial<TF>, Polynomial<TF>)> { (((A * dd) + (B * cc)), g) };
        list.AddRange(LogToAtan(dd, cc, depth + 1));
        return list;
    }

    /// <summary>
    /// Residues that are the roots of an irreducible quartic factor of $R(z)$ splitting over $\mathbb{Q}(\sqrt d, i)$: real roots
    /// $c \in \mathbb{Q}(\sqrt d)$ give $c\ln|\gcd(d, a - c\,Dd)|$ over $K(\sqrt d)$, conjugate pairs $u \pm iv$ the real form of
    /// <see cref="QuadraticResidues"/> with the gcd over $K(\sqrt d)(\alpha)$; the sum of the logarithmic derivatives lies in $K$.
    /// </summary>
    private void QuarticResidues(Polynomial<TowerElement> a, Polynomial<TowerElement> d, Polynomial<TowerElement> dd, FactorPower<Polynomial<Rational>> factor, int L, RischPart result)
    {
        var roots = Antiderivatives.Quiet(() => PolynomialRoots.RootsOfFactor(factor));
        if (roots.Any(r => r.Exact is null))
        {
            throw new RischUndecidedException("The residues are roots of an irreducible quartic that does not split over a field Q(sqrt d, i).");
        }

        var exact = roots.Select(r => r.Exact!.Value).ToList();
        var dField = exact.First(e => !e.IsGaussian).D;
        if (exact.Any(e => !e.IsGaussian && e.D != dField))
        {
            throw new RischUndecidedException("Residues in different quadratic fields.");
        }

        var z0 = T.Zero(L - 1);
        var bZero = new Ext2<TowerElement>(z0, z0, z0, Rat(-dField, L - 1));          // β² = d
        Ext2<TowerElement> Bc(Rational x, Rational y) => bZero.With(Rat(x, L - 1), Rat(y, L - 1));
        Polynomial<Ext2<TowerElement>> ToB(Polynomial<TowerElement> p) => p.Map(bZero, c => bZero.With(c, z0));
        Polynomial<Ext2<TowerElement>> DB(Polynomial<Ext2<TowerElement>> p)
        {
            var c0 = T.D(p.Map(z0, c => c.C0), L);
            var c1 = T.D(p.Map(z0, c => c.C1), L);
            return RischPoly.Of(bZero, Enumerable.Range(0, Math.Max(c0.Degree, c1.Degree) + 1).Select(i => bZero.With(c0[i], c1[i])));
        }
        var sqrtD = Expression.Sqrt(C(dField));
        Expression EB(Ext2<TowerElement> c) => c.C0.ToExpression() + c.C1.ToExpression() * sqrtD;
        Expression EP(Polynomial<Ext2<TowerElement>> p) => E(p.Map(z0, c => c.C0), L) + sqrtD * E(p.Map(z0, c => c.C1), L);

        var dB = ToB(d);
        var aB = ToB(a);
        var ddB = ToB(dd);
        var psiN = dB.Zero;
        var psiD = dB.One;
        void AddPsi(Polynomial<Ext2<TowerElement>> n, Polynomial<Ext2<TowerElement>> m)
        {
            psiN = ((psiN * m) + (n * psiD));
            psiD = (psiD * m);
        }
        var done = new bool[exact.Count];
        for (int i = 0; i < exact.Count; i++)
        {
            if (done[i])
            {
                continue;
            }

            done[i] = true;
            var e = exact[i];
            if (e.IsReal)
            {
                var c = Bc(e.A, e.B);
                var S = RischPoly.Gcd(dB, (aB - ddB.Scale(c)));
                if (S.Degree < 1)
                {
                    continue;
                }

                result.Logs.Add(EB(c) * Expression.Ln(Expression.Abs(EP(S))));
                AddPsi(DB(S).Scale(c), S);
                continue;
            }
            int j = exact.FindIndex(i + 1, x => x.A == e.A && x.B == e.B && x.C == -e.C && x.E == -e.E);
            if (j < 0)
            {
                throw new RischUndecidedException("Complex residues without their conjugates.");
            }

            done[j] = true;
            var u = Bc(e.A, e.B);
            var v = Bc(e.C, e.E);
            var p = u.Mul(Bc(-2, 0));
            var q = u.Mul(u).Add(v.Mul(v));
            var aZero = new Ext2<Ext2<TowerElement>>(bZero, bZero, p, q);
            var dA = dB.Map(aZero, c => aZero.With(c, bZero));
            int n = Math.Max(aB.Degree, ddB.Degree);
            var bA = RischPoly.Of(aZero, Enumerable.Range(0, n + 1).Select(k => aZero.With(aB[k], ddB[k].Neg())));
            var Sa = RischPoly.Gcd(dA, bA);
            if (Sa.Degree < 1)
            {
                continue;
            }

            var s0 = Sa.Map(bZero, c => c.C0);
            var s1 = Sa.Map(bZero, c => c.C1);
            var ds0 = DB(s0);
            var ds1 = DB(s1);
            var norm = (((s0 * s0) - (s0 * s1).Scale(p)) + (s1 * s1).Scale(q));
            var numer = ((((ds0 * s0) + (ds1 * s1).Scale(q)).Scale(p.Neg())
                 + (ds0 * s1).Scale(q.Mul(Bc(2, 0))))
                 + (ds1 * s0).Scale(p.Mul(p).Sub(q.Mul(Bc(2, 0)))));
            AddPsi(numer, norm);
            var A = (s0 + s1.Scale(u));
            var B = s1.Scale(v);
            Expression term = u.IsZero ? C(0) : EB(u) * Expression.Ln(EP(((A * A) + (B * B))));
            foreach (var (num, den) in LogToAtan(A, B, 0))
            {
                term = term + EB(v) * C(2) * Expression.Atan(EP(num) / EP(den));
            }

            result.Logs.Add(term);
        }
        var g = RischPoly.Gcd(psiN, psiD);
        psiN = (psiN / g);
        psiD = (psiD / g);
        var inv = psiD.LeadingCoefficient.One.Div(psiD.LeadingCoefficient);
        psiN = psiN.Scale(inv);
        psiD = psiD.Scale(inv);
        if (psiN.Coefficients.Concat(psiD.Coefficients).Any(c => !c.C1.IsZero))
        {
            throw new RischUndecidedException("The logarithmic part did not reduce to the base field.");
        }

        result.Psi = result.Psi.Add(TowerElement.Make(T, L, psiN.Map(z0, c => c.C0), psiD.Map(z0, c => c.C0)));
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Residues: roots of an irreducible quartic in Q(√{LatexFormatter.Format(dField)}, i) (real form)",
                string.Join(" + ", result.Logs.TakeLast(exact.Count).Select(l => l.Tidy().ToLatex())));
        }
    }

    private void IntegratePrimitivePolynomial(Polynomial<TowerElement> p, int L, RischPart result)
    {
        var eta = T[L].Eta.ToLevel(L - 1);
        var t = T.T(L);
        var cur = TowerElement.FromPoly(p, L, T);
        int guard = 0;
        while (!cur.IsZero && cur.Num!.Degree > 0)
        {
            if (++guard > 50)
            {
                throw new RischUndecidedException("Polynomial reduction did not terminate.");
            }

            int m = cur.Num.Degree;
            var lc = cur.Num.LeadingCoefficient;
            RischPart sub;
            using (Steps.Section($"Leading coefficient of $t_{{{L}}}^{{{m}}}$: integrate ${Tex(lc)}$"))
            {
                sub = Integrate(lc, L - 1);
            }
            // limited integration: lc = D b + c η with a constant c
            var c = Param.Zero;
            if (!sub.Psi.IsZero)
            {
                var ratio = sub.Psi.Div(eta);
                if (!ratio.IsConstant(out c))
                {
                    var msg = $"No $b$ and constant $c$ with ${Tex(lc)} = Db + c\\,D t_{{{L}}}$: the logarithmic part of its integral is not a multiple of $t_{{{L}}}$";
                    Steps.Add(msg);
                    if (L - 1 == 1)
                    {
                        throw new RischNonElementaryException(msg);
                    }

                    throw new RischUndecidedException("Limited integration over a transcendental coefficient field is not implemented.");
                }
            }
            var b = sub.G.ToLevel(L);
            var q0 = t.Pow(m + 1).Scale(c.Mul(Param.Of(new Rational(1, m + 1)))).Add(b.Mul(t.Pow(m)));
            result.G = result.G.Add(q0);
            var next = cur.Sub(q0.Derivative());
            if (!next.IsPolynomial || (!next.IsZero && next.Num!.Degree >= m))
            {
                throw new RischUndecidedException("Polynomial reduction failed.");
            }

            cur = next;
        }
        if (cur.IsZero)
        {
            return;
        }

        var r = cur.ToLevel(L - 1);
        using (Steps.Section($"Remaining coefficient free of $t_{{{L}}}$: integrate ${Tex(r)}$"))
        {
            var rest = Integrate(r, L - 1);
            result.G = result.G.Add(rest.G);
            result.Psi = result.Psi.Add(rest.Psi);
            result.Logs.AddRange(rest.Logs);
        }
    }

    private void IntegrateExponentialPolynomial(TowerElement rest, int L, RischPart result)
    {
        var dtheta = T[L].Eta.ToLevel(L - 1);
        int s = rest.Den!.Degree;
        var num = rest.Num!;
        for (int k = 0; k <= num.Degree; k++)
        {
            var a = num[k];
            if (a.IsZero)
            {
                continue;
            }

            int i = k - s;
            if (i == 0)
            {
                using (Steps.Section($"Coefficient of $t_{{{L}}}^0$: integrate ${Tex(a)}$"))
                {
                    var sub = Integrate(a, L - 1);
                    result.G = result.G.Add(sub.G);
                    result.Psi = result.Psi.Add(sub.Psi);
                    result.Logs.AddRange(sub.Logs);
                }
                continue;
            }
            var f = dtheta.Scale(i);
            TowerElement? y;
            using (Steps.Section($"Coefficient of $t_{{{L}}}^{{{i}}}$: Risch differential equation $Dy + {Tex(f)}\\,y = {Tex(a)}$"))
            {
                y = Rde(f, a, L - 1);
                if (y is null)
                {
                    var msg = $"The Risch differential equation $Dy + {Tex(f)}\\,y = {Tex(a)}$ has no solution in the coefficient field";
                    Steps.Add(msg);
                    throw new RischNonElementaryException(msg);
                }
                if (Steps.IsRecording)
                {
                    Steps.AddFormula("Solution", $"y = {Tex(y)}");
                }
            }
            var ti = i > 0 ? T.T(L).Pow(i) : T.T(L).Pow(-i).Inverse();
            result.G = result.G.Add(y.ToLevel(L).Mul(ti));
        }
    }

    #endregion

    #region Risch differential equation

    /// <summary>
    /// A solution $y \in K_L$ of $Dy + f y = g$, or <c>null</c> if there is none. $f$ is the derivative of a nonzero
    /// integer combination of exponential arguments, so the homogeneous equation has no nonzero solution in $K_L$.
    /// </summary>
    public TowerElement? Rde(TowerElement f, TowerElement g, int L)
    {
        f = f.ToLevel(L);
        g = g.ToLevel(L);
        if (g.IsZero)
        {
            return T.Zero(L);
        }

        T.Tick(10);
        return L == 1 ? RdeBase(f, g) : RdeTower(f, g, L);
    }

    private TowerElement? RdeBase(TowerElement f, TowerElement g)
    {
        var one = PolyOne(1);
        var z0 = T.Zero(0);
        var hExtra = one;
        if (!f.IsZero && f.Den!.Degree > 0)
        {
            // weak normalisation: simple poles of f with positive integer residue n allow a pole of order n in y
            var simple = f.Den.SquareFree().Where(s => s.Multiplicity == 1).Select(s => s.Factor).FirstOrDefault();
            if (simple is not null && simple.Degree > 0)
            {
                var w = (f.Den / simple);
                var ws = (w * simple.Derivative());
                int n = simple.Degree;
                var vals = new List<Param>();
                for (int i = 0; i <= n; i++)
                {
                    vals.Add(RischPoly.Resultant(simple, (f.Num! - ws.Scale(Rat(i, 0)))).Q);
                }

                var r = Interpolate(vals);
                IEnumerable<Rational> candidates;
                if (r.All(c => c.IsRational(out _)))
                {
                    candidates = Polynomial.Of([.. r.Select(c => { c.IsRational(out var q); return q; })]).RationalRootsWithMultiplicity().Item1.Select(t => t.Item1);
                }
                else
                {
                    // parametric residues: generic parameters, only a positive integer root valid for all of them counts
                    candidates = Enumerable.Range(1, 60).Select(i => new Rational(i)).Where(i => EvaluateAt(r, Param.Of(i)).IsZero);
                }

                foreach (var root in candidates)
                {
                    if (!root.IsInteger || !root.IsPositive)
                    {
                        continue;
                    }

                    if (root > 60)
                    {
                        throw new RischUndecidedException("Residue too large.");
                    }

                    var gf = RischPoly.Gcd(simple, (f.Num! - ws.Scale(Rat(root, 0))));
                    hExtra = (hExtra * gf.Pow((int)root.Numerator));
                }
            }
        }
        var gd = g.Den!;
        var h = (RischPoly.Gcd(gd, gd.Derivative()) * hExtra);
        var hT = TowerElement.FromPoly(h, 1, T);
        var Ae = f.Mul(hT).Sub(hT.Derivative());
        var Ce = g.Mul(hT).Mul(hT);
        var lcmD = Lcm(Ae.Den!, Ce.Den!);
        var P1 = (lcmD * h);
        var P2 = (Ae.Num! * (lcmD / Ae.Den!));
        var P3 = (Ce.Num! * (lcmD / Ce.Den!));
        int dB = P1.Degree, dA = P2.Degree, dC = P3.Degree;
        int n2;
        if (P2.IsZero || dA < dB - 1)
        {
            n2 = dC - dB + 1;
        }
        else if (dA > dB - 1)
        {
            n2 = dC - dA;
        }
        else
        {
            n2 = dC - dA;
            if (P2.LeadingCoefficient.Q.Neg().Div(P1.LeadingCoefficient.Q).IsRational(out var m) && m.IsInteger && m > n2)
            {
                n2 = (int)m.Numerator;
            }
        }
        if (n2 > 80)
        {
            throw new RischUndecidedException("Degree bound too large.");
        }

        if (n2 < 0)
        {
            return P3.IsZero ? T.Zero(1) : null;
        }

        int K = Math.Max(Math.Max(dB - 1 + n2, dA + n2), dC);
        var rows = new List<Param[]>();
        var rhs = new List<Param>();
        for (int k = 0; k <= K; k++)
        {
            var row = new Param[n2 + 1];
            for (int j = 0; j <= n2; j++)
            {
                row[j] = Param.Of(j).Mul(P1[k - j + 1].Q).Add(P2[k - j].Q);
            }

            rows.Add(row);
            rhs.Add(P3[k].Q);
        }
        var sol = RischLinear.Solve(rows, rhs, n2 + 1);
        if (sol is null)
        {
            return null;
        }

        var zp = RischPoly.Of(z0, sol.Select(v => TowerElement.Constant(T, v)));
        return TowerElement.Make(T, 1, zp, h);
    }

    /// <summary>Coefficients (lowest first) of the Newton interpolation through the values at 0, 1, ..., n.</summary>
    private static List<Param> Interpolate(List<Param> values)
    {
        int n = values.Count - 1;
        var dif = values.ToArray();
        for (int k = 1; k <= n; k++)
        {
            for (int i = n; i >= k; i--)
            {
                dif[i] = dif[i].Sub(dif[i - 1]).Mul(Param.Of(new Rational(1, k)));
            }
        }

        var r = new List<Param> { dif[n] };
        for (int k = n - 1; k >= 0; k--)
        {
            // r = r (z - k) + dif[k]
            var next = new Param[r.Count + 1];
            Array.Fill(next, Param.Zero);
            for (int i = 0; i < r.Count; i++)
            {
                next[i + 1] = next[i + 1].Add(r[i]);
                next[i] = next[i].Sub(r[i].Mul(Param.Of(k)));
            }
            next[0] = next[0].Add(dif[k]);
            r = [.. next];
        }
        return r;
    }

    private static Param EvaluateAt(List<Param> coefficients, Param z)
    {
        var v = Param.Zero;
        for (int i = coefficients.Count - 1; i >= 0; i--)
        {
            v = v.Mul(z).Add(coefficients[i]);
        }

        return v;
    }

    private static Polynomial<TowerElement> Lcm(Polynomial<TowerElement> a, Polynomial<TowerElement> b)
        => ((a * b) / RischPoly.Gcd(a, b)).MakeMonic();

    private TowerElement? RdeTower(TowerElement f, TowerElement g, int L)
    {
        var ext = T[L];
        bool isExp = ext.Kind == RischExtensionKind.Exponential;
        if (f.Den!.Degree > 0)
        {
            throw new RischUndecidedException("Risch differential equation with a non-polynomial coefficient.");
        }

        var fp = f.Num!;
        var gd = g.Den!;
        int s = isExp ? gd.Order : 0;
        var en = gd.Unshift(s);
        var h = RischPoly.Gcd(en, T.D(en, L));
        var hT = TowerElement.FromPoly(h, L, T);
        var A = f.Mul(hT).Sub(hT.Derivative());
        if (!A.IsPolynomial)
        {
            throw new RischUndecidedException("Unexpected denominator.");
        }

        var Ap = A.Num!;
        var residual = g.Mul(hT).Mul(hT);
        if (!IsLaurent(residual, isExp))
        {
            return null;
        }

        int degA = Ap.IsZero ? -1 : Ap.Degree, degB = h.Degree;
        bool algebraic = degA > degB;
        bool recursive = degA == degB && fp.Degree <= 0;
        if (!algebraic && !recursive)
        {
            throw new RischUndecidedException("Cancellation case of the Risch differential equation.");
        }

        bool soundNo = !(isExp && algebraic && Ap.Order == 0);
        var (lowC, highC) = Range(residual);
        int lead = Math.Max(degA, degB);
        int top = highC - lead;
        int bottom = !isExp ? 0 : recursive ? lowC : Math.Min(lowC, 0);
        if (top - bottom > 60)
        {
            throw new RischUndecidedException("Degree bound too large.");
        }

        var lcA = Ap.LeadingCoefficient;
        var z = T.Zero(L);
        for (int m = top; m >= bottom; m--)
        {
            var coef = Coefficient(residual, m + lead);
            if (coef.IsZero)
            {
                continue;
            }

            TowerElement zm;
            if (algebraic)
            {
                zm = coef.Div(lcA);
            }
            else
            {
                var fm = isExp ? lcA.Add(ext.Eta.ToLevel(L - 1).Scale(m)) : lcA;
                var sol = Rde(fm, coef, L - 1);
                if (sol is null)
                {
                    return null;
                }

                zm = sol;
            }
            var M = Monomial(zm, m, L);
            residual = residual.Sub(hT.Mul(M.Derivative()).Add(A.Mul(M)));
            z = z.Add(M);
            if (!IsLaurent(residual, isExp))
            {
                throw new RischUndecidedException("Unexpected denominator.");
            }
        }
        if (!residual.IsZero)
        {
            if (soundNo)
            {
                return null;
            }

            throw new RischUndecidedException("The Risch differential equation could not be decided.");
        }
        return z.Div(hT);
    }

    private TowerElement Monomial(TowerElement c, int m, int L)
    {
        var t = T.T(L);
        return c.ToLevel(L).Mul(m >= 0 ? t.Pow(m) : t.Pow(-m).Inverse());
    }

    private static bool IsLaurent(TowerElement r, bool isExp)
        => r.IsZero || (isExp ? r.Den!.Degree == r.Den.Order : r.Den!.Degree == 0);

    private static (int Low, int High) Range(TowerElement r)
    {
        if (r.IsZero)
        {
            return (0, -1);
        }

        int s = r.Den!.Degree;
        return (r.Num!.Order - s, r.Num!.Degree - s);
    }

    private TowerElement Coefficient(TowerElement r, int exponent)
    {
        if (r.IsZero)
        {
            return T.Zero(r.Level - 1);
        }

        return r.Num![exponent + r.Den!.Degree];
    }

    #endregion
}
