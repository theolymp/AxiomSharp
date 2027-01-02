namespace AxiomSharp.Circuits;

// x' = A x + b with two states, rational A and b: x(t) = Phi(t) x0 + g(t) in closed form
internal sealed class LinearPair
{
    public LinearPair(Rational a11, Rational a12, Rational a21, Rational a22, Rational b1, Rational b2)
    {
        (A11, A12, A21, A22, B1, B2) = (a11, a12, a21, a22, b1, b2);
        Determinant = a11 * a22 - a12 * a21;
        Half = (a11 + a22) / 2;
        Discriminant = Half * Half - Determinant;
        if (Determinant.IsZero && !(a11.IsZero && a12.IsZero && a21.IsZero))
        {
            throw new InvalidOperationException("Only a pure integrator in the first state may have no equilibrium.");
        }
    }

    public Rational A11 { get; }

    public Rational A12 { get; }

    public Rational A21 { get; }

    public Rational A22 { get; }

    public Rational B1 { get; }

    public Rational B2 { get; }

    public Rational Determinant { get; }

    public Rational Half { get; }

    // positive: two real exponents, negative: an oscillation, zero: a double exponent
    public Rational Discriminant { get; }

    public (Rational First, Rational Second) Equilibrium =>
        ((A12 * B2 - A22 * B1) / Determinant, (A21 * B1 - A11 * B2) / Determinant);

    public (Rational First, Rational Second) Derivative(Rational x1, Rational x2) =>
        (A11 * x1 + A12 * x2 + B1, A21 * x1 + A22 * x2 + B2);

    // the entries of Phi(t) and g(t) as expressions in the time t
    public Flow At(Expression t)
    {
        var zero = PowerNumbers.E(Rational.Zero);
        var one = PowerNumbers.E(Rational.One);
        if (Determinant.IsZero)
        {
            // the first state integrates b1, the second decays on its own (b2 = 0 or an offset)
            var decay = Expression.Exp(PowerNumbers.E(A22) * t);
            var offset = A22.IsZero ? PowerNumbers.E(B2) * t : PowerNumbers.E(B2 / A22) * (decay - one);
            return new(one, zero, zero, decay, PowerNumbers.E(B1) * t, offset);
        }

        Expression c, s;
        if (Discriminant.IsZero)
        {
            c = one;
            s = t;
        }
        else
        {
            var w = PowerNumbers.Sqrt(Rational.Abs(Discriminant));
            var angle = w * t;
            c = Discriminant.IsPositive ? Expression.Cosh(angle) : Expression.Cos(angle);
            s = (Discriminant.IsPositive ? Expression.Sinh(angle) : Expression.Sin(angle)) / w;
        }

        var envelope = Half.IsZero ? one : Expression.Exp(PowerNumbers.E(Half) * t);
        var p11 = envelope * (c + s * PowerNumbers.E(A11 - Half));
        var p12 = envelope * s * PowerNumbers.E(A12);
        var p21 = envelope * s * PowerNumbers.E(A21);
        var p22 = envelope * (c + s * PowerNumbers.E(A22 - Half));
        var (q1, q2) = Equilibrium;
        var g1 = PowerNumbers.E(q1) - p11 * PowerNumbers.E(q1) - p12 * PowerNumbers.E(q2);
        var g2 = PowerNumbers.E(q2) - p21 * PowerNumbers.E(q1) - p22 * PowerNumbers.E(q2);
        return new(p11, p12, p21, p22, g1, g2);
    }

    // the same flow rounded to numbers
    public NumberFlow At(Rational t, int digits)
    {
        if (Determinant.IsZero)
        {
            var decay = A22.IsZero ? Rational.One : RationalMath.Exp(A22 * t, digits);
            var offset = A22.IsZero ? B2 * t : B2 / A22 * (decay - 1);
            return new(1, 0, 0, decay, B1 * t, offset);
        }

        Rational c, s;
        if (Discriminant.IsZero)
        {
            (c, s) = (1, t);
        }
        else
        {
            var w = RationalMath.Sqrt(Rational.Abs(Discriminant), digits + 6);
            var angle = RationalMath.Round(w * t, digits + 6);
            if (Discriminant.IsPositive)
            {
                var up = RationalMath.Exp(angle, digits + 6);
                var down = RationalMath.Exp(-angle, digits + 6);
                (c, s) = ((up + down) / 2, (up - down) / (2 * w));
            }
            else
            {
                (c, s) = (RationalMath.Cos(angle, digits + 6), RationalMath.Sin(angle, digits + 6) / w);
            }
        }

        var envelope = Half.IsZero ? Rational.One : RationalMath.Exp(Half * t, digits + 6);
        Rational Round(Rational x) => RationalMath.Round(x, digits);
        var p11 = Round(envelope * (c + s * (A11 - Half)));
        var p12 = Round(envelope * s * A12);
        var p21 = Round(envelope * s * A21);
        var p22 = Round(envelope * (c + s * (A22 - Half)));
        var (q1, q2) = Equilibrium;
        return new(p11, p12, p21, p22, Round(q1 - p11 * q1 - p12 * q2), Round(q2 - p21 * q1 - p22 * q2));
    }

    internal readonly record struct Flow(Expression P11, Expression P12, Expression P21, Expression P22, Expression G1, Expression G2)
    {
        public (Expression First, Expression Second) Apply(Expression x1, Expression x2) =>
            x2.IsZero ? (P11 * x1 + G1, P21 * x1 + G2) : (P11 * x1 + P12 * x2 + G1, P21 * x1 + P22 * x2 + G2);
    }

    internal readonly record struct NumberFlow(Rational P11, Rational P12, Rational P21, Rational P22, Rational G1, Rational G2)
    {
        public (Rational First, Rational Second) Apply(Rational x1, Rational x2) =>
            (P11 * x1 + P12 * x2 + G1, P21 * x1 + P22 * x2 + G2);
    }
}
