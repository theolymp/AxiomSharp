using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>
        /// Residues of $\frac{N(z)}{\prod_j q_j(z)^{m_j}}e^{\lambda z}$ where the factors contain radicals $\sqrt[n]{a}$ of positive
        /// rationals and the variable <c>i</c>. All radicals lie in one number field $K = \mathbb{Q}(\theta)$; the poles are roots of
        /// linear factors over $K(i)$ and of quadratic factors with rational coefficients, so equal poles written differently are
        /// recognised exactly.
        /// </summary>
        private static class RadicalPoles
        {
            private const int LargestDegree = 16;

            /// <summary><c>null</c> if $f$ does not have this form.</summary>
            public static List<PoleResidue>? TryResidues(Expression f, string z)
            {
                if (f.GetSymbols().Any(s => s.Name != z && s.Name != "i"))
                {
                    return null;
                }

                var numerator = new List<(Expression E, int N)>();
                var denominator = new List<(Expression E, int N)>();
                var exponents = new List<(Expression E, int Sign)>();
                Split(f, z, 1, numerator, denominator, exponents);
                var exponent = exponents.Aggregate(Zero, (s, e) => e.Sign > 0 ? s + e.E : s - e.E);
                if (!TryLinearExponent(exponent, z, out var lambdaRe, out var lambdaIm, out var shift) || !shift.IsZero)
                {
                    return null;
                }

                var radicals = new List<(Rational Base, int Degree)>();
                if (!numerator.Concat(denominator).All(p => Collect(p.E, radicals)))
                {
                    return null;
                }

                foreach (var (e, _) in denominator)
                {
                    if (!Polynomial.TryFrom(e, z, out var poly) || poly.Degree < 2)
                    {
                        continue;
                    }

                    foreach (var factor in PolynomialRoots.Factor(poly.Coefficients).Factors.Where(g => g.Factor.Degree == 2))
                    {
                        var g = factor.Factor;
                        var (root, radicand) = SquarePart(Rational.Abs(g[1] * g[1] - g[2] * g[0] * 4));
                        if (radicand != 1)
                        {
                            Add(radicals, (radicand, 2));
                        }
                    }
                }

                // a binomial factor z^n - b beside radicals needs |b|^(1/n) and the square root in its roots of unity
                if (radicals.Count > 0)
                {
                    foreach (var (e, _) in denominator)
                    {
                        if (!Polynomial.TryFrom(e, z, out var poly) || poly.Degree < 3)
                        {
                            continue;
                        }

                        foreach (var factor in PolynomialRoots.Factor(poly.Coefficients).Factors)
                        {
                            if (Binomial(factor.Factor) is not var (b, n))
                            {
                                continue;
                            }

                            if (Rational.Abs(b) != 1)
                            {
                                Add(radicals, (Rational.Abs(b), n));
                            }

                            if (n is 3 or 6)
                            {
                                Add(radicals, (3, 2));
                            }
                            else if (b.IsNegative)
                            {
                                Add(radicals, (2, 2));
                            }
                        }
                    }
                }

                // sqrt(2) is (2^(1/4))^2: a root that is a power of another one is not a generator of its own
                radicals.RemoveAll(r => radicals.Exists(o => o.Base == r.Base && o.Degree > r.Degree && o.Degree % r.Degree == 0));
                if (radicals.Count == 0 || radicals.Aggregate(1L, (d, r) => Math.Min(d * r.Degree, 1000)) > LargestDegree
                    || Field.TryCreate(radicals) is not { } field)
                {
                    return null;
                }

                var num = new[] { field.One };
                foreach (var (e, n) in numerator)
                {
                    if (field.Parse(e, z) is not { } p)
                    {
                        return null;
                    }

                    for (int k = 0; k < n; k++)
                    {
                        if (num.Length + p.Length > 40)
                        {
                            return null;
                        }

                        num = field.Times(num, p);
                    }
                }

                var scale = field.One;
                var poles = new List<(Pair At, int Order)>();
                void Pole(Pair at, int order)
                {
                    int i = poles.FindIndex(p => p.At.Equals(at));
                    if (i < 0)
                    {
                        poles.Add((at, order));
                    }
                    else
                    {
                        poles[i] = (at, poles[i].Order + order);
                    }
                }

                foreach (var (e, n) in denominator)
                {
                    if (field.Parse(e, z) is not { } p || (p.Length == 1 && p[0].IsZero))
                    {
                        return null;
                    }

                    for (int k = 0; k < n; k++)
                    {
                        scale *= p[^1];
                    }

                    if (p.Length == 2)
                    {
                        Pole(-p[0] / p[1], n);
                    }
                    else if (p.Length > 2)
                    {
                        // only rational coefficients (up to a common factor): irreducible factors of degree 1 and 2
                        var monic = p.Select(c => c / p[^1]).ToArray();
                        if (!monic.All(c => c.Im.IsZero && c.Re.IsRational))
                        {
                            return null;
                        }

                        foreach (var factor in PolynomialRoots.Factor([.. monic.Select(c => c.Re.ToRational())]).Factors)
                        {
                            var g = factor.Factor;
                            if (g.Degree == 1)
                            {
                                Pole(field.Rational(-g[0] / g[1]), n * factor.Multiplicity);
                            }
                            else if (g.Degree == 2)
                            {
                                var discriminant = g[1] * g[1] - g[2] * g[0] * 4;
                                if (field.SquareRoot(Rational.Abs(discriminant)) is not { } w)
                                {
                                    return null;
                                }

                                var half = field.Rational(-g[1] / (g[2] * 2));
                                var offset = (discriminant.IsNegative ? new Pair(w.Field.Zero, w) : new Pair(w, w.Field.Zero)) * field.Rational(1 / (g[2] * 2));
                                Pole(half + offset, n * factor.Multiplicity);
                                Pole(half - offset, n * factor.Multiplicity);
                            }
                            else if (Binomial(g) is var (b, degree) && BinomialRoots(field, b, degree) is { } roots)
                            {
                                foreach (var root in roots)
                                {
                                    Pole(root, n * factor.Multiplicity);
                                }
                            }
                            else
                            {
                                return null;
                            }
                        }
                    }
                }

                if (poles.Sum(p => p.Order) > 40)
                {
                    return null;
                }

                var lambda = new Pair(field.Element(lambdaRe), field.Element(lambdaIm));
                var result = new List<PoleResidue>();
                foreach (var (at, order) in poles)
                {
                    var series = field.Shift(num, at, order);
                    int valuation = 0;
                    while (valuation < order && series[valuation].IsZero)
                    {
                        valuation++;
                    }

                    if (valuation == order)
                    {
                        continue;           // removable: the numerator cancels the pole
                    }

                    var power = field.One;
                    var exp = new Pair[order];
                    for (int k = 0; k < order; k++)
                    {
                        exp[k] = power;
                        power = power * lambda * field.Rational(new Rational(1, k + 1));
                    }

                    series = field.Times(series, exp, order);
                    foreach (var (other, m) in poles.Where(p => !p.At.Equals(at)))
                    {
                        var inverse = (at - other).Reciprocal();
                        for (int k = 0; k < m; k++)     // divide by (at - other + t)
                        {
                            var quotient = new Pair[order];
                            for (int j = 0; j < order; j++)
                            {
                                quotient[j] = (series[j] - (j > 0 ? quotient[j - 1] : field.Zero)) * inverse;
                            }

                            series = quotient;
                        }
                    }

                    var residue = series[order - 1] * scale.Reciprocal();
                    var location = new ComplexExpression(field.ToExpression(at.Re), field.ToExpression(at.Im));
                    var value = new ComplexExpression(field.ToExpression(residue.Re), field.ToExpression(residue.Im));
                    var w0 = lambda * at;
                    if (!w0.IsZero)
                    {
                        var size = w0.Re.IsZero ? Expression.Constant(AxiomSharp.Core.NumberSystems.Rational.One) : Expression.Exp(field.ToExpression(w0.Re));
                        var turn = w0.Im.IsZero ? null : field.ToExpression(w0.Im);
                        value = turn is null
                            ? new((size * value.Real).Tidy(), (size * value.Imaginary).Tidy())
                            : new((size * (value.Real * Expression.Cos(turn) - value.Imaginary * Expression.Sin(turn))).Tidy(),
                                (size * (value.Real * Expression.Sin(turn) + value.Imaginary * Expression.Cos(turn))).Tidy());
                    }

                    result.Add(new PoleResidue(location, order - valuation, value));
                }

                Steps.Add($"Poles in the number field of the radicals: {result.Count} poles, equal ones merged exactly", rule: "residue");
                return result;
            }

            private static void Split(Expression e, string z, int sign, List<(Expression, int)> numerator, List<(Expression, int)> denominator,
                List<(Expression, int)> exponents)
            {
                switch (e)
                {
                    case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                        Split(m.Left, z, sign, numerator, denominator, exponents);
                        Split(m.Right, z, sign, numerator, denominator, exponents);
                        break;
                    case DivideExpression d when d.GetType() == typeof(DivideExpression):
                        Split(d.Left, z, sign, numerator, denominator, exponents);
                        Split(d.Right, z, -sign, numerator, denominator, exponents);
                        break;
                    case FunctionExpression { FunctionName: KnownFunctions.Exp } g when g.DependsOn(z):
                        exponents.Add((g.Argument, sign));
                        break;
                    case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p when Rational.Abs(k) <= 12:
                        var n = (int)k.Numerator;
                        if (n != 0)
                        {
                            (n * sign > 0 ? numerator : denominator).Add((p.Base, Math.Abs(n)));
                        }

                        break;
                    default:
                        (sign > 0 ? numerator : denominator).Add((e, 1));
                        break;
                }
            }

            /// <summary>(b, n) if $g$ is a multiple of $z^n - b$ with $n \in \{3, 4, 6\}$.</summary>
            private static (Rational B, int N)? Binomial(Polynomial<Rational> g)
            {
                if (g.Degree is not (3 or 4 or 6) || g[0].IsZero)
                {
                    return null;
                }

                for (int j = 1; j < g.Degree; j++)
                {
                    if (!g[j].IsZero)
                    {
                        return null;
                    }
                }

                return (-g[0] / g[g.Degree], g.Degree);
            }

            // |b|^(1/n) e^(i pi m/n) with even m for b > 0 and odd m for b < 0; null if a needed radical is not in the field
            private static List<Pair>? BinomialRoots(Field field, Rational b, int n)
            {
                var size = Rational.Abs(b) == 1 ? field.One.Re : field.Root(Rational.Abs(b), n);
                if (size is not { } rho)
                {
                    return null;
                }

                var roots = new List<Pair>();
                for (int m = b.IsNegative ? 1 : 0; m < 2 * n; m += 2)
                {
                    int twelfth = 12 * m / n;                    // the angle in steps of pi/12
                    if (Sine(field, twelfth + 6) is not { } cos || Sine(field, twelfth) is not { } sin)
                    {
                        return null;
                    }

                    roots.Add(new Pair(cos * rho, sin * rho));
                }

                return roots;
            }

            // sin(k pi/12) for the multiples of pi/6 and pi/4
            private static NumberFieldElement? Sine(Field field, int k)
            {
                k %= 24;
                int reduced = k % 12;
                reduced = Math.Min(reduced, 12 - reduced);       // sin(pi - x) = sin x
                NumberFieldElement? value = reduced switch
                {
                    0 => field.Zero.Re,
                    2 => field.Element(Rational.Half),
                    3 => field.SquareRoot(2) is { } two ? two * field.Element(Rational.Half) : null,
                    4 => field.SquareRoot(3) is { } three ? three * field.Element(Rational.Half) : null,
                    6 => field.One.Re,
                    _ => null,
                };
                return value is { } v && k >= 12 ? -v : value;
            }

            private static void Add(List<(Rational Base, int Degree)> radicals, (Rational Base, int Degree) r)
            {
                if (!radicals.Contains(r))
                {
                    radicals.Add(r);
                }
            }

            /// <summary>$(a^{1/n}, p)$ for a radical $a^{p/n}$ of a positive rational $a$.</summary>
            private static (Rational Base, int Degree, int Power)? AsRadical(Expression e)
            {
                (Expression Base, Rational Exponent)? parts = e switch
                {
                    FunctionExpression { FunctionName: KnownFunctions.Sqrt } g => (g.Argument, new Rational(1, 2)),
                    FunctionExpression { FunctionName: KnownFunctions.Cbrt } g => (g.Argument, new Rational(1, 3)),
                    PowerExpression p when p.Exponent.Tidy() is ConstantExpression { Value: { IsInteger: false } k } => (p.Base, k),
                    _ => null,
                };
                return parts is var (b, x) && b.Tidy() is ConstantExpression { Value: { IsPositive: true } a }
                    && x.Denominator <= LargestDegree && BigInteger.Abs(x.Numerator) <= 100
                    ? (a, (int)x.Denominator, (int)x.Numerator)
                    : null;
            }

            private static bool Collect(Expression e, List<(Rational, int)> radicals)
            {
                if (AsRadical(e) is { } r)
                {
                    Add(radicals, (r.Base, r.Degree));
                    return true;
                }

                return e.GetChildren().All(c => Collect(c, radicals));
            }

            // q = r² s with a square-free part s as far as trial division up to 10^4 finds it
            private static (Rational Root, Rational Radicand) SquarePart(Rational q)
            {
                if (q.IsZero)
                {
                    return (AxiomSharp.Core.NumberSystems.Rational.Zero, AxiomSharp.Core.NumberSystems.Rational.One);
                }

                var rest = q.Numerator * q.Denominator;
                var root = BigInteger.One;
                for (int p = 2; p <= 10_000 && (BigInteger)p * p <= rest; p++)
                {
                    while (rest % ((BigInteger)p * p) == 0)
                    {
                        (rest, root) = (rest / ((BigInteger)p * p), root * p);
                    }
                }

                if (PolynomialRoots.IsSquare(rest, out var whole))
                {
                    (rest, root) = (1, root * whole.Numerator);
                }

                return (new Rational(root, q.Denominator), rest);
            }

            /// <summary>An element of $K(i)$.</summary>
            private readonly record struct Pair(NumberFieldElement Re, NumberFieldElement Im)
            {
                public bool IsZero => Re.IsZero && Im.IsZero;
                public bool Equals(Pair other) => (Re - other.Re).IsZero && (Im - other.Im).IsZero;
                public override int GetHashCode() => 0;
                public static Pair operator +(Pair a, Pair b) => new(a.Re + b.Re, a.Im + b.Im);
                public static Pair operator -(Pair a, Pair b) => new(a.Re - b.Re, a.Im - b.Im);
                public static Pair operator -(Pair a) => new(-a.Re, -a.Im);
                public static Pair operator *(Pair a, Pair b) => new(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);
                public Pair Reciprocal()
                {
                    var n = (Re * Re + Im * Im).Reciprocal();
                    return new(Re * n, -(Im * n));
                }

                public static Pair operator /(Pair a, Pair b) => a * b.Reciprocal();
            }

            /// <summary>$K = \mathbb{Q}(\theta)$ generated by the radicals, with a basis of radical monomials for printing.</summary>
            private sealed class Field
            {
                private readonly NumberField _k;
                private readonly List<(Rational Base, int Degree)> _radicals;
                private readonly NumberFieldElement[] _generators;
                private readonly List<(int[] Powers, NumberFieldElement Value)> _basis = [];

                private Field(NumberField k, List<(Rational, int)> radicals, NumberFieldElement[] generators)
                {
                    (_k, _radicals, _generators) = (k, radicals, generators);
                    var rows = new List<Rational[]>();
                    var powers = new int[radicals.Count];
                    while (_basis.Count < k.Degree)
                    {
                        var value = k.One;
                        for (int i = 0; i < powers.Length; i++)
                        {
                            for (int j = 0; j < powers[i]; j++)
                            {
                                value *= generators[i];
                            }
                        }

                        rows.Add([.. value.Coefficients]);
                        if (Rank(rows) == rows.Count)
                        {
                            _basis.Add(([.. powers], value));
                        }
                        else
                        {
                            rows.RemoveAt(rows.Count - 1);
                        }

                        for (int i = 0; i < powers.Length; i++)
                        {
                            if (++powers[i] < _radicals[i].Degree)
                            {
                                break;
                            }

                            powers[i] = 0;
                        }
                    }
                }

                public Pair Zero => new(_k.Zero, _k.Zero);
                public Pair One => new(_k.One, _k.Zero);
                public Pair Rational(AxiomSharp.Core.NumberSystems.Rational r) => new(_k.FromRational(r), _k.Zero);
                public NumberFieldElement Element(Rational r) => _k.FromRational(r);

                // θ = Σ c^i x_i in Q[x_1, …]/(x_i^{n_i} - a_i); θ generates that algebra if its powers are independent
                public static Field? TryCreate(List<(Rational Base, int Degree)> radicals)
                {
                    int size = radicals.Aggregate(1, (d, r) => d * r.Degree);
                    var strides = new int[radicals.Count];
                    for (int i = 0, s = 1; i < strides.Length; s *= radicals[i].Degree, i++)
                    {
                        strides[i] = s;
                    }

                    for (int c = 1; c <= 8; c++)
                    {
                        Rational[] Step(Rational[] v)
                        {
                            var next = Enumerable.Repeat(AxiomSharp.Core.NumberSystems.Rational.Zero, size).ToArray();
                            Rational weight = 1;
                            for (int i = 0; i < radicals.Count; i++, weight *= c)
                            {
                                var (a, n) = radicals[i];
                                for (int m = 0; m < size; m++)
                                {
                                    if (v[m].IsZero)
                                    {
                                        continue;
                                    }

                                    bool wraps = m / strides[i] % n == n - 1;
                                    var to = wraps ? m - (n - 1) * strides[i] : m + strides[i];
                                    next[to] += v[m] * weight * (wraps ? a : 1);
                                }
                            }

                            return next;
                        }

                        var powers = new List<Rational[]> { Enumerable.Range(0, size).Select(m => (Rational)(m == 0 ? 1 : 0)).ToArray() };
                        for (int k = 1; k <= size; k++)
                        {
                            powers.Add(Step(powers[^1]));
                        }

                        if (Solve(powers.Take(size).ToList(), powers[size]) is not { } top)
                        {
                            continue;
                        }

                        var modulus = Polynomial.Of([.. top.Select(t => -t), AxiomSharp.Core.NumberSystems.Rational.One]);
                        Expression theta = ResidueCalculus.Zero;
                        AxiomSharp.Core.NumberSystems.Rational w = 1;
                        foreach (var (a, n) in radicals)
                        {
                            theta += Expression.Constant(w) * Radical(a, n, 1);
                            w *= c;
                        }

                        var x = theta.Tidy().Evaluate(EvaluationContext.Empty.WithDigits(80));
                        var factors = PolynomialRoots.Factor(modulus.Coefficients).Factors;
                        var vanishing = factors.Where(g => AxiomSharp.Core.NumberSystems.Rational.Abs(g.Factor.Evaluate(x)) < AxiomSharp.Core.NumberSystems.Rational.Pow(10, -50)).ToList();
                        if (vanishing.Count != 1)
                        {
                            return null;
                        }

                        var field = new NumberField(vanishing[0].Factor.Coefficients);
                        var generators = new NumberFieldElement[radicals.Count];
                        for (int i = 0; i < radicals.Count; i++)
                        {
                            var unit = Enumerable.Range(0, size).Select(m => (Rational)(m == strides[i] ? 1 : 0)).ToArray();
                            if (Solve(powers.Take(size).ToList(), unit) is not { } coefficients)
                            {
                                return null;
                            }

                            generators[i] = field.FromPolynomial(coefficients);
                        }

                        return new Field(field, radicals, generators);
                    }

                    return null;
                }

                private static Expression Radical(Rational a, int n, int p)
                {
                    var value = Expression.Constant(a);
                    return n == 2 && p == 1 ? Expression.Sqrt(value) : Expression.Pow(value, Expression.Constant(new Rational(p, n)));
                }

                // Gaussian elimination on the columns; null if they are dependent or the target is outside their span
                private static Rational[]? Solve(List<Rational[]> columns, Rational[] target)
                {
                    int rows = target.Length, n = columns.Count;
                    var m = new Rational[rows][];
                    for (int r = 0; r < rows; r++)
                    {
                        m[r] = [.. columns.Select(col => col[r]), target[r]];
                    }

                    for (int col = 0; col < n; col++)
                    {
                        int pivot = Array.FindIndex(m, col, row => !row[col].IsZero);
                        if (pivot < 0)
                        {
                            return null;
                        }

                        (m[col], m[pivot]) = (m[pivot], m[col]);
                        for (int r = 0; r < rows; r++)
                        {
                            if (r != col && !m[r][col].IsZero)
                            {
                                var factor = m[r][col] / m[col][col];
                                for (int k = col; k <= n; k++)
                                {
                                    m[r][k] -= factor * m[col][k];
                                }
                            }
                        }
                    }

                    return m.Skip(n).Any(row => !row[n].IsZero) ? null : [.. Enumerable.Range(0, n).Select(k => m[k][n] / m[k][k])];
                }

                private static int Rank(List<Rational[]> vectors)
                {
                    var m = vectors.Select(v => v.ToArray()).ToArray();
                    int rank = 0;
                    for (int col = 0; col < m[0].Length && rank < m.Length; col++)
                    {
                        int pivot = Array.FindIndex(m, rank, row => !row[col].IsZero);
                        if (pivot < 0)
                        {
                            continue;
                        }

                        (m[rank], m[pivot]) = (m[pivot], m[rank]);
                        for (int r = rank + 1; r < m.Length; r++)
                        {
                            var factor = m[r][col] / m[rank][col];
                            for (int k = col; k < m[r].Length; k++)
                            {
                                m[r][k] -= factor * m[rank][k];
                            }
                        }

                        rank++;
                    }

                    return rank;
                }

                /// <summary>$\sqrt q$ for a rational $q \ge 0$, <c>null</c> if it does not lie in $K$ by construction.</summary>
                public NumberFieldElement? SquareRoot(Rational q)
                {
                    var (root, radicand) = SquarePart(q);
                    if (radicand == 1)
                    {
                        return _k.FromRational(root);
                    }

                    return Generator(radicand, 2) is { } g ? g * _k.FromRational(root) : null;
                }

                /// <summary>The generator $a^{1/n}$, or <c>null</c> if it is not one of the radicals.</summary>
                public NumberFieldElement? Root(Rational a, int n)
                {
                    return n == 2 ? SquareRoot(a) : Generator(a, n);
                }

                // a^(1/n) as a power of a generator a^(1/m) with n | m
                private NumberFieldElement? Generator(Rational a, int n)
                {
                    int i = _radicals.FindIndex(r => r.Base == a && r.Degree % n == 0);
                    if (i < 0)
                    {
                        return null;
                    }

                    var value = _k.One;
                    for (int k = 0; k < _radicals[i].Degree / n; k++)
                    {
                        value *= _generators[i];
                    }

                    return value;
                }

                /// <summary>The coefficients, ascending in $z$, of a polynomial over $K(i)$; <c>null</c> otherwise.</summary>
                public Pair[]? Parse(Expression e, string z)
                {
                    if (AsRadical(e) is var (a, n, p))
                    {
                        var g = Generator(a, n)!.Value;
                        var value = _k.One;
                        for (int k = 0; k < Math.Abs(p); k++)
                        {
                            value *= g;
                        }

                        return [new(p < 0 ? value.Reciprocal() : value, _k.Zero)];
                    }

                    switch (e)
                    {
                        case ConstantExpression c:
                            return [Rational(c.Value)];
                        case VariableExpression v when v.Name == z:
                            return [Zero, One];
                        case VariableExpression { Name: "i" }:
                            return [new(_k.Zero, _k.One)];
                        case NegateExpression g:
                            return Parse(g.Operand, z) is { } u ? [.. u.Select(c => -c)] : null;
                        case AddExpression s when s.GetType() == typeof(AddExpression):
                            return Parse(s.Left, z) is { } l && Parse(s.Right, z) is { } r ? Plus(l, r) : null;
                        case SubtractExpression s when s.GetType() == typeof(SubtractExpression):
                            return Parse(s.Left, z) is { } l1 && Parse(s.Right, z) is { } r1 ? Plus(l1, [.. r1.Select(c => -c)]) : null;
                        case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                            return Parse(m.Left, z) is { } l2 && Parse(m.Right, z) is { } r2 && l2.Length + r2.Length <= 40 ? Times(l2, r2) : null;
                        case DivideExpression d when d.GetType() == typeof(DivideExpression):
                            return Parse(d.Left, z) is { } l3 && Parse(d.Right, z) is [var by] && !by.IsZero
                                ? [.. l3.Select(c => c / by)]
                                : null;
                        case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } pw when k >= 0 && k <= 12:
                            if (Parse(pw.Base, z) is not { } b)
                            {
                                return null;
                            }

                            Pair[] result = [One];
                            for (int j = 0; j < (int)k.Numerator; j++)
                            {
                                if (result.Length + b.Length > 40)
                                {
                                    return null;
                                }

                                result = Times(result, b);
                            }

                            return result;
                        default:
                            return null;
                    }
                }

                private Pair[] Plus(Pair[] a, Pair[] b)
                    => Trim([.. Enumerable.Range(0, Math.Max(a.Length, b.Length)).Select(k => (k < a.Length ? a[k] : Zero) + (k < b.Length ? b[k] : Zero))]);

                private static Pair[] Trim(Pair[] a)
                {
                    int n = a.Length;
                    while (n > 1 && a[n - 1].IsZero)
                    {
                        n--;
                    }

                    return a[..n];
                }

                public Pair[] Times(Pair[] a, Pair[] b) => Trim(Times(a, b, a.Length + b.Length - 1));

                /// <summary>The first <paramref name="length"/> coefficients of the product.</summary>
                public Pair[] Times(Pair[] a, Pair[] b, int length)
                {
                    var result = Enumerable.Repeat(Zero, length).ToArray();
                    for (int i = 0; i < a.Length; i++)
                    {
                        for (int j = 0; j < b.Length && i + j < length; j++)
                        {
                            result[i + j] += a[i] * b[j];
                        }
                    }

                    return result;
                }

                /// <summary>The first coefficients of $N(\alpha + t)$.</summary>
                public Pair[] Shift(Pair[] n, Pair at, int length)
                {
                    var result = Enumerable.Repeat(Zero, length).ToArray();
                    for (int k = n.Length - 1; k >= 0; k--)
                    {
                        for (int j = length - 1; j >= 0; j--)
                        {
                            result[j] = result[j] * at + (j > 0 ? result[j - 1] : Zero);
                        }

                        result[0] += n[k];
                    }

                    return result;
                }

                public Expression ToExpression(NumberFieldElement value)
                {
                    var coefficients = Solve([.. _basis.Select(b => b.Value.Coefficients.ToArray())], [.. value.Coefficients])
                        ?? throw new InvalidOperationException("The radical monomials do not span the number field.");
                    Expression sum = ResidueCalculus.Zero;
                    for (int m = 0; m < coefficients.Length; m++)
                    {
                        if (coefficients[m].IsZero)
                        {
                            continue;
                        }

                        Expression term = Expression.Constant(coefficients[m]);
                        for (int i = 0; i < _radicals.Count; i++)
                        {
                            if (_basis[m].Powers[i] > 0)
                            {
                                term *= Radical(_radicals[i].Base, _radicals[i].Degree, _basis[m].Powers[i]);
                            }
                        }

                        sum += term;
                    }

                    return sum.Tidy();
                }
            }
        }

        // exponent = (a + ib) z + c with rationals a, b and a shift c free of z
        private static bool TryLinearExponent(Expression exponent, string z, out Rational real, out Rational imaginary, out Expression shift)
        {
            (real, imaginary) = (Rational.Zero, Rational.Zero);
            shift = exponent.Substitute(z, Zero).Simplify();
            if (exponent.IsZero)
            {
                return true;
            }

            var slope = exponent.Differentiate(z).Simplify();
            if (slope.GetSymbols().Any(s => s.Name != "i")
                || slope.Substitute("i", Zero).Simplify() is not ConstantExpression { Value: var a }
                || slope.Substitute("i", Expression.Constant(Rational.One)).Simplify() is not ConstantExpression { Value: var sum }
                || !(slope - Expression.Constant(a) - Expression.Constant(sum - a) * Expression.Variable("i")).Simplify().IsZero)
            {
                return false;
            }

            (real, imaginary) = (a, sum - a);
            return true;
        }
    }
}
