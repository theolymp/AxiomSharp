#nullable enable

using AxiomSharp.Core.Expressions;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Matrices and vectors directly on <see cref="Expression"/>: <c>Expression.Matrix([[1, 2], [3, 4]])</c>, <c>Expression.Vector(1, 2, 3)</c>.
/// </summary>
public static class ExpressionMatrices
{
    extension(Expression)
    {
        /// <summary>The matrix with the given rows: <c>Expression.Matrix([[1, 2], [3, 4]])</c>.</summary>
        public static Matrix Matrix(Matrix rows) => rows;

        /// <summary>The vector with the given components.</summary>
        public static Vector Vector(params Expression[] components) => new(components);

        /// <summary>The identity matrix $I_n$.</summary>
        public static Matrix IdentityMatrix(int size) => LinearAlgebra.Matrix.Identity(size);

        /// <summary>The zero matrix.</summary>
        public static Matrix ZeroMatrix(int rows, int columns) => LinearAlgebra.Matrix.Zero(rows, columns);

        /// <summary>The diagonal matrix with the given entries.</summary>
        public static Matrix DiagonalMatrix(params Expression[] diagonal) => LinearAlgebra.Matrix.Diagonal(diagonal);

        /// <summary>The zero vector.</summary>
        public static Vector ZeroVector(int dimension) => LinearAlgebra.Vector.Zero(dimension);

        /// <summary>The unit vector with a 1 at <paramref name="position"/> (see <c>Vector.Unit</c>).</summary>
        public static Vector UnitVector(int dimension, int position) => LinearAlgebra.Vector.Unit(dimension, position);
    }
}
