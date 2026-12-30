using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Calculus;

/// <summary>A function together with its exact symbolic gradient, compiled into one floating-point function.</summary>
public static class CompiledGradient
{
    extension(Expression f)
    {
        /// <summary>
        /// Compiles the value and the partial derivatives with respect to the parameters, in this order, into one function
        /// with shared subexpressions: <c>var g = f.CompileWithGradient&lt;double&gt;(x, y); g.InvokeInto([1, 2], results)</c>.
        /// </summary>
        public CompiledFunction<T> CompileWithGradient<T>(params Expression[] parameters)
            where T : System.Numerics.INumber<T>
        {
            ArgumentNullException.ThrowIfNull(parameters);
            return CompiledFunction.Create<T>([f, .. parameters.Select(p => f.Differentiate(p))], parameters);
        }
    }
}
