#nullable enable

using System.Collections.Frozen;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

// The bounds of the functions: how the error of an argument shows in the value.
internal static class BallFunctions
{
    private enum Form
    {
        // |f'| <= 1
        Flat,
        Exp, Hyperbolic, Ln, Sqrt, Cbrt, ArcSine, ArCosh, ArTanh, ArSech, ArCsch, Tan, Sec, Csc, Cot, Coth, Csch, Lambert, LambertLower,
        // steps: exact between the jumps
        Floor, Ceiling, Round, Frac, Sign, Delta,
        Abs,
    }

    private static readonly FrozenDictionary<string, Form> Forms = BuildForms();

    private static FrozenDictionary<string, Form> BuildForms()
    {
        var forms = new Dictionary<string, Form>();
        void Add(Form form, params ReadOnlySpan<string> names)
        {
            foreach (var name in names)
            {
                forms[name] = form;
            }
        }

        Add(Form.Flat, "sin", "cos", "arctan", "atan", "tanh", "sech", "arccot", "acot", "arsinh", "asinh", "arcsinh", "pi", "e");
        Add(Form.Exp, "exp");
        Add(Form.Hyperbolic, "sinh", "cosh");
        Add(Form.Ln, "ln", "log", "log10", "lg", "log2", "ld", "lb");
        Add(Form.Sqrt, "sqrt");
        Add(Form.Cbrt, "cbrt");
        Add(Form.ArcSine, "arcsin", "asin", "arccos", "acos");
        Add(Form.ArCosh, "arcosh", "acosh", "arccosh", "asec", "arcsec", "acsc", "arccsc");
        Add(Form.ArTanh, "artanh", "atanh", "arctanh", "arcoth", "acoth", "arccoth");
        Add(Form.ArSech, "arsech", "asech", "arcsech");
        Add(Form.ArCsch, "arcsch", "acsch", "arccsch");
        Add(Form.Tan, "tan");
        Add(Form.Sec, "sec");
        Add(Form.Csc, "csc");
        Add(Form.Cot, "cot");
        Add(Form.Coth, "coth");
        Add(Form.Csch, "csch");
        Add(Form.Lambert, "lambertw");
        Add(Form.LambertLower, "lambertwm");
        Add(Form.Floor, "floor");
        Add(Form.Ceiling, "ceil", "ceiling");
        Add(Form.Round, "round");
        Add(Form.Frac, "frac");
        Add(Form.Sign, "sign", "sgn", "signum", "heaviside", "step");
        Add(Form.Delta, "kronecker");
        Add(Form.Abs, "abs");
        return forms.ToFrozenDictionary();
    }

    public static Ball Apply(string functionName, Expression argument, in Ball x, in BallState state)
    {
        var context = state.Context;
        var name = functionName.ToLowerInvariant();
        bool replaced = context.Functions.ContainsKey(name);
        var known = Forms.TryGetValue(name, out var form);
        // heaviside and step come from modules and have no built-in entry
        bool builtIn = known && !replaced && (context.IsBuiltIn(name) || name is "heaviside" or "step");
        return builtIn ? BuiltIn(functionName, name, form, argument, x, state, context) : Registered(functionName, name, x, state, context);
    }

    private static Ball Registered(string functionName, string name, in Ball x, in BallState state, EvaluationContext context)
    {
        if (x.IsUnknown)
        {
            return Ball.Unknown(x.Flags | BallFlags.Opaque);
        }

        var value = context.CallFunction(functionName, x.Value);
        var contract = BallEvaluator.Target(state.Digits);
        var flags = x.Flags | BallFlags.Opaque;
        if (x.IsExact)
        {
            return new Ball(value, name == "factorial" && x.Value.IsInteger ? double.NegativeInfinity : contract, flags);
        }

        if (context.LipschitzOf(name) is { } slope)
        {
            return new Ball(value, Ball.Add(contract, Ball.Upper(slope) + x.Error), flags);
        }

        // no bound: compare with a second argument at the edge of the ball
        var error = contract;
        try
        {
            var other = context.CallFunction(functionName, x.Value + Ball.Radius(x.Error));
            error = Ball.Add(contract, Ball.Upper(value - other) + 1);
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException)
        {
            // the edge is outside the domain: nothing to compare with
        }

        return new Ball(value, error, flags | BallFlags.Unproved);
    }

    private static Ball BuiltIn(string functionName, string name, Form form, Expression argument, in Ball x, in BallState state,
        EvaluationContext context)
    {
        var flags = x.Flags;
        if (x.IsUnknown)
        {
            return name is "pi" or "e" ? Exactness(context.CallFunction(functionName, x.Value), name, form, Rational.Zero, flags, state)
                : Ball.Unknown(flags);
        }

        var v = x.Value;
        if (x.IsExact || name is "pi" or "e")
        {
            return Exactness(context.CallFunction(functionName, v), name, form, v, flags, state);
        }

        if (form >= Form.Floor && form <= Form.Delta)
        {
            return Step(functionName, form, argument, x, state, context);
        }

        double a = x.Error;
        if (form == Form.Abs)
        {
            return new Ball(Rational.Abs(v), a, flags);
        }

        // Points where the function or its derivative is not finite: the ball must keep away from them, or the argument is the point.
        if (!x.IsOpaque && form is not (Form.Cbrt or Form.Lambert))
        {
            foreach (var point in Singular(form))
            {
                var distance = v - point;
                if (distance.IsZero || Ball.Lower(distance) < a + 1)
                {
                    return state.Proves && BallEvaluator.ProvesEqual(argument, point, state)
                        ? Exactness(context.CallFunction(functionName, point), name, form, point, flags, state)
                        : Ball.Unknown(flags);
                }
            }
        }

        // poles that depend on the argument: a proof that the argument is one
        var w = context.CallFunction(functionName, v);
        double kernel = BallEvaluator.Kernel(state.Digits);
        double slope;
        switch (form)
        {
            case Form.Flat:
                slope = a;
                break;
            case Form.Exp:
                if (a > -1)
                {
                    return Ball.Unknown(flags);
                }

                slope = a + 1 + Ball.Add(Ball.Upper(w), kernel);
                break;
            case Form.Hyperbolic:
                if (a > -1)
                {
                    return Ball.Unknown(flags);
                }

                slope = a + 1 + Ball.Add(Ball.Upper(w), 1);
                break;
            case Form.Ln:
                slope = a + 2 - Ball.Lower(v);
                break;
            case Form.Sqrt:
                slope = a - Ball.Lower(v) / 2;
                break;
            case Form.Cbrt:
                // away from 0 the derivative, next to it Hoelder continuity
                slope = !v.IsZero && Ball.Lower(v) >= a + 1 ? a - 2 * (Ball.Lower(v) - 1) / 3 : 2 + Ball.Add(a, Ball.Upper(v)) / 3;
                break;
            case Form.ArcSine:
                slope = a + (1 - Ball.Lower(1 - Rational.Abs(v))) / 2 + 1;
                break;
            case Form.ArCosh:
                slope = a + (1 - Ball.Lower(Rational.Abs(v) - 1)) / 2 + 1;
                break;
            case Form.ArTanh:
                slope = a + 1 - Ball.Lower(Rational.Abs(Rational.Abs(v) - 1));
                break;
            case Form.ArSech:
                slope = a + 2 - Ball.Lower(v) - Ball.Lower(1 - v) / 2;
                break;
            case Form.ArCsch:
                slope = a + 1 - Ball.Lower(v);
                break;
            case Form.Lambert or Form.LambertLower:
                slope = LambertSlope(form, v, w, a);
                break;
            default:
                // tan, cot, coth: |y'| <= 1 + y^2; sec, csc: <= y^2; csch: <= y^2 + |y| -- all within 4 (1 + y^2) while δ (1 + |y|) <= 1/4
                var size = Ball.Add(0, Ball.Upper(w));
                if (a + size > -2)
                {
                    if (state.Proves && Pole(form, argument, state))
                    {
                        throw form == Form.Tan
                            ? new ArgumentOutOfRangeException(nameof(argument), "tan is undefined at odd multiples of π/2.")
                            : new DivideByZeroException($"{name} is undefined here.");
                    }

                    return Ball.Unknown(flags);
                }

                slope = a + 2 + 2 * size;
                break;
        }

        return new Ball(w, Ball.Add(slope, form == Form.Lambert || form == Form.LambertLower ? -(state.Digits + 1) * 3.3219280948873622 : kernel), flags);
    }

    private static double LambertSlope(Form form, Rational v, Rational w, double a)
    {
        // away from the branch point -1/e
        if (v >= new Rational(-1, 4))
        {
            return form == Form.Lambert ? a + 2 : a + 2 - Ball.Lower(v);
        }

        var g = 1 + w;
        return !g.IsZero && 2 * Ball.Lower(g) >= a + 5 ? a + 3 - Ball.Lower(g) : a / 2 + 2;
    }

    private static ReadOnlySpan<Rational> Singular(Form form) => form switch
    {
        Form.Ln or Form.Sqrt or Form.ArCsch or Form.Csc or Form.Cot or Form.Coth or Form.Csch or Form.LambertLower => s_zero,
        Form.ArcSine or Form.ArTanh => s_units,
        Form.ArCosh => s_cosh,
        Form.ArSech => s_sech,
        _ => default,
    };

    private static readonly Rational[] s_zero = [Rational.Zero];
    private static readonly Rational[] s_units = [Rational.One, -Rational.One];
    private static readonly Rational[] s_cosh = [Rational.One, -Rational.One, Rational.Zero];
    private static readonly Rational[] s_sech = [Rational.One, Rational.Zero];

    private static bool Pole(Form form, Expression argument, in BallState state)
        => form switch
        {
            Form.Tan or Form.Sec => BallEvaluator.ProvesEqual(new FunctionExpression("cos", argument), Rational.Zero, state),
            Form.Cot or Form.Csc => BallEvaluator.ProvesEqual(new FunctionExpression("sin", argument), Rational.Zero, state),
            _ => false,
        };

    // The value of a function at an exact argument: exact where it is rational, otherwise within the kernel bound.
    private static Ball Exactness(Rational w, string name, Form form, Rational v, BallFlags flags, in BallState state)
    {
        bool exact = name is not ("pi" or "e") && (form switch
        {
            Form.Floor or Form.Ceiling or Form.Round or Form.Frac or Form.Sign or Form.Delta or Form.Abs => true,
            // the bit lengths first: the product of two long approximations is not cheap
            Form.Sqrt => 2 * w.Denominator.GetBitLength() <= v.Denominator.GetBitLength() + 1 && w * w == v,
            Form.Cbrt => 3 * w.Denominator.GetBitLength() <= v.Denominator.GetBitLength() + 2 && w * w * w == v,
            Form.Ln when name is "ln" or "log" => v.IsOne,
            Form.Ln => w.IsInteger && BigInteger.Abs(w.Numerator) < 100_000
                && Rational.Power(name is "log10" or "lg" ? 10 : 2, (int)w.Numerator) == v,
            Form.ArCosh or Form.ArSech when name is not ("asec" or "arcsec" or "acsc" or "arccsc") => v.IsOne,
            Form.ArCosh => v.IsOne && w.IsZero,
            Form.ArcSine when name is "arccos" or "acos" => v.IsOne,
            Form.Flat when name is "arccot" or "acot" => false,
            _ => v.IsZero,
        });
        if (exact)
        {
            return new Ball(w, double.NegativeInfinity, flags);
        }

        var error = form is Form.Lambert or Form.LambertLower ? -(state.Digits + 1) * 3.3219280948873622
            : form == Form.Ln ? BallEvaluator.Kernel(state.Digits) + Math.Max(0, Math.Log2(Math.Abs(Ball.Upper(v)) + 1) - 12)
            : BallEvaluator.Kernel(state.Digits);
        return new Ball(w, error, flags);
    }

    private static Ball Step(string functionName, Form form, Expression argument, in Ball x, in BallState state, EvaluationContext context)
    {
        var v = x.Value;
        var radius = Ball.Radius(x.Error);
        var (low, high) = (v - radius, v + radius);
        Rational? jump = form switch
        {
            Form.Floor or Form.Frac => Rational.Floor(low) == Rational.Floor(high) ? null : Rational.Floor(high),
            Form.Ceiling => Rational.Ceiling(low) == Rational.Ceiling(high) ? null : Rational.Ceiling(low),
            // halves away from zero
            Form.Round => Rational.Round(low) == Rational.Round(high) ? null : Rational.Floor(high - Rational.Half) + Rational.Half,
            _ => low.IsPositive || high.IsNegative ? null : Rational.Zero,
        };
        if (jump is not { } point || x.IsOpaque)
        {
            return new Ball(context.CallFunction(functionName, v), form == Form.Frac ? x.Error : double.NegativeInfinity,
                jump is null ? x.Flags : x.Flags | BallFlags.Unproved);
        }

        return state.Proves && BallEvaluator.ProvesEqual(argument, point, state)
            ? new Ball(context.CallFunction(functionName, point), double.NegativeInfinity, x.Flags)
            : Ball.Unknown(x.Flags);
    }
}
