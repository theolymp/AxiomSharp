namespace AxiomSharp.Circuits;

// Q(letters, sqrt(p) for primes p, pi): every element is a quotient of polynomials with the roots reduced to degree one
// and none left in the denominator, so a value is zero exactly when its numerator is the zero polynomial. Anything else
// (a function, a root of a letter) is an opaque letter; with one of those a nonzero numerator proves nothing.
internal sealed class ExactField
{
    private readonly MultivariatePolynomialRing _ring;
    private readonly Dictionary<Expression, int> _atoms = [];
    private readonly Dictionary<int, long> _roots = [];
    private readonly Expression?[] _meaning;
    private readonly bool _opaque;

    public ExactField(IEnumerable<Expression?> inputs, params ReadOnlySpan<int> primes)
    {
        var expressions = inputs.OfType<Expression>().ToList();
        SymbolIsolation.RequireDistinctNames(expressions);
        var roots = new SortedSet<long>();
        foreach (int p in primes)
        {
            roots.Add(p);
        }

        var atoms = new List<Expression>();
        var letters = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var e in expressions)
        {
            Scan(e, roots, atoms, letters);
        }

        List<string> names = [.. letters];
        var meaning = new List<Expression?>(names.Select(_ => (Expression?)null));
        foreach (long p in roots)
        {
            _roots.Add(names.Count, p);
            names.Add($"zzsqrt{p}");
            meaning.Add(Expression.Sqrt(Expression.Constant(new Rational(p))));
        }

        foreach (var atom in atoms)
        {
            _atoms.Add(atom, names.Count);
            names.Add($"zzatom{_atoms.Count}");
            meaning.Add(atom);
            _opaque |= atom != Expression.Pi;
        }

        names.Add("zzunused");
        meaning.Add(null);
        _ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [.. names]);
        _ring.Resolve(expressions.SelectMany(e => e.GetSymbols()));
        _meaning = [.. meaning];
        Zero = new Ratio(_ring.One - _ring.One, _ring.One);
        One = new Ratio(_ring.One, _ring.One);
    }

    public Ratio Zero { get; }

    public Ratio One { get; }

    public Complex ComplexZero => new(Zero, Zero);

    public Complex ComplexOne => new(One, Zero);

    private static void Scan(Expression e, SortedSet<long> roots, List<Expression> atoms, SortedSet<string> letters)
    {
        switch (e)
        {
            case ConstantExpression:
                break;
            case VariableExpression v:
                letters.Add(v.Name);
                break;
            case NegateExpression n:
                Scan(n.Operand, roots, atoms, letters);
                break;
            case AddExpression or SubtractExpression or MultiplyExpression or DivideExpression:
                var b = (BinaryExpression)e;
                Scan(b.Left, roots, atoms, letters);
                Scan(b.Right, roots, atoms, letters);
                break;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger:
                Scan(p.Base, roots, atoms, letters);
                break;
            case PowerExpression { Base: ConstantExpression { Value: var q }, Exponent: ConstantExpression { Value: var h } } when IsRoot(q, h):
                foreach (long prime in SquareFreePrimes(q))
                {
                    roots.Add(prime);
                }

                break;
            default:
                if (!atoms.Contains(e))
                {
                    atoms.Add(e);
                }

                break;
        }
    }

    private static bool IsRoot(Rational value, Rational exponent) =>
        exponent.Denominator == 2 && value > Rational.Zero
        && value.Numerator <= 1_000_000_000_000L && value.Denominator <= 1_000_000_000_000L
        && System.Numerics.BigInteger.Abs(exponent.Numerator) <= 64;

    // sqrt(n/d) = sqrt(n d)/d: the primes that stay under the root, and what comes out of it
    private static (List<long> Primes, long Outside) Split(long n)
    {
        var primes = new List<long>();
        long outside = 1;
        for (long p = 2; p * p <= n; p++)
        {
            int count = 0;
            for (; n % p == 0; n /= p)
            {
                count++;
            }

            for (int i = 0; i < count / 2; i++)
            {
                outside *= p;
            }

            if (count % 2 == 1)
            {
                primes.Add(p);
            }
        }

        if (n > 1)
        {
            primes.Add(n);
        }

        return (primes, outside);
    }

    private static IEnumerable<long> SquareFreePrimes(Rational q) =>
        Split((long)q.Numerator).Primes.Concat(Split((long)q.Denominator).Primes);

    public Ratio Of(Rational value) => new(_ring.One * value, _ring.One);

    public Ratio Of(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c:
                return Of(c.Value);
            case VariableExpression v:
                return Letter(_ring.Variables.ToList().IndexOf(v.Name));
            case NegateExpression n:
                return -Of(n.Operand);
            case AddExpression a:
                return Add(Of(a.Left), Of(a.Right));
            case SubtractExpression s:
                return Sub(Of(s.Left), Of(s.Right));
            case MultiplyExpression m:
                return Mul(Of(m.Left), Of(m.Right));
            case DivideExpression d:
                return Div(Of(d.Left), Of(d.Right));
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger:
                return Power(Of(p.Base), (int)k.Numerator);
            case PowerExpression { Base: ConstantExpression { Value: var q }, Exponent: ConstantExpression { Value: var h } } when IsRoot(q, h):
                return Power(Root(q), (int)h.Numerator);
            default:
                return Letter(_atoms[e]);
        }
    }

    private Ratio Letter(int index) => new(_ring.Variable(index), _ring.One);

    private Ratio Root(Rational q)
    {
        var (top, a) = Split((long)q.Numerator);
        var (bottom, b) = Split((long)q.Denominator);
        var result = Of(new Rational(a, b));
        foreach (long p in top)
        {
            result = Mul(result, Root(p));
        }

        foreach (long p in bottom)
        {
            result = Div(result, Root(p));
        }

        return result;
    }

    // sqrt(p) for a prime the field was built with
    public Ratio Root(long prime) => Letter(_roots.First(r => r.Value == prime).Key);

    public Ratio Add(Ratio a, Ratio b) => Normalize(a + b);

    public Ratio Sub(Ratio a, Ratio b) => Normalize(a - b);

    public Ratio Mul(Ratio a, Ratio b) => Normalize(a * b);

    public Ratio Div(Ratio a, Ratio b) =>
        b.IsZero ? throw new DivideByZeroException("Division by zero in an exact circuit computation.") : Normalize(a / b);

    public Ratio Power(Ratio a, int exponent)
    {
        var result = One;
        for (int i = 0; i < Math.Abs(exponent); i++)
        {
            result = Mul(result, a);
        }

        return exponent >= 0 ? result : Div(One, result);
    }

    public Complex Add(Complex a, Complex b) => new(Add(a.Re, b.Re), Add(a.Im, b.Im));

    public Complex Sub(Complex a, Complex b) => new(Sub(a.Re, b.Re), Sub(a.Im, b.Im));

    public Complex Mul(Complex a, Complex b) =>
        new(Sub(Mul(a.Re, b.Re), Mul(a.Im, b.Im)), Add(Mul(a.Re, b.Im), Mul(a.Im, b.Re)));

    public Complex Div(Complex a, Complex b)
    {
        var norm = SquaredAbs(b);
        var top = Mul(a, b.Conjugate());
        return new(Div(top.Re, norm), Div(top.Im, norm));
    }

    public Ratio SquaredAbs(Complex a) => Add(Mul(a.Re, a.Re), Mul(a.Im, a.Im));

    public Complex Of(ComplexExpression z) => new(Of(z.Real), Of(z.Imaginary));

    private Ratio Normalize(Ratio r)
    {
        if (_roots.Count == 0)
        {
            return r;
        }

        var n = Reduce(r.Numerator);
        var d = Reduce(r.Denominator);
        foreach (var (index, _) in _roots)
        {
            if (d.Terms.Any(t => t.Monomial[index] > 0))
            {
                // d = a + b sqrt(p), times a - b sqrt(p)
                var conjugate = Map(d, (monomial, c) => monomial(index) % 2 == 1 ? -c : c);
                n = Reduce(n * conjugate);
                d = Reduce(d * conjugate);
            }
        }

        return n.IsZero ? Zero : Ratio.Of(n, d);
    }

    private MultivariatePolynomial<Rational> Map(MultivariatePolynomial<Rational> p, Func<Func<int, int>, Rational, Rational> factor)
    {
        var result = _ring.One - _ring.One;
        foreach (var (monomial, coefficient) in p.Terms)
        {
            var term = _ring.One * factor(i => monomial[i], coefficient);
            for (int i = 0; i < _ring.Variables.Count; i++)
            {
                if (monomial[i] > 0)
                {
                    term *= _ring.Variable(i).Power(monomial[i]);
                }
            }

            result += term;
        }

        return result;
    }

    private MultivariatePolynomial<Rational> Reduce(MultivariatePolynomial<Rational> p)
    {
        if (!p.Terms.Any(t => _roots.Keys.Any(i => t.Monomial[i] > 1)))
        {
            return p;
        }

        var result = _ring.One - _ring.One;
        foreach (var (monomial, coefficient) in p.Terms)
        {
            var term = _ring.One * coefficient;
            for (int i = 0; i < _ring.Variables.Count; i++)
            {
                int k = monomial[i];
                if (_roots.TryGetValue(i, out long prime))
                {
                    term *= Rational.Pow(new Rational(prime), k / 2);
                    k %= 2;
                }

                if (k > 0)
                {
                    term *= _ring.Variable(i).Power(k);
                }
            }

            result += term;
        }

        return result;
    }

    // the same value with a letter for every root and opaque part, for solvers that only take rational functions
    public Expression Lettered(Expression e) => Of(e).ToExpression();

    public Expression Expr(Ratio r)
    {
        var e = r.ToExpression();
        for (int i = 0; i < _meaning.Length; i++)
        {
            if (_meaning[i] is { } meaning && (Uses(r.Numerator, i) || Uses(r.Denominator, i)))
            {
                e = e.Substitute(_ring.Variables[i], meaning);
            }
        }

        return e;
    }

    public ComplexExpression Expr(Complex z) => new(Expr(z.Re), Expr(z.Im));

    private static bool Uses(MultivariatePolynomial<Rational> p, int index) => p.Terms.Any(t => t.Monomial[index] > 0);

    // the sign of a value that is a number; null for letters and for what cannot be separated from zero
    public int? Sign(Ratio r)
    {
        if (r.IsZero)
        {
            return 0;
        }

        var e = Expr(r);
        return e.GetVariables().IsEmpty && Real.TryCompare(Real.FromExpression(e), Real.Zero, 40, out int sign) && sign != 0 ? sign : null;
    }

    // Yes: identically zero; No: not identically zero; Undecided: opaque parts that may cancel
    public PropertyVerdict IsZero(Ratio r) =>
        r.IsZero ? PropertyVerdict.Yes : !_opaque || Sign(r) is not null ? PropertyVerdict.No : PropertyVerdict.Undecided;

    // Gauss-Jordan for A X = B; false when A is singular
    public bool TrySolve(Complex[,] a, Complex[,] b, out Complex[,] x)
    {
        int n = a.GetLength(0), m = b.GetLength(1);
        var work = (Complex[,])a.Clone();
        x = (Complex[,])b.Clone();
        for (int column = 0; column < n; column++)
        {
            int pivot = column;
            while (pivot < n && work[pivot, column].IsZero)
            {
                pivot++;
            }

            if (pivot == n)
            {
                return false;
            }

            var inverse = Div(ComplexOne, work[pivot, column]);
            for (int j = 0; j < n; j++)
            {
                (work[column, j], work[pivot, j]) = (work[pivot, j], work[column, j]);
                work[column, j] = Mul(work[column, j], inverse);
            }

            for (int j = 0; j < m; j++)
            {
                (x[column, j], x[pivot, j]) = (x[pivot, j], x[column, j]);
                x[column, j] = Mul(x[column, j], inverse);
            }

            for (int row = 0; row < n; row++)
            {
                var factor = work[row, column];
                if (row == column || factor.IsZero)
                {
                    continue;
                }

                for (int j = 0; j < n; j++)
                {
                    work[row, j] = Sub(work[row, j], Mul(factor, work[column, j]));
                }

                for (int j = 0; j < m; j++)
                {
                    x[row, j] = Sub(x[row, j], Mul(factor, x[column, j]));
                }
            }
        }

        return true;
    }
}
