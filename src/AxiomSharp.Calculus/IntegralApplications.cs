using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Applications of integration.
/// Implements area, volume, arc length, surface area, and center of mass calculations
/// </summary>
public static class IntegralApplications
{
    /// <summary>Value of a definite integral used by the applications.</summary>
    /// <param name="Value">The value (exact or accurate to 30 digits when an antiderivative exists, otherwise adaptive Simpson).</param>
    /// <param name="IsExact">True if the fundamental theorem was used.</param>
    public sealed record DefiniteValue(Rational Value, bool IsExact);

    /// <summary>
    /// $\int_a^b f\,dx$: by the fundamental theorem when <see cref="Antiderivatives.TryIntegrate"/> finds an antiderivative
    /// (for $|g|$ the interval is split at the real zeros of $g$), otherwise by the adaptive Simpson rule.
    /// $\pi$ is the exact symbol <c>pi</c> (evaluated to 30 digits), not an approximation such as $22/7$.
    /// </summary>
    internal static DefiniteValue Definite(Expression integrand, string variable, Rational a, Rational b)
    {
        var ctx = EvaluationContext.Empty.WithDigits(30);
        Rational? Exact(Expression f, Rational lo, Rational hi)
        {
            var F = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(f, variable));
            if (F is null)
            {
                return null;
            }

            try { return F.Evaluate(ctx.With(variable, hi)) - F.Evaluate(ctx.With(variable, lo)); }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException) { return null; }
        }

        DefiniteIntegral.RequireContinuous(integrand, Expression.Variable(variable), a, b);
        var (coefficient, inner) = SplitAbs(integrand.Tidy());
        if (inner is not null)
        {
            var cuts = new List<Rational> { a };
            cuts.AddRange(RealRoots.Find(inner, variable, a, b).Where(r => r > a && r < b));
            cuts.Add(b);
            Rational sum = Rational.Zero;
            bool ok = true;
            for (int i = 0; i + 1 < cuts.Count && ok; i++)
            {
                var piece = Exact((coefficient * inner).Tidy(), cuts[i], cuts[i + 1]);
                if (piece is null)
                {
                    ok = false;
                }
                else
                {
                    sum += Rational.Abs(piece.Value);
                }
            }
            if (ok)
            {
                Steps.AddValue("Definite integral (split at the zeros inside |…|)", "I", sum);
                return new DefiniteValue(sum, true);
            }
        }
        else if (Exact(integrand, a, b) is { } v)
        {
            Steps.AddValue("Definite integral by the fundamental theorem", "I", v);
            return new DefiniteValue(v, true);
        }
        var numeric = NumericalIntegration.AdaptiveSimpsonsRule(integrand, variable, a, b).Value;
        Steps.AddValue("Definite integral by the adaptive Simpson rule", "I", numeric, approximate: true);
        return new DefiniteValue(numeric, false);
    }

    // c * |g|  ->  (c, g) with c ≥ 0 constant
    private static (Expression Coefficient, Expression? Inner) SplitAbs(Expression e)
    {
        if (e is FunctionExpression { FunctionName: KnownFunctions.Abs } f)
        {
            return (Expression.Constant(Rational.One), f.Argument);
        }

        if (e is MultiplyExpression { Left: var c, Right: FunctionExpression { FunctionName: KnownFunctions.Abs } g } && c.IsConstant)
        {
            return (c, g.Argument);
        }

        return (e, null);
    }

    /// <summary>
    /// Area calculations using integration
    /// </summary>
    public static class AreaCalculations
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational AreaUnderCurve(Expression f, VariableExpression variable, Rational a, Rational b, int subdivisions = 100)
            => SymbolIsolation.Run([f], variable, (e, name) => AreaUnderCurve(e[0], name, a, b, subdivisions), static (r, _, _) => r);

        /// <summary>
        /// Area between curve and x-axis: A = ∫[a,b] |f(x)| dx
        /// </summary>
        public static Rational AreaUnderCurve(Expression f, string variable, Rational a, Rational b, int subdivisions = 100)
        {
            var absF = Expression.Abs(f);
            var result = Definite(absF, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational AreaBetweenCurves(Expression f, Expression g, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f, g], variable, (e, name) => AreaBetweenCurves(e[0], e[1], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Area between two curves: A = ∫[a,b] |f(x) - g(x)| dx
        /// </summary>
        public static Rational AreaBetweenCurves(Expression f, Expression g, string variable, Rational a, Rational b)
        {
            var difference = f - g;
            var absDifference = Expression.Abs(difference);
            var result = Definite(absDifference, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ParametricArea(Expression x, Expression y, VariableExpression parameter, Rational t1, Rational t2)
            => SymbolIsolation.Run([x, y], parameter, (e, name) => ParametricArea(e[0], e[1], name, t1, t2), static (r, _, _) => r);

        /// <summary>
        /// Area in parametric form: A = ∫[t₁,t₂] |x'(t) · y(t)| dt
        /// </summary>
        public static Rational ParametricArea(Expression x, Expression y, string parameter, Rational t1, Rational t2)
        {
            var xPrime = x.Differentiate(parameter);
            var integrand = Expression.Abs(xPrime * y);
            var result = Definite(integrand, parameter, t1, t2);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational PolarArea(Expression r, VariableExpression angleVariable, Rational alpha, Rational beta)
            => SymbolIsolation.Run([r], angleVariable, (e, name) => PolarArea(e[0], name, alpha, beta), static (r, _, _) => r);

        /// <summary>
        /// Area in polar coordinates: A = (1/2) ∫[α,β] r²(φ) dφ
        /// </summary>
        public static Rational PolarArea(Expression r, string angleVariable, Rational alpha, Rational beta)
        {
            var integrand = r * r / Expression.Constant(new Rational(2));
            var result = Definite(integrand, angleVariable, alpha, beta);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational RegionArea(List<Expression> boundaries, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Distinct([.. boundaries], [variable], (e, v) => RegionArea([.. e], v[0].Name, a, b));

        /// <summary>
        /// Area of region bounded by multiple curves
        /// </summary>
        public static Rational RegionArea(List<Expression> boundaries, string variable, Rational a, Rational b)
        {
            if (boundaries.Count != 2)
            {
                throw new ArgumentException("Need exactly two boundary curves");
            }

            var upper = boundaries[0];
            var lower = boundaries[1];

            return AreaBetweenCurves(upper, lower, variable, a, b);
        }
    }

    /// <summary>
    /// Volume calculations using integration
    /// </summary>
    public static class VolumeCalculations
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational VolumeAroundXAxis(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => VolumeAroundXAxis(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Volume of revolution around x-axis: V = π ∫[a,b] [f(x)]² dx
        /// </summary>
        public static Rational VolumeAroundXAxis(Expression f, string variable, Rational a, Rational b)
        {
            var integrand = Expression.Pi * f * f;
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational VolumeAroundYAxis(Expression x, VariableExpression variable, Rational c, Rational d)
            => SymbolIsolation.Run([x], variable, (e, name) => VolumeAroundYAxis(e[0], name, c, d), static (r, _, _) => r);

        /// <summary>
        /// Volume of revolution around y-axis: V = π ∫[c,d] x²(y) dy
        /// where x = f⁻¹(y)
        /// </summary>
        public static Rational VolumeAroundYAxis(Expression x, string variable, Rational c, Rational d)
        {
            var integrand = Expression.Pi * x * x;
            var result = Definite(integrand, variable, c, d);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational DiskMethod(Expression radius, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([radius], variable, (e, name) => DiskMethod(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Volume using disk method: V = π ∫[a,b] [R(x)]² dx
        /// </summary>
        public static Rational DiskMethod(Expression radius, string variable, Rational a, Rational b)
        {
            return VolumeAroundXAxis(radius, variable, a, b);
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational WasherMethod(Expression outerRadius, Expression innerRadius, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([outerRadius, innerRadius], variable, (e, name) => WasherMethod(e[0], e[1], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Volume using washer method: V = π ∫[a,b] ([R(x)]² - [r(x)]²) dx
        /// </summary>
        public static Rational WasherMethod(Expression outerRadius, Expression innerRadius, string variable, Rational a, Rational b)
        {
            var integrand = Expression.Pi * (outerRadius * outerRadius - innerRadius * innerRadius);
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ShellMethod(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => ShellMethod(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Volume using shell method: V = 2π ∫[a,b] x · f(x) dx
        /// </summary>
        public static Rational ShellMethod(Expression f, string variable, Rational a, Rational b)
        {
            var x = Expression.Variable(variable);
            var integrand = 2 * Expression.Pi * x * f;
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational CrossSectionVolume(Expression crossSectionArea, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([crossSectionArea], variable, (e, name) => CrossSectionVolume(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Volume of solid with known cross-sections: V = ∫[a,b] A(x) dx
        /// </summary>
        public static Rational CrossSectionVolume(Expression crossSectionArea, string variable, Rational a, Rational b)
        {
            var result = Definite(crossSectionArea, variable, a, b);
            return result.Value;
        }
    }

    /// <summary>
    /// Arc length calculations
    /// </summary>
    public static class ArcLengthCalculations
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational CartesianArcLength(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => CartesianArcLength(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Arc length in Cartesian coordinates: s = ∫[a,b] √(1 + [f'(x)]²) dx
        /// </summary>
        public static Rational CartesianArcLength(Expression f, string variable, Rational a, Rational b)
        {
            var fPrime = f.Differentiate(variable);
            var integrand = Expression.Sqrt(Expression.Constant(Rational.One) + fPrime * fPrime);
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ParametricArcLength(Expression x, Expression y, VariableExpression parameter, Rational t1, Rational t2)
            => SymbolIsolation.Run([x, y], parameter, (e, name) => ParametricArcLength(e[0], e[1], name, t1, t2), static (r, _, _) => r);

        /// <summary>
        /// Arc length in parametric form: s = ∫[t₁,t₂] √([x'(t)]² + [y'(t)]²) dt
        /// </summary>
        public static Rational ParametricArcLength(Expression x, Expression y, string parameter, Rational t1, Rational t2)
        {
            var xPrime = x.Differentiate(parameter);
            var yPrime = y.Differentiate(parameter);
            var integrand = Expression.Sqrt(xPrime * xPrime + yPrime * yPrime);
            var result = Definite(integrand, parameter, t1, t2);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational PolarArcLength(Expression r, VariableExpression angleVariable, Rational alpha, Rational beta)
            => SymbolIsolation.Run([r], angleVariable, (e, name) => PolarArcLength(e[0], name, alpha, beta), static (r, _, _) => r);

        /// <summary>
        /// Arc length in polar coordinates: s = ∫[α,β] √(r² + [r'(φ)]²) dφ
        /// </summary>
        public static Rational PolarArcLength(Expression r, string angleVariable, Rational alpha, Rational beta)
        {
            var rPrime = r.Differentiate(angleVariable);
            var integrand = Expression.Sqrt(r * r + rPrime * rPrime);
            var result = Definite(integrand, angleVariable, alpha, beta);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ParametricArcLength3D(Expression x, Expression y, Expression z, VariableExpression parameter, Rational t1, Rational t2)
            => SymbolIsolation.Run([x, y, z], parameter, (e, name) => ParametricArcLength3D(e[0], e[1], e[2], name, t1, t2), static (r, _, _) => r);

        /// <summary>
        /// Arc length for 3D parametric curves: s = ∫[t₁,t₂] √([x'(t)]² + [y'(t)]² + [z'(t)]²) dt
        /// </summary>
        public static Rational ParametricArcLength3D(Expression x, Expression y, Expression z, string parameter, Rational t1, Rational t2)
        {
            var xPrime = x.Differentiate(parameter);
            var yPrime = y.Differentiate(parameter);
            var zPrime = z.Differentiate(parameter);
            var integrand = Expression.Sqrt(xPrime * xPrime + yPrime * yPrime + zPrime * zPrime);
            var result = Definite(integrand, parameter, t1, t2);
            return result.Value;
        }
    }

    /// <summary>
    /// Surface area calculations
    /// </summary>
    public static class SurfaceAreaCalculations
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational SurfaceAreaAroundXAxis(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => SurfaceAreaAroundXAxis(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Surface area of revolution around x-axis: S = 2π ∫[a,b] |f(x)| √(1 + [f'(x)]²) dx
        /// </summary>
        public static Rational SurfaceAreaAroundXAxis(Expression f, string variable, Rational a, Rational b)
        {
            var fPrime = f.Differentiate(variable);
            var integrand = 2 * Expression.Pi * Expression.Abs(f) *
                           Expression.Sqrt(Expression.Constant(Rational.One) + fPrime * fPrime);
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational SurfaceAreaAroundYAxis(Expression x, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([x], variable, (e, name) => SurfaceAreaAroundYAxis(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Surface area of revolution around y-axis: S = 2π ∫[a,b] |x| √(1 + [x'(y)]²) dy
        /// </summary>
        public static Rational SurfaceAreaAroundYAxis(Expression x, string variable, Rational a, Rational b)
        {
            var xPrime = x.Differentiate(variable);
            var integrand = 2 * Expression.Pi * Expression.Abs(x) *
                           Expression.Sqrt(Expression.Constant(Rational.One) + xPrime * xPrime);
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ParametricSurfaceArea(Expression x, Expression y, Expression r, VariableExpression parameter, Rational t1, Rational t2)
            => SymbolIsolation.Run([x, y, r], parameter, (e, name) => ParametricSurfaceArea(e[0], e[1], e[2], name, t1, t2), static (r, _, _) => r);

        /// <summary>
        /// Surface area in parametric form: S = 2π ∫[t₁,t₂] r(t) √([x'(t)]² + [y'(t)]²) dt
        /// where r(t) is the distance from axis of rotation
        /// </summary>
        public static Rational ParametricSurfaceArea(Expression x, Expression y, Expression r, string parameter, Rational t1, Rational t2)
        {
            var xPrime = x.Differentiate(parameter);
            var yPrime = y.Differentiate(parameter);
            var integrand = 2 * Expression.Pi * r *
                           Expression.Sqrt(xPrime * xPrime + yPrime * yPrime);
            var result = Definite(integrand, parameter, t1, t2);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ExplicitSurfaceArea(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => ExplicitSurfaceArea(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Surface area for explicit surface z = f(x,y) over region D
        /// S = ∬_D √(1 + (∂f/∂x)² + (∂f/∂y)²) dA
        /// Simplified to single variable for now
        /// </summary>
        public static Rational ExplicitSurfaceArea(Expression f, string variable, Rational a, Rational b)
        {
            var fPrime = f.Differentiate(variable);
            var integrand = Expression.Sqrt(Expression.Constant(Rational.One) + fPrime * fPrime);
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }
    }

    /// <summary>
    /// Center of mass and centroid calculations
    /// </summary>
    public static class CenterOfMass
    {
        /// <summary>
        /// Centroid of region under curve
        /// </summary>
        public class Centroid
        {
            /// <summary>$x$-coordinate $x_s$ of the centroid.</summary>
            public Rational X { get; set; }
            /// <summary>$y$-coordinate $y_s$ of the centroid.</summary>
            public Rational Y { get; set; }
            /// <summary>Area (or arc length) of the region the centroid belongs to.</summary>
            public Rational Area { get; set; }
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Centroid RegionCentroid(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Distinct(f, variable, (e, name) => RegionCentroid(e, name, a, b));

        /// <summary>
        /// Centroid of region bounded by curve and x-axis
        /// x̄ = (1/A) ∫[a,b] x · f(x) dx
        /// ȳ = (1/A) ∫[a,b] (1/2) [f(x)]² dx
        /// </summary>
        public static Centroid RegionCentroid(Expression f, string variable, Rational a, Rational b)
        {
            // Calculate area first
            var area = AreaCalculations.AreaUnderCurve(f, variable, a, b);

            if (area == Rational.Zero)
            {
                throw new ArgumentException("Region has zero area");
            }

            // Calculate x-coordinate of centroid
            var x = Expression.Variable(variable);
            var xMoment = x * f;
            var xCentroidResult = Definite(xMoment, variable, a, b);
            var xCentroid = xCentroidResult.Value / area;

            // Calculate y-coordinate of centroid
            var yMoment = f * f / Expression.Constant(new Rational(2));
            var yCentroidResult = Definite(yMoment, variable, a, b);
            var yCentroid = yCentroidResult.Value / area;

            return new Centroid
            {
                X = xCentroid,
                Y = yCentroid,
                Area = area
            };
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Centroid RegionCentroidBetweenCurves(Expression upper, Expression lower, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Distinct([upper, lower], [variable], (e, v) => RegionCentroidBetweenCurves(e[0], e[1], v[0].Name, a, b));

        /// <summary>
        /// Centroid of region between two curves
        /// </summary>
        public static Centroid RegionCentroidBetweenCurves(Expression upper, Expression lower, string variable, Rational a, Rational b)
        {
            var height = upper - lower;
            var area = AreaCalculations.AreaBetweenCurves(upper, lower, variable, a, b);

            if (area == Rational.Zero)
            {
                throw new ArgumentException("Region has zero area");
            }

            var x = Expression.Variable(variable);

            // x-coordinate: (1/A) ∫ x · h(x) dx
            var xMoment = x * height;
            var xCentroidResult = Definite(xMoment, variable, a, b);
            var xCentroid = xCentroidResult.Value / area;

            // y-coordinate: (1/2A) ∫ [f(x)]² - [g(x)]² dx
            var yMoment = (upper * upper - lower * lower) / Expression.Constant(new Rational(2));
            var yCentroidResult = Definite(yMoment, variable, a, b);
            var yCentroid = yCentroidResult.Value / area;

            return new Centroid
            {
                X = xCentroid,
                Y = yCentroid,
                Area = area
            };
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational CenterOfMass1D(Expression density, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([density], variable, (e, name) => CenterOfMass1D(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Center of mass for variable density ρ(x, y)
        /// Simplified to 1D for now: M = ∫[a,b] ρ(x) dx, x̄ = (1/M) ∫[a,b] x ρ(x) dx
        /// </summary>
        public static Rational CenterOfMass1D(Expression density, string variable, Rational a, Rational b)
        {
            // Total mass
            var massResult = Definite(density, variable, a, b);
            var totalMass = massResult.Value;

            if (totalMass == Rational.Zero)
            {
                throw new ArgumentException("Total mass is zero");
            }

            // First moment
            var x = Expression.Variable(variable);
            var moment = x * density;
            var momentResult = Definite(moment, variable, a, b);

            return momentResult.Value / totalMass;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Centroid ArcCentroid(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Distinct(f, variable, (e, name) => ArcCentroid(e, name, a, b));

        /// <summary>
        /// Centroid of arc (curve)
        /// </summary>
        public static Centroid ArcCentroid(Expression f, string variable, Rational a, Rational b)
        {
            var arcLength = ArcLengthCalculations.CartesianArcLength(f, variable, a, b);

            if (arcLength == Rational.Zero)
            {
                throw new ArgumentException("Arc has zero length");
            }

            var fPrime = f.Differentiate(variable);
            var dsElement = Expression.Sqrt(Expression.Constant(Rational.One) + fPrime * fPrime);

            var x = Expression.Variable(variable);

            // x-coordinate
            var xMoment = x * dsElement;
            var xResult = Definite(xMoment, variable, a, b);
            var xCentroid = xResult.Value / arcLength;

            // y-coordinate
            var yMoment = f * dsElement;
            var yResult = Definite(yMoment, variable, a, b);
            var yCentroid = yResult.Value / arcLength;

            return new Centroid
            {
                X = xCentroid,
                Y = yCentroid,
                Area = arcLength // Using area field to store arc length
            };
        }
    }

    /// <summary>
    /// Moment of inertia calculations
    /// </summary>
    public static class MomentOfInertia
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational SecondMomentAboutXAxis(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => SecondMomentAboutXAxis(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Second moment of area about x-axis: Ix = ∫∫ y² dA
        /// For region under curve: Ix = ∫[a,b] (1/3)[f(x)]³ dx
        /// </summary>
        public static Rational SecondMomentAboutXAxis(Expression f, string variable, Rational a, Rational b)
        {
            var integrand = f * f * f / Expression.Constant(new Rational(3));
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational SecondMomentAboutYAxis(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => SecondMomentAboutYAxis(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Second moment of area about y-axis: Iy = ∫∫ x² dA
        /// For region under curve: Iy = ∫[a,b] x² f(x) dx
        /// </summary>
        public static Rational SecondMomentAboutYAxis(Expression f, string variable, Rational a, Rational b)
        {
            var x = Expression.Variable(variable);
            var integrand = x * x * f;
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational PolarMomentOfInertia(Expression f, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([f], variable, (e, name) => PolarMomentOfInertia(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Polar moment of inertia: I₀ = Ix + Iy
        /// </summary>
        public static Rational PolarMomentOfInertia(Expression f, string variable, Rational a, Rational b)
        {
            var ix = SecondMomentAboutXAxis(f, variable, a, b);
            var iy = SecondMomentAboutYAxis(f, variable, a, b);
            return ix + iy;
        }

        /// <summary>
        /// Radius of gyration: r = √(I/A)
        /// </summary>
        public static Rational RadiusOfGyration(Rational momentOfInertia, Rational area)
        {
            if (area == Rational.Zero)
            {
                throw new ArgumentException("Area cannot be zero");
            }

            return Rational.Sqrt(momentOfInertia / area);
        }

        /// <summary>
        /// Parallel axis theorem: I = Ic + Ad²
        /// where Ic is moment about centroidal axis, A is area, d is distance between axes
        /// </summary>
        public static Rational ParallelAxisTheorem(Rational centroidalMoment, Rational area, Rational distance)
        {
            return centroidalMoment + area * distance * distance;
        }
    }

    /// <summary>
    /// Work and energy calculations using integration
    /// </summary>
    public static class WorkAndEnergy
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational WorkByVariableForce(Expression force, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([force], variable, (e, name) => WorkByVariableForce(e[0], name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Work done by variable force: W = ∫[a,b] F(x) dx
        /// </summary>
        public static Rational WorkByVariableForce(Expression force, string variable, Rational a, Rational b)
        {
            var result = Definite(force, variable, a, b);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational PumpingWork(Expression crossSectionArea, Expression liftingDistance, Rational density, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([crossSectionArea, liftingDistance], variable, (e, name) => PumpingWork(e[0], e[1], density, name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Work done in pumping liquid from tank
        /// W = ∫ (weight per unit volume) × (volume of slice) × (distance to pump) dx
        /// </summary>
        public static Rational PumpingWork(Expression crossSectionArea, Expression liftingDistance,
            Rational density, string variable, Rational a, Rational b)
        {
            var integrand = Expression.Constant(density) * crossSectionArea * liftingDistance;
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }

        /// <summary>
        /// Work done in stretching/compressing spring: W = ∫[0,x] kx dx = (1/2)kx²
        /// </summary>
        public static Rational SpringWork(Rational springConstant, Rational displacement)
        {
            return springConstant * displacement * displacement / new Rational(2);
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational HydrostaticForce(Expression width, Expression depth, Rational fluidDensity, VariableExpression variable, Rational a, Rational b)
            => SymbolIsolation.Run([width, depth], variable, (e, name) => HydrostaticForce(e[0], e[1], fluidDensity, name, a, b), static (r, _, _) => r);

        /// <summary>
        /// Hydrostatic pressure force on submerged surface
        /// F = ∫ ρg·h(y)·w(y) dy where h is depth, w is width at depth y
        /// </summary>
        public static Rational HydrostaticForce(Expression width, Expression depth,
            Rational fluidDensity, string variable, Rational a, Rational b)
        {
            var g = new Rational(98, 10); // Approximation of 9.8 m/s²
            var integrand = Expression.Constant(fluidDensity * g) * depth * width;
            var result = Definite(integrand, variable, a, b);
            return result.Value;
        }
    }

    /// <summary>
    /// Economic applications using integration
    /// </summary>
    public static class EconomicApplications
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ConsumerSurplus(Expression demandFunction, VariableExpression quantity, Rational equilibriumPrice, Rational equilibriumQuantity)
            => SymbolIsolation.Run([demandFunction], quantity, (e, name) => ConsumerSurplus(e[0], name, equilibriumPrice, equilibriumQuantity), static (r, _, _) => r);

        /// <summary>
        /// Consumer surplus: CS = ∫[0,q₀] [D(q) - p₀] dq
        /// where D(q) is demand function, p₀ is equilibrium price, q₀ is equilibrium quantity
        /// </summary>
        public static Rational ConsumerSurplus(Expression demandFunction, string quantity,
            Rational equilibriumPrice, Rational equilibriumQuantity)
        {
            var surplusFunction = demandFunction - Expression.Constant(equilibriumPrice);
            var result = Definite(surplusFunction, quantity, Rational.Zero, equilibriumQuantity);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational ProducerSurplus(Expression supplyFunction, VariableExpression quantity, Rational equilibriumPrice, Rational equilibriumQuantity)
            => SymbolIsolation.Run([supplyFunction], quantity, (e, name) => ProducerSurplus(e[0], name, equilibriumPrice, equilibriumQuantity), static (r, _, _) => r);

        /// <summary>
        /// Producer surplus: PS = ∫[0,q₀] [p₀ - S(q)] dq
        /// where S(q) is supply function
        /// </summary>
        public static Rational ProducerSurplus(Expression supplyFunction, string quantity,
            Rational equilibriumPrice, Rational equilibriumQuantity)
        {
            var surplusFunction = Expression.Constant(equilibriumPrice) - supplyFunction;
            var result = Definite(surplusFunction, quantity, Rational.Zero, equilibriumQuantity);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational PresentValue(Expression revenueFunction, VariableExpression time, Rational interestRate, Rational timePeriod)
            => SymbolIsolation.Run([revenueFunction], time, (e, name) => PresentValue(e[0], name, interestRate, timePeriod), static (r, _, _) => r);

        /// <summary>
        /// Present value of continuous income stream: PV = ∫[0,T] R(t)e^(-rt) dt
        /// where R(t) is revenue function, r is interest rate, T is time period
        /// </summary>
        public static Rational PresentValue(Expression revenueFunction, string time,
            Rational interestRate, Rational timePeriod)
        {
            var t = Expression.Variable(time);
            var discountFactor = Expression.Exp(-Expression.Constant(interestRate) * t);
            var integrand = revenueFunction * discountFactor;
            var result = Definite(integrand, time, Rational.Zero, timePeriod);
            return result.Value;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Rational CapitalFormation(Expression investmentFunction, VariableExpression time, Rational timePeriod)
            => SymbolIsolation.Run([investmentFunction], time, (e, name) => CapitalFormation(e[0], name, timePeriod), static (r, _, _) => r);

        /// <summary>
        /// Capital formation (investment): K = ∫[0,T] I(t) dt
        /// where I(t) is investment function
        /// </summary>
        public static Rational CapitalFormation(Expression investmentFunction, string time, Rational timePeriod)
        {
            var result = Definite(investmentFunction, time, Rational.Zero, timePeriod);
            return result.Value;
        }
    }
}
