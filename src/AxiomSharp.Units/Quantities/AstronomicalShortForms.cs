using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Short forms for the lengths and times of astronomy: <c>1.AstronomicalUnits()</c>, <c>4.LightYears()</c>, <c>2.JulianYears()</c>,
/// <c>10.Parsecs()</c>. The number types give the same quantities as in <see cref="QuantityShortForms"/>. The parsec has a factor
/// $\pi$, so it is a <see cref="Quantity"/> and no value of <see cref="LengthUnit"/>.
/// </summary>
public static class AstronomicalShortForms
{
    extension(int v)
    {
        /// <summary><c>v</c> astronomical units.</summary>
        public Length<double> AstronomicalUnits() => Length<double>.FromAstronomicalUnits((double)v);
        /// <summary><c>v</c> light years.</summary>
        public Length<double> LightYears() => Length<double>.FromLightYears((double)v);
        /// <summary><c>v</c> Julian years of 365.25 days.</summary>
        public Duration<double> JulianYears() => Duration<double>.FromJulianYears((double)v);
        /// <summary><c>v</c> parsecs as an exact <see cref="Quantity"/>: $648000/\pi$ astronomical units each.</summary>
        public Quantity Parsecs() => new(new Rational(v), PhysicalUnit.Parsec);
    }

    extension(long v)
    {
        /// <summary><c>v</c> astronomical units.</summary>
        public Length<double> AstronomicalUnits() => Length<double>.FromAstronomicalUnits((double)v);
        /// <summary><c>v</c> light years.</summary>
        public Length<double> LightYears() => Length<double>.FromLightYears((double)v);
        /// <summary><c>v</c> Julian years of 365.25 days.</summary>
        public Duration<double> JulianYears() => Duration<double>.FromJulianYears((double)v);
        /// <summary><c>v</c> parsecs as an exact <see cref="Quantity"/>: $648000/\pi$ astronomical units each.</summary>
        public Quantity Parsecs() => new(new Rational(v), PhysicalUnit.Parsec);
    }

    extension(double v)
    {
        /// <summary><c>v</c> astronomical units.</summary>
        public Length<double> AstronomicalUnits() => Length<double>.FromAstronomicalUnits(v);
        /// <summary><c>v</c> light years.</summary>
        public Length<double> LightYears() => Length<double>.FromLightYears(v);
        /// <summary><c>v</c> Julian years of 365.25 days.</summary>
        public Duration<double> JulianYears() => Duration<double>.FromJulianYears(v);
        /// <summary><c>v</c> parsecs as an exact <see cref="Quantity"/>: $648000/\pi$ astronomical units each.</summary>
        public Quantity Parsecs() => new(Rational.FromDouble(v), PhysicalUnit.Parsec);
    }

    extension(decimal v)
    {
        /// <summary><c>v</c> astronomical units.</summary>
        public Length<decimal> AstronomicalUnits() => Length<decimal>.FromAstronomicalUnits(v);
        /// <summary><c>v</c> light years.</summary>
        public Length<decimal> LightYears() => Length<decimal>.FromLightYears(v);
        /// <summary><c>v</c> Julian years of 365.25 days.</summary>
        public Duration<decimal> JulianYears() => Duration<decimal>.FromJulianYears(v);
        /// <summary><c>v</c> parsecs as an exact <see cref="Quantity"/>: $648000/\pi$ astronomical units each.</summary>
        public Quantity Parsecs() => new(Rational.FromDecimal(v), PhysicalUnit.Parsec);
    }

    extension(Rational v)
    {
        /// <summary><c>v</c> astronomical units.</summary>
        public Length<Rational> AstronomicalUnits() => Length<Rational>.FromAstronomicalUnits(v);
        /// <summary><c>v</c> light years.</summary>
        public Length<Rational> LightYears() => Length<Rational>.FromLightYears(v);
        /// <summary><c>v</c> Julian years of 365.25 days.</summary>
        public Duration<Rational> JulianYears() => Duration<Rational>.FromJulianYears(v);
        /// <summary><c>v</c> parsecs as an exact <see cref="Quantity"/>: $648000/\pi$ astronomical units each.</summary>
        public Quantity Parsecs() => new(v, PhysicalUnit.Parsec);
    }

    extension(BigInteger v)
    {
        /// <summary><c>v</c> astronomical units.</summary>
        public Length<Rational> AstronomicalUnits() => Length<Rational>.FromAstronomicalUnits((Rational)v);
        /// <summary><c>v</c> light years.</summary>
        public Length<Rational> LightYears() => Length<Rational>.FromLightYears((Rational)v);
        /// <summary><c>v</c> Julian years of 365.25 days.</summary>
        public Duration<Rational> JulianYears() => Duration<Rational>.FromJulianYears((Rational)v);
        /// <summary><c>v</c> parsecs as an exact <see cref="Quantity"/>: $648000/\pi$ astronomical units each.</summary>
        public Quantity Parsecs() => new(new Rational(v), PhysicalUnit.Parsec);
    }
}
