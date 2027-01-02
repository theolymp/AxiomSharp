#nullable enable

using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

[Flags]
internal enum BallFlags : byte
{
    None = 0,

    // a registered function or a foreign node took part: its value is taken as it is at jumps and boundaries
    Opaque = 1,

    // the bound is a comparison of two computations, no proof: no claim about a sign may rest on it
    Unproved = 2,
}

// A value with a bound of its absolute error as a power of two: |value - true| <= 2^Error; -infinity is exact, +infinity unknown.
internal readonly record struct Ball(Rational Value, double Error, BallFlags Flags = BallFlags.None)
{
    public static Ball Exact(Rational value) => new(value, double.NegativeInfinity);

    public static Ball Unknown(BallFlags flags) => new(Rational.Zero, double.PositiveInfinity, flags);

    public bool IsExact => double.IsNegativeInfinity(Error);

    public bool IsUnknown => double.IsPositiveInfinity(Error);

    public bool IsOpaque => (Flags & BallFlags.Opaque) != 0;

    public bool IsProved => (Flags & BallFlags.Unproved) == 0;

    // log2(2^a + 2^b)
    public static double Add(double a, double b)
    {
        var (high, low) = a >= b ? (a, b) : (b, a);
        return double.IsInfinity(high) || double.IsNegativeInfinity(low) ? high : high + Math.Log2(1 + Math.Pow(2, low - high));
    }

    // log2|x| < Upper(x) and log2|x| > Lower(x), within two of the truth
    public static double Upper(Rational x)
        => x.IsZero ? double.NegativeInfinity
            : (double)(BigInteger.Abs(x.Numerator).GetBitLength() - x.Denominator.GetBitLength() + 1);

    public static double Lower(Rational x) => Upper(x) - 2;

    // a close upper bound of log2|x|, for the exponents of powers
    public static double Log2(Rational x)
        => x.IsZero ? double.NegativeInfinity
            : (BigInteger.Log(BigInteger.Abs(x.Numerator)) - BigInteger.Log(x.Denominator)) / Math.Log(2) + 1e-6;

    // a power of two that is at least 2^error
    public static Rational Radius(double error)
    {
        int k = (int)Math.Ceiling(error);
        return k >= 0 ? new Rational(BigInteger.One << k) : new Rational(BigInteger.One, BigInteger.One << -k);
    }
}

// What an evaluation of a tree carries down: the variables (as given, or a context at the working accuracy).
internal readonly record struct BallState(IReadOnlyDictionary<string, Rational> Variables, int Digits, int Requested)
{
    public EvaluationContext Context => EvaluationContext.For(Variables);

    // exact zeros are worth a proof once more digits than asked for did not separate
    public bool Proves => Digits > Requested;

    public BallState At(int digits)
        => this with { Variables = EvaluationContext.For(Variables).WithWorkingDigits(digits), Digits = digits };
}

// The sign of a number: Undecided is no claim at all.
internal enum NumberSign
{
    Undecided,
    Negative,
    Zero,
    Positive,
}

internal static class BallEvaluator
{
    private const double BitsPerDigit = 3.3219280948873622;

    // the digits a cheap sign test goes to: 2^-6600, far below anything a tiny exponential of moderate size reaches
    private const int SignDigits = 2000;

    public static double Target(int digits) => -digits * BitsPerDigit;

    public static int Requested(IReadOnlyDictionary<string, Rational> variables)
        => variables is EvaluationContext context ? context.Digits : RationalMath.DefaultDigits;

    /// <summary>The value with an absolute error below 10^-digits, exact where every step is exact.</summary>
    public static Rational Evaluate(Expression e, IReadOnlyDictionary<string, Rational> variables)
    {
        // one context for all functions of the tree
        variables = EvaluationContext.For(variables);
        int requested = Requested(variables);
        var state = new BallState(variables, requested, requested);
        var ball = requested > RationalMath.MaxDigits - 100 ? Widened(e, state) : e.EvaluateBall(state);
        var target = Target(requested);
        return ball.Error <= target ? ball.Value : Refine(e, state, ball, target).Value;
    }

    /// <summary>
    /// The value with an error below 10^-digits and below 10^-digits times its size, so a tiny value keeps its digits;
    /// 0 where it is proved, where the value is below 10^-1000 and not told apart from 0 with more than 2000 digits
    /// (an identity the library does not recognise), or as the value of a function without a proved bound.
    /// </summary>
    public static Rational EvaluateRelative(Expression e, IReadOnlyDictionary<string, Rational> variables,
        int digits = RationalMath.DefaultDigits)
    {
        variables = EvaluationContext.For(variables).WithWorkingDigits(digits);
        var state = new BallState(variables, digits, digits);
        var target = Target(digits);
        var ball = e.EvaluateBall(state);
        if (IsRelative(ball))
        {
            return ball.Value;
        }

        if (ball.IsProved && ProvesEqual(e, Rational.Zero, state))
        {
            return Rational.Zero;
        }

        int limit = Math.Max(SignDigits, 2 * digits + 2000);
        for (int work = digits, round = 0; ; round++)
        {
            var wanted = ball.IsUnknown || ball.Value.IsZero
                ? 2.0 * work
                : work + Math.Ceiling((ball.Error - target - Math.Min(0, Ball.Lower(ball.Value))) / BitsPerDigit) + 5;
            work = (int)Math.Clamp(wanted, work + 1, limit);
            ball = Widened(e, state.At(work));
            if (IsRelative(ball))
            {
                return ball.Value;
            }

            // a function without a proved bound gets no more digits than its absolute accuracy is worth
            if (!ball.IsUnknown && (ball.IsOpaque || !ball.IsProved) && ball.Error <= target + 10 && (round >= 3 || work >= limit))
            {
                return ball.Value;
            }

            if (work >= limit)
            {
                // the value is not larger than about its error here, otherwise it would have been accepted above
                if (!ball.IsUnknown && ball.Error <= Target(1000 + digits))
                {
                    return Rational.Zero;
                }

                throw new AccuracyException($"{Name(e)} is not told apart from 0 with {work} digits.");
            }
        }

        bool IsRelative(Ball b)
            => b.IsExact || (!b.Value.IsZero && b.Error <= target + Math.Min(0, Ball.Lower(b.Value)));
    }

    /// <summary>The nearest double up to about one unit in the last place; 0 below the smallest double.</summary>
    public static double EvaluateDouble(Expression e, IReadOnlyDictionary<string, Rational> variables)
    {
        int requested = Requested(variables);
        var state = new BallState(variables, requested, requested);
        var ball = e.EvaluateBall(state);
        if (IsDouble(ball))
        {
            return ball.Value.ToDouble();
        }

        if (ball.IsProved && ProvesEqual(e, Rational.Zero, state))
        {
            return 0;
        }

        for (int digits = requested, round = 0; ; round++)
        {
            // from the error a value of this size needs, or twice the digits while its size is unknown
            var missing = ball.IsUnknown || ball.Value.IsZero ? double.PositiveInfinity : ball.Error - (Ball.Lower(ball.Value) - 55);
            digits = double.IsPositiveInfinity(missing) ? 2 * digits : digits + (int)Math.Ceiling(missing / BitsPerDigit) + 5;
            digits = Math.Min(digits, SignDigits);
            ball = Widened(e, state.At(digits));
            if (IsDouble(ball))
            {
                return ball.Value.ToDouble();
            }

            if (digits >= SignDigits || (!ball.IsProved && round >= 2))
            {
                return ball.IsUnknown
                    ? throw new AccuracyException($"The double value of {Name(e)} is not decided with {digits} digits.")
                    : ball.Value.ToDouble();
            }
        }

        static bool IsDouble(Ball b)
        {
            if (b.IsExact || (!b.Value.IsZero && b.Error <= Ball.Lower(b.Value) - 55))
            {
                return true;
            }

            // |value| + bound < 2^-1075 rounds to 0
            return b.Error < -1077 && Ball.Upper(b.Value) < -1077;
        }
    }

    /// <summary>The sign of an expression without free variables (or at the given values), proved or not claimed.</summary>
    /// <remarks>
    /// With <paramref name="compared"/> the computed value of functions without a proved bound (registered without a Lipschitz
    /// constant, nodes of other modules) decides, as it does in <c>Evaluate</c>.
    /// </remarks>
    public static NumberSign Sign(Expression e, IReadOnlyDictionary<string, Rational>? variables = null, int maxDigits = SignDigits,
        bool compared = false)
    {
        var state = new BallState(variables ?? EvaluationContext.Empty, Requested(variables ?? EvaluationContext.Empty),
            Requested(variables ?? EvaluationContext.Empty));
        try
        {
            var ball = e.EvaluateBall(state);
            bool asked = false;
            for (int digits = state.Digits; ; digits = Math.Min(maxDigits, 2 * digits))
            {
                if (digits != state.Digits)
                {
                    ball = Widened(e, state.At(digits));
                }

                if (ball.IsExact && ball.IsProved)
                {
                    return Of(ball.Value.Numerator.Sign);
                }

                if (!ball.IsProved)
                {
                    return compared && !ball.IsUnknown ? Of(ball.Value.Numerator.Sign) : NumberSign.Undecided;
                }

                if (!ball.IsUnknown && !ball.Value.IsZero && Ball.Lower(ball.Value) >= ball.Error)
                {
                    return Of(ball.Value.Numerator.Sign);
                }

                if (!asked)
                {
                    asked = true;
                    if (ProvesEqual(e, Rational.Zero, state))
                    {
                        return NumberSign.Zero;
                    }
                }

                if (digits >= maxDigits)
                {
                    return NumberSign.Undecided;
                }
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return NumberSign.Undecided;
        }

        static NumberSign Of(int sign) => sign > 0 ? NumberSign.Positive : sign < 0 ? NumberSign.Negative : NumberSign.Zero;
    }

    // Whether e equals the number, by the exact simplification or by the zero bound of the exact reals; false means unknown.
    public static bool ProvesEqual(Expression e, Rational number, in BallState state)
    {
        try
        {
            foreach (var name in e.GetVariables())
            {
                e = e.Substitute(name, new ConstantExpression(new VariableExpression(name).Evaluate(state.Variables)));
            }

            var difference = number.IsZero ? e : e - new ConstantExpression(number);
            var simple = difference.Simplify();
            if (simple is ConstantExpression { IsApproximate: false } constant)
            {
                return constant.Value.IsZero;
            }

            var real = difference.ToReal();
            return real.TrySign(100, out int sign) && sign == 0;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    // The evaluation with working digits that may pass the public limit.
    private static Ball Widened(Expression e, in BallState state)
    {
        var before = RationalMath.Headroom;
        RationalMath.Headroom = RationalMath.MaxHeadroom;
        try
        {
            return e.EvaluateBall(state);
        }
        finally
        {
            RationalMath.Headroom = before;
        }
    }

    // More digits until the bound is small enough.
    private static Ball Refine(Expression e, in BallState state, Ball ball, double target)
    {
        int requested = state.Requested, digits = requested;
        int unknownLimit = Math.Max(3000, 3 * requested + 200), limit = Math.Max(20_000, 2 * requested + 2000);
        for (int round = 0; ; round++)
        {
            // a bound without a proof never stops an evaluation, and a few bits are not worth a second run
            if (!ball.IsUnknown && (ball.IsOpaque || !ball.IsProved) && (ball.Error <= target + 10 || round >= 3))
            {
                return ball;
            }

            if (ball.Error <= target)
            {
                return ball;
            }

            double wanted = ball.IsUnknown ? 2.0 * digits : digits + Math.Ceiling((ball.Error - target) / BitsPerDigit) + 5;
            int cap = ball.IsUnknown ? unknownLimit : limit;
            if (round >= 40 || (ball.IsUnknown ? digits >= cap : wanted > cap))
            {
                throw new AccuracyException(
                    $"{Name(e)} cannot be evaluated to {requested} digits: " + (ball.IsUnknown
                        ? $"a value is not separated from a jump or a boundary of its domain with {digits} digits."
                        : $"it needs more than {cap} working digits."));
            }

            digits = (int)Math.Min(wanted, cap);
            ball = Widened(e, state.At(digits));
        }
    }

    private static string Name(Expression e)
    {
        try
        {
            var text = e.ToString();
            return text.Length <= 80 ? text : text[..77] + "...";
        }
        catch (InsufficientExecutionStackException)
        {
            return "the expression";
        }
    }

    // A child of a node that is not part of a chain: a very deep tree continues on a thread with its own stack.
    public static Ball Child(Expression e, in BallState state)
    {
        if (RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            return e.EvaluateBall(state);
        }

        var local = state;
        var headroom = RationalMath.Headroom;
        Ball result = default;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
        var thread = new Thread(
            () =>
            {
                RationalMath.Headroom = headroom;
                try
                {
                    result = e.EvaluateBall(local);
                }
                catch (Exception ex)
                {
                    failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);
                }
            },
            256 * 1024 * 1024);
        thread.Start();
        thread.Join();
        failure?.Throw();
        return result;
    }

    public static Ball Sum(in Ball a, in Ball b, bool negate)
        => new(negate ? a.Value - b.Value : a.Value + b.Value,
            a.IsUnknown || b.IsUnknown ? double.PositiveInfinity : Ball.Add(a.Error, b.Error), a.Flags | b.Flags);

    public static Ball Product(in Ball a, in Ball b)
    {
        var flags = a.Flags | b.Flags;
        if ((a.IsExact && a.Value.IsZero) || (b.IsExact && b.Value.IsZero))
        {
            return new Ball(Rational.Zero, double.NegativeInfinity, flags);
        }

        if (a.IsUnknown || b.IsUnknown)
        {
            return Ball.Unknown(flags);
        }

        var value = a.Value * b.Value;
        if (a.IsExact && b.IsExact)
        {
            return new Ball(value, double.NegativeInfinity, flags);
        }

        var error = Ball.Add(a.IsExact ? double.NegativeInfinity : a.Error + Ball.Upper(b.Value),
            b.IsExact ? double.NegativeInfinity : b.Error + Ball.Upper(a.Value));
        return new Ball(value, Ball.Add(error, a.IsExact || b.IsExact ? double.NegativeInfinity : a.Error + b.Error), flags);
    }

    // The divisor of a quotient, which is evaluated first and must be told apart from 0.
    public static Ball Divisor(Expression divisor, in BallState state)
    {
        return Checked(divisor, Child(divisor, state), state);
    }

    public static Ball Checked(Expression divisor, in Ball b, in BallState state)
    {
        var nearZero = !b.IsExact && (b.IsUnknown || b.Value.IsZero || Ball.Lower(b.Value) < b.Error + 1);
        if (nearZero && !b.IsOpaque)
        {
            if (state.Proves && ProvesEqual(divisor, Rational.Zero, state))
            {
                throw new DivideByZeroException("Cannot divide by zero.");
            }

            return Ball.Unknown(b.Flags);
        }

        return !b.IsUnknown && b.Value.IsZero ? throw new DivideByZeroException("Cannot divide by zero.") : b;
    }

    public static Ball Quotient(in Ball a, in Ball b)
    {
        var flags = a.Flags | b.Flags;
        if (a.IsUnknown || b.IsUnknown)
        {
            return Ball.Unknown(flags);
        }

        var value = a.Value / b.Value;
        if (a.IsExact && b.IsExact)
        {
            return new Ball(value, double.NegativeInfinity, flags);
        }

        var low = Ball.Lower(b.Value);
        var error = a.IsExact ? double.NegativeInfinity : a.Error - low + 1;
        if (!b.IsExact && !a.Value.IsZero)
        {
            error = Ball.Add(error, Ball.Upper(a.Value) + b.Error - 2 * low + 1);
        }
        else if (!b.IsExact)
        {
            error = Ball.Add(error, a.Error + b.Error - 2 * low + 1);
        }

        return new Ball(value, error, flags);
    }

    public static Ball Power(Expression @base, Expression exponent, in BallState state)
    {
        var b = Child(@base, state);
        var y = Child(exponent, state);
        return Power(@base, b, y, state);
    }

    public static Ball Power(Expression @base, in Ball b, in Ball y, in BallState state)
    {
        var flags = b.Flags | y.Flags;
        if (b.IsUnknown || y.IsUnknown)
        {
            return Ball.Unknown(flags);
        }

        var integer = y.Value.IsInteger && y.Value.Numerator >= int.MinValue && y.Value.Numerator <= int.MaxValue;
        if (y.IsExact && integer)
        {
            return IntegerPower(@base, b, (int)y.Value.Numerator, flags, state);
        }

        if (b.IsExact && y.IsExact)
        {
            var w = RationalMath.Pow(b.Value, y.Value, state.Digits);
            return new Ball(w, IsExactPower(w, b.Value, y.Value) ? double.NegativeInfinity : PowerKernel(w, b.Value, y.Value, state.Digits), flags);
        }

        // the base next to 0
        var nearZero = !b.IsExact && (b.Value.IsZero || Ball.Lower(b.Value) < b.Error + 1);
        if (nearZero && !b.IsOpaque)
        {
            bool odd = y.IsExact && !y.Value.Denominator.IsEven;
            if (odd && y.Value.IsPositive)
            {
                // |t^y - s^y| <= 2 max|t|^y on the interval
                var top = RationalMath.Pow(b.Value, y.Value, state.Digits);
                var bound = 2 + y.Value.ToDouble() * Ball.Add(Ball.Log2(b.Value), b.Error);
                return new Ball(top, Ball.Add(bound, Kernel(state.Digits)), flags);
            }

            if (state.Proves && ProvesEqual(@base, Rational.Zero, state))
            {
                var at = integer && y.IsExact ? Rational.Power(Rational.Zero, (int)y.Value.Numerator) : RationalMath.Pow(Rational.Zero, y.Value, state.Digits);
                return new Ball(at, y.IsExact ? double.NegativeInfinity : y.Error, flags);
            }

            return Ball.Unknown(flags);
        }

        Rational value;
        if (integer)
        {
            value = Rational.Power(b.Value, (int)y.Value.Numerator);
        }
        else
        {
            value = RationalMath.Pow(b.Value, y.Value, state.Digits);
        }

        var kernel = PowerKernel(value, b.Value, y.Value, state.Digits);
        var logB = Ball.Log2(b.Value);
        double error;
        if (y.IsExact)
        {
            // |y| max t^(y-1) δ over the interval
            var n = y.Value.ToDouble() - 1;
            var high = b.IsExact ? logB : Ball.Add(logB, b.Error);
            var low = b.IsExact ? logB : logB - 1.001;
            error = b.IsExact ? double.NegativeInfinity : Ball.Log2(y.Value) + Math.Max(n * high, n * low) + b.Error;
        }
        else
        {
            if (!b.Value.IsPositive)
            {
                return b.IsOpaque || y.IsOpaque ? new Ball(value, y.Error, flags | BallFlags.Unproved) : Ball.Unknown(flags);
            }

            // z = y ln b: |dz| <= |y| 2δ/|b| + ε (|ln b| + 2δ/|b|)
            var relative = b.IsExact ? double.NegativeInfinity : b.Error + 1 - Ball.Lower(b.Value);
            var ln = Math.Log2(Math.Abs(RationalMath.ApproximateLn(b.Value)) + 1);
            var dz = Ball.Add(b.IsExact ? double.NegativeInfinity : Ball.Upper(y.Value) + relative, y.Error + Ball.Add(ln, relative));
            if (dz > -1)
            {
                return Ball.Unknown(flags);
            }

            error = Ball.Add(Ball.Upper(value), kernel) + 1 + dz;
        }

        return new Ball(value, Ball.Add(error, kernel), flags);
    }

    private static Ball IntegerPower(Expression @base, in Ball b, int n, BallFlags flags, in BallState state)
    {
        if (b.IsExact || n == 0)
        {
            return new Ball(Rational.Power(b.Value, n), double.NegativeInfinity, flags);
        }

        if (n > 0)
        {
            var value = Rational.Power(b.Value, n);
            var top = Ball.Add(Ball.Log2(b.Value), b.Error);
            return new Ball(value, Math.Log2(n) + (n - 1) * top + b.Error, flags);
        }

        var nearZero = b.Value.IsZero || Ball.Lower(b.Value) < b.Error + 1;
        if (nearZero && !b.IsOpaque)
        {
            return state.Proves && ProvesEqual(@base, Rational.Zero, state)
                ? Ball.Exact(Rational.Power(Rational.Zero, n))
                : Ball.Unknown(flags);
        }

        var inverse = Rational.Power(b.Value, n);
        return new Ball(inverse, Math.Log2(-(double)n) + (n - 1) * (Ball.Log2(b.Value) - 1.001) + b.Error, flags);
    }

    private static bool IsExactPower(Rational w, Rational b, Rational y)
        => y.Denominator <= 64 && BigInteger.Abs(y.Numerator) <= 64 && Rational.Power(w, (int)y.Denominator) == Rational.Power(b, (int)y.Numerator);

    // the bound of the kernels for exact arguments, see the remarks of RationalMath
    public static double Kernel(int digits) => 3 - (Math.Ceiling(digits * BitsPerDigit) + 24);

    private static double PowerKernel(Rational w, Rational b, Rational y, int digits)
        => y.Denominator <= 64 && BigInteger.Abs(y.Numerator) <= 64
            ? Kernel(digits)
            // exp(y ln b) with guard digits: the error of ln b is amplified by |y| and by the size of the result
            : Kernel(digits) + Math.Max(0, Ball.Upper(y)) + Math.Max(0, Ball.Upper(w));

    // A node of a type without a bound of its own: two computations are compared; equal values are taken as they are.
    public static Ball Foreign(Expression e, in BallState state)
    {
        var value = e.Evaluate(state.Variables);
        var before = RationalMath.Headroom;
        RationalMath.Headroom = RationalMath.MaxHeadroom;
        try
        {
            var finer = e.Evaluate(state.At(state.Digits + 15).Variables);
            var error = value == finer ? double.NegativeInfinity : Ball.Add(Ball.Upper(value - finer) + 1, Target(state.Digits));
            return new Ball(value, error, BallFlags.Opaque | BallFlags.Unproved);
        }
        finally
        {
            RationalMath.Headroom = before;
        }
    }
}
