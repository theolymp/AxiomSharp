#nullable enable

using System.Runtime.InteropServices;

namespace AxiomSharp.Core.Compilation;

// The switch from the interpreter to IL: after a number of single calls, or at once by Prepare.
internal sealed partial class IeeeEngine<T>
{
    private const int CallsBeforeCompiling = 64;

    // Beyond this the JIT takes long and gives up optimizing, so the interpreter stays.
    private const int MaxCompiledInstructions = 2000;

    private volatile Func<T, T>? _one;
    private volatile Func<T, T, T>? _two;
    private volatile Func<T, T, T, T>? _three;
    private volatile ProgramKernel<T>? _general;
    private int _calls;
    private int _claimed;

    public override bool IsCompiled => _one is not null || _two is not null || _three is not null || _general is not null;

    public override void KeepInterpreted() => _claimed = 1;

    public override void Prepare()
    {
        if (!IsCompiled)
        {
            Build();
        }

        var arguments = new T[_scalar.Parameters];
        var results = new T[_scalar.Outputs.Length];
        if (_scalar.Outputs.Length == 1 && _scalar.Parameters is >= 1 and <= 3)
        {
            _ = _scalar.Parameters switch { 1 => Run(T.Zero), 2 => Run(T.Zero, T.Zero), _ => Run(T.Zero, T.Zero, T.Zero) };
        }

        Run(arguments, results);
    }

    public override Delegate Delegate(int arguments)
        => (Delegate?)(arguments switch { 1 => _one, 2 => (Delegate?)_two, _ => _three }) ?? base.Delegate(arguments);

    public override void FlushSubnormals(Span<T> values)
    {
        // the smallest normal number: an exponent below that of 1 by the exponent range
        var smallest = SmallestNormal;
        foreach (ref var value in values)
        {
            if (T.Abs(value) < smallest && value != T.Zero)
            {
                value = T.Zero;
            }
        }
    }

    private static readonly T SmallestNormal = typeof(T) == typeof(double) ? T.ScaleB(T.One, -1022)
        : typeof(T) == typeof(float) ? T.ScaleB(T.One, -126) : T.ScaleB(T.One, -14);

    // the count need not be exact; only one caller builds, and nobody waits for it
    private void CountCall()
    {
        if (_claimed == 0 && ++_calls > CallsBeforeCompiling && Interlocked.Exchange(ref _claimed, 1) == 0)
        {
            Build();
        }
    }

    private void Build()
    {
        _claimed = 1;
        if (!RuntimeFeature.IsDynamicCodeCompiled || _scalar.Code.Length > MaxCompiledInstructions)
        {
            return;
        }

        Func<T, T>[] functions = [.. _functions.Select(f => f.Scalar)];
        if (_scalar.Outputs.Length == 1 && _scalar.Parameters is >= 1 and <= 3)
        {
            var compiled = IlCompiler<T>.Fixed(_scalar, functions);
            _one = compiled as Func<T, T>;
            _two = compiled as Func<T, T, T>;
            _three = compiled as Func<T, T, T, T>;
        }
        else
        {
            _general = IlCompiler<T>.General(_scalar, functions);
        }
    }
}
