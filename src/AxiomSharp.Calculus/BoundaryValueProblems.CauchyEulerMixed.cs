using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// $(x^\alpha y')' + cx^{\alpha-2}y + \lambda x^{\alpha-2}y = 0$ on $[a, b]$, $0 \lt a \lt b$, with one Dirichlet and one Neumann end and
    /// $\alpha \ne 1$: the eigenvalues solve a transcendental equation and are enclosed to <paramref name="digits"/> digits.
    /// </summary>
    /// <remarks>
    /// <para>With $L = \ln(b/a)$, $h = \frac{\alpha-1}2$ and $\mu = hL$ (Dirichlet at $a$) or $\mu = -hL$ (Neumann at $a$) the eigenvalues are
    /// $\lambda = (\theta/L)^2 + h^2 - c$ with $\theta\cos\theta = \mu\sin\theta$. Since $\theta\cot\theta$ decreases strictly on each
    /// $(n\pi, (n+1)\pi)$, there is exactly one root in each such interval for $n \ge 1$, and one in $(0, \pi)$ if $\mu \lt 1$. If
    /// $\mu \gt 1$, the lowest eigenvalue is $h^2 - c - (\sigma/L)^2$ with $\sigma\cosh\sigma = \mu\sinh\sigma$. ($\mu = 1$ is impossible: $L$ is
    /// transcendental.) Eigenfunctions: $(x/a)^{-h}\sin(k\ln(x/a))$ or $(x/a)^{-h}\sin(k\ln(b/x))$, with $\sinh$ for the lowest mode if
    /// $\mu \gt 1$.</para>
    /// <para>Each <see cref="ApproximateEigenpair.Eigenvalue"/> lies within <see cref="ApproximateEigenpair.ErrorBound"/> of the true
    /// eigenvalue; the eigenfunctions use the rational approximation <see cref="ApproximateEigenpair.Frequency"/> of $k$. The eigenvalue is
    /// $k^2 + h^2 - c$ for a mode with $\sin$ and $h^2 - c - k^2$ for the mode with $\sinh$.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The ends are of the same kind or $\alpha = 1$ (closed forms: the overload without digits).</exception>
    /// <exception cref="NotSupportedException">A root could not be separated at the working precision.</exception>
    public static RobinSpectrum SturmLiouvilleCauchyEuler(Expression x, Rational from, Rational to, BoundaryCondition left,
        BoundaryCondition right, Rational alpha, Rational c, int count, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        if (!from.IsPositive || to <= from)
        {
            throw new ArgumentException("The interval needs 0 < a < b.");
        }

        bool dirichletNeumann = left == BoundaryCondition.Dirichlet && right == BoundaryCondition.Neumann;
        if (alpha.IsOne || !(dirichletNeumann || (left == BoundaryCondition.Neumann && right == BoundaryCondition.Dirichlet)))
        {
            throw new ArgumentException("This overload is for one Dirichlet and one Neumann end with alpha != 1.");
        }

        var h = (alpha - 1) / 2;
        // near μ = 1 the lowest root is flat: the sign of the equation needs about twice the digits of |μ - 1| more
        int extra = 0;
        var rough = RationalMath.Ln(to / from, digits + 30);
        if (rough < Rational.Pow(10, -20))
        {
            throw new NotSupportedException("The interval is too short for the working precision.");
        }

        var gap = Rational.Abs(Rational.Abs(h) * rough - 1);
        while (extra < 2 * digits + 40 && gap < Rational.Pow(10, -extra / 2))
        {
            extra += 2;
        }

        // large roots (many terms, a short interval, large |μ|) need a finer relative width and as many more digits
        var largest = ((count + 1) * 4 / rough) + Rational.Abs(h);     // bounds k = θ/L
        int magnitude = 0;
        while (Rational.Pow(10, magnitude) < largest)
        {
            magnitude++;
        }

        extra += 2 * magnitude;
        int p = digits + 30 + extra;
        var error = Rational.Pow(10, -(digits + 15 + extra));
        var length = RationalMath.Ln(to / from, p);
        var (low, high) = (length - error, length + error);     // encloses L
        var mu = (dirichletNeumann ? h : -h) * length;
        var muError = Rational.Abs(h) * error;
        var pi = RationalMath.Pi(p);
        // relative width of θ = kL; the error of λ = k² is about 2k²·width
        var width = Rational.Pow(10, -(digits + 2 + (2 * magnitude)));

        // the sign of θ cos θ - μ sin θ (or σ cosh σ - μ sinh σ), certain for every μ in the enclosure
        int Sign(Rational at, bool hyperbolic)
        {
            Rational sin, cos;
            if (hyperbolic)
            {
                var e = RationalMath.Exp(at, p);
                (sin, cos) = ((e - 1 / e) / 2, (e + 1 / e) / 2);
            }
            else
            {
                (sin, cos) = RationalMath.SinCos(at, p);
            }

            var value = at * cos - mu * sin;
            var bound = muError * Rational.Abs(sin) + error * (Rational.Abs(at) + Rational.Abs(mu) + 1) * (hyperbolic ? cos : 1);
            return Rational.Abs(value) <= bound
                ? throw new NotSupportedException("A root could not be separated; ask for more digits.")
                : value.IsNegative ? -1 : 1;
        }

        // an interval around the root, where the sign at the lower end is `below`
        (Rational, Rational) Bisect(Rational lo, Rational hi, int below, bool hyperbolic)
        {
            if (Sign(lo, hyperbolic) != below || Sign(hi, hyperbolic) != -below)
            {
                throw new NotSupportedException("A root lies too close to the end of its interval.");
            }

            while (hi - lo > width * lo)
            {
                var mid = Round((lo + hi) / 2, p);
                if (mid <= lo || mid >= hi)
                {
                    throw new NotSupportedException("A root could not be enclosed at the working precision; ask for more digits.");
                }

                if (Sign(mid, hyperbolic) == below)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return (lo, hi);
        }

        var xn = VariableNames.Of(x);
        var space = Expression.Variable(xn);
        var argument = dirichletNeumann ? Expression.Ln((space / C(from)).Tidy()) : Expression.Ln((C(to) / space).Tidy());
        var factor = Expression.Pow((space / C(from)).Tidy(), C(-h));
        var pairs = new List<ApproximateEigenpair>();
        var small = Rational.Pow(10, -6);
        bool below = Rational.Abs(mu - 1) > muError && mu < 1
            ? false
            : mu - muError > 1 ? true : throw new NotSupportedException("It cannot be decided whether mu exceeds 1.");

        void Add(Rational lo, Rational hi, bool hyperbolic)
        {
            var (a, b) = ((lo / high) * (lo / high), (hi / low) * (hi / low));
            var (min, max) = hyperbolic ? (h * h - c - b, h * h - c - a) : (a + h * h - c, b + h * h - c);
            var root = (lo + hi) / 2 / length;
            int places = digits + 6;
            while (root < Rational.Pow(10, -(places - digits - 3)))     // keep significant digits of a small root
            {
                places += 3;
            }

            var k = Round(root, places);
            var wave = (C(k) * argument).Tidy();
            var shape = factor * (hyperbolic ? Expression.Sinh(wave) : Expression.Sin(wave));
            pairs.Add(new ApproximateEigenpair(pairs.Count + 1, Round((min + max) / 2, digits + 6), (max - min) / 2 + Rational.Pow(10, -(digits + 5)),
                k, shape.Tidy(), hyperbolic));
        }

        if (below)
        {
            // σ coth σ = μ > 1 increases from 1 and exceeds σ, so 0 < σ < μ
            var start = small;
            while (start > (mu - 1) / 2)
            {
                start /= 10;
            }

            var (lo, hi) = Bisect(start, Round(mu + 1, p), -1, hyperbolic: true);
            Add(lo, hi, hyperbolic: true);
        }

        for (int n = below ? 1 : 0; pairs.Count < count; n++)
        {
            var first = small;
            while (n == 0 && first > (1 - mu) / 2)     // for μ just below 1 the root is about √(3(1 - μ))
            {
                first /= 10;
            }

            // the sign is (-1)^n just above nπ (for n = 0 because μ < 1) and (-1)^(n+1) just below (n+1)π
            int sign = n % 2 == 0 ? 1 : -1;
            var (lo, hi) = Bisect(n == 0 ? first : Round(n * pi + small, p), Round((n + 1) * pi - small, p), sign, hyperbolic: false);
            Add(lo, hi, hyperbolic: false);
        }

        var frequency = Expression.Variable("k");
        var theta = (frequency * Expression.Ln(C(to / from))).Tidy();
        var muExact = (C(dirichletNeumann ? h : -h) * Expression.Ln(C(to / from))).Tidy();
        var characteristic = (theta * Expression.Cos(theta) - muExact * Expression.Sin(theta)).Tidy();
        Steps.AddFormula("Eigenvalue equation for k", $"{characteristic.ToLatex()} = 0,\\quad \\lambda = k^2 + ({h * h - c})", "Cauchy-Euler, mixed ends");
        return new RobinSpectrum(characteristic, frequency, (Expression.Pow(frequency, C(2)) + C(h * h - c)).Tidy(), pairs);

        static Rational Round(Rational value, int places)
        {
            var scale = Rational.Pow(10, places);
            return Rational.Floor(value * scale) / scale;
        }
    }
}
