using AxiomSharp.Units.Quantities;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Astronomy;

// Every decision is made with rational numbers: |r| = sqrt(r2) only appears in values a + b sqrt(r2), whose sign is exact.
internal static class ElementsFromState
{
    public static OrbitalElements Of(Expression muValue, Rational[] r, Rational[] v)
    {
        if (muValue is not ConstantExpression { Value: var mu })
        {
            throw new NotSupportedException("Elements need a rational gravitational parameter.");
        }

        var r2 = Dot(r, r);
        var v2 = Dot(v, v);
        var rv = Dot(r, v);
        var h = Cross(r, v);
        var h2 = Dot(h, h);
        var distance = Root(r2);

        // energy = v^2/2 - mu/|r|, so 2 |r| energy = v^2 sqrt(r2) - 2 mu
        var energySign = Sign(-2 * mu, v2, r2);
        var energy = (C(v2 / 2) - C(mu) / distance).Simplify();
        Steps.Add("specific energy ε = v²/2 − μ/|r|", energy, "conservation of energy");

        if (h2.IsZero)
        {
            var direction = new Vector([.. r.Select(x => (C(x) / distance).Simplify())]);
            var radial = (C(rv) / distance).Simplify();
            Steps.Add("r × v = 0: radial motion through the central body", radial, "degenerate case");
            var motion = energySign < 0 ? RadialMotion.Bound : energySign == 0 ? RadialMotion.Marginal : RadialMotion.Escaping;
            return new RadialElements(muValue, energy, motion, direction, distance, radial);
        }

        // eccentricity vector e = (v x h)/mu - r/|r|, e^2 = v^2 h^2/mu^2 - 2 h^2/(mu |r|) + 1
        var vh = Cross(v, h);
        var e2 = (C(v2 * h2 / (mu * mu) + 1) - C(2 * h2 / mu) / distance).Simplify();
        var circular = Sign(v2 * h2 / (mu * mu) + 1, -2 * h2 / (mu * r2), r2) == 0;
        var e = circular ? C(0) : Expression.Sqrt(e2).Simplify();
        var p = h2 / mu;
        var q = (C(p) / (1 + e)).Simplify();
        Orbit orbit = circular
            ? Orbit.Circle(muValue, distance)
            : energySign switch
            {
                < 0 => new EllipticOrbit(muValue, q, e, (-C(mu) / (2 * energy)).Simplify(), []).Decided(),
                0 => new ParabolicOrbit(muValue, C(p / 2), []).Decided(),
                _ => new HyperbolicOrbit(muValue, q, e, (-C(mu) / (2 * energy)).Simplify(), []).Decided(),
            };
        Steps.Add("semi-latus rectum p = h²/μ and eccentricity e from e = (v × h)/μ − r/|r|", e, "Laplace-Runge-Lenz vector");

        var length = Root(h2);
        var inPlane = h[0] * h[0] + h[1] * h[1];
        var equatorial = inPlane.IsZero;
        if (equatorial)
        {
            var sense = h[2] > 0 ? OrbitSense.Prograde : OrbitSense.Retrograde;
            var s = h[2] > 0 ? 1 : -1;
            if (circular)
            {
                return new CircularEquatorialElements(orbit, sense, Turn(C(s * r[1]), r[1].Numerator.Sign * s, C(r[0])));
            }

            // e_x = (v x h)_x/mu - x/|r|
            var ex = (C(vh[0] / mu) - C(r[0]) / distance).Simplify();
            var ey = (C(vh[1] / mu) - C(r[1]) / distance).Simplify();
            var longitude = Turn((s * ey).Simplify(), s * Sign(vh[1] / mu, -r[1] / r2, r2), ex);
            return new EquatorialElements(orbit, sense, longitude, TrueAnomaly());
        }

        var inclination = Fn.Atan2(Root(inPlane), C(h[2])).Simplify();
        Rational[] n = [-h[1], h[0], 0];
        var node = Turn(C(n[1]), n[1].Numerator.Sign, C(n[0]));
        var m = Cross(h, n);
        if (circular)
        {
            var u = Turn(C(Dot(m, r)), Dot(m, r).Numerator.Sign, (length * C(Dot(n, r))).Simplify());
            return new CircularInclinedElements(orbit, inclination, node, u);
        }

        // cos w ~ |h| n.e, sin w ~ m.e
        var y = (C(Dot(m, vh) / mu) - C(Dot(m, r)) / distance).Simplify();
        var x = (length * (C(Dot(n, vh) / mu) - C(Dot(n, r)) / distance)).Simplify();
        var argument = Turn(y, Sign(Dot(m, vh) / mu, -Dot(m, r) / r2, r2), x);
        return new InclinedElements(orbit, inclination, node, argument, TrueAnomaly());

        // e cos nu = p/|r| - 1, e sin nu = |h| (r.v)/(mu |r|)
        Expression TrueAnomaly()
            => Turn((length * C(rv / mu) / distance).Simplify(), rv.Numerator.Sign, (C(p) / distance - 1).Simplify());
    }

    // the angle of (x, y) in [0, 2 pi)
    private static Expression Turn(Expression y, int signY, Expression x)
    {
        var angle = Fn.Atan2(y, x).Simplify();
        return signY < 0 ? (angle + 2 * Expression.Pi).Simplify() : angle;
    }

    // the sign of a + b sqrt(c) for c > 0
    private static int Sign(Rational a, Rational b, Rational c)
    {
        int sa = a.Numerator.Sign, sb = b.Numerator.Sign;
        if (sb == 0 || sa == sb)
        {
            return sa;
        }

        if (sa == 0)
        {
            return sb;
        }

        var order = (a * a).CompareTo(b * b * c);
        return order > 0 ? sa : order < 0 ? sb : 0;
    }

    private static Expression C(Rational value) => Expression.Constant(value);

    private static Expression Root(Rational value) => Expression.Sqrt(C(value)).Simplify();

    private static Rational Dot(Rational[] a, Rational[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static Rational[] Cross(Rational[] a, Rational[] b)
        => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
}
