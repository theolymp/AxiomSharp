using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>
/// Context-aware reading of <see cref="Polynomial{Rational}"/> values, the elements of the polynomial function spaces
/// (<see cref="PolynomialHilbertSpace"/>): other variables bound in an <see cref="EvaluationContext"/> count as constants.
/// </summary>
public static class RationalPolynomialExpressions
{
    extension(Polynomial<Rational>)
    {
        /// <summary>
        /// Converts a polynomial expression in <paramref name="variable"/> (sums, products, integer powers, division by
        /// constants; other variables bound in <paramref name="context"/> count as constants) into its coefficients.
        /// </summary>
        /// <exception cref="ArgumentException">The expression is not a polynomial in <paramref name="variable"/>.</exception>
        public static Polynomial<Rational> FromExpression(Expression expression, string variable = "x", EvaluationContext? context = null)
        {
            if (!TryFromExpression(expression, variable, out var p, context))
            {
                throw new ArgumentException($"'{expression}' is not a polynomial in {variable} with rational coefficients.", nameof(expression));
            }

            return p;
        }

        /// <summary>Like <see cref="FromExpression"/>, but returns false instead of throwing.</summary>
        public static bool TryFromExpression(Expression expression, string variable, out Polynomial<Rational> polynomial, EvaluationContext? context = null)
        {
            var terms = PolynomialExtractor.TryExtract(expression, [variable], context ?? EvaluationContext.Empty);
            if (terms is null) { polynomial = Polynomial.Of(); return false; }
            int deg = terms.Count == 0 ? -1 : terms.Keys.Max(k => k[0]);
            var c = new Rational[deg + 1];
            Array.Fill(c, Rational.Zero);
            foreach (var (k, v) in terms)
            {
                c[k[0]] = v;
            }

            polynomial = Polynomial.Of(c);
            return true;
        }
    }
}

internal static class PolynomialExtractor
{
    internal sealed class KeyComparer : IEqualityComparer<int[]>
    {
        public static readonly KeyComparer Instance = new();
        public bool Equals(int[]? a, int[]? b) => a is not null && b is not null && a.AsSpan().SequenceEqual(b);
        public int GetHashCode(int[] k)
        {
            var h = new HashCode();
            foreach (var e in k)
            {
                h.Add(e);
            }

            return h.ToHashCode();
        }
    }

    public static Dictionary<int[], Rational>? TryExtract(Expression e, string[] vars, EvaluationContext context)
    {
        try { return Extract(e, vars, context); }
        catch (NotPolynomialException) { return null; }
    }

    private sealed class NotPolynomialException : Exception;

    private static Dictionary<int[], Rational> Const(Rational c, int n)
    {
        var d = new Dictionary<int[], Rational>(KeyComparer.Instance);
        if (!c.IsZero)
        {
            d[new int[n]] = c;
        }

        return d;
    }

    private static Dictionary<int[], Rational> Extract(Expression e, string[] vars, EvaluationContext ctx)
    {
        int n = vars.Length;
        switch (e)
        {
            case ConstantExpression c:
                return Const(c.Value, n);
            case VariableExpression v:
                {
                    int i = Array.IndexOf(vars, v.Name);
                    if (i < 0)
                    {
                        if (ctx.TryGetValue(v.Name, out var value))
                        {
                            return Const(value, n);
                        }

                        throw new NotPolynomialException();
                    }
                    var key = new int[n];
                    key[i] = 1;
                    return new Dictionary<int[], Rational>(KeyComparer.Instance) { [key] = Rational.One };
                }
            case AddExpression a:
                return Combine(Extract(a.Left, vars, ctx), Extract(a.Right, vars, ctx), Rational.One);
            case SubtractExpression s:
                return Combine(Extract(s.Left, vars, ctx), Extract(s.Right, vars, ctx), Rational.NegativeOne);
            case NegateExpression ng:
                return Scale(Extract(ng.Operand, vars, ctx), Rational.NegativeOne);
            case MultiplyExpression m:
                return Multiply(Extract(m.Left, vars, ctx), Extract(m.Right, vars, ctx), n);
            case DivideExpression d:
                {
                    var den = Extract(d.Right, vars, ctx);
                    if (den.Count != 1 || den.Keys.First().Any(k => k != 0))
                    {
                        throw new NotPolynomialException();
                    }

                    return Scale(Extract(d.Left, vars, ctx), Rational.One / den.Values.First());
                }
            case PowerExpression p:
                {
                    var exp = Extract(p.Exponent, vars, ctx);
                    Rational k = exp.Count == 0 ? Rational.Zero
                        : exp.Count == 1 && exp.Keys.First().All(x => x == 0) ? exp.Values.First()
                        : throw new NotPolynomialException();
                    if (!k.IsInteger || k.IsNegative || k > 1000)
                    {
                        // a constant base with a fractional or negative exponent is still a constant
                        var b = Extract(p.Base, vars, ctx);
                        if (b.Count <= 1 && b.Keys.All(key => key.All(x => x == 0)) && k.IsInteger)
                        {
                            return Const(Rational.Pow(b.Count == 0 ? Rational.Zero : b.Values.First(), (int)k.Numerator), n);
                        }

                        throw new NotPolynomialException();
                    }
                    var basePoly = Extract(p.Base, vars, ctx);
                    var result = Const(Rational.One, n);
                    for (int i = 0; i < (int)k.Numerator; i++)
                    {
                        result = Multiply(result, basePoly, n);
                    }

                    return result;
                }
            default:
                // functions and symbolic constants such as pi are not polynomial with rational coefficients
                throw new NotPolynomialException();
        }
    }

    private static Dictionary<int[], Rational> Combine(Dictionary<int[], Rational> a, Dictionary<int[], Rational> b, Rational sign)
    {
        var r = new Dictionary<int[], Rational>(a, KeyComparer.Instance);
        foreach (var (k, v) in b)
        {
            var s = (r.TryGetValue(k, out var old) ? old : Rational.Zero) + sign * v;
            if (s.IsZero)
            {
                r.Remove(k);
            }
            else
            {
                r[k] = s;
            }
        }
        return r;
    }

    private static Dictionary<int[], Rational> Scale(Dictionary<int[], Rational> a, Rational f)
    {
        var r = new Dictionary<int[], Rational>(KeyComparer.Instance);
        if (f.IsZero)
        {
            return r;
        }

        foreach (var (k, v) in a)
        {
            r[k] = v * f;
        }

        return r;
    }

    private static Dictionary<int[], Rational> Multiply(Dictionary<int[], Rational> a, Dictionary<int[], Rational> b, int n)
    {
        var r = new Dictionary<int[], Rational>(KeyComparer.Instance);
        foreach (var (ka, va) in a)
        {
            foreach (var (kb, vb) in b)
            {
                var k = new int[n];
                for (int i = 0; i < n; i++)
                {
                    k[i] = ka[i] + kb[i];
                }

                var s = (r.TryGetValue(k, out var old) ? old : Rational.Zero) + va * vb;
                if (s.IsZero)
                {
                    r.Remove(k);
                }
                else
                {
                    r[k] = s;
                }
            }
        }

        return r;
    }
}
