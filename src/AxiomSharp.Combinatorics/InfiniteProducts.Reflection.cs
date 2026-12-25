using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class InfiniteProducts
{
    private const int MaxFactoredDegree = 16;

    // the gamma values of irrational and complex zeros: Rational * pi^PiExponent * prod Value^Exponent over Parts
    private sealed class Reflected
    {
        public Rational Rational { get; private set; } = Rational.One;

        public int PiExponent { get; private set; }

        public List<(Expression Value, int Exponent)> Parts { get; } = [];

        // rest has no rational roots; sign is -1 for zeros, whose gamma values divide, and 1 for poles
        public bool TryAdd(Poly rest, int sign, int from)
        {
            if (rest.Degree <= 0)
            {
                return true;
            }

            if (rest.Degree > MaxFactoredDegree)
            {
                return false;
            }

            foreach (var (factor, multiplicity) in PolynomialRoots.Factor(rest.Coefficients).Factors)
            {
                var f = factor.Scale(Rational.One / factor.LeadingCoefficient);
                if (!TryAddFactor(f, sign * multiplicity, from))
                {
                    return false;
                }
            }

            return true;
        }

        // The zeros of f are c +- s for the roots t = s^2 of G, where f(k) = G((k - c)^2). With x = m - c - s one has
        // Gamma(m - c - s) Gamma(m - c + s) = Gamma(N/2 + s) Gamma(N/2 - s), N = 2(m - c) an integer. Shifting both arguments
        // to N/2 in {0, 1/2} + 1 leaves the rational factors j^2 - t, whose product over the roots t is G(j^2).
        private bool TryAddFactor(Poly f, int exponent, int from)
        {
            if (f.Degree is not (2 or 4))
            {
                return false;
            }

            var centre = -f[f.Degree - 1] / f.Degree;
            if (!(2 * centre).IsInteger)
            {
                return false;
            }

            var shifted = Shift(f, centre);
            if (f.Degree == 4 && !(shifted[1].IsZero && shifted[3].IsZero))
            {
                return false;
            }

            var n = 2 * (from - centre);
            var h = Rational.Floor(n / 2);
            if (Rational.Abs(h) > MaxGammaShift)
            {
                return false;
            }

            bool odd = !(n / 2).IsInteger;
            var offset = odd ? new Rational(1, 2) : Rational.Zero;
            var g = f.Degree == 2 ? Polynomial.Of(shifted[0], Rational.One) : Polynomial.Of(shifted[0], shifted[2], Rational.One);

            // h >= 1 (odd: h >= 0): multiply by G(j^2) for j from offset (even: 1) to h - 1 + offset; otherwise divide
            int top = (int)h.Numerator;
            var product = Rational.One;
            if (top >= (odd ? 0 : 1))
            {
                for (int j = odd ? 0 : 1; j < top; j++)
                {
                    product *= g.Evaluate((j + offset) * (j + offset));
                }
            }
            else
            {
                for (int j = 0; j < (odd ? -top : 1 - top); j++)
                {
                    product /= g.Evaluate((j + offset) * (j + offset));
                }
            }

            Rational *= Rational.Pow(product, exponent);
            PiExponent += f.Degree / 2 * exponent;
            if (f.Degree == 2)
            {
                Trigonometric(Expression.Constant(-shifted[0]), shifted[0].IsNegative ? 1 : -1, odd, exponent);
                return true;
            }

            var (a, b) = (shifted[2], shifted[0]);
            var discriminant = a * a - 4 * b;
            if (discriminant.IsNegative)
            {
                ConjugatePair(a, b, odd, exponent);
                return true;
            }

            // two real roots t = (-a +- sqrt(d))/2 with the signs given by a and b
            var root = Expression.Sqrt(Expression.Constant(discriminant));
            foreach (int s in (int[])[1, -1])
            {
                var t = (Expression.Constant(-a) + s * root) / 2;
                var tSign = b.IsNegative ? s : a.IsNegative ? 1 : -1;
                Trigonometric(tSign > 0 ? t : -t, tSign, odd, exponent);
            }

            return true;
        }

        // Gamma(1/2 + s) Gamma(1/2 - s) = pi / cos(pi s) and Gamma(1 + s) Gamma(1 - s) = pi s / sin(pi s), s^2 = t;
        // square is |t| and pi is counted by the caller
        private void Trigonometric(Expression square, int tSign, bool odd, int exponent)
        {
            if (square is ConstantExpression { Value: var value })
            {
                square = Expression.Constant(Rational.Abs(value));
            }

            using (Steps.Suppress())
            {
                var r = Expression.Sqrt(square).Simplify();
                var angle = Expression.Pi * r;
                if (odd)
                {
                    Multiply(tSign > 0 ? Expression.Cos(angle) : Expression.Cosh(angle), -exponent);
                }
                else
                {
                    Multiply(r, exponent);
                    Multiply(tSign > 0 ? Expression.Sin(angle) : Expression.Sinh(angle), -exponent);
                }
            }
        }

        // t = -a/2 +- i sqrt(4b - a^2)/2 with |t| = sqrt(b) and s = u + i v
        private void ConjugatePair(Rational a, Rational b, bool odd, int exponent)
        {
            using (Steps.Suppress())
            {
                var modulus = Expression.Sqrt(Expression.Constant(b)).Simplify();
                var u = Expression.Sqrt((modulus - a / 2) / 2).Simplify();
                var v = Expression.Sqrt((modulus + a / 2) / 2).Simplify();
                var cosh = Expression.Cosh(2 * Expression.Pi * v);
                var cos = Expression.Cos(2 * Expression.Pi * u);
                Rational *= Rational.Pow(2, exponent);
                if (!odd)
                {
                    Multiply(modulus, exponent);
                }

                Multiply(odd ? cosh + cos : cosh - cos, -exponent);
            }
        }

        private void Multiply(Expression value, int exponent)
        {
            int i = Parts.FindIndex(p => Equals(p.Value, value));
            if (i < 0)
            {
                Parts.Add((value, exponent));
            }
            else if (Parts[i].Exponent + exponent == 0)
            {
                Parts.RemoveAt(i);
            }
            else
            {
                Parts[i] = (value, Parts[i].Exponent + exponent);
            }
        }

        // the coefficients of f(y + c)
        private static Poly Shift(Poly f, Rational c)
        {
            var result = Polynomial.Of(Rational.Zero);
            var linear = Polynomial.Of(c, Rational.One);
            for (int i = f.Degree; i >= 0; i--)
            {
                result = result * linear + Polynomial.Of(f[i]);
            }

            return result;
        }
    }
}
