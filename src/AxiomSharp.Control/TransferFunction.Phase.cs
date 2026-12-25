#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    /// <summary>
    /// The continuous phase of $G(j\omega)$ at $\omega \ge 0$ (not at a zero or pole) to an error far below $\pi$, without any root:
    /// enough to choose the number of full turns. Same convention as <see cref="PhaseRadiansAt(double)"/>.
    /// </summary>
    private Rational PhaseEstimate(Rational omega)
    {
        var phase = PhaseEstimate(Numerator, omega) - PhaseEstimate(Denominator, omega);
        return Numerator.LeadingCoefficient.IsNegative ? phase - RationalMath.Pi(PhaseDigits) : phase;
    }

    private const int PhaseDigits = 20;

    /// <summary>
    /// The sum over the roots $r$ of $p$ of the continuous angle of $j\omega - r$. With $p = s^m g q$ and
    /// $g(s) = \gcd(p/s^m, p(-s)/(-s)^m)$, the roots of $g$ (even, it holds every root on the imaginary axis) add $\pi$ for
    /// each pair $r, -r$ off the axis and $\pi$ for each root $jb$ with $0 &lt; b &lt; \omega$; both numbers are Sturm counts.
    /// $q(j\omega) = R + jI$ has no zero, and its angle is $\pi(U - \operatorname{Ind}_0^\omega(I/R)) + \arctan(I/R)$ with the
    /// number $U$ of roots of $q$ in the right half plane and the Cauchy index, a difference of Sturm sign changes.
    /// </summary>
    private static Rational PhaseEstimate(Polynomial<Rational> p, Rational omega)
    {
        var pi = RationalMath.Pi(PhaseDigits);
        int m = 0;
        while (p[m].IsZero)
        {
            m++;
        }

        var rest = Polynomial<Rational>.Create(p.Domain, Enumerable.Range(0, p.Degree - m + 1).Select(k => p[m + k])).MakeMonic();
        var phase = omega.IsZero ? Rational.Zero : m * pi / 2;
        if (rest.IsConstant)
        {
            return phase;
        }

        var g = Routh.PairedPart(rest);
        if (!g.IsConstant)
        {
            // g(s) = h(s^2), and jb is a root for x = -b^2; repeating with gcd(h, h') counts with multiplicity
            var h = Polynomial<Rational>.Create(p.Domain, Enumerable.Range(0, g.Degree / 2 + 1).Select(k => g[2 * k]));
            var from = -(omega * omega);
            phase += h.Degree * pi;
            for (var d = h; d.Degree > 0;)
            {
                var (chain, last) = Routh.SturmChain(d, d.Derivative());
                int atZero = Routh.SignVariations(chain, x => x[0]);
                int negative = Routh.SignVariations(chain, x => x.Degree % 2 == 0 ? x.LeadingCoefficient : -x.LeadingCoefficient) - atZero;
                int passed = Routh.SignVariations(chain, x => x.Evaluate(from)) - atZero;
                phase += (passed - negative) * pi;
                d = last.MakeMonic();
            }
        }

        var q = rest / g;
        if (q.IsConstant)
        {
            return phase;
        }

        var (re, im) = Routh.OnImaginaryAxis(q);
        int right = (q.Degree - Routh.LeftMinusRight(re, im, q.Degree)) / 2;

        // turn q(jw) by 1 - jt (the angle -atan t), so that the new real part does not vanish at omega
        var t = Rational.Zero;
        while ((re.Evaluate(omega) + t * im.Evaluate(omega)).IsZero)
        {
            t += 1;
        }

        var (real, imaginary) = (re + im.Scale(t), im - re.Scale(t));
        var sturm = Routh.SturmChain(real, imaginary).Chain;
        int index = Routh.SignVariations(sturm, x => x[0]) - Routh.SignVariations(sturm, x => x.Evaluate(omega));
        return phase + (right - index) * pi
            + RationalMath.Atan(imaginary.Evaluate(omega) / real.Evaluate(omega), PhaseDigits)
            + RationalMath.Atan(t, PhaseDigits);
    }
}
