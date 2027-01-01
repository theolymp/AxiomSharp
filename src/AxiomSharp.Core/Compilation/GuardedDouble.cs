#nullable enable

using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Compilation;

/// <summary>
/// The operations of <c>Compile&lt;double&gt;</c> with a running first-order error bound $\varepsilon$ per value:
/// $\varepsilon_{f(a)} = |f'(a)|\,\varepsilon_a + u\,|f(a)|$ with the unit roundoff $u$. A result is accepted only if
/// $\varepsilon$ is small compared with it; cancellation, overflow and an undecidable domain edge are refused, so that the
/// caller can evaluate exactly instead.
/// </summary>
internal sealed class GuardedDouble
{
    private const double U = 2.220446049250313e-16;   // 2^-52, one unit in the last place for the library functions
    private const double Tiny = 2.2250738585072014e-308;
    private const double Overflow = 710, Underflow = -746;   // exp leaves the range of double beyond these arguments
    private const double Hopeless = 1e5;                     // exp of more has too many digits for an exact evaluation per point
    private const double Tolerance = 1e-12, SteepTolerance = 1e-9, Steep = 1e3;

    private readonly Node[] _nodes;
    private readonly double[] _values;
    private readonly int _output;

    private GuardedDouble(Node[] nodes, double[] values, int output) => (_nodes, _values, _output) = (nodes, values, output);

    /// <summary>
    /// Compiles a function of one variable; null if it has no compiled form (a user function, an unbound further variable,
    /// a node without floating-point version).
    /// </summary>
    public static GuardedDouble? TryCompile(Expression function, Expression parameter, EvaluationContext context)
    {
        try
        {
            var tape = new NumericTape([function], [parameter], context, name => context.FindNumeric<double>(name) is not null);
            if (tape.Functions.Count > 0)
            {
                return null;   // a delegate: its error is unknown
            }

            var (nodes, values, outputs) = NumericBinder<double>.Bind(tape, NumericCompileOptions.Default);
            return new GuardedDouble(nodes, values, outputs[0]);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or ArithmeticException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// The value at <paramref name="x"/> (NaN where the function is certainly undefined). False if the rounding error
    /// could exceed about $10^{-12}$ relative ($10^{-9}$ for values beyond $10^3$, next to poles).
    /// A value that certainly exceeds the range of double counts as undefined, like an exact result without a finite double;
    /// so does a refused value that contains the exponential of more than $10^5$, whose exact evaluation would not end.
    /// </summary>
    public bool TryEvaluate(double x, out double value)
    {
        int n = _nodes.Length;
        Span<double> v = n <= 128 ? stackalloc double[n] : new double[n];
        Span<double> e = n <= 128 ? stackalloc double[n] : new double[n];
        value = double.NaN;
        bool refused = false, hopeless = false;
        for (int i = 0; i < n; i++)
        {
            var node = _nodes[i];
            switch (node.Op)
            {
                case Op.Nop:
                    v[i] = e[i] = 0;
                    continue;
                case Op.Param:
                    v[i] = x;
                    e[i] = 0;
                    continue;
                case Op.Const:
                    var c = _values[i];
                    v[i] = c;
                    e[i] = double.IsInteger(c) && Math.Abs(c) < 9e15 ? 0 : U * Math.Abs(c);
                    if (!double.IsFinite(c))
                    {
                        return false;
                    }

                    continue;
            }

            double a = v[node.A], ea = e[node.A];
            int arity = node.Arity;
            double b = arity > 1 ? v[node.B] : 0, eb = arity > 1 ? e[node.B] : 0;
            if (double.IsNaN(a) || double.IsNaN(b))
            {
                v[i] = double.NaN;   // undefined stays undefined (IEEE would give 1 for 1^NaN)
                e[i] = 0;
                continue;
            }

            hopeless |= node.Op == Op.Exp && a > Hopeless;
            double r, er;
            if (double.IsInfinity(a) || double.IsInfinity(b))
            {
                refused |= !Saturated(node.Op, a, ea, b, eb, out r, out er);
            }
            else if (!Step(node, a, ea, b, eb, out r, out er) || (double.IsInfinity(r) && node.Op != Op.Exp))
            {
                refused = true;   // go on without a bound, only to see whether an exact evaluation can end
                er = double.PositiveInfinity;
            }

            v[i] = r;
            e[i] = er;
        }

        if (refused)
        {
            return hopeless;
        }

        value = v[_output];
        if (double.IsInfinity(value))
        {
            value = double.NaN;
        }

        double error = e[_output];
        if (double.IsNaN(value))
        {
            return true;
        }

        var tolerance = Math.Abs(value) > Steep ? SteepTolerance : Tolerance;
        return error <= tolerance * Math.Abs(value) + 1e-300;
    }

    // An operand beyond the range of double: infinite stands for "certainly larger than every double", with its sign.
    // False where that does not settle the result (the difference or the quotient of two such values, a small factor).
    private static bool Saturated(Op op, double a, double ea, double b, double eb, out double r, out double er)
    {
        er = 0;
        r = double.NaN;
        switch (op)
        {
            case Op.Add:
            case Op.Sub:
                r = op == Op.Add ? a + b : a - b;
                return !double.IsNaN(r);
            case Op.Mul:
                r = a * b;
                return Math.Abs(a) - ea >= 1 && Math.Abs(b) - eb >= 1;
            case Op.Div when double.IsInfinity(a):
                r = a / b;
                return Math.Abs(b) + eb <= 1 && Math.Abs(b) > eb;
            case Op.Div:
                r = 0;
                er = (Math.Abs(a) + ea) * Tiny;
                return true;
            case Op.Reciprocal:
                r = 0;
                er = Tiny;
                return true;
            case Op.Neg:
                r = -a;
                return true;
            case Op.Abs:
            case Op.Square:
                r = double.PositiveInfinity;
                return true;
            case Op.Cube:
                r = a;
                return true;
            case Op.Exp:
                r = a > 0 ? a : 0;
                er = a > 0 ? 0 : Tiny;
                return true;
            case Op.Atan:
            case Op.Tanh:
                r = op == Op.Atan ? Math.Atan(a) : Math.Sign(a);
                er = U * Math.Abs(r);
                return true;
            default:
                return false;
        }
    }

    // One operation; false where the error decides between different results (domain edge, jump, cancelled divisor).
    private static bool Step(in Node node, double a, double ea, double b, double eb, out double r, out double er)
    {
        er = 0;
        double ma = Math.Abs(a);
        switch (node.Op)
        {
            case Op.Add:
            case Op.Sub:
                r = node.Op == Op.Add ? a + b : a - b;
                er = ea + eb + U * Math.Abs(r);
                return true;
            case Op.Mul:
                r = a * b;
                er = (ma * eb) + (Math.Abs(b) * ea) + (ea * eb) + Rounding(r, a != 0 && b != 0);
                return true;
            case Op.Div:
                return Divide(a, ea, b, eb, out r, out er);
            case Op.Reciprocal:
                return Divide(1, 0, a, ea, out r, out er);
            case Op.Neg:
                r = -a;
                er = ea;
                return true;
            case Op.Abs:
                r = ma;
                er = ea;
                return true;
            case Op.Square:
                r = a * a;
                er = (2 * ma * ea) + (ea * ea) + Rounding(r, a != 0);
                return true;
            case Op.Cube:
                r = a * a * a;
                er = (3 * a * a * ea) + (2 * Rounding(r, a != 0));
                return true;
            case Op.Pow:
            case Op.RootPow:
            case Op.EvenPow:
                return Power(node, a, ea, b, eb, out r, out er);
            case Op.Floor:
            case Op.Ceiling:
                r = node.Op == Op.Floor ? Math.Floor(a) : Math.Ceiling(a);
                return ea == 0 || (node.Op == Op.Floor
                    ? Math.Floor(a - ea) == Math.Floor(a + ea)
                    : Math.Ceiling(a - ea) == Math.Ceiling(a + ea));
            case Op.Sign:
                r = Math.Sign(a);
                return ea == 0 || ma > ea;
            case Op.Kronecker:
                r = a == 0 ? 1 : 0;
                return ea == 0 || ma > ea;
        }

        double slope;
        switch (node.Op)
        {
            case Op.Sqrt:
                if (a < 0)
                {
                    r = double.NaN;
                    return ma > ea;
                }

                r = Math.Sqrt(a);
                if (ea > 0 && a <= 2 * ea)
                {
                    return false;
                }

                slope = ea > 0 ? 0.5 / Math.Sqrt(a - ea) : 0;
                break;
            case Op.Cbrt:
                r = Math.Cbrt(a);
                if (ea > 0 && ma <= 2 * ea)
                {
                    return false;
                }

                slope = ea > 0 ? Math.Abs(r) / (3 * (ma - ea)) : 0;
                break;
            case Op.Log:
            case Op.Log10:
            case Op.Log2:
                if (a <= 0)
                {
                    r = double.NaN;
                    return ea == 0 || ma > ea;
                }

                r = node.Op == Op.Log ? Math.Log(a) : node.Op == Op.Log10 ? Math.Log10(a) : Math.Log2(a);
                if (ea > 0 && a <= 2 * ea)
                {
                    return false;
                }

                slope = 1.5 / (a - ea);   // 1/ln 2 < 1.5
                break;
            case Op.Exp:
                if (a - ea > Overflow)
                {
                    r = double.PositiveInfinity;
                    return true;
                }

                if (a + ea < Underflow)
                {
                    r = 0;
                    er = Tiny;
                    return true;
                }

                r = Math.Exp(a);
                er = (Math.Abs(r) * ea * 1.5) + (2 * Rounding(r, true));
                return ea < 0.5 && !double.IsInfinity(r);
            case Op.Sin:
                r = Math.Sin(a);
                slope = 1;
                break;
            case Op.Cos:
                r = Math.Cos(a);
                slope = 1;
                break;
            case Op.Tan:
                r = Math.Tan(a);
                slope = 1 + (r * r);
                break;
            case Op.Cot:
                r = a == 0 ? double.NaN : 1 / Math.Tan(a);
                slope = 1 + (r * r);
                break;
            case Op.Sec:
            case Op.Csc:
                var divisor = node.Op == Op.Sec ? Math.Cos(a) : Math.Sin(a);
                r = divisor == 0 ? double.NaN : 1 / divisor;
                slope = 1 + (r * r);
                break;
            case Op.Asin:
            case Op.Acos:
                if (ma > 1)
                {
                    r = double.NaN;
                    return ea == 0 || ma - 1 > ea;
                }

                r = node.Op == Op.Asin ? Math.Asin(a) : Math.Acos(a);
                if (ea > 0 && 1 - ma <= 2 * ea)
                {
                    return false;
                }

                slope = ea > 0 ? 1 / Math.Sqrt((1 - ma - ea) * (1 + ma)) : 0;
                break;
            case Op.Atan:
                r = Math.Atan(a);
                slope = 1;
                break;
            case Op.Acot:
                r = IeeeEngine<double>.ArcCot(a);
                slope = 1;
                break;
            case Op.Sinh:
                r = Math.Sinh(a);
                slope = Math.Abs(r) + 1;
                break;
            case Op.Cosh:
                r = Math.Cosh(a);
                slope = r;
                break;
            case Op.Tanh:
                r = Math.Tanh(a);
                slope = 1;
                break;
            case Op.Coth:
                r = a == 0 ? double.NaN : 1 / Math.Tanh(a);
                slope = (r * r) + 1;
                break;
            case Op.Sech:
                r = 1 / Math.Cosh(a);
                slope = 1;
                break;
            case Op.Csch:
                r = a == 0 ? double.NaN : 1 / Math.Sinh(a);
                slope = (r * r) + Math.Abs(r);
                break;
            case Op.Asinh:
                r = Math.Asinh(a);
                slope = 1;
                break;
            case Op.Acosh:
                if (a < 1)
                {
                    r = double.NaN;
                    return ea == 0 || 1 - a > ea;
                }

                r = Math.Acosh(a);
                if (ea > 0 && a - 1 <= 2 * ea)
                {
                    return false;
                }

                slope = ea > 0 ? 1 / Math.Sqrt((a - ea - 1) * (a + 1)) : 0;
                break;
            case Op.Atanh:
                if (ma >= 1)
                {
                    r = double.NaN;
                    return ea == 0 || ma - 1 > ea;
                }

                r = Math.Atanh(a);
                if (ea > 0 && 1 - ma <= 2 * ea)
                {
                    return false;
                }

                slope = 1 / (1 - (a * a));
                break;
            default:
                r = double.NaN;
                return false;   // operations that the binder does not produce without options
        }

        // twice the slope covers the change of the slope within the error
        er = (ea > 0 ? 2 * slope * ea : 0) + (2 * U * Math.Abs(r));
        return true;
    }

    // u|r|, and the absolute spacing of the subnormal range where a nonzero result underflows
    private static double Rounding(double r, bool nonzero) => (U * Math.Abs(r)) + (nonzero && Math.Abs(r) < Tiny ? Tiny : 0);

    private static bool Divide(double a, double ea, double b, double eb, out double r, out double er)
    {
        er = 0;
        if (b == 0)
        {
            r = eb == 0 ? double.NaN : a / b;
            return eb == 0;   // division by an exact zero: undefined
        }

        r = a / b;
        double mb = Math.Abs(b);
        if (eb > 0 && mb <= 2 * eb)
        {
            return false;
        }

        er = ((ea + (Math.Abs(r) * eb)) / (mb - eb)) + Rounding(r, a != 0);
        return true;
    }

    private static bool Power(in Node node, double a, double ea, double b, double eb, out double r, out double er)
    {
        er = 0;
        if (node.Op == Op.EvenPow && a < 0)
        {
            r = double.NaN;
            return -a > ea;
        }

        double ma = Math.Abs(a);
        if (ea > 0 && ma <= 2 * ea)
        {
            r = double.NaN;
            return false;
        }

        if (a == 0)
        {
            r = b < 0 ? double.NaN : Math.Pow(a, b);
            return eb == 0 || Math.Abs(b) > eb;
        }

        if (node.Op == Op.RootPow)
        {
            r = IeeeEngine<double>.RootPow(a, b, node.C != 0);
        }
        else
        {
            r = Math.Pow(a, b);
        }

        // a negative base is defined for integer exponents only, so an uncertain exponent decides
        if (node.Op == Op.Pow && a < 0 && eb > 0)
        {
            return false;
        }

        if (!double.IsNaN(r))
        {
            er = (Math.Abs(r) * 1.5 * ((Math.Abs(b) * ea / (ma - ea)) + (eb > 0 ? Math.Abs(Math.Log(ma)) * eb : 0))) + (2 * Rounding(r, true));
        }

        return true;
    }
}
