using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Quantities;

/// <summary>Short forms for small times and lengths: <c>4.Nanoseconds()</c>, <c>250.Microseconds()</c>, <c>500.Nanometers()</c>.</summary>
public static class SmallScaleShortForms
{
    extension(int v)
    {
        /// <summary>A duration of <c>v</c> microseconds.</summary>
        public Duration<double> Microseconds() => new((double)v, DurationUnit.Microsecond);
        /// <summary>A duration of <c>v</c> nanoseconds.</summary>
        public Duration<double> Nanoseconds() => new((double)v, DurationUnit.Nanosecond);
        /// <summary>A duration of <c>v</c> picoseconds.</summary>
        public Duration<double> Picoseconds() => new((double)v, DurationUnit.Picosecond);
        /// <summary>A length of <c>v</c> micrometers.</summary>
        public Length<double> Micrometers() => new((double)v, LengthUnit.Micrometer);
        /// <summary>A length of <c>v</c> nanometers.</summary>
        public Length<double> Nanometers() => new((double)v, LengthUnit.Nanometer);
    }

    extension(long v)
    {
        /// <summary>A duration of <c>v</c> microseconds.</summary>
        public Duration<double> Microseconds() => new((double)v, DurationUnit.Microsecond);
        /// <summary>A duration of <c>v</c> nanoseconds.</summary>
        public Duration<double> Nanoseconds() => new((double)v, DurationUnit.Nanosecond);
        /// <summary>A duration of <c>v</c> picoseconds.</summary>
        public Duration<double> Picoseconds() => new((double)v, DurationUnit.Picosecond);
        /// <summary>A length of <c>v</c> micrometers.</summary>
        public Length<double> Micrometers() => new((double)v, LengthUnit.Micrometer);
        /// <summary>A length of <c>v</c> nanometers.</summary>
        public Length<double> Nanometers() => new((double)v, LengthUnit.Nanometer);
    }

    extension(double v)
    {
        /// <summary>A duration of <c>v</c> microseconds.</summary>
        public Duration<double> Microseconds() => new(v, DurationUnit.Microsecond);
        /// <summary>A duration of <c>v</c> nanoseconds.</summary>
        public Duration<double> Nanoseconds() => new(v, DurationUnit.Nanosecond);
        /// <summary>A duration of <c>v</c> picoseconds.</summary>
        public Duration<double> Picoseconds() => new(v, DurationUnit.Picosecond);
        /// <summary>A length of <c>v</c> micrometers.</summary>
        public Length<double> Micrometers() => new(v, LengthUnit.Micrometer);
        /// <summary>A length of <c>v</c> nanometers.</summary>
        public Length<double> Nanometers() => new(v, LengthUnit.Nanometer);
    }

    extension(decimal v)
    {
        /// <summary>A duration of <c>v</c> microseconds.</summary>
        public Duration<decimal> Microseconds() => new(v, DurationUnit.Microsecond);
        /// <summary>A duration of <c>v</c> nanoseconds.</summary>
        public Duration<decimal> Nanoseconds() => new(v, DurationUnit.Nanosecond);
        /// <summary>A duration of <c>v</c> picoseconds.</summary>
        public Duration<decimal> Picoseconds() => new(v, DurationUnit.Picosecond);
        /// <summary>A length of <c>v</c> micrometers.</summary>
        public Length<decimal> Micrometers() => new(v, LengthUnit.Micrometer);
        /// <summary>A length of <c>v</c> nanometers.</summary>
        public Length<decimal> Nanometers() => new(v, LengthUnit.Nanometer);
    }

    extension(Rational v)
    {
        /// <summary>A duration of <c>v</c> microseconds.</summary>
        public Duration<Rational> Microseconds() => new(v, DurationUnit.Microsecond);
        /// <summary>A duration of <c>v</c> nanoseconds.</summary>
        public Duration<Rational> Nanoseconds() => new(v, DurationUnit.Nanosecond);
        /// <summary>A duration of <c>v</c> picoseconds.</summary>
        public Duration<Rational> Picoseconds() => new(v, DurationUnit.Picosecond);
        /// <summary>A length of <c>v</c> micrometers.</summary>
        public Length<Rational> Micrometers() => new(v, LengthUnit.Micrometer);
        /// <summary>A length of <c>v</c> nanometers.</summary>
        public Length<Rational> Nanometers() => new(v, LengthUnit.Nanometer);
    }
}
