using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

public static partial class Interpolation
{
    private static Rational Smaller(Rational a, Rational b) => a <= b ? a : b;

    // the Taylor coefficients of an expression at one point, in rational interval arithmetic with outward rounding
    private static class PointJet
    {
        private const int Digits = 60;
        private const int Bits = 220;
        private static readonly Rational Unit = Rational.Pow(2, Bits);
        private static readonly Rational Slack = Rational.One / Rational.Pow(10, Digits);

        internal readonly record struct Ball(Rational Lo, Rational Hi)
        {
            internal static Ball Of(Rational v) => new(v, v);
            internal static Ball Rounded(Rational lo, Rational hi) => new(Rational.Floor(lo * Unit) / Unit, Rational.Ceiling(hi * Unit) / Unit);
            public static Ball operator +(Ball a, Ball b) => new(a.Lo + b.Lo, a.Hi + b.Hi);
            public static Ball operator -(Ball a) => new(-a.Hi, -a.Lo);
            public static Ball operator -(Ball a, Ball b) => a + -b;

            public static Ball operator *(Ball a, Ball b)
            {
                Rational p = a.Lo * b.Lo, q = a.Lo * b.Hi, r = a.Hi * b.Lo, s = a.Hi * b.Hi;
                return Rounded(Smaller(Smaller(p, q), Smaller(r, s)), Larger(Larger(p, q), Larger(r, s)));
            }

            internal Ball? Reciprocal() =>
                Lo.IsPositive || Hi.IsNegative ? Rounded(Rational.One / Hi, Rational.One / Lo) : null;
        }

        // null: a part of f that is not handled, or a point outside the domain of a part
        internal static Ball[]? Of(Expression e, string x, Rational at, int order)
        {
            switch (e)
            {
                case ConstantExpression c: return Constant(Ball.Of(c.Value), order);
                case VariableExpression v when v.Name == x:
                    var j = Constant(Ball.Of(at), order);
                    if (order > 0)
                    {
                        j[1] = Ball.Of(Rational.One);
                    }

                    return j;
                case NegateExpression n: return Of(n.Operand, x, at, order) is { } a ? Array.ConvertAll(a, v => -v) : null;
                case AddExpression s:
                    return Of(s.Left, x, at, order) is { } l && Of(s.Right, x, at, order) is { } r ? Sum(l, r) : null;
                case SubtractExpression s:
                    return Of(s.Left, x, at, order) is { } m && Of(s.Right, x, at, order) is { } q ? Sum(m, Array.ConvertAll(q, v => -v)) : null;
                case MultiplyExpression s:
                    return Of(s.Left, x, at, order) is { } u && Of(s.Right, x, at, order) is { } w ? Product(u, w) : null;
                case DivideExpression s:
                    return Of(s.Left, x, at, order) is { } top && Of(s.Right, x, at, order) is { } bottom && Inverse(bottom) is { } i
                        ? Product(top, i) : null;
                case PowerExpression p: return Power(p, x, at, order);
                case FunctionExpression f: return Function(f, x, at, order);
                default: return null;
            }
        }

        private static Ball[] Constant(Ball value, int order)
        {
            var r = new Ball[order + 1];
            Array.Fill(r, Ball.Of(Rational.Zero));
            r[0] = value;
            return r;
        }

        private static Ball[] Sum(Ball[] a, Ball[] b) => [.. a.Zip(b, (u, v) => u + v)];

        private static Ball[] Product(Ball[] a, Ball[] b)
        {
            var r = Constant(Ball.Of(Rational.Zero), a.Length - 1);
            for (int k = 0; k < r.Length; k++)
            {
                for (int i = 0; i <= k; i++)
                {
                    r[k] += a[i] * b[k - i];
                }
            }

            return r;
        }

        // sum of weight(j) u_j v_{k-j} over j = 1..top
        private static Ball Convolution(Ball[] u, Ball[] v, int k, int top, Func<int, Rational> weight)
        {
            var sum = Ball.Of(Rational.Zero);
            for (int j = 1; j <= top; j++)
            {
                sum += Ball.Of(weight(j)) * u[j] * v[k - j];
            }

            return sum;
        }

        private static Ball[]? Inverse(Ball[] u)
        {
            if (u[0].Reciprocal() is not { } first)
            {
                return null;
            }

            var r = Constant(first, u.Length - 1);
            for (int k = 1; k < u.Length; k++)
            {
                r[k] = -(first * Convolution(u, r, k, k, _ => Rational.One));
            }

            return r;
        }

        private static Ball[]? Power(PowerExpression p, string x, Rational at, int order)
        {
            if (p.Exponent is not ConstantExpression { Value: var e })
            {
                // b^g = exp(g ln b)
                return Of(p.Base, x, at, order) is { } b && Of(p.Exponent, x, at, order) is { } g && Ln(b) is { } ln
                    ? Exp(Product(g, ln)) : null;
            }

            if (Of(p.Base, x, at, order) is not { } u)
            {
                return null;
            }

            if (e.Denominator.IsOne)
            {
                if (Rational.Abs(e) > 1000)
                {
                    return null;
                }

                var result = Constant(Ball.Of(Rational.One), order);
                for (int n = Math.Abs((int)e.Numerator), bit = n == 0 ? 0 : 1 << int.Log2(n); bit > 0; bit >>= 1)
                {
                    result = Product(result, result);
                    if ((n & bit) != 0)
                    {
                        result = Product(result, u);
                    }
                }

                return e.IsNegative ? Inverse(result) : result;
            }

            if (!u[0].Lo.IsPositive || Rational.Abs(e) > 1000)
            {
                return null;
            }

            var q = (int)e.Denominator;
            var numerator = (int)e.Numerator;
            // the root is exact to 10^-Digits; its power is enclosed through the neighbours of the root
            var lo = RationalMath.Root(u[0].Lo, q, Digits) - Slack;
            var hi = RationalMath.Root(u[0].Hi, q, Digits) + Slack;
            if (!lo.IsPositive)
            {
                return null;
            }

            var (first, second) = (Rational.Pow(lo, numerator), Rational.Pow(hi, numerator));
            var v0 = Ball.Rounded(Smaller(first, second), Larger(first, second));
            var r = Constant(v0, order);
            var inverse = u[0].Reciprocal()!.Value;
            for (int k = 1; k <= order; k++)
            {
                int n = k;
                r[k] = Convolution(u, r, k, k, j => e * j - (n - j)) * inverse * Ball.Of(new Rational(1, k));
            }

            return r;
        }

        private static Ball? Monotone(Ball u, Func<Rational, Rational> f) => Ball.Rounded(f(u.Lo) - Slack, f(u.Hi) + Slack);

        private static Ball[] Integral(Ball value, Ball[] u, Ball[] outer)
        {
            var r = Constant(value, u.Length - 1);
            for (int k = 1; k < u.Length; k++)
            {
                r[k] = Convolution(u, outer, k, k, j => j) * Ball.Of(new Rational(1, k));
            }

            return r;
        }

        private static Ball[]? Exp(Ball[] u)
        {
            if (Larger(Rational.Abs(u[0].Lo), Rational.Abs(u[0].Hi)) > 1000)
            {
                return null;
            }

            var r = Constant(Monotone(u[0], v => RationalMath.Exp(v, Digits))!.Value, u.Length - 1);
            for (int k = 1; k < u.Length; k++)
            {
                r[k] = Convolution(u, r, k, k, j => j) * Ball.Of(new Rational(1, k));
            }

            return r;
        }

        private static Ball[]? Ln(Ball[] u)
        {
            if (!u[0].Lo.IsPositive)
            {
                return null;
            }

            var inverse = u[0].Reciprocal()!.Value;
            var r = Constant(Monotone(u[0], v => RationalMath.Ln(v, Digits))!.Value, u.Length - 1);
            for (int k = 1; k < u.Length; k++)
            {
                r[k] = (u[k] - Convolution(r, u, k, k - 1, j => j) * Ball.Of(new Rational(1, k))) * inverse;
            }

            return r;
        }

        private static (Ball[] Sin, Ball[] Cos)? SinCos(Ball[] u)
        {
            var (lo, width) = (u[0].Lo, u[0].Hi - u[0].Lo);
            if (Rational.Abs(lo) > 1000000)
            {
                return null;
            }

            // both functions are Lipschitz with constant 1
            Ball Around(Rational v) => Ball.Rounded(v - width - Slack, v + width + Slack);
            var s = Constant(Around(RationalMath.Sin(lo, Digits)), u.Length - 1);
            var c = Constant(Around(RationalMath.Cos(lo, Digits)), u.Length - 1);
            for (int k = 1; k < u.Length; k++)
            {
                s[k] = Convolution(u, c, k, k, j => j) * Ball.Of(new Rational(1, k));
                c[k] = -(Convolution(u, s, k, k, j => j) * Ball.Of(new Rational(1, k)));
            }

            return (s, c);
        }

        private static Ball[]? Function(FunctionExpression f, string x, Rational at, int order)
        {
            var name = f.FunctionName.ToLowerInvariant();
            if (name is "pi" or "e" && f.Argument.IsOne)
            {
                var v = name == "pi" ? RationalMath.Pi(Digits) : RationalMath.E(Digits);
                return Constant(Ball.Rounded(v - Slack, v + Slack), order);
            }

            if (Of(f.Argument, x, at, order) is not { } u)
            {
                return null;
            }

            switch (name)
            {
                case "exp": return Exp(u);
                case "ln" or "log": return Ln(u);
                case "sin": return SinCos(u)?.Sin;
                case "cos": return SinCos(u)?.Cos;
                case "tan":
                    return SinCos(u) is var (s, c) && Inverse(c) is { } ic ? Product(s, ic) : null;
                case "sqrt":
                    return Power(new PowerExpression(f.Argument, Expression.Constant(new Rational(1, 2))), x, at, order);
                case "sinh" or "cosh" or "tanh":
                    {
                        if (Exp(u) is not { } plus || Inverse(plus) is not { } minus)
                        {
                            return null;
                        }

                        var half = Constant(Ball.Of(new Rational(1, 2)), order);
                        var sinh = Product(half, Sum(plus, Array.ConvertAll(minus, v => -v)));
                        var cosh = Product(half, Sum(plus, minus));
                        return name == "sinh" ? sinh : name == "cosh" ? cosh : Inverse(cosh) is { } i ? Product(sinh, i) : null;
                    }

                case "arctan" or "atan":
                    {
                        var square = Sum(Constant(Ball.Of(Rational.One), order), Product(u, u));
                        return Inverse(square) is { } outer
                            ? Integral(Monotone(u[0], v => RationalMath.Atan(v, Digits))!.Value, u, outer)
                            : null;
                    }

                default: return null;
            }
        }
    }
}
