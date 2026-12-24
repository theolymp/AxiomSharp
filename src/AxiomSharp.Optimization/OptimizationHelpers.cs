using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.Optimization;

/// <summary>Shared internals: exact dense linear algebra on <c>Rational[]</c>, bounded iterates, step formatting, compiled objectives.</summary>
internal static class OptimizationHelpers
{
    private static readonly Dictionary<string, Rational> NoVariables = new();

    public static Rational Max(Rational a, Rational b) => a > b ? a : b;

    public static Rational Tol(Rational tolerance) => tolerance == default ? new Rational(1, 1_000_000) : tolerance;

    public static int Bits(EvaluationContext? context) =>
        (int)Math.Ceiling((context ?? EvaluationContext.Empty).Digits * 3.3219280948873622) + 32;

    public static Rational Limit(Rational x, int bits)
    {
        if (x.Denominator.GetBitLength() <= bits)
        {
            return x;
        }

        var scaled = x.Numerator << bits;
        var q = BigInteger.DivRem(scaled, x.Denominator, out var r);
        if (BigInteger.Abs(r) * 2 >= x.Denominator)
        {
            q += scaled.Sign;
        }

        return new Rational(q, BigInteger.One << bits);
    }

    public static Rational[] Limit(Rational[] x, int bits)
    {
        var r = new Rational[x.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = Limit(x[i], bits);
        }

        return r;
    }

    // ---- divergence: iterates this far from the start point mean that there is no minimiser to approach (for example an unbounded problem)
    private static readonly Rational DivergenceFactor = new(BigInteger.Pow(10, 20), BigInteger.One);

    public static Rational DivergenceLimit(Rational[] start) => DivergenceFactor * Max(Rational.One, MaxAbs(start));

    public static bool Diverged(Rational[] x, Rational limit)
    {
        if (MaxAbs(x) <= limit)
        {
            return false;
        }

        Steps.Add("The iterates diverge: the method stops (the problem appears to be unbounded)");
        return true;
    }

    // ---- vectors / matrices
    public static Rational[] Zeros(int n)
    {
        var a = new Rational[n];
        Array.Fill(a, Rational.Zero);
        return a;
    }

    public static Rational[,] Zeros(int r, int c)
    {
        var a = new Rational[r, c];
        for (int i = 0; i < r; i++)
        {
            for (int j = 0; j < c; j++)
            {
                a[i, j] = Rational.Zero;
            }
        }

        return a;
    }

    public static Rational[,] Identity(int n)
    {
        var a = Zeros(n, n);
        for (int i = 0; i < n; i++)
        {
            a[i, i] = Rational.One;
        }

        return a;
    }

    public static Rational Dot(Rational[] a, Rational[] b)
    {
        var s = Rational.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            s += a[i] * b[i];
        }

        return s;
    }

    public static Rational[] Add(Rational[] a, Rational[] b, Rational scaleB)
    {
        var r = new Rational[a.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = a[i] + scaleB * b[i];
        }

        return r;
    }

    public static Rational[] Scale(Rational[] a, Rational s)
    {
        var r = new Rational[a.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = a[i] * s;
        }

        return r;
    }

    public static Rational[] Negate(Rational[] a) => Scale(a, Rational.NegativeOne);

    public static Rational[] MatVec(Rational[,] m, Rational[] v)
    {
        int r = m.GetLength(0), c = m.GetLength(1);
        var res = new Rational[r];
        for (int i = 0; i < r; i++)
        {
            var s = Rational.Zero;
            for (int j = 0; j < c; j++)
            {
                s += m[i, j] * v[j];
            }

            res[i] = s;
        }
        return res;
    }

    public static Rational NormSquared(Rational[] v) => Dot(v, v);

    public static Rational MaxAbs(Rational[] v)
    {
        var m = Rational.Zero;
        foreach (var x in v)
        {
            if (Rational.Abs(x) > m)
            {
                m = Rational.Abs(x);
            }
        }

        return m;
    }

    /// <summary>Solves $Ax=b$ exactly (Gauss, row pivoting); <c>null</c> if singular.</summary>
    public static Rational[]? Solve(Rational[,] a, Rational[] b)
    {
        int n = b.Length;
        var m = new Rational[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = a[i, j];
            }

            m[i, n] = b[i];
        }
        for (int k = 0; k < n; k++)
        {
            int piv = -1;
            for (int i = k; i < n; i++)
            {
                if (!m[i, k].IsZero && (piv < 0 || Rational.Abs(m[i, k]) > Rational.Abs(m[piv, k])))
                {
                    piv = i;
                }
            }

            if (piv < 0)
            {
                return null;
            }

            if (piv != k)
            {
                for (int j = k; j <= n; j++)
                {
                    (m[k, j], m[piv, j]) = (m[piv, j], m[k, j]);
                }
            }

            for (int i = k + 1; i < n; i++)
            {
                if (m[i, k].IsZero)
                {
                    continue;
                }

                var f = m[i, k] / m[k, k];
                for (int j = k; j <= n; j++)
                {
                    m[i, j] -= f * m[k, j];
                }
            }
        }
        var x = new Rational[n];
        for (int i = n - 1; i >= 0; i--)
        {
            var s = m[i, n];
            for (int j = i + 1; j < n; j++)
            {
                s -= m[i, j] * x[j];
            }

            x[i] = s / m[i, i];
        }
        return x;
    }

    // ---- conversions to and from the public Vector/Matrix types
    public static Rational ToRational(Expression e, EvaluationContext? context) =>
        e is ConstantExpression c ? c.Value : e.Evaluate((context ?? EvaluationContext.Empty).ToDictionary(kv => kv.Key, kv => kv.Value));

    public static Rational[] ToArray(Vector v, EvaluationContext? context)
    {
        var r = new Rational[v.Dimension];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = ToRational(v[i], context);
        }

        return r;
    }

    public static Vector ToVector(Rational[] a) => new(a.Select(x => (Expression)Expression.Constant(x)).ToArray());

    public static Vector? ToVectorOrNull(Rational[] a) => a.Length == 0 ? null : ToVector(a);

    public static Rational[,] ToArray(Matrix m, EvaluationContext? context)
    {
        var r = new Rational[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                r[i, j] = ToRational(m[i, j], context);
            }
        }

        return r;
    }

    public static Expression[] DefaultVariables(int n) => Enumerable.Range(0, n).Select(i => (Expression)Expression.Variable($"x{i}")).ToArray();

    // ---- formatting of steps
    private static bool IsShort(Rational x) => x.Denominator.GetBitLength() <= 40 && x.Numerator.GetBitLength() <= 80;

    public static string Fmt(Rational x)
    {
        if (IsShort(x))
        {
            return LatexFormatter.Format(x);
        }

        var scale = BigInteger.Pow(10, 10);
        var scaled = BigInteger.Abs(x.Numerator) * scale / x.Denominator;
        var s = scaled.ToString().PadLeft(11, '0');
        var sb = new StringBuilder();
        if (x.IsNegative && !scaled.IsZero)
        {
            sb.Append('-');
        }

        sb.Append(s, 0, s.Length - 10).Append('.').Append(s, s.Length - 10, 10);
        return sb.ToString();
    }

    public static void Value(string description, string symbol, Rational x)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        var exact = IsShort(x);
        Steps.AddFormula(description, $"{symbol} {(exact ? "=" : @"\approx")} {Fmt(x)}", approximate: !exact);
    }

    public static void Values(string description, string symbol, IReadOnlyList<Rational> x)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.AddFormula(description, $"{symbol} = \\left({string.Join(", ", x.Select(Fmt))}\\right)", approximate: !x.All(IsShort));
    }

    public static void Iteration(int k, Rational[] x, Rational fx, Rational gradNormSquared, Rational tolerance)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        bool done = gradNormSquared < tolerance * tolerance;
        using (Steps.Section($"Iteration {k}"))
        {
            Values("Iterate", @"\mathbf{x}", x);
            Value("Objective value", "f", fx);
            Steps.AddFormula(done ? "Stopping criterion met" : "Stopping criterion not met",
                $"\\|\\nabla f\\|^2 = {Fmt(gradNormSquared)} {(done ? "<" : @"\ge")} \\text{{tol}}^2 = {Fmt(tolerance * tolerance)}");
        }
    }
}

/// <summary>A smooth function of several variables: value, gradient and (optionally) Hessian as delegates on exact vectors.</summary>
internal sealed class Smooth
{
    public required int N { get; init; }
    public required Func<Rational[], Rational> F { get; init; }
    public required Func<Rational[], Rational[]> G { get; init; }
    public Func<Rational[], Rational[,]>? H { get; init; }

    /// <summary>The Hessian if it is constant (quadratic objective), else <c>null</c>.</summary>
    public Rational[,]? ConstantHessian { get; init; }

    public int Evaluations;

    /// <summary>Objective without derivatives (for derivative-free methods and non-smooth functions such as those with <c>abs</c>).</summary>
    public static Smooth ValueOnly(Expression f, Expression[] variables, EvaluationContext? context)
    {
        var names = variables.Select(v => (v as VariableExpression ?? throw new ArgumentException("Variables must be plain variables.", nameof(variables))).Name).ToArray();
        var fc = f.Compile(context ?? EvaluationContext.Empty, names);
        return new Smooth
        {
            N = names.Length,
            F = x => fc.Invoke(x),
            G = _ => throw new NotSupportedException("No derivatives available for this objective."),
        };
    }

    public static Smooth FromExpression(Expression f, Expression[] variables, EvaluationContext? context, bool hessian)
    {
        var vars = variables.Select(v => v as VariableExpression ?? throw new ArgumentException("Variables must be plain variables.", nameof(variables))).ToArray();
        var names = vars.Select(v => v.Name).ToArray();
        var ctx = context ?? EvaluationContext.Empty;
        var fc = f.Compile(ctx, names);
        var grad = vars.Select(v => global::AxiomSharp.Calculus.DifferentialCalculus.Differentiate(f, v)).ToArray();
        var gc = grad.Select(g => g.Compile(ctx, names)).ToArray();
        CompiledExpression[,]? hc = null;
        Rational[,]? constant = null;
        if (hessian)
        {
            int n = vars.Length;
            hc = new CompiledExpression[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    hc[i, j] = global::AxiomSharp.Calculus.DifferentialCalculus.Differentiate(grad[i], vars[j]).Compile(ctx, names);
                }
            }
            // The Hessian is constant (quadratic objective) if it takes the same value at several probe points
            // (symbolic derivatives are not always simplified, so the expression text cannot be inspected).
            try
            {
                var probes = new[]
                {
                    OptimizationHelpers.Zeros(n),
                    Enumerable.Range(0, n).Select(i => new Rational(2 * i + 1, 3)).ToArray(),
                    Enumerable.Range(0, n).Select(i => new Rational(-17 - i, 5)).ToArray(),
                };
                var h0 = new Rational[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        h0[i, j] = hc[i, j].Invoke(probes[0]);
                    }
                }

                bool isConst = true;
                for (int pr = 1; pr < probes.Length && isConst; pr++)
                {
                    for (int i = 0; i < n && isConst; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            if (hc[i, j].Invoke(probes[pr]) != h0[i, j]) { isConst = false; break; }
                        }
                    }
                }

                if (isConst)
                {
                    constant = h0;
                }
            }
            catch (Exception) { constant = null; }
        }
        var hcLocal = hc;
        return new Smooth
        {
            N = vars.Length,
            F = x => fc.Invoke(x),
            G = x => gc.Select(g => g.Invoke(x)).ToArray(),
            H = hcLocal is null ? null : x =>
            {
                int n = x.Length;
                var m = new Rational[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        m[i, j] = hcLocal[i, j].Invoke(x);
                    }
                }

                return m;
            },
            ConstantHessian = constant,
        };
    }
}
