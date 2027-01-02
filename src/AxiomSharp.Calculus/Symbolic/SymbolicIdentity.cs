using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Zero test for expressions: exact for rational expressions that tidy to a constant or to a polynomial in one variable,
/// otherwise probabilistic (evaluation at several fixed rational points with 30 digits).
/// </summary>
internal static class SymbolicIdentity
{
    private static readonly Rational[][] Points =
    [
        [new(3, 7), new(5, 11), new(2, 13), new(7, 5)],
        [new(-4, 9), new(8, 3), new(-1, 6), new(9, 7)],
        [new(13, 10), new(-7, 4), new(11, 5), new(-3, 8)],
        [new(5, 2), new(1, 9), new(-9, 5), new(4, 3)],
        [new(-11, 6), new(6, 7), new(3, 2), new(-5, 9)],
        [new(17, 12), new(-2, 3), new(7, 9), new(10, 7)],
    ];

    // digits up to which a small value is examined
    internal const int ProofDigits = 500;

    public static bool IsZero(Expression e)
    {
        var t = e.Tidy();
        if (t is ConstantExpression c)
        {
            return c.Value.IsZero;
        }

        var vars = t.GetVariables().OrderBy(v => v, StringComparer.Ordinal).ToList();
        if (vars.Count == 1 && Polynomial.TryFrom(t, vars[0], out var p))
        {
            return p.IsZero;
        }
        // normal form (rational in the variables and in sin, cos, roots and other atoms): 0 proves the identity; for a rational
        // function of the variables alone the normal form N/D is canonical, so a non-zero N proves the opposite
        Expression? normal = null;
        try { normal = PolynomialSystems.Normal(t); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException) { }
        if (normal is ConstantExpression nc)
        {
            return nc.Value.IsZero;
        }

        if (normal is not null && IsRationalInVariables(t))
        {
            return false;
        }

        var tol = new Rational(1, BigInteger.Pow(10, 20));
        int ok = 0;
        foreach (var pt in Points)
        {
            try
            {
                var ctx = EvaluationContext.Empty.WithDigits(30);
                for (int i = 0; i < vars.Count; i++)
                {
                    int shift = i / 4;                              // integer offset so repeated points differ
                    ctx = ctx.With(vars[i], pt[i % pt.Length] + shift);
                }
                if (Rational.Abs(t.Evaluate(ctx)) > tol)
                {
                    return false;
                }

                // a value that is small but proved not to be 0, such as exp(-200) x, is no identity
                if (ok == 0 && BallEvaluator.Sign(t, ctx, ProofDigits) is NumberSign.Positive or NumberSign.Negative)
                {
                    return false;
                }

                ok++;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException)
            {
            }
        }
        return ok >= 3;
    }

    public static bool AreEqual(Expression a, Expression b) => a.Equals(b) || IsZero(a - b);

    /// <summary><c>true</c> if <paramref name="e"/> is built from variables and rationals with $+ - \cdot /$ and integer powers.</summary>
    internal static bool IsRationalInVariables(Expression e) => e switch
    {
        ConstantExpression or VariableExpression => true,
        NegateExpression n => IsRationalInVariables(n.Operand),
        PowerExpression pw => pw.Exponent is ConstantExpression { Value.IsInteger: true } && IsRationalInVariables(pw.Base),
        AddExpression or SubtractExpression or MultiplyExpression or DivideExpression
            => IsRationalInVariables(((BinaryExpression)e).Left) && IsRationalInVariables(((BinaryExpression)e).Right),
        _ => false,
    };
}
