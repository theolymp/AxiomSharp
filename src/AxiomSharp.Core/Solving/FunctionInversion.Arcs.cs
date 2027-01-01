#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    // the canonical name of an arc or area function, or null
    private static string? ArcName(string name) => name switch
    {
        KnownFunctions.Asin or "arcsin" => KnownFunctions.Asin,
        KnownFunctions.Acos or "arccos" => KnownFunctions.Acos,
        KnownFunctions.Atan or "arctan" => KnownFunctions.Atan,
        KnownFunctions.Acot or "arccot" => KnownFunctions.Acot,
        KnownFunctions.Asec or "arcsec" => KnownFunctions.Asec,
        KnownFunctions.Acsc or "arccsc" => KnownFunctions.Acsc,
        KnownFunctions.Asinh or "asinh" or "arcsinh" => KnownFunctions.Asinh,
        KnownFunctions.Acosh or "acosh" or "arccosh" => KnownFunctions.Acosh,
        KnownFunctions.Atanh or "atanh" or "arctanh" => KnownFunctions.Atanh,
        KnownFunctions.Acoth or "acoth" or "arccoth" => KnownFunctions.Acoth,
        KnownFunctions.Asech or "asech" or "arcsech" => KnownFunctions.Asech,
        KnownFunctions.Acsch or "acsch" or "arccsch" => KnownFunctions.Acsch,
        _ => null,
    };

    // whether c is a value of the function (the principal range); null if this is not decided. Letters give requirements.
    private static bool? InArcRange(string name, Expression c, List<Requirement> requirements)
    {
        var zero = Expression.Constant(Rational.Zero);
        var pi = Expression.Pi;
        var half = pi / Expression.Constant(new Rational(2));
        (Expression? Low, bool LowClosed, Expression? High, bool HighClosed, Expression? Hole) range = name switch
        {
            KnownFunctions.Asin => (-half, true, half, true, null),
            KnownFunctions.Acos => (zero, true, pi, true, null),
            KnownFunctions.Atan => (-half, false, half, false, null),
            KnownFunctions.Acot => (zero, false, pi, false, null),
            KnownFunctions.Asec => (zero, true, pi, true, half),
            KnownFunctions.Acsc => (-half, true, half, true, zero),
            KnownFunctions.Acosh or KnownFunctions.Asech => (zero, true, null, false, null),
            KnownFunctions.Acoth or KnownFunctions.Acsch => (null, false, null, false, zero),
            _ => (null, false, null, false, null),
        };

        string reason = $"{c} must be a value of {name}";
        if (HasParameter(c))
        {
            if (range.Low is { } low)
            {
                requirements.Add(new Requirement(range.LowClosed ? c >= low : c > low, reason));
            }

            if (range.High is { } high)
            {
                requirements.Add(new Requirement(range.HighClosed ? c <= high : c < high, reason));
            }

            if (range.Hole is { } hole)
            {
                requirements.Add(new Requirement(c.NotEqualTo(hole), reason));
            }

            return true;
        }

        bool? Side(Expression? end, bool closed, int direction)
            => end is null ? true
                : EquationSolver.SignOfConstant(c - end) is { } sign ? sign == direction || closed && sign == 0 : null;

        bool? above = Side(range.Low, range.LowClosed, 1), below = Side(range.High, range.HighClosed, -1);
        bool? off = range.Hole is null ? true : EquationSolver.SignOfConstant(c - range.Hole) is { } s ? s != 0 : null;
        return above == false || below == false || off == false ? false : above & below & off;
    }

    private static Expression UndoArc(string name, Expression c)
    {
        var one = Expression.Constant(Rational.One);
        Expression Of(string function) => Expression.Function(function, c);
        var value = name switch
        {
            KnownFunctions.Asin => Of(KnownFunctions.Sin),
            KnownFunctions.Acos => Of(KnownFunctions.Cos),
            KnownFunctions.Atan => Of(KnownFunctions.Tan),
            KnownFunctions.Acot => Of(KnownFunctions.Cot),
            KnownFunctions.Asec => one / Of(KnownFunctions.Cos),
            KnownFunctions.Acsc => one / Of(KnownFunctions.Sin),
            KnownFunctions.Asinh => Of(KnownFunctions.Sinh),
            KnownFunctions.Acosh => Of(KnownFunctions.Cosh),
            KnownFunctions.Atanh => Of(KnownFunctions.Tanh),
            KnownFunctions.Acoth => Of(KnownFunctions.Coth),
            KnownFunctions.Asech => one / Of(KnownFunctions.Cosh),
            _ => one / Of(KnownFunctions.Sinh),
        };
        return value.Simplify();
    }
}
