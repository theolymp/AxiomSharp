namespace AxiomSharp.Earth;

// checks of measured values: numbers must have the right sign, letters pass
internal static class Inputs
{
    public static Expression Positive(Expression value, string name)
    {
        var simplified = value.Simplify();
        if (EarthMath.IsNumber(simplified) && simplified.Evaluate(60).Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(name, $"The {name} {simplified} must be positive.");
        }

        return simplified;
    }

    public static Expression NotNegative(Expression value, string name)
    {
        var simplified = value.Simplify();
        if (EarthMath.IsNumber(simplified) && simplified.Evaluate(60).Sign < 0)
        {
            throw new ArgumentOutOfRangeException(name, $"The {name} {simplified} must not be negative.");
        }

        return simplified;
    }

    public static Rational StandardGravity { get; } = new(980_665, 100_000);

    public static Expression Gravity(Si<Acceleration> gravity) =>
        Positive(gravity.ValueOrNull ?? EarthMath.Constant(StandardGravity), "gravity");

    public static Expression Number(int value) => EarthMath.Constant(new Rational(value));

    public static Expression GasConstant => EarthMath.Constant(PhysicalConstants.GasConstant);
}
