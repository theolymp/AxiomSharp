using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Quantities;

/// <summary>Capacitances: <c>100.Nanofarads()</c> is a <see cref="Capacitance{TNumber}"/>. An int or long gives a double quantity, decimal and Rational stay exact.</summary>
public static class CapacitanceShortForms
{
    extension(int v)
    {
        /// <summary>A capacitance in farads.</summary>
        public Capacitance<double> Farads() => new(v, CapacitanceUnit.Farad);
        /// <summary>A capacitance in microfarads.</summary>
        public Capacitance<double> Microfarads() => new(v, CapacitanceUnit.Microfarad);
        /// <summary>A capacitance in nanofarads.</summary>
        public Capacitance<double> Nanofarads() => new(v, CapacitanceUnit.Nanofarad);
        /// <summary>A capacitance in picofarads.</summary>
        public Capacitance<double> Picofarads() => new(v, CapacitanceUnit.Picofarad);
    }

    extension(long v)
    {
        /// <summary>A capacitance in farads.</summary>
        public Capacitance<double> Farads() => new((double)v, CapacitanceUnit.Farad);
        /// <summary>A capacitance in microfarads.</summary>
        public Capacitance<double> Microfarads() => new((double)v, CapacitanceUnit.Microfarad);
        /// <summary>A capacitance in nanofarads.</summary>
        public Capacitance<double> Nanofarads() => new((double)v, CapacitanceUnit.Nanofarad);
        /// <summary>A capacitance in picofarads.</summary>
        public Capacitance<double> Picofarads() => new((double)v, CapacitanceUnit.Picofarad);
    }

    extension(double v)
    {
        /// <summary>A capacitance in farads.</summary>
        public Capacitance<double> Farads() => new(v, CapacitanceUnit.Farad);
        /// <summary>A capacitance in microfarads.</summary>
        public Capacitance<double> Microfarads() => new(v, CapacitanceUnit.Microfarad);
        /// <summary>A capacitance in nanofarads.</summary>
        public Capacitance<double> Nanofarads() => new(v, CapacitanceUnit.Nanofarad);
        /// <summary>A capacitance in picofarads.</summary>
        public Capacitance<double> Picofarads() => new(v, CapacitanceUnit.Picofarad);
    }

    extension(decimal v)
    {
        /// <summary>A capacitance in farads.</summary>
        public Capacitance<decimal> Farads() => new(v, CapacitanceUnit.Farad);
        /// <summary>A capacitance in microfarads.</summary>
        public Capacitance<decimal> Microfarads() => new(v, CapacitanceUnit.Microfarad);
        /// <summary>A capacitance in nanofarads.</summary>
        public Capacitance<decimal> Nanofarads() => new(v, CapacitanceUnit.Nanofarad);
        /// <summary>A capacitance in picofarads.</summary>
        public Capacitance<decimal> Picofarads() => new(v, CapacitanceUnit.Picofarad);
    }

    extension(Rational v)
    {
        /// <summary>A capacitance in farads.</summary>
        public Capacitance<Rational> Farads() => new(v, CapacitanceUnit.Farad);
        /// <summary>A capacitance in microfarads.</summary>
        public Capacitance<Rational> Microfarads() => new(v, CapacitanceUnit.Microfarad);
        /// <summary>A capacitance in nanofarads.</summary>
        public Capacitance<Rational> Nanofarads() => new(v, CapacitanceUnit.Nanofarad);
        /// <summary>A capacitance in picofarads.</summary>
        public Capacitance<Rational> Picofarads() => new(v, CapacitanceUnit.Picofarad);
    }

    extension(BigInteger v)
    {
        /// <summary>A capacitance in farads.</summary>
        public Capacitance<Rational> Farads() => new(new Rational(v), CapacitanceUnit.Farad);
        /// <summary>A capacitance in microfarads.</summary>
        public Capacitance<Rational> Microfarads() => new(new Rational(v), CapacitanceUnit.Microfarad);
        /// <summary>A capacitance in nanofarads.</summary>
        public Capacitance<Rational> Nanofarads() => new(new Rational(v), CapacitanceUnit.Nanofarad);
        /// <summary>A capacitance in picofarads.</summary>
        public Capacitance<Rational> Picofarads() => new(new Rational(v), CapacitanceUnit.Picofarad);
    }
}
