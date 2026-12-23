using System.Numerics;

namespace AxiomSharp.LinearAlgebra;

/// <summary>Numeric (complex double) evaluation of closed-form expressions, used to verify roots before they are accepted.</summary>
internal static class ComplexCheck
{
    /// <summary>Evaluates <paramref name="e"/> with the variables in <paramref name="env"/> (<c>i</c> is the imaginary unit);
    /// <c>cbrt</c> is the real cube root of a real number and the principal root otherwise. Returns false if a node is unsupported.</summary>
    public static bool TryEval(Expression e, IReadOnlyDictionary<string, Rational> env, out Complex value)
    {
        try { value = Eval(e, env); return !double.IsNaN(value.Real) && !double.IsNaN(value.Imaginary) && Complex.Abs(value) < 1e100; }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or OverflowException or InvalidCastException)
        {
            value = default;
            return false;
        }
    }

    private static Complex Eval(Expression e, IReadOnlyDictionary<string, Rational> env)
    {
        switch (e)
        {
            case ConstantExpression c: return c.Value.ToDouble();
            case VariableExpression v:
                if (v.Name == "i")
                {
                    return Complex.ImaginaryOne;
                }

                return env.TryGetValue(v.Name, out var r) ? r.ToDouble() : throw new ArgumentException(v.Name);
            case AddExpression a: return Eval(a.Left, env) + Eval(a.Right, env);
            case SubtractExpression s: return Eval(s.Left, env) - Eval(s.Right, env);
            case MultiplyExpression m: return Eval(m.Left, env) * Eval(m.Right, env);
            case DivideExpression d: return Eval(d.Left, env) / Eval(d.Right, env);
            case NegateExpression n: return -Eval(n.Operand, env);
            case PowerExpression p:
                {
                    var b = Eval(p.Base, env);
                    var x = Eval(p.Exponent, env);
                    if (x.Imaginary == 0 && x.Real == Math.Round(x.Real) && Math.Abs(x.Real) < 64)
                    {
                        var res = Complex.One;
                        for (int k = 0; k < (int)Math.Abs(x.Real); k++)
                        {
                            res *= b;
                        }

                        return x.Real < 0 ? 1 / res : res;
                    }
                    return Complex.Pow(b, x);
                }
            case FunctionExpression f:
                {
                    var z = Eval(f.Argument, env);
                    switch (f.FunctionName)
                    {
                        case "pi": return Math.PI * z;
                        case "cbrt":
                            if (z.Imaginary == 0)
                            {
                                return Math.Cbrt(z.Real);
                            }

                            return Complex.Pow(z, 1.0 / 3);
                        case "cos": return Complex.Cos(z);
                        case "sin": return Complex.Sin(z);
                        case "arccos": return Complex.Acos(z);
                    }
                    break;
                }
        }
        throw new NotSupportedException(e.ToString());
    }
}
