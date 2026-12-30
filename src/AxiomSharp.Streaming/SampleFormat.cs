namespace AxiomSharp.Streaming;

#pragma warning disable CA1720 // the members are named after the stored types
/// <summary>How one sample is stored.</summary>
public enum SampleFormat
{
    /// <summary>8-bit unsigned integer, zero at 128.</summary>
    UInt8,

    /// <summary>16-bit signed integer.</summary>
    Int16,

    /// <summary>24-bit signed integer packed into three bytes.</summary>
    Int24,

    /// <summary>32-bit signed integer.</summary>
    Int32,

    /// <summary>32-bit IEEE float.</summary>
    Float32,

    /// <summary>64-bit IEEE float.</summary>
    Float64,
}
