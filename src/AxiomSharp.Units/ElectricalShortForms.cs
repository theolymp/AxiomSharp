using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Quantities;

/// <summary>Inductances, frequencies and angles: <c>10.Millihenries()</c>, <c>50.Hertz()</c>, <c>45.Degrees()</c>.</summary>
public static class ElectricalShortForms
{
    extension(int v)
    {
        /// <summary>A inductance in Henries.</summary>
        public Inductance<double> Henries() => new(v, InductanceUnit.Henry);
        /// <summary>A inductance in Millihenries.</summary>
        public Inductance<double> Millihenries() => new(v, InductanceUnit.Millihenry);
        /// <summary>A inductance in Microhenries.</summary>
        public Inductance<double> Microhenries() => new(v, InductanceUnit.Microhenry);
        /// <summary>A inductance in Nanohenries.</summary>
        public Inductance<double> Nanohenries() => new(v, InductanceUnit.Nanohenry);
        /// <summary>A frequency in Hertz.</summary>
        public Frequency<double> Hertz() => new(v, FrequencyUnit.Hertz);
        /// <summary>A frequency in Kilohertz.</summary>
        public Frequency<double> Kilohertz() => new(v, FrequencyUnit.Kilohertz);
        /// <summary>A frequency in Megahertz.</summary>
        public Frequency<double> Megahertz() => new(v, FrequencyUnit.Megahertz);
        /// <summary>A frequency in Gigahertz.</summary>
        public Frequency<double> Gigahertz() => new(v, FrequencyUnit.Gigahertz);
        /// <summary>A frequency in Terahertz.</summary>
        public Frequency<double> Terahertz() => new(v, FrequencyUnit.Terahertz);
        /// <summary>A angular frequency in RadiansPerSecond.</summary>
        public AngularFrequency<double> RadiansPerSecond() => new(v, AngularFrequencyUnit.RadianPerSecond);
        /// <summary>A angle in Degrees.</summary>
        public Angle<double> Degrees() => new(v, AngleUnit.Degree);
        /// <summary>A angle in Radians.</summary>
        public Angle<double> Radians() => new(v, AngleUnit.Radian);
    }

    extension(long v)
    {
        /// <summary>A inductance in Henries.</summary>
        public Inductance<double> Henries() => new((double)v, InductanceUnit.Henry);
        /// <summary>A inductance in Millihenries.</summary>
        public Inductance<double> Millihenries() => new((double)v, InductanceUnit.Millihenry);
        /// <summary>A inductance in Microhenries.</summary>
        public Inductance<double> Microhenries() => new((double)v, InductanceUnit.Microhenry);
        /// <summary>A inductance in Nanohenries.</summary>
        public Inductance<double> Nanohenries() => new((double)v, InductanceUnit.Nanohenry);
        /// <summary>A frequency in Hertz.</summary>
        public Frequency<double> Hertz() => new((double)v, FrequencyUnit.Hertz);
        /// <summary>A frequency in Kilohertz.</summary>
        public Frequency<double> Kilohertz() => new((double)v, FrequencyUnit.Kilohertz);
        /// <summary>A frequency in Megahertz.</summary>
        public Frequency<double> Megahertz() => new((double)v, FrequencyUnit.Megahertz);
        /// <summary>A frequency in Gigahertz.</summary>
        public Frequency<double> Gigahertz() => new((double)v, FrequencyUnit.Gigahertz);
        /// <summary>A frequency in Terahertz.</summary>
        public Frequency<double> Terahertz() => new((double)v, FrequencyUnit.Terahertz);
        /// <summary>A angular frequency in RadiansPerSecond.</summary>
        public AngularFrequency<double> RadiansPerSecond() => new((double)v, AngularFrequencyUnit.RadianPerSecond);
        /// <summary>A angle in Degrees.</summary>
        public Angle<double> Degrees() => new((double)v, AngleUnit.Degree);
        /// <summary>A angle in Radians.</summary>
        public Angle<double> Radians() => new((double)v, AngleUnit.Radian);
    }

    extension(double v)
    {
        /// <summary>A inductance in Henries.</summary>
        public Inductance<double> Henries() => new(v, InductanceUnit.Henry);
        /// <summary>A inductance in Millihenries.</summary>
        public Inductance<double> Millihenries() => new(v, InductanceUnit.Millihenry);
        /// <summary>A inductance in Microhenries.</summary>
        public Inductance<double> Microhenries() => new(v, InductanceUnit.Microhenry);
        /// <summary>A inductance in Nanohenries.</summary>
        public Inductance<double> Nanohenries() => new(v, InductanceUnit.Nanohenry);
        /// <summary>A frequency in Hertz.</summary>
        public Frequency<double> Hertz() => new(v, FrequencyUnit.Hertz);
        /// <summary>A frequency in Kilohertz.</summary>
        public Frequency<double> Kilohertz() => new(v, FrequencyUnit.Kilohertz);
        /// <summary>A frequency in Megahertz.</summary>
        public Frequency<double> Megahertz() => new(v, FrequencyUnit.Megahertz);
        /// <summary>A frequency in Gigahertz.</summary>
        public Frequency<double> Gigahertz() => new(v, FrequencyUnit.Gigahertz);
        /// <summary>A frequency in Terahertz.</summary>
        public Frequency<double> Terahertz() => new(v, FrequencyUnit.Terahertz);
        /// <summary>A angular frequency in RadiansPerSecond.</summary>
        public AngularFrequency<double> RadiansPerSecond() => new(v, AngularFrequencyUnit.RadianPerSecond);
        /// <summary>A angle in Degrees.</summary>
        public Angle<double> Degrees() => new(v, AngleUnit.Degree);
        /// <summary>A angle in Radians.</summary>
        public Angle<double> Radians() => new(v, AngleUnit.Radian);
    }

    extension(decimal v)
    {
        /// <summary>A inductance in Henries.</summary>
        public Inductance<decimal> Henries() => new(v, InductanceUnit.Henry);
        /// <summary>A inductance in Millihenries.</summary>
        public Inductance<decimal> Millihenries() => new(v, InductanceUnit.Millihenry);
        /// <summary>A inductance in Microhenries.</summary>
        public Inductance<decimal> Microhenries() => new(v, InductanceUnit.Microhenry);
        /// <summary>A inductance in Nanohenries.</summary>
        public Inductance<decimal> Nanohenries() => new(v, InductanceUnit.Nanohenry);
        /// <summary>A frequency in Hertz.</summary>
        public Frequency<decimal> Hertz() => new(v, FrequencyUnit.Hertz);
        /// <summary>A frequency in Kilohertz.</summary>
        public Frequency<decimal> Kilohertz() => new(v, FrequencyUnit.Kilohertz);
        /// <summary>A frequency in Megahertz.</summary>
        public Frequency<decimal> Megahertz() => new(v, FrequencyUnit.Megahertz);
        /// <summary>A frequency in Gigahertz.</summary>
        public Frequency<decimal> Gigahertz() => new(v, FrequencyUnit.Gigahertz);
        /// <summary>A frequency in Terahertz.</summary>
        public Frequency<decimal> Terahertz() => new(v, FrequencyUnit.Terahertz);
        /// <summary>A angular frequency in RadiansPerSecond.</summary>
        public AngularFrequency<decimal> RadiansPerSecond() => new(v, AngularFrequencyUnit.RadianPerSecond);
        /// <summary>A angle in Degrees.</summary>
        public Angle<decimal> Degrees() => new(v, AngleUnit.Degree);
        /// <summary>A angle in Radians.</summary>
        public Angle<decimal> Radians() => new(v, AngleUnit.Radian);
    }

    extension(Rational v)
    {
        /// <summary>A inductance in Henries.</summary>
        public Inductance<Rational> Henries() => new(v, InductanceUnit.Henry);
        /// <summary>A inductance in Millihenries.</summary>
        public Inductance<Rational> Millihenries() => new(v, InductanceUnit.Millihenry);
        /// <summary>A inductance in Microhenries.</summary>
        public Inductance<Rational> Microhenries() => new(v, InductanceUnit.Microhenry);
        /// <summary>A inductance in Nanohenries.</summary>
        public Inductance<Rational> Nanohenries() => new(v, InductanceUnit.Nanohenry);
        /// <summary>A frequency in Hertz.</summary>
        public Frequency<Rational> Hertz() => new(v, FrequencyUnit.Hertz);
        /// <summary>A frequency in Kilohertz.</summary>
        public Frequency<Rational> Kilohertz() => new(v, FrequencyUnit.Kilohertz);
        /// <summary>A frequency in Megahertz.</summary>
        public Frequency<Rational> Megahertz() => new(v, FrequencyUnit.Megahertz);
        /// <summary>A frequency in Gigahertz.</summary>
        public Frequency<Rational> Gigahertz() => new(v, FrequencyUnit.Gigahertz);
        /// <summary>A frequency in Terahertz.</summary>
        public Frequency<Rational> Terahertz() => new(v, FrequencyUnit.Terahertz);
        /// <summary>A angular frequency in RadiansPerSecond.</summary>
        public AngularFrequency<Rational> RadiansPerSecond() => new(v, AngularFrequencyUnit.RadianPerSecond);
        /// <summary>A angle in Degrees.</summary>
        public Angle<Rational> Degrees() => new(v, AngleUnit.Degree);
        /// <summary>A angle in Radians.</summary>
        public Angle<Rational> Radians() => new(v, AngleUnit.Radian);
    }

    extension(BigInteger v)
    {
        /// <summary>A inductance in Henries.</summary>
        public Inductance<Rational> Henries() => new(new Rational(v), InductanceUnit.Henry);
        /// <summary>A inductance in Millihenries.</summary>
        public Inductance<Rational> Millihenries() => new(new Rational(v), InductanceUnit.Millihenry);
        /// <summary>A inductance in Microhenries.</summary>
        public Inductance<Rational> Microhenries() => new(new Rational(v), InductanceUnit.Microhenry);
        /// <summary>A inductance in Nanohenries.</summary>
        public Inductance<Rational> Nanohenries() => new(new Rational(v), InductanceUnit.Nanohenry);
        /// <summary>A frequency in Hertz.</summary>
        public Frequency<Rational> Hertz() => new(new Rational(v), FrequencyUnit.Hertz);
        /// <summary>A frequency in Kilohertz.</summary>
        public Frequency<Rational> Kilohertz() => new(new Rational(v), FrequencyUnit.Kilohertz);
        /// <summary>A frequency in Megahertz.</summary>
        public Frequency<Rational> Megahertz() => new(new Rational(v), FrequencyUnit.Megahertz);
        /// <summary>A frequency in Gigahertz.</summary>
        public Frequency<Rational> Gigahertz() => new(new Rational(v), FrequencyUnit.Gigahertz);
        /// <summary>A frequency in Terahertz.</summary>
        public Frequency<Rational> Terahertz() => new(new Rational(v), FrequencyUnit.Terahertz);
        /// <summary>A angular frequency in RadiansPerSecond.</summary>
        public AngularFrequency<Rational> RadiansPerSecond() => new(new Rational(v), AngularFrequencyUnit.RadianPerSecond);
        /// <summary>A angle in Degrees.</summary>
        public Angle<Rational> Degrees() => new(new Rational(v), AngleUnit.Degree);
        /// <summary>A angle in Radians.</summary>
        public Angle<Rational> Radians() => new(new Rational(v), AngleUnit.Radian);
    }
}
