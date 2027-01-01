using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Multiple integration methods
/// Implements double and triple integrals with various coordinate systems
/// </summary>
public static class MultipleIntegration
{
    /// <summary>
    /// Integration result with error estimation
    /// </summary>
    public class MultipleIntegrationResult
    {
        /// <summary>Approximate value of the integral.</summary>
        public Rational Value { get; set; }
        /// <summary>Estimated error, if available.</summary>
        public Rational? ErrorEstimate { get; set; }
        /// <summary>Number of integrand evaluations.</summary>
        public int FunctionEvaluations { get; set; }
        /// <summary>Name of the method used.</summary>
        public QuadratureMethod Method { get; set; }

        /// <summary>The rule with its parameters as readable text.</summary>
        public string Description { get => _description ?? Method.ToString(); set => _description = value; }

        private string? _description;
        /// <summary><c>true</c> if the requested accuracy was reached.</summary>
        public bool Converged { get; set; } = true;
    }

    /// <summary>
    /// Double integral over rectangular region [a,b] × [c,d]
    /// ∫∫ f(x,y) dx dy
    /// </summary>
    public static MultipleIntegrationResult DoubleIntegralRectangular(
        MultivariableFunction f,
        Rational a, Rational b,
        Rational c, Rational d,
        int nx = 50, int ny = 50)
    {
        if (f.Dimension != 2)
        {
            throw new ArgumentException("Function must be two-dimensional for double integral");
        }

        var hx = (b - a) / new Rational(nx);
        var hy = (d - c) / new Rational(ny);
        var sum = Rational.Zero;
        var evaluations = 0;

        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < ny; j++)
            {
                var x = a + (new Rational(i) + new Rational(1, 2)) * hx;
                var y = c + (new Rational(j) + new Rational(1, 2)) * hy;

                sum += f.Evaluate(x, y);
                evaluations++;
            }
        }

        var result = hx * hy * sum;

        return new MultipleIntegrationResult
        {
            Value = result,
            FunctionEvaluations = evaluations,
            Method = QuadratureMethod.Rectangular,
            Description = $"Rectangular rule ({nx}×{ny})",
            ErrorEstimate = EstimateDoubleIntegralError(f, a, b, c, d, nx, ny)
        };
    }

    /// <summary>
    /// Double integral over general region using Monte Carlo method
    /// </summary>
    public static MultipleIntegrationResult DoubleIntegralMonteCarlo(
        MultivariableFunction f,
        Func<Rational, Rational, bool> regionTest,
        Rational xMin, Rational xMax,
        Rational yMin, Rational yMax,
        int sampleCount = 10000,
        int seed = 42)
    {
        var random = new Random(seed);
        var insideCount = 0;
        var sum = Rational.Zero;
        var totalArea = (xMax - xMin) * (yMax - yMin);

        for (int i = 0; i < sampleCount; i++)
        {
            var x = xMin + (xMax - xMin) * Rational.FromDouble(random.NextDouble());
            var y = yMin + (yMax - yMin) * Rational.FromDouble(random.NextDouble());

            if (regionTest(x, y))
            {
                sum += f.Evaluate(x, y);
                insideCount++;
            }
        }

        if (insideCount == 0)
        {
            return new MultipleIntegrationResult
            {
                Value = Rational.Zero,
                Method = QuadratureMethod.MonteCarlo,
                Description = "Monte Carlo (no points in region)",
                FunctionEvaluations = sampleCount,
                Converged = false
            };
        }

        var regionArea = totalArea * new Rational(insideCount) / new Rational(sampleCount);
        var average = sum / new Rational(insideCount);
        var result = regionArea * average;

        return new MultipleIntegrationResult
        {
            Value = result,
            FunctionEvaluations = sampleCount,
            Method = QuadratureMethod.MonteCarlo,
            Description = "Monte Carlo",
            ErrorEstimate = EstimateMonteCarloError(sum, insideCount, regionArea)
        };
    }

    /// <summary>
    /// Double integral in polar coordinates
    /// ∫∫ f(r cos θ, r sin θ) r dr dθ
    /// </summary>
    public static MultipleIntegrationResult DoubleIntegralPolar(
        MultivariableFunction f,
        Rational rMin, Rational rMax,
        Rational thetaMin, Rational thetaMax,
        int nr = 50, int ntheta = 50)
    {
        if (f.Dimension != 2)
        {
            throw new ArgumentException("Function must be two-dimensional");
        }

        var hr = (rMax - rMin) / new Rational(nr);
        var htheta = (thetaMax - thetaMin) / new Rational(ntheta);
        var sum = Rational.Zero;
        var evaluations = 0;

        for (int i = 0; i < nr; i++)
        {
            for (int j = 0; j < ntheta; j++)
            {
                var r = rMin + (new Rational(i) + new Rational(1, 2)) * hr;
                var theta = thetaMin + (new Rational(j) + new Rational(1, 2)) * htheta;

                // Convert to Cartesian coordinates
                var x = r * RationalTrigonometry.Cos(theta);
                var y = r * RationalTrigonometry.Sin(theta);

                // Jacobian for polar coordinates is r
                var jacobian = r;
                sum += f.Evaluate(x, y) * jacobian;
                evaluations++;
            }
        }

        var result = hr * htheta * sum;

        return new MultipleIntegrationResult
        {
            Value = result,
            FunctionEvaluations = evaluations,
            Method = QuadratureMethod.PolarCoordinates,
            Description = $"Polar coordinates ({nr}×{ntheta})",
            ErrorEstimate = null // Would need more sophisticated error estimation
        };
    }

    /// <summary>
    /// Triple integral over rectangular box [a,b] × [c,d] × [e,f]
    /// ∫∫∫ f(x,y,z) dx dy dz
    /// </summary>
    public static MultipleIntegrationResult TripleIntegralRectangular(
        MultivariableFunction f,
        Rational a, Rational b,
        Rational c, Rational d,
        Rational e, Rational fVal,
        int nx = 20, int ny = 20, int nz = 20)
    {
        if (f.Dimension != 3)
        {
            throw new ArgumentException("Function must be three-dimensional for triple integral");
        }

        var hx = (b - a) / new Rational(nx);
        var hy = (d - c) / new Rational(ny);
        var hz = (fVal - e) / new Rational(nz);
        var sum = Rational.Zero;
        var evaluations = 0;

        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < ny; j++)
            {
                for (int k = 0; k < nz; k++)
                {
                    var x = a + (new Rational(i) + new Rational(1, 2)) * hx;
                    var y = c + (new Rational(j) + new Rational(1, 2)) * hy;
                    var z = e + (new Rational(k) + new Rational(1, 2)) * hz;

                    sum += f.Evaluate(x, y, z);
                    evaluations++;
                }
            }
        }

        var result = hx * hy * hz * sum;

        return new MultipleIntegrationResult
        {
            Value = result,
            FunctionEvaluations = evaluations,
            Method = QuadratureMethod.Rectangular,
            Description = $"Rectangular rule ({nx}×{ny}×{nz})"
        };
    }

    /// <summary>
    /// Triple integral in cylindrical coordinates (r, θ, z)
    /// ∫∫∫ f(r cos θ, r sin θ, z) r dr dθ dz
    /// </summary>
    public static MultipleIntegrationResult TripleIntegralCylindrical(
        MultivariableFunction f,
        Rational rMin, Rational rMax,
        Rational thetaMin, Rational thetaMax,
        Rational zMin, Rational zMax,
        int nr = 20, int ntheta = 20, int nz = 20)
    {
        if (f.Dimension != 3)
        {
            throw new ArgumentException("Function must be three-dimensional");
        }

        var hr = (rMax - rMin) / new Rational(nr);
        var htheta = (thetaMax - thetaMin) / new Rational(ntheta);
        var hz = (zMax - zMin) / new Rational(nz);
        var sum = Rational.Zero;
        var evaluations = 0;

        for (int i = 0; i < nr; i++)
        {
            for (int j = 0; j < ntheta; j++)
            {
                for (int k = 0; k < nz; k++)
                {
                    var r = rMin + (new Rational(i) + new Rational(1, 2)) * hr;
                    var theta = thetaMin + (new Rational(j) + new Rational(1, 2)) * htheta;
                    var z = zMin + (new Rational(k) + new Rational(1, 2)) * hz;

                    // Convert to Cartesian coordinates
                    var x = r * RationalTrigonometry.Cos(theta);
                    var y = r * RationalTrigonometry.Sin(theta);

                    // Jacobian for cylindrical coordinates is r
                    var jacobian = r;
                    sum += f.Evaluate(x, y, z) * jacobian;
                    evaluations++;
                }
            }
        }

        var result = hr * htheta * hz * sum;

        return new MultipleIntegrationResult
        {
            Value = result,
            FunctionEvaluations = evaluations,
            Method = QuadratureMethod.CylindricalCoordinates,
            Description = $"Cylindrical coordinates ({nr}×{ntheta}×{nz})"
        };
    }

    /// <summary>
    /// Triple integral in spherical coordinates (ρ, θ, φ)
    /// ∫∫∫ f(ρ sin φ cos θ, ρ sin φ sin θ, ρ cos φ) ρ² sin φ dρ dθ dφ
    /// </summary>
    public static MultipleIntegrationResult TripleIntegralSpherical(
        MultivariableFunction f,
        Rational rhoMin, Rational rhoMax,
        Rational thetaMin, Rational thetaMax,
        Rational phiMin, Rational phiMax,
        int nrho = 20, int ntheta = 20, int nphi = 20)
    {
        if (f.Dimension != 3)
        {
            throw new ArgumentException("Function must be three-dimensional");
        }

        var hrho = (rhoMax - rhoMin) / new Rational(nrho);
        var htheta = (thetaMax - thetaMin) / new Rational(ntheta);
        var hphi = (phiMax - phiMin) / new Rational(nphi);
        var sum = Rational.Zero;
        var evaluations = 0;

        for (int i = 0; i < nrho; i++)
        {
            for (int j = 0; j < ntheta; j++)
            {
                for (int k = 0; k < nphi; k++)
                {
                    var rho = rhoMin + (new Rational(i) + new Rational(1, 2)) * hrho;
                    var theta = thetaMin + (new Rational(j) + new Rational(1, 2)) * htheta;
                    var phi = phiMin + (new Rational(k) + new Rational(1, 2)) * hphi;

                    // Convert to Cartesian coordinates
                    var sinPhi = RationalTrigonometry.Sin(phi);
                    var cosPhi = RationalTrigonometry.Cos(phi);
                    var cosTheta = RationalTrigonometry.Cos(theta);
                    var sinTheta = RationalTrigonometry.Sin(theta);

                    var x = rho * sinPhi * cosTheta;
                    var y = rho * sinPhi * sinTheta;
                    var z = rho * cosPhi;

                    // Jacobian for spherical coordinates is ρ² sin φ
                    var jacobian = rho * rho * sinPhi;
                    sum += f.Evaluate(x, y, z) * jacobian;
                    evaluations++;
                }
            }
        }

        var result = hrho * htheta * hphi * sum;

        return new MultipleIntegrationResult
        {
            Value = result,
            FunctionEvaluations = evaluations,
            Method = QuadratureMethod.SphericalCoordinates,
            Description = $"Spherical coordinates ({nrho}×{ntheta}×{nphi})"
        };
    }

    /// <summary>
    /// Adaptive double integral using recursive subdivision
    /// </summary>
    public static MultipleIntegrationResult AdaptiveDoubleIntegral(
        MultivariableFunction f,
        Rational a, Rational b, Rational c, Rational d,
        Rational tolerance = default,
        int maxDepth = 10)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        var result = AdaptiveDoubleIntegralRecursive(f, a, b, c, d, tolerance, 0, maxDepth);

        return new MultipleIntegrationResult
        {
            Value = result.Value,
            FunctionEvaluations = result.Evaluations,
            Method = QuadratureMethod.AdaptiveRectangular,
            Description = "Adaptive rectangular",
            ErrorEstimate = tolerance,
            Converged = result.Converged
        };
    }

    /// <summary>
    /// Recursive helper for adaptive double integration
    /// </summary>
    private static (Rational Value, int Evaluations, bool Converged) AdaptiveDoubleIntegralRecursive(
        MultivariableFunction f,
        Rational a, Rational b, Rational c, Rational d,
        Rational tolerance, int depth, int maxDepth)
    {
        // Coarse approximation
        var coarse = DoubleIntegralRectangular(f, a, b, c, d, 2, 2);

        // Fine approximation  
        var fine = DoubleIntegralRectangular(f, a, b, c, d, 4, 4);

        var error = Rational.Abs(fine.Value - coarse.Value);
        var totalEvaluations = coarse.FunctionEvaluations + fine.FunctionEvaluations;

        if (error < tolerance || depth >= maxDepth)
        {
            return (fine.Value, totalEvaluations, depth < maxDepth);
        }

        // Subdivide region into 4 quadrants
        var midX = (a + b) / new Rational(2);
        var midY = (c + d) / new Rational(2);
        var subTolerance = tolerance / new Rational(4);

        var q1 = AdaptiveDoubleIntegralRecursive(f, a, midX, c, midY, subTolerance, depth + 1, maxDepth);
        var q2 = AdaptiveDoubleIntegralRecursive(f, midX, b, c, midY, subTolerance, depth + 1, maxDepth);
        var q3 = AdaptiveDoubleIntegralRecursive(f, a, midX, midY, d, subTolerance, depth + 1, maxDepth);
        var q4 = AdaptiveDoubleIntegralRecursive(f, midX, b, midY, d, subTolerance, depth + 1, maxDepth);

        var totalValue = q1.Value + q2.Value + q3.Value + q4.Value;
        var totalEvals = totalEvaluations + q1.Evaluations + q2.Evaluations + q3.Evaluations + q4.Evaluations;
        var converged = q1.Converged && q2.Converged && q3.Converged && q4.Converged;

        return (totalValue, totalEvals, converged);
    }

    /// <summary>
    /// Compute volume under surface z = f(x,y) over region D
    /// </summary>
    public static Rational ComputeVolume(MultivariableFunction f,
        Rational a, Rational b, Rational c, Rational d)
    {
        var result = DoubleIntegralRectangular(f, a, b, c, d, 100, 100);
        return result.Value;
    }

    /// <summary>
    /// Compute mass of lamina with density ρ(x,y)
    /// </summary>
    public static Rational ComputeMass(MultivariableFunction density,
        Func<Rational, Rational, bool> regionTest,
        Rational xMin, Rational xMax, Rational yMin, Rational yMax)
    {
        var result = DoubleIntegralMonteCarlo(density, regionTest, xMin, xMax, yMin, yMax, 50000);
        return result.Value;
    }

    /// <summary>
    /// Compute center of mass of lamina
    /// </summary>
    public static (Rational X, Rational Y) ComputeCenterOfMass(
        MultivariableFunction density,
        Func<Rational, Rational, bool> regionTest,
        Rational xMin, Rational xMax, Rational yMin, Rational yMax)
    {
        var mass = ComputeMass(density, regionTest, xMin, xMax, yMin, yMax);

        if (mass == Rational.Zero)
        {
            throw new ArgumentException("Mass is zero - cannot compute center of mass");
        }

        // Create moment functions
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var xMomentFunction = new MultivariableFunction(x * density.Expression, "x", "y");
        var yMomentFunction = new MultivariableFunction(y * density.Expression, "x", "y");

        var xMoment = DoubleIntegralMonteCarlo(xMomentFunction, regionTest, xMin, xMax, yMin, yMax, 50000);
        var yMoment = DoubleIntegralMonteCarlo(yMomentFunction, regionTest, xMin, xMax, yMin, yMax, 50000);

        return (xMoment.Value / mass, yMoment.Value / mass);
    }

    /// <summary>
    /// Estimate error for double integral (simplified)
    /// </summary>
    private static Rational? EstimateDoubleIntegralError(MultivariableFunction f,
        Rational a, Rational b, Rational c, Rational d, int nx, int ny)
    {
        try
        {
            // Simplified error estimation based on grid spacing
            var hx = (b - a) / new Rational(nx);
            var hy = (d - c) / new Rational(ny);
            var area = (b - a) * (d - c);

            // O(h²) error for rectangular rule
            return area * hx * hy / new Rational(12);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Estimate Monte Carlo integration error
    /// </summary>
    private static Rational? EstimateMonteCarloError(Rational sum, int sampleCount, Rational area)
    {
        if (sampleCount <= 1)
        {
            return null;
        }

        // Standard error estimate: σ/√n
        var mean = sum / new Rational(sampleCount);
        var errorFactor = area / Rational.Sqrt(new Rational(sampleCount));

        return errorFactor; // Simplified estimate
    }
}

/// <summary>
/// Rational trigonometry helper class for coordinate transformations
/// </summary>
internal static class RationalTrigonometry
{
    /// <summary>
    /// Approximate rational cosine using Taylor series
    /// </summary>
    public static Rational Cos(Rational x)
    {
        // Reduce to [-π, π] range (approximately)
        var twoPi = new Rational(44, 7); // 2π ≈ 44/7
        while (x > twoPi / new Rational(2))
        {
            x -= twoPi;
        }

        while (x < -twoPi / new Rational(2))
        {
            x += twoPi;
        }

        // Taylor series: cos(x) = 1 - x²/2! + x⁴/4! - x⁶/6! + ...
        var result = Rational.One;
        var term = Rational.One;
        var xSquared = x * x;

        for (int n = 1; n <= 10; n++) // 10 terms for reasonable accuracy
        {
            term = -term * xSquared / (new Rational(2 * n - 1) * new Rational(2 * n));
            result += term;
        }

        return result;
    }

    /// <summary>
    /// Approximate rational sine using Taylor series
    /// </summary>
    public static Rational Sin(Rational x)
    {
        // Reduce to [-π, π] range
        var twoPi = new Rational(44, 7);
        while (x > twoPi / new Rational(2))
        {
            x -= twoPi;
        }

        while (x < -twoPi / new Rational(2))
        {
            x += twoPi;
        }

        // Taylor series: sin(x) = x - x³/3! + x⁵/5! - x⁷/7! + ...
        var result = x;
        var term = x;
        var xSquared = x * x;

        for (int n = 1; n <= 10; n++)
        {
            term = -term * xSquared / (new Rational(2 * n) * new Rational(2 * n + 1));
            result += term;
        }

        return result;
    }
}
