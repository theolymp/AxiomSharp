#nullable enable

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Bessel functions of complex argument

    private const int MaxBesselOrder = 500;
    private const int MaxBesselArgument = 5000;

    // beyond this |z| the power series is too expensive: Hankel's expansion has to apply
    private const int MaxSeriesArgument = 1000;

    /// <summary>
    /// Bessel function of the first kind $J_\nu(z)$ for complex (rational) order $\nu$ and argument $z$, principal branch:
    /// for non-integer $\nu$ there is a cut along the negative real axis, and on the cut the value is the limit from
    /// $\operatorname{Im} z \gt 0$. Real and imaginary part have an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>.
    /// Example: <c>BesselJ(1.Over(2), ComplexOf&lt;Rational&gt;.I, 50)</c>.
    /// </summary>
    /// <remarks>Limits: $|\nu| \le 500$, $|z| \le 5000$ (beyond $|z| = 1000$ only where Hankel's expansion applies),
    /// $d \le 1000$.</remarks>
    /// <exception cref="ArgumentException">$z = 0$ and the function is not finite there.</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ BesselJ(CQ nu, CQ z, int digits = RationalMath.DefaultDigits) => Bessel(nu, z, digits, ComplexBessel.J);

    /// <summary>Bessel function of the second kind $Y_\nu(z)$, $z \ne 0$ (integer orders: the limit); branch, accuracy and limits
    /// as for <see cref="BesselJ(CQ, CQ, int)"/>.</summary>
    public static CQ BesselY(CQ nu, CQ z, int digits = RationalMath.DefaultDigits) => Bessel(nu, z, digits, ComplexBessel.Y);

    /// <summary>Modified Bessel function of the first kind $I_\nu(z)$; branch, accuracy and limits as for
    /// <see cref="BesselJ(CQ, CQ, int)"/>.</summary>
    public static CQ BesselI(CQ nu, CQ z, int digits = RationalMath.DefaultDigits) => Bessel(nu, z, digits, ComplexBessel.I);

    /// <summary>Modified Bessel function of the second kind $K_\nu(z)$, $z \ne 0$; branch, accuracy and limits as for
    /// <see cref="BesselJ(CQ, CQ, int)"/>.</summary>
    public static CQ BesselK(CQ nu, CQ z, int digits = RationalMath.DefaultDigits) => Bessel(nu, z, digits, ComplexBessel.K);

    private static CQ Bessel(CQ nu, CQ z, int digits, Func<PC, PC, int, PC> f)
    {
        PC order = Parts(nu), argument = Parts(z);
        CheckSize(order, MaxBesselOrder, "nu");
        CheckSize(argument, MaxBesselArgument, "z");
        bool large = argument.NormSquared > new Rational(MaxSeriesArgument * MaxSeriesArgument);
        if (large && order.NormSquared * order.NormSquared > 16 * argument.NormSquared)
        {
            throw new NotSupportedException($"For |z| > {MaxSeriesArgument} the order must satisfy |nu|^2 <= 4 |z|.");
        }

        return Certify(digits, w =>
        {
            if (large && argument.Magnitude < 1.2 * (w + 20) + order.Magnitude)
            {
                throw new NotSupportedException($"For |z| > {MaxSeriesArgument} the accuracy needed here is out of reach of Hankel's expansion.");
            }

            return f(order, argument, w);
        });
    }

    #endregion
}
