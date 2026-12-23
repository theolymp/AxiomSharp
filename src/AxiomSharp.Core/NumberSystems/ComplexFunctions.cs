#nullable enable

using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Modulus, argument, roots and elementary functions of complex numbers whose components have these functions themselves: <see cref="Real"/> (lazily exact) and
/// floating point. All functions are principal branches, with the argument in $(-\pi, \pi]$. For <see cref="Rational"/> components see
/// <see cref="ComplexOfRational"/> (rounded), or <c>z.Convert&lt;Real&gt;()</c> for exact results.
/// </summary>
public static class ComplexFunctions
{
    extension<T>(ComplexOf<T> z)
        where T : INumber<T>, IRootFunctions<T>, IExponentialFunctions<T>, ILogarithmicFunctions<T>, ITrigonometricFunctions<T>, IHyperbolicFunctions<T>
    {
        /// <summary>$|z| = \sqrt{a^2 + b^2}$, for <see cref="Real"/> exact ($|3 + 4i| = 5$).</summary>
        public T Abs => T.Hypot(z.Re, z.Im);

        /// <summary>The principal argument in $(-\pi, \pi]$.</summary>
        /// <exception cref="ArgumentException">The number is 0.</exception>
        public T Arg
        {
            get
            {
                if (z.IsZero)
                {
                    throw new ArgumentException("The argument of 0 is undefined.");
                }

                T a = z.Re, b = z.Im, half = T.Pi / T.CreateChecked(2);
                if (T.IsZero(a))
                {
                    return T.IsNegative(b) ? -half : half;
                }

                T t = T.Atan(b / a);
                if (!T.IsNegative(a))
                {
                    return t;
                }

                return T.IsNegative(b) && !T.IsZero(b) ? t - T.Pi : t + T.Pi;
            }
        }

        /// <summary>$(|z|, \arg z)$.</summary>
        public (T Abs, T Arg) ToPolar() => (z.Abs, z.Arg);

        /// <summary>All $n$ solutions of $w^n = z$, the principal one first, then counter-clockwise (only $0$ for $z = 0$).</summary>
        public ComplexOf<T>[] Roots(int n)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
            if (z.IsZero)
            {
                return [z];
            }

            var first = n == 1 ? z : n == 2 ? ComplexOf<T>.Sqrt(z) : ComplexOf<T>.FromPolar(T.RootN(z.Abs, n), z.Arg / T.CreateChecked(n));
            return [.. ComplexOf<T>.RootsOfUnity(n).Select(w => first * w)];
        }
    }

    extension<T>(ComplexOf<T>)
        where T : INumber<T>, IRootFunctions<T>, IExponentialFunctions<T>, ILogarithmicFunctions<T>, ITrigonometricFunctions<T>, IHyperbolicFunctions<T>
    {
        /// <summary>$r e^{i\varphi} = r\cos\varphi + i\,r\sin\varphi$.</summary>
        public static ComplexOf<T> FromPolar(T abs, T arg) => new(abs * T.Cos(arg), abs * T.Sin(arg));

        /// <summary>The $n$ roots of unity $e^{2\pi i k/n}$, $k = 0, \dots, n-1$.</summary>
        public static ComplexOf<T>[] RootsOfUnity(int n)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
            var roots = new ComplexOf<T>[n];
            for (int k = 0; k < n; k++)
            {
                T turn = T.CreateChecked(2L * k) / T.CreateChecked(n);
                roots[k] = new(T.CosPi(turn), T.SinPi(turn));
            }
            return roots;
        }

        /// <summary>The principal square root: the one with a non-negative real part ($\sqrt{-1} = i$).</summary>
        public static ComplexOf<T> Sqrt(ComplexOf<T> z)
        {
            if (z.IsZero)
            {
                return z;
            }
            // the larger of the two parts first, so that nothing cancels: w = u + iv with u^2 - v^2 = a, 2uv = b
            T two = T.CreateChecked(2), s = T.Sqrt((z.Abs + T.Abs(z.Re)) / two);
            if (!T.IsNegative(z.Re))
            {
                return new(s, z.Im / (two * s));
            }

            return new(T.Abs(z.Im) / (two * s), T.IsNegative(z.Im) && !T.IsZero(z.Im) ? -s : s);
        }

        /// <summary>$e^{a+bi} = e^a(\cos b + i\sin b)$.</summary>
        public static ComplexOf<T> Exp(ComplexOf<T> z) => ComplexOf<T>.FromPolar(T.Exp(z.Re), z.Im);

        /// <summary>The principal logarithm $\ln|z| + i\arg z$.</summary>
        /// <exception cref="ArgumentException">The number is 0.</exception>
        public static ComplexOf<T> Log(ComplexOf<T> z) => new(T.Log(z.Abs), z.Arg);

        /// <summary>$z^w = e^{w\ln z}$; $0^w = 0$ for $\operatorname{Re} w \gt 0$.</summary>
        /// <exception cref="ArgumentException">$0^w$ with $\operatorname{Re} w \le 0$.</exception>
        public static ComplexOf<T> Pow(ComplexOf<T> z, ComplexOf<T> w)
        {
            if (!z.IsZero)
            {
                return ComplexOf<T>.Exp(w * ComplexOf<T>.Log(z));
            }

            return w.Re > T.Zero ? z : throw new ArgumentException("0^w is undefined for Re(w) <= 0.");
        }

        /// <summary>$\sin(a+bi) = \sin a\cosh b + i\cos a\sinh b$.</summary>
        public static ComplexOf<T> Sin(ComplexOf<T> z) => new(T.Sin(z.Re) * T.Cosh(z.Im), T.Cos(z.Re) * T.Sinh(z.Im));

        /// <summary>$\cos(a+bi) = \cos a\cosh b - i\sin a\sinh b$.</summary>
        public static ComplexOf<T> Cos(ComplexOf<T> z) => new(T.Cos(z.Re) * T.Cosh(z.Im), -(T.Sin(z.Re) * T.Sinh(z.Im)));

        /// <summary>$\tan z = \sin z/\cos z$.</summary>
        public static ComplexOf<T> Tan(ComplexOf<T> z) => ComplexOf<T>.Sin(z) / ComplexOf<T>.Cos(z);

        /// <summary>$\sinh(a+bi) = \sinh a\cos b + i\cosh a\sin b$.</summary>
        public static ComplexOf<T> Sinh(ComplexOf<T> z) => new(T.Sinh(z.Re) * T.Cos(z.Im), T.Cosh(z.Re) * T.Sin(z.Im));

        /// <summary>$\cosh(a+bi) = \cosh a\cos b + i\sinh a\sin b$.</summary>
        public static ComplexOf<T> Cosh(ComplexOf<T> z) => new(T.Cosh(z.Re) * T.Cos(z.Im), T.Sinh(z.Re) * T.Sin(z.Im));

        /// <summary>$\tanh z = \sinh z/\cosh z$.</summary>
        public static ComplexOf<T> Tanh(ComplexOf<T> z) => ComplexOf<T>.Sinh(z) / ComplexOf<T>.Cosh(z);

        /// <summary>$\arcsin z = -i\ln\left(iz + \sqrt{1 - z^2}\right)$.</summary>
        public static ComplexOf<T> Asin(ComplexOf<T> z)
        {
            var w = ComplexOf<T>.Asinh(new(-z.Im, z.Re));       // arcsin z = -i arsinh(iz)
            return new(w.Im, -w.Re);
        }

        /// <summary>$\arccos z = \frac\pi2 - \arcsin z$.</summary>
        public static ComplexOf<T> Acos(ComplexOf<T> z) => new ComplexOf<T>(T.Pi / T.CreateChecked(2)) - ComplexOf<T>.Asin(z);

        /// <summary>$\arctan z = \frac i2\left(\ln(1 - iz) - \ln(1 + iz)\right)$, $z \ne \pm i$.</summary>
        public static ComplexOf<T> Atan(ComplexOf<T> z)
        {
            var w = ComplexOf<T>.Atanh(new(-z.Im, z.Re));       // arctan z = -i artanh(iz)
            return new(w.Im, -w.Re);
        }

        /// <summary>$\operatorname{arsinh} z = \ln\left(z + \sqrt{z^2 + 1}\right)$.</summary>
        public static ComplexOf<T> Asinh(ComplexOf<T> z) => ComplexOf<T>.Log(z + ComplexOf<T>.Sqrt(z * z + ComplexOf<T>.One));

        /// <summary>$\operatorname{arcosh} z = \ln\left(z + \sqrt{z + 1}\sqrt{z - 1}\right)$.</summary>
        public static ComplexOf<T> Acosh(ComplexOf<T> z)
            => ComplexOf<T>.Log(z + ComplexOf<T>.Sqrt(z + ComplexOf<T>.One) * ComplexOf<T>.Sqrt(z - ComplexOf<T>.One));

        /// <summary>$\operatorname{artanh} z = \frac12\left(\ln(1 + z) - \ln(1 - z)\right)$, $z \ne \pm 1$.</summary>
        public static ComplexOf<T> Atanh(ComplexOf<T> z)
            => (ComplexOf<T>.Log(ComplexOf<T>.One + z) - ComplexOf<T>.Log(ComplexOf<T>.One - z)) / new ComplexOf<T>(T.CreateChecked(2));
    }
}
