using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

using Poly = MultivariatePolynomial<Rational>;

/// <summary>
/// Arithmetic with polynomials in one unknown $\lambda$ whose coefficients contain parameters. Everything in the coefficients that is not a rational
/// operation (letters, $\pi$, $\sqrt 2$) is a variable of one polynomial ring, so factorisation, gcd and zero tests are exact. Signs come from the
/// domains, guards and assumptions of the letters; what they leave open becomes a condition.
/// </summary>
internal abstract class ParameterField
{
    protected const string Lambda = "ode_lambda";
    protected static readonly Expression Zero = Expression.Constant(Rational.Zero), One = Expression.Constant(Rational.One);

    private readonly string _x;
    private readonly Dictionary<string, VariableExpression> _symbols;
    protected readonly List<(string Name, Expression Original, Expression Typed)> _atoms = [];
    protected MultivariatePolynomialRing<Rational> _ring = null!;

    /// <param name="x">A name that must not occur in the coefficients.</param>
    /// <param name="source">Gives the original symbols with their domains, because polynomials know names only.</param>
    protected ParameterField(string x, Expression source)
    {
        _x = x;
        _symbols = source.GetSymbols().Select(s => new VariableExpression(s)).DistinctBy(v => v.Name).ToDictionary(v => v.Name);
    }

    /// <summary>All coefficients are collected: builds the ring.</summary>
    protected void Close() => _ring = new MultivariatePolynomialRing([Lambda, .. _atoms.Select(t => t.Name)]);

    /// <summary>A quotient of polynomials in the parameters, in lowest terms.</summary>
    protected readonly record struct Ratio(Poly N, Poly D)
    {
        public static Ratio Of(Poly n, Poly d)
        {
            if (n.IsZero)
            {
                return new(n, d.Ring.One);
            }

            var g = MultivariatePolynomials.Gcd(n, d);
            if (!g.IsConstant)
            {
                (n, d) = (MultivariatePolynomials.DivideExact(n, g), MultivariatePolynomials.DivideExact(d, g));
            }

            var c = d.LeadingCoefficient.Reciprocal();
            return new(n * c, d * c);
        }

        public bool IsZero => N.IsZero;
        public static Ratio operator +(Ratio a, Ratio b) => Of(a.N * b.D + b.N * a.D, a.D * b.D);
        public static Ratio operator -(Ratio a) => new(-a.N, a.D);
        public static Ratio operator -(Ratio a, Ratio b) => a + -b;
        public static Ratio operator *(Ratio a, Ratio b) => Of(a.N * b.N, a.D * b.D);
        public static Ratio operator /(Ratio a, Ratio b) => Of(a.N * b.D, a.D * b.N);
    }

    // everything that is not a rational operation is a ring variable of its own: k, pi, sqrt(2)
    protected void Collect(Expression e)
    {
        if (e.DependsOn(_x))
        {
            throw new NotSupportedException("The coefficient is not constant.");
        }

        switch (e)
        {
            case ConstantExpression or VariableExpression { Name: Lambda }: return;
            case NegateExpression or AddExpression or SubtractExpression or MultiplyExpression or DivideExpression:
                foreach (var c in e.GetChildren())
                {
                    Collect(c);
                }

                return;
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } } } p: Collect(p.Base); return;
        }
        if (_atoms.Any(t => Same(t.Original, e)))
        {
            return;
        }

        if (e.DependsOn(Lambda))
        {
            throw new NotSupportedException("Not a rational function of the unknown.");
        }

        string name = $"ode_p{_atoms.Count}";
        // a parameter without a declared domain is read as a real number
        if (e is VariableExpression w && _symbols.TryGetValue(w.Name, out var declared))
        {
            e = declared;
        }

        var typed = e is VariableExpression v && !v.EffectiveDomain.IsReal ? new SymbolScope().Variable(v.Name, Domain.Reals)
            : e is PowerExpression { Base: var root } && root.GetVariables().Count > 0 && Assumptions.IsPositive(root) ? new SymbolScope().Variable(name, Domain.PositiveReals) : e;
        _atoms.Add((name, e, typed));
    }

    protected Ratio Parse(Expression e)
    {
        Ratio Whole(Rational c) => new(_ring.Constant(c), _ring.One);
        if (_atoms.FindIndex(t => Same(t.Original, e)) is >= 0 and var i)
        {
            return new(_ring.Variable(_atoms[i].Name), _ring.One);
        }

        switch (e)
        {
            case ConstantExpression c: return Whole(c.Value);
            case VariableExpression { Name: Lambda }: return new(_ring.Variable(Lambda), _ring.One);
            case NegateExpression n: return -Parse(n.Operand);
            case AddExpression a: return Parse(a.Left) + Parse(a.Right);
            case SubtractExpression s: return Parse(s.Left) - Parse(s.Right);
            case MultiplyExpression m: return Parse(m.Left) * Parse(m.Right);
            case DivideExpression d: return Parse(d.Left) / Parse(d.Right);
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                var b = Parse(p.Base);
                int n0 = (int)k.Numerator;
                return n0 >= 0 ? new(b.N.Power(n0), b.D.Power(n0)) : Ratio.Of(b.D.Power(-n0), b.N.Power(-n0));
            default: throw new NotSupportedException();
        }
    }

    protected Expression Back(Poly p, bool typed = false)
    {
        var e = p.ToExpression();
        foreach (var (name, original, real) in _atoms)
        {
            e = e.Substitute(name, typed ? real : original);
        }

        return typed ? e : e.Tidy();                                 // keeps the symbols with their domains
    }

    protected static bool Same(Expression a, Expression b) => a is VariableExpression v && b is VariableExpression w ? v.Name == w.Name : a.Equals(b);

    protected Expression Back(Ratio r) => r.D.IsConstant ? Back(r.N * r.D.LeadingCoefficient.Reciprocal()) : (Back(r.N) / Back(r.D)).Tidy();

    protected Expression Show(Poly p) => Back(p).Substitute(Lambda, Expression.Variable("λ"));

    protected static int SignOf(Rational r) => r.IsZero ? 0 : r.IsNegative ? -1 : 1;

    // 1, -1, 0, or null if the parameters decide
    protected int? Sign(Poly p)
    {
        if (p.IsConstant)
        {
            return p.IsZero ? 0 : SignOf(p.LeadingCoefficient);
        }

        var e = Back(p, typed: true);
        if (e.GetVariables().Count == 0)
        {
            return BallEvaluator.Sign(e, maxDigits: SymbolicIdentity.ProofDigits) switch
            {
                NumberSign.Positive => 1,
                NumberSign.Negative => -1,
                NumberSign.Zero => 0,
                _ => SymbolicIdentity.IsZero(e) ? 0 : null,
            };
        }

        return Assumptions.IsPositive(e) ? 1 : Assumptions.IsNegative(e) ? -1 : null;
    }

    protected bool Vanishes(Ratio r) => r.IsZero || _atoms.Any(t => t.Original is not VariableExpression) && SymbolicIdentity.IsZero(Back(r.N));

    protected IEnumerable<FactorPower<Poly>> Factors(Poly p) => p.IsConstant ? [] : MultivariatePolynomials.Factor(p).Factors;

    protected void Need(List<Requirement> needs, Poly p, string reason)
    {
        foreach (var f in Factors(p))
        {
            var typed = Back(f.Factor, typed: true);
            if (Sign(f.Factor) is not null || Assumptions.IsNonZero(typed))
            {
                continue;
            }

            Add(needs, f.Factor, RelationKind.NotEqual, reason);
        }
    }

    protected void Add(List<Requirement> needs, Poly p, RelationKind kind, string reason)
    {
        var condition = new Condition.Relation(Back(p), kind, Zero).Simplify();
        if (condition is Condition.Constant { Value: true } || needs.Any(n => n.Condition.Equals(condition)))
        {
            return;
        }

        needs.Add(new(condition, reason));
    }

    protected Poly Coefficient(Poly p, int k)
        => _ring.Create(p.Terms.Where(t => t.Monomial[0] == k).Select(t => (new Monomial([0, .. Enumerable.Range(1, t.Monomial.Count - 1).Select(i => t.Monomial[i])]), t.Coefficient)));

    // resultant in lambda: 0 exactly where the factors have a common root; null if both have a degree above 1 and one above 2
    protected Poly? Resultant(Poly f, Poly g)
    {
        if (f.DegreeIn(0) < g.DegreeIn(0))
        {
            (f, g) = (g, f);
        }

        if (f.DegreeIn(0) is > 2 and var high)
        {
            if (g.DegreeIn(0) != 1)
            {
                return null;
            }

            var (g1, g0) = (Coefficient(g, 1), Coefficient(g, 0));
            return Enumerable.Range(0, high + 1).Aggregate(_ring.Zero, (s, k) => s + Coefficient(f, k) * (-g0).Power(k) * g1.Power(high - k));
        }
        var (a, b, c) = (Coefficient(f, 2), Coefficient(f, 1), Coefficient(f, 0));
        var (d, e, h) = (Coefficient(g, 2), Coefficient(g, 1), Coefficient(g, 0));
        if (a.IsZero)
        {
            return b * h - e * c;
        }

        if (d.IsZero)
        {
            return a * h * h - b * h * e + c * e * e;
        }

        var u = a * h - d * c;
        return u * u - (a * e - d * b) * (b * h - e * c);
    }

    /// <summary>The roots of $a\lambda^2 + b\lambda + c$: <paramref name="Half"/> $\pm$ <c>Root(1)</c>, $\pm i$ <c>Root(-1)</c> or a double root, by the sign of
    /// the discriminant. <paramref name="Open"/> is the part of it whose sign the parameters decide (positive for the sign <paramref name="Sign"/>).</summary>
    protected sealed record RootSplit(Expression Half, int Sign, int[] Signs, Poly Open, List<Requirement> Distinct, Func<int, Expression> Root);

    protected RootSplit Discriminant(Poly a, Poly b, Poly c)
    {
        // D = b^2 - 4ac = unit * square^2 * open; the sign of D is the sign of unit * open
        var half = Back(Ratio.Of(-b, a * 2));
        var parts = MultivariatePolynomials.Factor(b * b - a * c * 4);
        var (square, open, definite) = (_ring.One, _ring.One, _ring.One);
        int sign = SignOf(parts.Unit);
        foreach (var f in parts.Factors)
        {
            square *= f.Factor.Power(f.Multiplicity / 2);
            if (f.Multiplicity % 2 == 0)
            {
                continue;
            }

            if (Sign(f.Factor) is { } known)
            {
                if (known == 0) { sign = 0; break; }
                sign *= known;
                definite *= f.Factor;
            }
            else
            {
                open *= f.Factor;
            }
        }
        // |D|^(1/2) / 2a for D of the given sign
        Expression Root(int s)
        {
            if (b.IsZero && square.IsConstant)
            {
                return Expression.Sqrt(Back(Ratio.Of(s > 0 ? -c : c, a))).Tidy();
            }

            var inner = definite * open * parts.Unit;
            if (s < 0)
            {
                inner = -inner;
            }

            var number = Rational.Abs(inner.LeadingCoefficient);
            var factorOut = Expression.Sqrt(Expression.Constant(number)).Tidy();
            var rest = inner * number.Reciprocal();
            var front = (factorOut * Back(Ratio.Of(square, a * 2))).Tidy();
            return (rest.IsConstant ? front : front * Expression.Sqrt(Back(rest))).Tidy();
        }
        var distinct = new List<Requirement>();
        Need(distinct, square, "different roots");
        return new(half, sign, sign == 0 ? [0] : open.IsConstant ? [sign] : [sign, -sign, 0], open, distinct, Root);
    }
}
