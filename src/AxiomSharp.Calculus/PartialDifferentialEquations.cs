using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Partial differential equation solver
/// Implements separation of variables and finite difference methods
/// </summary>
public static class PartialDifferentialEquations
{
    /// <summary>
    /// Classification of second-order PDEs
    /// </summary>
    public enum PDEType
    {
        Elliptic,    // Δ < 0 (e.g., Laplace equation)
        Parabolic,   // Δ = 0 (e.g., Heat equation)
        Hyperbolic,  // Δ > 0 (e.g., Wave equation)
        /// <summary>The type could not be determined (for example variable coefficients).</summary>
        Unknown
    }

    /// <summary>
    /// Represents a second-order linear PDE: Au_xx + Bu_xy + Cu_yy + Du_x + Eu_y + Fu = G
    /// </summary>
    public class SecondOrderPDE
    {
        /// <summary>Coefficient $A$ of $u_{xx}$.</summary>
        public Expression A { get; } // Coefficient of u_xx
        /// <summary>Coefficient $B$ of $u_{xy}$.</summary>
        public Expression B { get; } // Coefficient of u_xy
        /// <summary>Coefficient $C$ of $u_{yy}$.</summary>
        public Expression C { get; } // Coefficient of u_yy
        /// <summary>Coefficient $D$ of $u_x$.</summary>
        public Expression D { get; } // Coefficient of u_x
        /// <summary>Coefficient $E$ of $u_y$.</summary>
        public Expression E { get; } // Coefficient of u_y
        /// <summary>Coefficient $F$ of $u$.</summary>
        public Expression F { get; } // Coefficient of u
        /// <summary>Right-hand side $G$.</summary>
        public Expression G { get; } // Right-hand side

        /// <summary>Names of the two independent variables.</summary>
        public string[] Variables { get; }
        /// <summary>Name of the unknown function $u$.</summary>
        public string UnknownFunction { get; }

        /// <summary>
        /// The equation $a u_{xx} + b u_{xy} + c u_{yy} + d u_x + e u_y + f u = g$ in the two given variables:
        /// <c>new SecondOrderPDE(1, 0, -1, 0, 0, 0, 0, x, t)</c>.
        /// </summary>
        /// <exception cref="ArgumentException">Both variables have the same name.</exception>
        public SecondOrderPDE(Expression a, Expression b, Expression c, Expression d, Expression e, Expression f, Expression g,
            VariableExpression x, VariableExpression y, string unknown = "u")
            : this(a, b, c, d, e, f, g, Names(x, y), unknown)
        {
        }

        private static string[] Names(VariableExpression x, VariableExpression y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            return x.Name != y.Name
                ? [x.Name, y.Name]
                : throw new ArgumentException($"Two different variables are needed, not '{x.Name}' twice.", nameof(y));
        }

        /// <summary>Creates $A u_{xx} + B u_{xy} + C u_{yy} + D u_x + E u_y + F u = G$.</summary>
        public SecondOrderPDE(Expression a, Expression b, Expression c, Expression d, Expression e, Expression f, Expression g,
                            string[]? variables = null, string unknown = "u")
        {
            A = a ?? Expression.Constant(Rational.Zero);
            B = b ?? Expression.Constant(Rational.Zero);
            C = c ?? Expression.Constant(Rational.Zero);
            D = d ?? Expression.Constant(Rational.Zero);
            E = e ?? Expression.Constant(Rational.Zero);
            F = f ?? Expression.Constant(Rational.Zero);
            G = g ?? Expression.Constant(Rational.Zero);

            Variables = variables ?? new[] { "x", "y" };
            UnknownFunction = unknown;
        }

        /// <summary>
        /// Classifies the equation by the discriminant $\Delta = B^{2} - 4AC$: elliptic ($\Delta \lt 0$), parabolic ($\Delta = 0$),
        /// hyperbolic ($\Delta \gt 0$). Requires constant coefficients $A, B, C$; if one of them depends on the variables the
        /// type may change from point to point and <see cref="PDEType.Unknown"/> is returned (use <see cref="ClassifyAt"/>).
        /// </summary>
        public PDEType ClassifyPDE()
        {
            if (!A.IsConstant || !B.IsConstant || !C.IsConstant)
            {
                return PDEType.Unknown;
            }

            try
            {
                return Classify(A.Evaluate(EvaluationContext.Empty), B.Evaluate(EvaluationContext.Empty), C.Evaluate(EvaluationContext.Empty));
            }
            catch (Exception e) when (e is NotSupportedException or ArithmeticException or KeyNotFoundException)
            {
                return PDEType.Unknown;
            }
        }

        /// <summary>Classifies the equation at a point (variable coefficients), e.g. <c>pde.ClassifyAt(("x", 1), ("y", 0))</c>;
        /// the Tricomi equation $y\,u_{xx} + u_{yy} = 0$ is elliptic for $y \gt 0$ and hyperbolic for $y \lt 0$.</summary>
        public PDEType ClassifyAt(params ReadOnlySpan<Binding> point)
        {
            var ctx = EvaluationContext.Of(point);
            return Classify(A.Evaluate(ctx), B.Evaluate(ctx), C.Evaluate(ctx));
        }

        private static PDEType Classify(Rational a, Rational b, Rational c)
        {
            var discriminant = b * b - 4 * a * c;
            Steps.AddValue("Discriminant B^2 - 4AC", "\\Delta", discriminant);
            if (a.IsZero && b.IsZero && c.IsZero)
            {
                return PDEType.Unknown;   // first order
            }

            return discriminant < 0 ? PDEType.Elliptic : discriminant == 0 ? PDEType.Parabolic : PDEType.Hyperbolic;
        }
    }

    /// <summary>
    /// Standard PDEs factory
    /// </summary>
    public static class StandardPDEs
    {
        /// <summary>
        /// 2D Laplace equation: ∇²u = u_xx + u_yy = 0
        /// </summary>
        public static SecondOrderPDE LaplaceEquation2D()
        {
            var one = Expression.Constant(Rational.One);
            var zero = Expression.Constant(Rational.Zero);

            return new SecondOrderPDE(
                a: one,   // u_xx coefficient
                b: zero,  // u_xy coefficient
                c: one,   // u_yy coefficient
                d: zero,  // u_x coefficient
                e: zero,  // u_y coefficient
                f: zero,  // u coefficient
                g: zero   // RHS
            );
        }

        /// <summary>
        /// 2D Poisson equation: ∇²u = f(x,y)
        /// </summary>
        public static SecondOrderPDE PoissonEquation2D(Expression forcing)
        {
            var one = Expression.Constant(Rational.One);
            var zero = Expression.Constant(Rational.Zero);

            return new SecondOrderPDE(
                a: one,
                b: zero,
                c: one,
                d: zero,
                e: zero,
                f: zero,
                g: forcing
            );
        }

        /// <summary>
        /// Heat equation $u_t = \alpha^{2}u_{xx}$ in the two variables $(x, t)$, written as
        /// $u_{xx} - \frac{1}{\alpha^{2}}u_t = 0$: $A = 1$, $B = C = 0$, $E = -1/\alpha^{2}$, hence parabolic ($\Delta = 0$).
        /// </summary>
        /// <remarks>Earlier versions also set the coefficient of $u_{tt}$ and were therefore classified as elliptic.</remarks>
        public static SecondOrderPDE HeatEquation2D(Rational diffusivity)
        {
            var one = Expression.Constant(Rational.One);
            var zero = Expression.Constant(Rational.Zero);
            return new SecondOrderPDE(
                a: one,
                b: zero,
                c: zero,
                d: zero,
                e: Expression.Constant(-Rational.One / (diffusivity * diffusivity)),
                f: zero,
                g: zero,
                variables: new[] { "x", "t" }
            );
        }

        /// <summary>
        /// Wave equation $u_{tt} = c^{2}u_{xx}$ in the two variables $(x, t)$, written as $c^{2}u_{xx} - u_{tt} = 0$:
        /// $A = c^{2}$, $C = -1$, hence hyperbolic ($\Delta = 4c^{2} \gt 0$).
        /// </summary>
        /// <remarks>Earlier versions encoded $u_{tt}$ as the coefficient of $u$ and were classified as elliptic.</remarks>
        public static SecondOrderPDE WaveEquation2D(Rational waveSpeed)
        {
            var zero = Expression.Constant(Rational.Zero);
            return new SecondOrderPDE(
                a: Expression.Constant(waveSpeed * waveSpeed),
                b: zero,
                c: Expression.Constant(-Rational.One),
                d: zero,
                e: zero,
                f: zero,
                g: zero,
                variables: new[] { "x", "t" }
            );
        }
    }
}
