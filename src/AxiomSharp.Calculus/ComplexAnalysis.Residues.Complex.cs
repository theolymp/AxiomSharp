using System.Collections.Immutable;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

using Poly = MultivariatePolynomial<Rational>;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>One branch of the case distinction: $R\,e^{\lambda z + c}$, what still has to be 0, what is known to be different from 0, and the equations used so far.</summary>
        private sealed record Branch(Expression Rational, Expression Lambda, Expression Shift, ImmutableList<Expression> Zeros, ImmutableList<Expression> NonZeros, ImmutableList<Requirement> Equations)
        {
            public Branch Insert(string letter, Expression value) => new(Rational.Substitute(letter, value), Lambda.Substitute(letter, value), Shift.Substitute(letter, value),
                [.. Zeros.Select(e => e.Substitute(letter, value))], [.. NonZeros.Select(e => e.Substitute(letter, value))], Equations);
        }

        /// <summary>
        /// Residues where the imaginary unit occurs in the coefficients. The poles of $\frac{P}{Q}$ are roots of $|Q|^2 = (\operatorname{Re} Q)^2 + (\operatorname{Im} Q)^2$,
        /// a polynomial with real coefficients whose factors have to be linear or quadratic. Poles that can meet give a condition; where it fails, one letter is eliminated and the
        /// calculation starts again.
        /// </summary>
        private sealed class ComplexResidues : ComplexParameterField
        {
            // a pole: known in the field, or the two roots of a real quadratic factor
            private sealed record Root(Pair At, Poly? Factor, RootSplit? Split);

            private readonly string _z;
            private readonly Branch _branch;
            private readonly List<Poly> _known = [];                 // factors that are not 0 in this branch

            private ComplexResidues(Branch branch, string z)
                : base(z, new[] { branch.Lambda, branch.Shift }.Concat(branch.Zeros).Concat(branch.NonZeros).Aggregate(branch.Rational, (a, b) => a + b))
            {
                (_branch, _z) = (branch, z);
                Collect(Unknown(branch.Rational));
                foreach (var e in branch.Zeros.Concat(branch.NonZeros).Append(branch.Lambda).Append(branch.Shift))
                {
                    Collect(e);
                }

                Close();
            }

            public static List<ParameterCase<ImmutableArray<PoleResidue>>> Run(Expression rational, Expression lambda, Expression shift, string z)
            {
                var start = new ComplexResidues(new(rational, lambda, shift, [], [], []), z);
                var needs = new List<Requirement>();
                foreach (var e in new[] { start.Unknown(rational), lambda, shift })
                {
                    start.Denominators(e, needs);
                }

                var nonZeros = needs.Select(n => ((Condition.Relation)n.Condition).Left - ((Condition.Relation)n.Condition).Right);
                return new ComplexResidues(start._branch with { NonZeros = [.. nonZeros] }, z).Solve();
            }

            private Expression Unknown(Expression e) => e.Substitute(_z, Expression.Variable(Lambda));

            private List<ParameterCase<ImmutableArray<PoleResidue>>> Next(Branch b) => new ComplexResidues(b, _z).Solve();

            private List<ParameterCase<ImmutableArray<PoleResidue>>> Solve()
            {
                foreach (var e in _branch.NonZeros)
                {
                    var r = Parse(e);
                    if (Vanishes(r))
                    {
                        return [];
                    }

                    _known.AddRange(Factors(r.N).Select(f => f.Factor));
                }

                return _branch.Zeros.IsEmpty ? General() : Eliminate();
            }

            private List<Poly> Open(Poly p) => [.. Factors(p).Select(f => f.Factor).Where(f => Sign(f) is null && !Assumptions.IsNonZero(Back(f, typed: true)) && !_known.Any(k => k.Equals(f) || k.Equals(-f)))];

            // the first equation of the branch: every factor that can be 0 gives branches with one letter less
            private List<ParameterCase<ImmutableArray<PoleResidue>>> Eliminate()
            {
                var (first, later) = (Parse(_branch.Zeros[0]), _branch.Zeros.RemoveAt(0));
                if (Vanishes(first))
                {
                    return Next(_branch with { Zeros = later });
                }

                var cases = new List<ParameterCase<ImmutableArray<PoleResidue>>>();
                var rest = _branch with { Zeros = later };
                foreach (var p in Open(first.N))
                {
                    if (p.Terms.All(t => t.Coefficient.IsNegative == p.LeadingCoefficient.IsNegative && Enumerable.Range(0, t.Monomial.Count).All(j => t.Monomial[j] % 2 == 0)))
                    {
                        // a sum of squares is 0 only if every square is
                        cases.AddRange(Next(rest with { Zeros = rest.Zeros.InsertRange(0, p.Terms.Select(t => Back(_ring.Create([t])))) }));
                    }
                    else
                    {
                        var (letter, slope, constant) = Linear(p)
                            ?? throw new NotSupportedException($"The case {Back(p)} = 0 cannot be solved for a letter: insert numbers, or declare the domains of the letters.");
                        var equation = new Requirement(new Condition.Relation(Back(p), RelationKind.Equal, Zero).Simplify(), "case");
                        var inner = rest with { NonZeros = slope.IsConstant ? rest.NonZeros : rest.NonZeros.Add(Back(slope)), Equations = rest.Equations.Add(equation) };
                        cases.AddRange(Next(inner.Insert(letter, Back(Ratio.Of(-constant, slope)))));
                        if (Open(slope).Count > 0)
                        {
                            cases.AddRange(Next(rest with { Zeros = rest.Zeros.InsertRange(0, [Back(slope), Back(constant)]) }));
                        }
                    }

                    rest = rest with { NonZeros = rest.NonZeros.Add(Back(p)) };
                }

                return cases;
            }

            // p = slope * letter + constant, with a constant slope if there is one
            private (string Letter, Poly Slope, Poly Constant)? Linear(Poly p)
            {
                var found = Enumerable.Range(1, _atoms.Count)
                    .Where(v => _atoms[v - 1].Original is VariableExpression x && p.DegreeIn(v) == 1
                        && !Enumerable.Range(1, _atoms.Count).Any(o => o != v && p.DegreeIn(o) > 0 && _atoms[o - 1].Original.DependsOn(x.Name)))
                    .Select(v => (((VariableExpression)_atoms[v - 1].Original).Name, Slope: Part(p, v, 1), Part(p, v, 0)))
                    .OrderBy(c => c.Slope.IsConstant ? 0 : 1).ToList();
                return found.Count == 0 ? null : found[0];
            }

            private List<ParameterCase<ImmutableArray<PoleResidue>>> General()
            {
                var whole = Parse(Unknown(_branch.Rational));
                var q = Enumerable.Range(0, whole.D.DegreeIn(0) + 1).Select(k => Complex(Coefficient(whole.D, k))).ToArray();
                var denominator = Complex(whole.D);
                var conditions = new List<Pair> { q[^1] };
                var roots = Roots((denominator.Re.N * denominator.Re.N) + (denominator.Im.N * denominator.Im.N), whole.D);
                for (int j = 0; j < roots.Count; j++)
                {
                    if (roots[j].Factor is { } own)
                    {
                        conditions.Add(Real(Coefficient(own, 1) * Coefficient(own, 1) - Coefficient(own, 2) * Coefficient(own, 0) * 4));
                    }

                    conditions.AddRange(roots.Take(j).Select(o => (o.Factor, roots[j].Factor) switch
                    {
                        (null, null) => o.At - roots[j].At,
                        ({ } f, null) => Shift(f, roots[j].At)[0],
                        (null, { } g) => Shift(g, o.At)[0],
                        ({ } f, { } g) => Real(Resultant(f, g)!),
                    }));
                }

                // special values first collect what they exclude, then every condition is given up once
                var cases = new List<ParameterCase<ImmutableArray<PoleResidue>>>();
                var special = new List<ParameterCase<ImmutableArray<PoleResidue>>>();
                var nonZeros = _branch.NonZeros;
                foreach (var c in conditions)
                {
                    if (Vanishes(c))
                    {
                        throw new NotSupportedException("Two poles agree for all values of the letters, but are written in different forms.");
                    }

                    var parts = new[] { c.Re, c.Im }.Where(r => !Vanishes(r)).Select(r => r.N).ToList();
                    if (parts.Any(p => Open(p).Count == 0))
                    {
                        continue;
                    }

                    special.AddRange(Next(_branch with { Zeros = [.. parts.Select(p => Back(p))], NonZeros = nonZeros }));
                    var size = Back(parts.Count == 1 ? parts[0] : c.Norm.N);
                    nonZeros = nonZeros.Add(size);
                }

                var (lambda, shift) = (Value(_branch.Lambda), Value(_branch.Shift));
                var split = roots.Where(r => r.Split is { Signs.Length: > 1 }).ToList();
                for (int mask = 0; mask < 1 << split.Count; mask++)
                {
                    int Side(Root r) => split.IndexOf(r) is >= 0 and var k ? r.Split!.Signs[mask >> k & 1] : r.Split!.Sign;
                    var needs = Definitions();
                    needs.AddRange(_branch.Equations);
                    foreach (var r in split)
                    {
                        // the sign of the discriminant is Split.Sign where Open is positive
                        Add(needs, r.Split!.Open, Side(r) == r.Split.Sign ? RelationKind.Greater : RelationKind.Less, "discriminant");
                    }

                    var signed = split.SelectMany(r => Factors(r.Split!.Open)).Select(f => f.Factor).ToList();
                    foreach (var f in nonZeros.SelectMany(e => Factors(Parse(e).N)).Select(f => f.Factor).Where(f => !signed.Any(s => s.Equals(f) || s.Equals(-f))))
                    {
                        Need(needs, f, "different poles");
                    }

                    var poles = roots.SelectMany(r => r.Split is null ? [Back(r.At)] : new[] { 1, -1 }.Select(side =>
                    {
                        var w = (side * r.Split.Root(Side(r))).Tidy();
                        return Side(r) > 0 ? new ComplexExpression((r.Split.Half + w).Tidy(), Zero) : new ComplexExpression(r.Split.Half, w);
                    }));
                    cases.Add(new([.. poles.Select(at => Residue(at, lambda, shift)).OfType<PoleResidue>()], [.. needs]));
                }

                return [.. cases, .. special];
            }

            private Pair Real(Poly p) => new(new(p, _ring.One), new(_ring.Zero, _ring.One));

            private ComplexExpression Back(Pair c) => new(Back(c.Re), Back(c.Im));

            private ComplexExpression Value(Expression e)
            {
                var r = Parse(e);
                return Back(Complex(r.N) / Complex(r.D));
            }

            private List<Root> Roots(Poly size, Poly denominator)
            {
                var roots = new List<Root>();
                foreach (var f in Factors(size).Select(f => f.Factor).Where(f => f.DegreeIn(0) > 0))
                {
                    var (a, b, c) = (Coefficient(f, 2), Coefficient(f, 1), Coefficient(f, 0));
                    var none = new Ratio(_ring.Zero, _ring.One);
                    var at = new List<Pair>();
                    switch (f.DegreeIn(0))
                    {
                        case 1: at.Add(new(Ratio.Of(-c, b), none)); break;
                        case 2 when SquareRoot(a * c * 4 - b * b) is { } w:
                            at.Add(new(Ratio.Of(-b, a * 2), Ratio.Of(w, a * 2)));
                            at.Add(new(Ratio.Of(-b, a * 2), Ratio.Of(-w, a * 2)));
                            break;
                        case 2: roots.Add(new(default, f, Discriminant(a, b, c))); break;
                        default: throw new NotSupportedException("With i in the coefficients, the poles must be roots of real factors of degree 1 or 2.");
                    }

                    // a root of |Q|^2 is a pole or the conjugate of one
                    roots.AddRange(at.Where(z0 => Vanishes(Shift(denominator, z0)[0])).Select(z0 => new Root(z0, null, null)));
                }

                return roots;
            }

            private Poly? SquareRoot(Poly p)
            {
                if (p.IsConstant)
                {
                    return AxiomSharp.Core.Solving.PolynomialRoots.IsSquare(p.LeadingCoefficient, out var r) ? _ring.Constant(r) : null;
                }

                var parts = MultivariatePolynomials.Factor(p);
                return parts.Factors.All(f => f.Multiplicity % 2 == 0) && AxiomSharp.Core.Solving.PolynomialRoots.IsSquare(parts.Unit, out var unit)
                    ? parts.Factors.Aggregate(_ring.Constant(unit), (s, f) => s * f.Factor.Power(f.Multiplicity / 2)) : null;
            }

            // e^(λ z0 + c) times the sum of a_{-j} λ^(j-1)/(j-1)!; null where the numerator removes the pole
            private PoleResidue? Residue(ComplexExpression at, ComplexExpression lambda, ComplexExpression shift)
            {
                var series = new ParametricLaurent(_branch.Rational, _z, at.Real + at.Imaginary * Expression.Variable("i")).Principal();
                if (series.PoleOrder == 0)
                {
                    return null;
                }

                if (lambda.Real.IsZero && lambda.Imaginary.IsZero)
                {
                    return new(at.Tidy(), series.PoleOrder, Times(series.Coefficient(-1), shift));
                }

                var (sum, power) = (ComplexExpression.FromReal(Zero), ComplexExpression.FromReal(One));
                for (int j = 1; j <= series.PoleOrder; j++)
                {
                    power = j == 1 ? power : (power * lambda * ComplexExpression.FromReal(Expression.Constant(new Rational(1, j - 1)))).Tidy();
                    sum = (sum + series.Coefficient(-j) * power).Tidy();
                }

                return new(at.Tidy(), series.PoleOrder, Times(sum, (lambda * at + shift).Tidy()));
            }

            private static ComplexExpression Times(ComplexExpression value, ComplexExpression exponent)
            {
                var size = Expression.Exp(exponent.Real);
                return (value * new ComplexExpression(size * Expression.Cos(exponent.Imaginary), size * Expression.Sin(exponent.Imaginary))).Tidy();
            }
        }
    }
}
