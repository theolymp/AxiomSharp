using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

using Poly = MultivariatePolynomial<Rational>;

/// <summary>A <see cref="ParameterField"/> in which the variable <c>i</c> is the imaginary unit and all other letters are real.</summary>
internal abstract class ComplexParameterField : ParameterField
{
    // a complex number with real parts in the field of the letters
    protected readonly record struct Pair(Ratio Re, Ratio Im)
    {
        public static Pair operator +(Pair a, Pair b) => new(a.Re + b.Re, a.Im + b.Im);
        public static Pair operator -(Pair a, Pair b) => new(a.Re - b.Re, a.Im - b.Im);
        public static Pair operator *(Pair a, Pair b) => new(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);
        public static Pair operator /(Pair a, Pair b)
        {
            if (b.Im.IsZero)
            {
                return new(a.Re / b.Re, a.Im / b.Re);
            }

            var n = b.Norm;
            return new((a.Re * b.Re + a.Im * b.Im) / n, (a.Im * b.Re - a.Re * b.Im) / n);
        }

        public Ratio Norm => Re * Re + Im * Im;
    }

    private int _i = -1;                                         // the ring variable of the imaginary unit, -1 without one

    protected ComplexParameterField(string x, Expression source) : base(x, source) { }

    protected new void Close()
    {
        if (_atoms.FirstOrDefault(t => t.Original is not VariableExpression && t.Original.DependsOn("i")).Original is { } bad)
        {
            throw new NotSupportedException($"The imaginary unit i must not occur inside {bad}.");
        }

        base.Close();
        int i = _atoms.FindIndex(t => t.Original is VariableExpression { Name: "i" });
        _i = i < 0 ? -1 : i + 1;
    }

    // where the roots and functions in the coefficients are defined
    protected List<Requirement> Definitions()
        => [.. _atoms.Where(t => t.Original is not VariableExpression).SelectMany(t => t.Original.DefinitionConditions()).DistinctBy(c => c.Condition)];

    protected bool Vanishes(Pair c) => Vanishes(c.Re) && Vanishes(c.Im);

    // denominators without the unknown must not be 0, also where the quotient cancels them
    protected void Denominators(Expression e, List<Requirement> needs)
    {
        var divisor = e switch
        {
            DivideExpression d => d.Right,
            PowerExpression { Exponent: ConstantExpression { Value.IsNegative: true } } p => p.Base,
            _ => null,
        };
        if (divisor is not null && !divisor.DependsOn(Lambda) && divisor.GetVariables().Count > 0)
        {
            AssumeNonZero(Complex(Parse(divisor).N), needs);
        }

        foreach (var c in e.GetChildren())
        {
            Denominators(c, needs);
        }
    }

    // adds the condition c != 0 and tells whether the letters leave it open
    protected bool AssumeNonZero(Pair c, List<Requirement> needs)
    {
        var size = Vanishes(c.Im) ? c.Re.N : Vanishes(c.Re) ? c.Im.N : c.Norm.N;
        int count = needs.Count;
        Need(needs, size, "denominator");

        return needs.Count > count;
    }

    // the coefficient of the k-th power of one variable
    protected Poly Part(Poly p, int variable, int k) => _ring.Create(p.Terms.Where(t => t.Monomial[variable] == k)
        .Select(t => (new Monomial([.. Enumerable.Range(0, t.Monomial.Count).Select(j => j == variable ? 0 : t.Monomial[j])]), t.Coefficient)));

    protected Pair Complex(Poly p)
    {
        if (_i < 0)
        {
            return new(new(p, _ring.One), new(_ring.Zero, _ring.One));
        }

        var parts = new[] { _ring.Zero, _ring.Zero };
        for (int k = 0; !p.IsZero && k <= p.DegreeIn(_i); k++)
        {
            parts[k % 2] = k % 4 < 2 ? parts[k % 2] + Part(p, _i, k) : parts[k % 2] - Part(p, _i, k);
        }

        return new(new(parts[0], _ring.One), new(parts[1], _ring.One));
    }

    // the coefficients of p(z0 + w), lowest first, by Horner's scheme
    protected Pair[] Shift(Poly p, Pair z0)
    {
        var c = Enumerable.Range(0, p.IsZero ? 0 : p.DegreeIn(0) + 1).Select(k => Complex(Coefficient(p, k))).ToArray();
        for (int low = 0; low < c.Length - 1; low++)
        {
            for (int k = c.Length - 2; k >= low; k--)
            {
                c[k] += c[k + 1] * z0;
            }
        }

        return c;
    }
}
