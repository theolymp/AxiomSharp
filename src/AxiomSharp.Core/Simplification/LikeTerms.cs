#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Simplification;

/// <summary>
/// Normal-form construction used by <see cref="Expression.Simplify"/>: sums are reduced to distinct monomials with one
/// rational coefficient each ($x + x = 2x$, $3x - x = 2x$), products collect their numeric factors and merge equal
/// bases into powers ($x \cdot x = x^2$, $2x \cdot 3x = 6x^2$). Subexpressions are treated as opaque factors.
/// </summary>
internal static class LikeTerms
{
    private sealed class Factor(Expression @base, Rational exponent)
    {
        public Expression Base = @base;
        public Rational Exponent = exponent;
        public string? Key;
    }

    // ---- products -------------------------------------------------------------------------------

    // An explicit stack instead of recursion: long products must not use one stack frame per factor.
    private static void Collect(Expression root, Rational rootPower, ref Rational coef, List<Factor> factors, ref IScalarLeaf? scalar)
    {
        var pending = new Stack<(Expression Node, Rational Power)>();
        pending.Push((root, rootPower));
        while (pending.TryPop(out var item))
        {
            var (e, power) = item;
            switch (e)
            {
                case ConstantExpression c when power.IsOne:
                    coef *= c.Value;
                    continue;
                case ConstantExpression c when power.IsInteger && !c.Value.IsZero && power.Numerator >= -64 && power.Numerator <= 64:
                    coef *= Rational.Power(c.Value, (int)power.Numerator);
                    continue;
                case NegateExpression n when power.IsOne:
                    coef = -coef;
                    pending.Push((n.Operand, power));
                    continue;
                case MultiplyExpression m when power.IsInteger:
                    pending.Push((m.Right, power));
                    pending.Push((m.Left, power));
                    continue;
                case DivideExpression { Right: ConstantExpression d } dv when power.IsOne && !d.Value.IsZero:
                    coef /= d.Value;
                    pending.Push((dv.Left, power));
                    continue;
                case PowerExpression { Exponent: ConstantExpression q } p when power.IsInteger && p.Base is not ConstantExpression:
                    pending.Push((p.Base, power * q.Value));
                    continue;
                default:
                    if (e is IScalarLeaf leaf)
                    {
                        scalar = leaf;
                    }

                    var existing = factors.Find(f => f.Base.Equals(e));
                    if (existing is not null)
                    {
                        existing.Exponent += power;
                    }
                    else
                    {
                        factors.Add(new Factor(e, power));
                    }

                    continue;
            }
        }
    }

    // Different variables of one name print alike; their order comes from the symbols, so that a b and b a are the same monomial.
    private static int BySymbols(Expression a, Expression b)
    {
        if (a.Equals(b))
        {
            return 0;
        }

        return Ids(a).SequenceCompareTo(Ids(b));

        static ReadOnlySpan<long> Ids(Expression e)
        {
            var ids = new List<long>();
            var pending = new Stack<Expression>();
            pending.Push(e);
            while (pending.TryPop(out var node))
            {
                if (node is VariableExpression v)
                {
                    ids.Add(v.Symbol.Id);
                }

                var children = node.GetChildren();
                for (int i = children.Count - 1; i >= 0; i--)
                {
                    pending.Push(children[i]);
                }
            }

            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(ids);
        }
    }

    private static (Rational Coef, Expression? Monomial) Split(Expression e, ref IScalarLeaf? scalar)
    {
        if (TrySplitSingle(e, out var single, out var atom))
        {
            return (single, atom);
        }

        var coef = Rational.One;
        var factors = new List<Factor>();
        Collect(e, Rational.One, ref coef, factors, ref scalar);
        factors.RemoveAll(f => f.Exponent.IsZero);
        if (factors.Count == 0)
        {
            return (coef, null);
        }
        // Sort by the fully bracketed text of the base; each key is formatted once instead of twice per comparison
        // (same comparison results, so the same order as before).
        if (factors.Count > 1)
        {
            foreach (var f in factors)
            {
                f.Key = ExpressionText.PlainKey(f.Base);
            }

            factors.Sort(static (a, b) => string.CompareOrdinal(a.Key, b.Key) is var byText && byText != 0 || !Symbol.HasHomonyms
                ? byText
                : BySymbols(a.Base, b.Base));
        }
        Expression? product = null;
        foreach (var f in factors)
        {
            // a power of a numeric root folds: √2·√2 = 2, √2·√2·√2 = 2√2
            if (!f.Exponent.IsOne && f.Exponent.IsInteger && f.Base is PowerExpression { Base: ConstantExpression, Exponent: ConstantExpression }
                && new PowerExpression(f.Base, new ConstantExpression(f.Exponent)).Simplify() is var folded && !folded.Equals(new PowerExpression(f.Base, new ConstantExpression(f.Exponent))))
            {
                if (folded is ConstantExpression k)
                {
                    coef *= k.Value;
                    continue;
                }
                if (folded is MultiplyExpression { Left: ConstantExpression fk } fm)
                {
                    coef *= fk.Value;
                    folded = fm.Right;
                }
                product = product is null ? folded : new MultiplyExpression(product, folded);
                continue;
            }
            Expression term = f.Exponent.IsOne ? f.Base : new PowerExpression(f.Base, new ConstantExpression(f.Exponent));
            product = product is null ? term : new MultiplyExpression(product, term);
        }
        return (coef, product);
    }

    // The common summand shapes a, c·a, -a with a = x, f(u), x^k: the same result as the general walk below,
    // without its work lists (sums are re-split once per added term).
    private static bool TrySplitSingle(Expression e, out Rational coef, out Expression? monomial)
    {
        coef = Rational.One;
        monomial = null;
        if (e is NegateExpression negate)
        {
            coef = Rational.NegativeOne;
            e = negate.Operand;
        }

        if (e is MultiplyExpression { Left: ConstantExpression c } product)
        {
            coef *= c.Value;
            e = product.Right;
        }

        if (e is VariableExpression or FunctionExpression)
        {
            monomial = e;
            return true;
        }

        if (e is PowerExpression { Base: VariableExpression or FunctionExpression, Exponent: ConstantExpression q } power
            && power.GetType() == typeof(PowerExpression) && q.GetType() == typeof(ConstantExpression) && !q.Value.IsZero)
        {
            monomial = q.Value.IsOne ? power.Base : power;
            return true;
        }

        return false;
    }

    // A product of numbers and reciprocals r/D is one quotient with the sign in the numerator:
    // 3·(-1/√2)/√5 = -3/(√2·√5), -1/(-ln 2) = 1/ln 2. Nothing is cancelled between numerator and denominator, and no
    // denominator is inverted twice, so the domain is unchanged. Null if e has another shape.
    internal static Expression? NumericQuotient(Expression e)
    {
        var coef = Rational.One;
        var denominators = new List<Expression>();
        bool divided = false;
        var pending = new Stack<(Expression Node, bool Below)>();
        pending.Push((e, false));
        while (pending.TryPop(out var item))
        {
            var (node, below) = item;
            switch (node)
            {
                case ConstantExpression c when !below:
                    coef *= c.Value;
                    break;
                case ConstantExpression c when !c.Value.IsZero:
                    coef /= c.Value;
                    break;
                case NegateExpression n:
                    coef = -coef;
                    pending.Push((n.Operand, below));
                    break;
                case MultiplyExpression m:
                    pending.Push((m.Right, below));
                    pending.Push((m.Left, below));
                    break;
                case DivideExpression d when !below:
                    divided = true;
                    pending.Push((d.Right, true));
                    pending.Push((d.Left, false));
                    break;
                case not DivideExpression and not IScalarLeaf when below:
                    denominators.Add(node);
                    break;
                default:
                    return null;
            }
        }

        if (!divided || coef.IsZero)
        {
            return null;
        }

        Expression? product = null;
        foreach (var d in denominators)
        {
            product = product is null ? d : new MultiplyExpression(product, d);
        }

        var divisor = new Rational(coef.Denominator);
        var top = new Rational(coef.Numerator);
        if (product is not null)
        {
            IScalarLeaf? scalar = null;
            var (number, monomial) = Split(product, ref scalar);
            if (number.IsZero)
            {
                return null;
            }

            divisor *= number;
            product = monomial;
        }

        var value = top / divisor;
        return product is null
            ? new ConstantExpression(value)
            : new DivideExpression(new ConstantExpression(new Rational(value.Numerator)),
                Term(new Rational(value.Denominator), product));
    }

    private static Expression Term(Rational coef, Expression? monomial)
    {
        if (monomial is null)
        {
            return new ConstantExpression(coef);
        }

        if (coef.IsOne)
        {
            return monomial;
        }

        if (coef == Rational.NegativeOne)
        {
            return new NegateExpression(monomial);
        }

        return new MultiplyExpression(new ConstantExpression(coef), monomial);
    }

    /// <summary>Normal form of a product-like expression (Multiply, Divide by a constant, Power of products).</summary>
    public static Expression SimplifyProduct(Expression e)
    {
        if (NumericQuotient(e) is { } quotient)
        {
            return quotient;
        }

        IScalarLeaf? scalar = null;
        var (coef, mono) = Split(e, ref scalar);
        var result = coef.IsZero ? new ConstantExpression(Rational.Zero) : Term(coef, mono);
        return scalar?.CollectTerms(result) ?? result;
    }

    // ---- sums -----------------------------------------------------------------------------------

    // The signed summands from left to right, with an explicit stack instead of recursion (long sums).
    private static void CollectTerms(Expression root, int rootSign, List<(Rational Coef, Expression Mono)> terms, ref Rational constant,
        ref IScalarLeaf? scalar)
    {
        var pending = new Stack<(Expression Node, int Sign)>();
        pending.Push((root, rootSign));
        // long sums look monomials up by hash; short ones scan the list
        Dictionary<Expression, int>? index = null;
        while (pending.TryPop(out var item))
        {
            var (e, sign) = item;
            switch (e)
            {
                case AddExpression a:
                    pending.Push((a.Right, sign));
                    pending.Push((a.Left, sign));
                    continue;
                case SubtractExpression s:
                    pending.Push((s.Right, -sign));
                    pending.Push((s.Left, sign));
                    continue;
                case NegateExpression n:
                    pending.Push((n.Operand, -sign));
                    continue;
            }

            var (coef, mono) = Split(e, ref scalar);
            coef = sign > 0 ? coef : -coef;
            if (mono is null) { constant += coef; continue; }
            if (index is null && terms.Count >= IndexThreshold)
            {
                index = new Dictionary<Expression, int>(4 * IndexThreshold);
                for (int k = 0; k < terms.Count; k++)
                {
                    index.TryAdd(terms[k].Mono, k);
                }
            }

            int i = index is null ? IndexOf(terms, mono) : index.GetValueOrDefault(mono, -1);
            if (i >= 0)
            {
                terms[i] = (terms[i].Coef + coef, mono);
            }
            else
            {
                index?.Add(mono, terms.Count);
                terms.Add((coef, mono));
            }
        }
    }

    private const int IndexThreshold = 12;

    // A loop instead of FindIndex: no closure per lookup.
    private static int IndexOf(List<(Rational Coef, Expression Mono)> terms, Expression mono)
    {
        for (int i = 0; i < terms.Count; i++)
        {
            if (terms[i].Mono.Equals(mono))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Collects like terms of a sum or difference.</summary>
    public static Expression SimplifySum(Expression e)
    {
        var terms = new List<(Rational Coef, Expression Mono)>();
        var constant = Rational.Zero;
        IScalarLeaf? scalar = null;
        CollectTerms(e, 1, terms, ref constant, ref scalar);
        Pythagoras(terms, ref constant);
        if (scalar is null)
        {
            Quotients(terms);
            LogarithmSums.Reduce(terms, ref constant);
        }

        Expression? result = null;
        void Append(Rational coef, Expression? mono)
        {
            if (coef.IsZero)
            {
                return;
            }

            if (result is null) { result = Term(coef, mono); return; }
            result = coef < Rational.Zero
                ? new SubtractExpression(result, Term(-coef, mono))
                : new AddExpression(result, Term(coef, mono));
        }

        foreach (var (c, m) in terms)
        {
            Append(c, m);
        }

        Append(constant, null);
        var sum = result ?? new ConstantExpression(Rational.Zero);

        // with constants of another domain R the rational coefficients above are only multiplicities of opaque terms:
        // the terms are collected again with R's arithmetic
        return scalar?.CollectTerms(sum) ?? sum;
    }

    // ---- quotients with numeric factors ----------------------------------------------------------

    // (a·N)/(b·D) = (a/b)·N/D: quotients that differ only in such numbers are like terms, 1/ln 2 and -1/(2 ln 2).
    // A quotient without a partner stays as it was written.
    private static void Quotients(List<(Rational Coef, Expression Mono)> terms)
    {
        List<(int Index, Rational Factor, Expression? Numerator, Expression Denominator)>? quotients = null;
        IScalarLeaf? scalar = null;
        for (int i = 0; i < terms.Count; i++)
        {
            if (terms[i].Mono is DivideExpression d && !terms[i].Coef.IsZero)
            {
                var (a, numerator) = Split(d.Left, ref scalar);
                var (b, denominator) = Split(d.Right, ref scalar);
                if (scalar is null && !b.IsZero && denominator is not null)
                {
                    (quotients ??= []).Add((i, a / b, numerator, denominator));
                }
            }
        }

        if (quotients is null || quotients.Count < 2)
        {
            return;
        }

        foreach (var group in quotients.GroupBy(q => (q.Numerator, q.Denominator)).Where(g => g.Count() > 1))
        {
            var total = Rational.Zero;
            foreach (var q in group)
            {
                total += terms[q.Index].Coef * q.Factor;
                terms[q.Index] = (Rational.Zero, terms[q.Index].Mono);
            }

            var (numerator, denominator) = group.Key;
            terms[group.First().Index] = (total, new DivideExpression(numerator ?? new ConstantExpression(Rational.One), denominator));
        }
    }

    // ---- sin² + cos² = 1 -------------------------------------------------------------------------

    /// <summary>Splits a monomial into a square $\sin^2 u$ (or $\cos^2 u$) and the remaining factors.</summary>
    private static bool SquareOf(Expression mono, string name, out Expression argument, out Expression? rest)
    {
        // a single factor that is no square needs no factor list
        if (mono is not MultiplyExpression and not PowerExpression)
        {
            argument = mono;
            rest = null;
            return false;
        }

        var factors = new List<Expression>();
        var pending = new Stack<Expression>();
        pending.Push(mono);
        while (pending.TryPop(out var m))
        {
            if (m is MultiplyExpression mm)
            {
                pending.Push(mm.Right);
                pending.Push(mm.Left);
            }
            else
            {
                factors.Add(m);
            }
        }
        for (int i = 0; i < factors.Count; i++)
        {
            if (factors[i] is PowerExpression { Base: FunctionExpression f, Exponent: ConstantExpression { Value: var q } } && f.FunctionName == name && q == 2)
            {
                argument = f.Argument;
                rest = null;
                for (int j = 0; j < factors.Count; j++)
                {
                    if (j != i)
                    {
                        rest = rest is null ? factors[j] : new MultiplyExpression(rest, factors[j]);
                    }
                }

                return true;
            }
        }
        argument = mono;
        rest = null;
        return false;
    }

    /// <summary>
    /// Applies $\sin^2 u + \cos^2 u = 1$: $a\,r\sin^2 u + a\,r\cos^2 u$ becomes $a\,r$, and $k - k\sin^2 u$ becomes $k\cos^2 u$
    /// (and $k - k\cos^2 u$ becomes $k\sin^2 u$).
    /// </summary>
    private static void Pythagoras(List<(Rational Coef, Expression Mono)> terms, ref Rational constant)
    {
        if (terms.Count == 0)
        {
            return;
        }

        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 0; i < terms.Count && !changed; i++)
            {
                var (a, mono) = terms[i];
                if (!SquareOf(mono, "sin", out var u, out var rest))
                {
                    continue;
                }

                var cosSquare = new PowerExpression(new FunctionExpression(KnownFunctions.Cos, u), new ConstantExpression(2));
                IScalarLeaf? ignored = null;
                var partner = Split(rest is null ? cosSquare : new MultiplyExpression(rest, cosSquare), ref ignored).Monomial;
                int j = terms.FindIndex(t => t.Mono.Equals(partner));
                if (j < 0 || terms[j].Coef != a)
                {
                    continue;
                }

                terms.RemoveAt(Math.Max(i, j));
                terms.RemoveAt(Math.Min(i, j));
                if (rest is null)
                {
                    constant += a;
                }
                else
                {
                    var (c, m) = Split(rest, ref ignored);
                    c *= a;
                    if (m is null)
                    {
                        constant += c;
                    }
                    else
                    {
                        int k = terms.FindIndex(t => t.Mono.Equals(m));
                        if (k >= 0)
                        {
                            terms[k] = (terms[k].Coef + c, m);
                        }
                        else
                        {
                            terms.Add((c, m));
                        }
                    }
                }
                changed = true;
            }
        }
        // k - k sin² u = k cos² u, k - k cos² u = k sin² u
        if (constant.IsZero)
        {
            return;
        }

        for (int i = 0; i < terms.Count; i++)
        {
            if (terms[i].Coef != -constant)
            {
                continue;
            }

            string? other = SquareOf(terms[i].Mono, "sin", out var u, out var rest) ? "cos"
                : SquareOf(terms[i].Mono, "cos", out u, out rest) ? "sin" : null;
            if (other is null || rest is not null)
            {
                continue;
            }

            terms[i] = (constant, new PowerExpression(new FunctionExpression(other, u), new ConstantExpression(2)));
            constant = Rational.Zero;
            return;
        }
    }

    /// <summary>Exact value of <c>b^e</c> for constants when it is rational (perfect powers), otherwise <c>null</c>.</summary>
    public static Rational? ExactPower(Rational b, Rational e)
    {
        if (e.IsInteger || b < Rational.Zero || b.IsZero)
        {
            return null;
        }

        if (e.Numerator > 64 || e.Numerator < -64 || e.Denominator > 64)
        {
            return null;
        }

        int p = (int)e.Numerator, q = (int)e.Denominator;
        var r = RationalMath.Root(b, q, 30);
        if (Rational.Power(r, q) != b)
        {
            return null;
        }

        return Rational.Power(r, p);
    }
}
