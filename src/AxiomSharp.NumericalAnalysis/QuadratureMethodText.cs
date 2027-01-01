using AxiomSharp.Calculus;

namespace AxiomSharp.NumericalAnalysis;

internal static class QuadratureMethodText
{
    public static string Describe(this QuadratureMethod method) => method switch
    {
        QuadratureMethod.Trapezoidal => "Trapezoidal",
        QuadratureMethod.Midpoint => "Midpoint",
        QuadratureMethod.Simpson => "Simpson",
        QuadratureMethod.SimpsonThreeEighths => "Simpson 3/8",
        QuadratureMethod.Romberg => "Romberg",
        QuadratureMethod.GaussianQuadrature => "Gauss-Legendre",
        QuadratureMethod.GaussKronrod => "Gauss-Kronrod",
        QuadratureMethod.ClenshawCurtis => "Clenshaw-Curtis",
        QuadratureMethod.AdaptiveSimpson => "Adaptive",
        QuadratureMethod.MonteCarlo => "Monte Carlo",
        QuadratureMethod.QuasiMonteCarlo => "Quasi-Monte Carlo (Halton)",
        QuadratureMethod.TanhSinh => "Tanh-sinh",
        QuadratureMethod.ExpSinh => "Exp-sinh",
        QuadratureMethod.SinhSinh => "Sinh-sinh",
        QuadratureMethod.None => "",
        _ => method.ToString(),
    };
}
