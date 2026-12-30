using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using SystemVector = System.Numerics.Vector;

namespace AxiomSharp.Calculus;

/// <summary>
/// Vector calculus operations
/// </summary>
public static class VectorCalculus
{
    /// <summary>
    /// Gradient of a scalar field: ∇f
    /// </summary>
    public static Vector Gradient(Expression scalarField, params VariableExpression[] variables)
    {
        var components = variables.Select(v =>
            DifferentialCalculus.PartialDerivative(scalarField, v)
        ).ToArray();

        return new Vector(components);
    }

    /// <summary>
    /// Divergence of a vector field: ∇·F
    /// </summary>
    public static Expression Divergence(Vector vectorField, params VariableExpression[] variables)
    {
        if (vectorField.Dimension != variables.Length)
        {
            throw new ArgumentException("Vector field dimension must match number of variables");
        }

        Expression result = Expression.Constant(Rational.Zero);

        for (int i = 0; i < vectorField.Dimension; i++)
        {
            result = result + DifferentialCalculus.PartialDerivative(vectorField[i], variables[i]);
        }

        return result;
    }

    /// <summary>
    /// Scalar curl of a plane field $F = (F_x, F_y)$: $\partial F_y/\partial x - \partial F_x/\partial y$ (the $z$-component of the
    /// curl of $(F_x, F_y, 0)$).
    /// </summary>
    public static Expression Curl(Vector vectorField, VariableExpression x, VariableExpression y)
    {
        if (vectorField.Dimension != 2)
        {
            throw new ArgumentException("The scalar curl is defined for 2D vector fields; use the overload with z in 3D.");
        }

        return (DifferentialCalculus.PartialDerivative(vectorField[1], x) - DifferentialCalculus.PartialDerivative(vectorField[0], y)).Tidy();
    }

    /// <summary>
    /// Curl of a vector field: ∇×F (in 3D)
    /// </summary>
    public static Vector Curl(Vector vectorField, VariableExpression x, VariableExpression y, VariableExpression z)
    {
        if (vectorField.Dimension != 3)
        {
            throw new ArgumentException("Curl is only defined for 3D vector fields");
        }

        var Fx = vectorField[0];
        var Fy = vectorField[1];
        var Fz = vectorField[2];

        // ∇×F = (∂Fz/∂y - ∂Fy/∂z, ∂Fx/∂z - ∂Fz/∂x, ∂Fy/∂x - ∂Fx/∂y)
        var components = new[]
        {
            DifferentialCalculus.PartialDerivative(Fz, y) - DifferentialCalculus.PartialDerivative(Fy, z),
            DifferentialCalculus.PartialDerivative(Fx, z) - DifferentialCalculus.PartialDerivative(Fz, x),
            DifferentialCalculus.PartialDerivative(Fy, x) - DifferentialCalculus.PartialDerivative(Fx, y)
        };

        return new Vector(components);
    }

    /// <summary>
    /// Laplacian of a scalar field: ∇²f = ∇·∇f
    /// </summary>
    public static Expression Laplacian(Expression scalarField, params VariableExpression[] variables)
    {
        Expression result = Expression.Constant(Rational.Zero);

        foreach (var v in variables)
        {
            var firstDerivative = DifferentialCalculus.PartialDerivative(scalarField, v);
            var secondDerivative = DifferentialCalculus.PartialDerivative(firstDerivative, v);
            result = result + secondDerivative;
        }

        return result;
    }

    /// <summary>
    /// Vector Laplacian: ∇²F
    /// </summary>
    public static Vector VectorLaplacian(Vector vectorField, params VariableExpression[] variables)
    {
        var components = new Expression[vectorField.Dimension];

        for (int i = 0; i < vectorField.Dimension; i++)
        {
            components[i] = Laplacian(vectorField[i], variables);
        }

        return new Vector(components);
    }

    /// <summary>
    /// Directional derivative of a scalar field: (∇f)·v̂
    /// </summary>
    public static Expression DirectionalDerivative(
        Expression scalarField,
        Vector direction,
        params VariableExpression[] variables)
    {
        if (direction.Dimension != variables.Length)
        {
            throw new ArgumentException("Direction dimension must match number of variables");
        }

        var grad = Gradient(scalarField, variables);
        return grad.DotProduct(direction);
    }

    /// <summary>
    /// Jacobian matrix of a vector field
    /// </summary>
    public static Matrix Jacobian(Vector vectorField, params VariableExpression[] variables)
    {
        var m = vectorField.Dimension;
        var n = variables.Length;
        var elements = new Expression[m, n];

        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                elements[i, j] = DifferentialCalculus.PartialDerivative(vectorField[i], variables[j]);
            }
        }

        return new Matrix(elements);
    }

    /// <summary>
    /// Hessian matrix of a scalar field
    /// </summary>
    public static Matrix Hessian(Expression scalarField, params VariableExpression[] variables)
    {
        var n = variables.Length;
        var elements = new Expression[n, n];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var firstPartial = DifferentialCalculus.PartialDerivative(scalarField, variables[i]);
                elements[i, j] = DifferentialCalculus.PartialDerivative(firstPartial, variables[j]);
            }
        }

        return new Matrix(elements);
    }

    /// <summary>
    /// Green's theorem in 2D
    /// ∮_C (P dx + Q dy) = ∬_D (∂Q/∂x - ∂P/∂y) dA
    /// </summary>
    public static class GreensTheorem
    {
        /// <summary>Integrand of the right-hand side of Green's theorem, $\partial Q/\partial x - \partial P/\partial y$; the integral itself is not evaluated.</summary>
        public static Expression LineIntegralToDoubleIntegral(
            Expression P,
            Expression Q,
            VariableExpression x,
            VariableExpression y)
        {
            var dQdx = DifferentialCalculus.PartialDerivative(Q, x);
            var dPdy = DifferentialCalculus.PartialDerivative(P, y);
            return dQdx - dPdy;
        }
    }

    /// <summary>
    /// Stokes' theorem
    /// ∮_C F·dr = ∬_S (∇×F)·n̂ dS
    /// </summary>
    public static class StokesTheorem
    {
        /// <summary>Integrand of Stokes' theorem: returns the curl $\nabla \times \mathbf{F}$ as a vector expression; the surface integral itself is not evaluated.</summary>
        public static Expression CirculationToFlux(
            Vector vectorField,
            VariableExpression x,
            VariableExpression y,
            VariableExpression z)
        {
            var curl = Curl(vectorField, x, y, z);
            // Returns the curl field - actual integration depends on surface
            return curl;
        }
    }

    /// <summary>
    /// Divergence theorem (Gauss's theorem)
    /// ∬_S F·n̂ dS = ∭_V (∇·F) dV
    /// </summary>
    public static class DivergenceTheorem
    {
        /// <summary>Integrand of Gauss's theorem: returns the divergence $\nabla \cdot \mathbf{F}$; the volume integral itself is not evaluated.</summary>
        public static Expression FluxToVolumeIntegral(
            Vector vectorField,
            params VariableExpression[] variables)
        {
            return Divergence(vectorField, variables);
        }
    }

    /// <summary>
    /// Coordinate transformations
    /// </summary>
    public static class CoordinateTransforms
    {
        /// <summary>
        /// Cartesian to cylindrical coordinates (r, θ, z)
        /// </summary>
        public static (Expression r, Expression theta, Expression z) CartesianToCylindrical(
            Expression x, Expression y, Expression z)
        {
            var r = new FunctionExpression(KnownFunctions.Sqrt, x * x + y * y);
            var theta = new MultiArgFunctionExpression("atan2", [y, x]);
            return (r, theta, z);
        }

        /// <summary>
        /// Cylindrical to Cartesian coordinates
        /// </summary>
        public static (Expression x, Expression y, Expression z) CylindricalToCartesian(
            Expression r, Expression theta, Expression z)
        {
            var x = r * new FunctionExpression(KnownFunctions.Cos, theta);
            var y = r * new FunctionExpression(KnownFunctions.Sin, theta);
            return (x, y, z);
        }

        /// <summary>
        /// Cartesian to spherical coordinates (r, θ, φ)
        /// </summary>
        public static (Expression r, Expression theta, Expression phi) CartesianToSpherical(
            Expression x, Expression y, Expression z)
        {
            var r = new FunctionExpression(KnownFunctions.Sqrt, x * x + y * y + z * z);
            var theta = new FunctionExpression(KnownFunctions.Acos, z / r);
            var phi = new MultiArgFunctionExpression("atan2", [y, x]);
            return (r, theta, phi);
        }

        /// <summary>
        /// Spherical to Cartesian coordinates
        /// </summary>
        public static (Expression x, Expression y, Expression z) SphericalToCartesian(
            Expression r, Expression theta, Expression phi)
        {
            var sinTheta = new FunctionExpression(KnownFunctions.Sin, theta);
            var cosTheta = new FunctionExpression(KnownFunctions.Cos, theta);
            var sinPhi = new FunctionExpression(KnownFunctions.Sin, phi);
            var cosPhi = new FunctionExpression(KnownFunctions.Cos, phi);

            var x = r * sinTheta * cosPhi;
            var y = r * sinTheta * sinPhi;
            var z = r * cosTheta;

            return (x, y, z);
        }

        /// <summary>
        /// Gradient in cylindrical coordinates
        /// </summary>
        public static Vector GradientCylindrical(
            Expression scalarField,
            VariableExpression r,
            VariableExpression theta,
            VariableExpression z)
        {
            var dFdr = DifferentialCalculus.PartialDerivative(scalarField, r);
            var dFdtheta = DifferentialCalculus.PartialDerivative(scalarField, theta) / r;
            var dFdz = DifferentialCalculus.PartialDerivative(scalarField, z);

            return new Vector(new[] { dFdr, dFdtheta, dFdz });
        }

        /// <summary>
        /// Gradient in spherical coordinates
        /// </summary>
        public static Vector GradientSpherical(
            Expression scalarField,
            VariableExpression r,
            VariableExpression theta,
            VariableExpression phi)
        {
            var dFdr = DifferentialCalculus.PartialDerivative(scalarField, r);
            var dFdtheta = DifferentialCalculus.PartialDerivative(scalarField, theta) / r;
            var sinTheta = new FunctionExpression(KnownFunctions.Sin, theta);
            var dFdphi = DifferentialCalculus.PartialDerivative(scalarField, phi) / (r * sinTheta);

            return new Vector(new[] { dFdr, dFdtheta, dFdphi });
        }

        /// <summary>
        /// Divergence in cylindrical coordinates
        /// </summary>
        public static Expression DivergenceCylindrical(
            Vector vectorField,
            VariableExpression r,
            VariableExpression theta,
            VariableExpression z)
        {
            if (vectorField.Dimension != 3)
            {
                throw new ArgumentException("Vector field must be 3D");
            }

            var Fr = vectorField[0];
            var Ftheta = vectorField[1];
            var Fz = vectorField[2];

            // ∇·F = (1/r)∂(rFr)/∂r + (1/r)∂Fθ/∂θ + ∂Fz/∂z
            var term1 = DifferentialCalculus.PartialDerivative(r * Fr, r) / r;
            var term2 = DifferentialCalculus.PartialDerivative(Ftheta, theta) / r;
            var term3 = DifferentialCalculus.PartialDerivative(Fz, z);

            return term1 + term2 + term3;
        }

        /// <summary>
        /// Divergence in spherical coordinates
        /// </summary>
        public static Expression DivergenceSpherical(
            Vector vectorField,
            VariableExpression r,
            VariableExpression theta,
            VariableExpression phi)
        {
            if (vectorField.Dimension != 3)
            {
                throw new ArgumentException("Vector field must be 3D");
            }

            var Fr = vectorField[0];
            var Ftheta = vectorField[1];
            var Fphi = vectorField[2];

            var sinTheta = new FunctionExpression(KnownFunctions.Sin, theta);

            // ∇·F = (1/r²)∂(r²Fr)/∂r + (1/r sinθ)∂(sinθ Fθ)/∂θ + (1/r sinθ)∂Fφ/∂φ
            var term1 = DifferentialCalculus.PartialDerivative(r * r * Fr, r) / (r * r);
            var term2 = DifferentialCalculus.PartialDerivative(sinTheta * Ftheta, theta) / (r * sinTheta);
            var term3 = DifferentialCalculus.PartialDerivative(Fphi, phi) / (r * sinTheta);

            return term1 + term2 + term3;
        }

        /// <summary>
        /// Laplacian in cylindrical coordinates
        /// </summary>
        public static Expression LaplacianCylindrical(
            Expression scalarField,
            VariableExpression r,
            VariableExpression theta,
            VariableExpression z)
        {
            // ∇²f = (1/r)∂/∂r(r ∂f/∂r) + (1/r²)∂²f/∂θ² + ∂²f/∂z²
            var dFdr = DifferentialCalculus.PartialDerivative(scalarField, r);
            var term1 = DifferentialCalculus.PartialDerivative(r * dFdr, r) / r;

            var d2Fdtheta2 = DifferentialCalculus.PartialDerivative(
                DifferentialCalculus.PartialDerivative(scalarField, theta), theta);
            var term2 = d2Fdtheta2 / (r * r);

            var d2Fdz2 = DifferentialCalculus.PartialDerivative(
                DifferentialCalculus.PartialDerivative(scalarField, z), z);

            return term1 + term2 + d2Fdz2;
        }

        /// <summary>
        /// Laplacian in spherical coordinates
        /// </summary>
        public static Expression LaplacianSpherical(
            Expression scalarField,
            VariableExpression r,
            VariableExpression theta,
            VariableExpression phi)
        {
            // ∇²f = (1/r²)∂/∂r(r² ∂f/∂r) + (1/r² sinθ)∂/∂θ(sinθ ∂f/∂θ) + (1/r² sin²θ)∂²f/∂φ²
            var sinTheta = new FunctionExpression(KnownFunctions.Sin, theta);

            var dFdr = DifferentialCalculus.PartialDerivative(scalarField, r);
            var term1 = DifferentialCalculus.PartialDerivative(r * r * dFdr, r) / (r * r);

            var dFdtheta = DifferentialCalculus.PartialDerivative(scalarField, theta);
            var term2 = DifferentialCalculus.PartialDerivative(sinTheta * dFdtheta, theta) / (r * r * sinTheta);

            var d2Fdphi2 = DifferentialCalculus.PartialDerivative(
                DifferentialCalculus.PartialDerivative(scalarField, phi), phi);
            var term3 = d2Fdphi2 / (r * r * sinTheta * sinTheta);

            return term1 + term2 + term3;
        }
    }
}
