using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Values $u(x_i, y_j)$ of a finite-difference solution on a rectangular grid.</summary>
/// <param name="X">The nodes in $x$.</param>
/// <param name="Y">The nodes in $y$.</param>
/// <param name="Values">Row $j$ holds $u(x_i, y_j)$ for all $i$.</param>
public sealed partial record PlaneGridSolution(ImmutableArray<double> X, ImmutableArray<double> Y, ImmutableArray<ImmutableArray<double>> Values)
{
    /// <summary>$u(x, y)$ by bilinear interpolation between the grid values.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$(x, y)$ lies outside the rectangle.</exception>
    public double At(double x, double y)
    {
        var (i, s) = GridSolution.Cell(X, x, nameof(x));
        var (j, r) = GridSolution.Cell(Y, y, nameof(y));
        double Row(int j) => Values[j][i] + s * (Values[j][i + 1] - Values[j][i]);
        return Row(j) + r * (Row(j + 1) - Row(j));
    }
}

/// <summary>
/// Finite differences for elliptic equations $-\nabla\cdot(a\,\nabla u) + c\,u = f$ on a rectangle with $u = g$ on its boundary.
/// </summary>
/// <remarks>
/// <para>The flux $a\,u_x$ is taken between neighbouring nodes, with $a$ at the midpoint:
/// $\frac{1}{h^2}\left(a_{i+1/2}(u_{i+1} - u_i) - a_{i-1/2}(u_i - u_{i-1})\right)$, and the same in $y$ (the five-point stencil for $a = 1$).
/// The error is of order 2 in the mesh widths. For $a \gt 0$ and $c \ge 0$ the matrix is symmetric and positive definite, so the conjugate gradient method
/// solves the sparse system without storing a matrix; it stops when the residual has fallen by a factor $10^{-12}$.</para>
/// </remarks>
public static partial class EllipticEquations
{
    /// <summary>Solves $-\nabla\cdot(a\,\nabla u) + c\,u = f$ on $[x_0, x_1] \times [y_0, y_1]$ with $u = g$ on the boundary.</summary>
    /// <param name="x">The first variable.</param>
    /// <param name="y">The second variable.</param>
    /// <param name="xRange">The interval in $x$.</param>
    /// <param name="yRange">The interval in $y$.</param>
    /// <param name="boundary">$g(x, y)$, evaluated on the boundary nodes.</param>
    /// <param name="a">The coefficient $a(x, y) \gt 0$ (default 1).</param>
    /// <param name="c">The coefficient $c(x, y) \ge 0$ (default 0).</param>
    /// <param name="f">The right side (default 0).</param>
    /// <param name="cells">The number of cells per direction.</param>
    /// <exception cref="ArgumentException">A range is empty, $a \le 0$ or $c \lt 0$ at a grid point.</exception>
    public static PlaneGridSolution Solve(VariableExpression x, VariableExpression y, (Rational From, Rational To) xRange, (Rational From, Rational To) yRange,
        Expression boundary, Expression? a = null, Expression? c = null, Expression? f = null, int cells = 50)
    {
        ArgumentNullException.ThrowIfNull(boundary);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        if (xRange.To <= xRange.From || yRange.To <= yRange.From)
        {
            throw new ArgumentException("The rectangle must not be empty.");
        }

        int n = cells;
        var (hx, hy) = ((xRange.To - xRange.From) / n, (yRange.To - yRange.From) / n);
        var two = new Rational(2);
        var (ca, cc, cf, cg) = ((a ?? 1).Compile(x, y), (c ?? 0).Compile(x, y), (f ?? 0).Compile(x, y), boundary.Compile(x, y));
        // node (i, j) is at (x0 + i hx, y0 + j hy); half indices give the midpoints
        double At(CompiledExpression e, int i2, int j2) => e.Invoke(xRange.From + hx * i2 / two, yRange.From + hy * j2 / two).ToDouble();
        double A(int i2, int j2)
        {
            var v = At(ca, i2, j2);
            return v > 0 ? v : throw new ArgumentException($"The coefficient a must be positive; it is {v} at a grid point.", nameof(a));
        }
        double ix2 = 1 / (hx * hx).ToDouble(), iy2 = 1 / (hy * hy).ToDouble();
        var (east, west, north, south, diag, rhs) = (new double[n + 1, n + 1], new double[n + 1, n + 1], new double[n + 1, n + 1], new double[n + 1, n + 1], new double[n + 1, n + 1], new double[n + 1, n + 1]);
        var u = new double[n + 1, n + 1];
        for (int i = 0; i <= n; i++)
        {
            for (int j = 0; j <= n; j++)
            {
                if (i == 0 || j == 0 || i == n || j == n) { u[i, j] = At(cg, 2 * i, 2 * j); continue; }
                (east[i, j], west[i, j]) = (A(2 * i + 1, 2 * j) * ix2, A(2 * i - 1, 2 * j) * ix2);
                (north[i, j], south[i, j]) = (A(2 * i, 2 * j + 1) * iy2, A(2 * i, 2 * j - 1) * iy2);
                var cv = At(cc, 2 * i, 2 * j);
                if (cv < 0)
                {
                    throw new ArgumentException($"The coefficient c must not be negative; it is {cv} at a grid point.", nameof(c));
                }

                diag[i, j] = east[i, j] + west[i, j] + north[i, j] + south[i, j] + cv;
                rhs[i, j] = At(cf, 2 * i, 2 * j);
            }
        }
        // move the known boundary values to the right side
        for (int i = 1; i < n; i++)
        {
            for (int j = 1; j < n; j++)
            {
                if (i == 1)
                {
                    rhs[i, j] += west[i, j] * u[0, j];
                }

                if (i == n - 1)
                {
                    rhs[i, j] += east[i, j] * u[n, j];
                }

                if (j == 1)
                {
                    rhs[i, j] += south[i, j] * u[i, 0];
                }

                if (j == n - 1)
                {
                    rhs[i, j] += north[i, j] * u[i, n];
                }
            }
        }
        // A v on the interior nodes (v = 0 on the boundary)
        void Apply(double[,] v, double[,] r)
        {
            for (int i = 1; i < n; i++)
            {
                for (int j = 1; j < n; j++)
                {
                    r[i, j] = diag[i, j] * v[i, j] - (i < n - 1 ? east[i, j] * v[i + 1, j] : 0) - (i > 1 ? west[i, j] * v[i - 1, j] : 0)
                        - (j < n - 1 ? north[i, j] * v[i, j + 1] : 0) - (j > 1 ? south[i, j] * v[i, j - 1] : 0);
                }
            }
        }
        double Dot(double[,] p, double[,] q)
        {
            double s = 0;
            for (int i = 1; i < n; i++)
            {
                for (int j = 1; j < n; j++)
                {
                    s += p[i, j] * q[i, j];
                }
            }

            return s;
        }
        // conjugate gradients from v = 0
        var (v, res, dir, ad) = (new double[n + 1, n + 1], (double[,])rhs.Clone(), (double[,])rhs.Clone(), new double[n + 1, n + 1]);
        double rr = Dot(res, res), stop = rr * 1e-24;
        for (int it = 0; it < 10 * n * n && rr > stop; it++)
        {
            Apply(dir, ad);
            double alpha = rr / Dot(dir, ad);
            for (int i = 1; i < n; i++)
            {
                for (int j = 1; j < n; j++) { v[i, j] += alpha * dir[i, j]; res[i, j] -= alpha * ad[i, j]; }
            }

            double next = Dot(res, res);
            for (int i = 1; i < n; i++)
            {
                for (int j = 1; j < n; j++)
                {
                    dir[i, j] = res[i, j] + next / rr * dir[i, j];
                }
            }

            rr = next;
        }
        for (int i = 1; i < n; i++)
        {
            for (int j = 1; j < n; j++)
            {
                u[i, j] = v[i, j];
            }
        }

        return new PlaneGridSolution(
            [.. Enumerable.Range(0, n + 1).Select(i => (xRange.From + hx * i).ToDouble())],
            [.. Enumerable.Range(0, n + 1).Select(j => (yRange.From + hy * j).ToDouble())],
            [.. Enumerable.Range(0, n + 1).Select(j => Enumerable.Range(0, n + 1).Select(i => u[i, j]).ToImmutableArray())]);
    }
}
