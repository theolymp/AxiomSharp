#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;

namespace AxiomSharp.Core.Compilation;

/// <summary>A compiled program with several arguments and results, passed as references to the first of each.</summary>
internal delegate void ProgramKernel<T>(ref T arguments, ref T results);

/// <summary>
/// Translates a <see cref="ScalarProgram{T}"/> into a dynamic method: registers become locals, constants immediates. Every
/// operation is the one the interpreter performs, so the results are the same bit by bit. The first parameter of each
/// method is the array of user functions, to which the delegate is bound.
/// </summary>
[RequiresDynamicCode("Emits IL at run time.")]
internal static class IlCompiler<T>
    where T : unmanaged, IFloatingPointIeee754<T>
{
    private static readonly bool Native = typeof(T) == typeof(double) || typeof(T) == typeof(float);
    private static readonly bool Single = typeof(T) == typeof(float);

    /// <summary>The form with one, two or three arguments and one result, as <c>Func&lt;T, ..., T&gt;</c>.</summary>
    public static Delegate Fixed(ScalarProgram<T> program, Func<T, T>[] functions)
    {
        var (parameters, delegateType) = program.Parameters switch
        {
            1 => (new[] { typeof(T) }, typeof(Func<T, T>)),
            2 => (new[] { typeof(T), typeof(T) }, typeof(Func<T, T, T>)),
            _ => (new[] { typeof(T), typeof(T), typeof(T) }, typeof(Func<T, T, T, T>)),
        };
        var method = Create(typeof(T), [typeof(Func<T, T>[]), .. parameters]);
        var il = method.GetILGenerator();
        var temporaries = Body(il, program, i => il.Emit(OpCodes.Ldarg, (short)(i + 1)));
        Load(il, program, temporaries, i => il.Emit(OpCodes.Ldarg, (short)(i + 1)), program.Outputs[0]);
        il.Emit(OpCodes.Ret);
        return method.CreateDelegate(delegateType, functions);
    }

    /// <summary>The form for any number of arguments and results.</summary>
    public static ProgramKernel<T> General(ScalarProgram<T> program, Func<T, T>[] functions)
    {
        var method = Create(typeof(void), [typeof(Func<T, T>[]), typeof(T).MakeByRefType(), typeof(T).MakeByRefType()]);
        var il = method.GetILGenerator();
        int size = Unsafe.SizeOf<T>();

        void Address(short argument, int index)
        {
            il.Emit(OpCodes.Ldarg, argument);
            if (index != 0)
            {
                il.Emit(OpCodes.Ldc_I4, checked(index * size));
                il.Emit(OpCodes.Conv_I);
                il.Emit(OpCodes.Add);
            }
        }

        // the arguments are read before any result is written, so both may be the same memory
        var arguments = new LocalBuilder[program.Parameters];
        for (int i = 0; i < arguments.Length; i++)
        {
            arguments[i] = il.DeclareLocal(typeof(T));
            Address(1, i);
            il.Emit(OpCodes.Ldobj, typeof(T));
            il.Emit(OpCodes.Stloc, arguments[i]);
        }

        void Argument(int i) => il.Emit(OpCodes.Ldloc, arguments[i]);
        var temporaries = Body(il, program, Argument);
        for (int i = 0; i < program.Outputs.Length; i++)
        {
            Address(2, i);
            Load(il, program, temporaries, Argument, program.Outputs[i]);
            il.Emit(OpCodes.Stobj, typeof(T));
        }

        il.Emit(OpCodes.Ret);
        return (ProgramKernel<T>)method.CreateDelegate(typeof(ProgramKernel<T>), functions);
    }

    private static DynamicMethod Create(Type result, Type[] parameters)
        => new("Compiled", result, parameters, typeof(IlCompiler<T>).Module, skipVisibility: true);

    private static LocalBuilder[] Body(ILGenerator il, ScalarProgram<T> program, Action<int> argument)
    {
        var temporaries = new LocalBuilder[program.Registers - program.Constants.Length - program.Parameters];
        for (int i = 0; i < temporaries.Length; i++)
        {
            temporaries[i] = il.DeclareLocal(typeof(T));
        }

        foreach (var i in program.Code)
        {
            Emit(il, program, temporaries, argument, i);
            il.Emit(OpCodes.Stloc, temporaries[i.D - program.Constants.Length - program.Parameters]);
        }

        return temporaries;
    }

    private static void Load(ILGenerator il, ScalarProgram<T> program, LocalBuilder[] temporaries, Action<int> argument, int register)
    {
        int constants = program.Constants.Length;
        if (register < constants)
        {
            Constant(il, program.Constants[register]);
        }
        else if (register < constants + program.Parameters)
        {
            argument(register - constants);
        }
        else
        {
            il.Emit(OpCodes.Ldloc, temporaries[register - constants - program.Parameters]);
        }
    }

    private static void Constant(ILGenerator il, T value)
    {
        if (value is double d)
        {
            il.Emit(OpCodes.Ldc_R8, d);
        }
        else if (value is float f)
        {
            il.Emit(OpCodes.Ldc_R4, f);
        }
        else
        {
            il.Emit(OpCodes.Ldc_I4, (int)BitConverter.HalfToInt16Bits((Half)(object)value));
            il.Emit(OpCodes.Call, ((Func<short, Half>)BitConverter.Int16BitsToHalf).Method);
        }
    }

    private static void Emit(ILGenerator il, ScalarProgram<T> program, LocalBuilder[] temporaries, Action<int> argument, Instruction i)
    {
        void A() => Load(il, program, temporaries, argument, i.A);
        void B() => Load(il, program, temporaries, argument, i.B);
        void C() => Load(il, program, temporaries, argument, i.C);

        // every operation is rounded to the type, also where the evaluation stack is wider
        void Arithmetic(OpCode code, Func<T, T, T> method)
        {
            if (Native)
            {
                il.Emit(code);
                Round();
            }
            else
            {
                il.Emit(OpCodes.Call, method.Method);
            }
        }

        void Round()
        {
            if (Single)
            {
                il.Emit(OpCodes.Conv_R4);
            }
        }

        void Negate()
        {
            if (Native)
            {
                il.Emit(OpCodes.Neg);
                Round();
            }
            else
            {
                il.Emit(OpCodes.Call, ((Func<T, T>)Kernels.Neg).Method);
            }
        }

        void Multiply() => Arithmetic(OpCodes.Mul, Kernels.Mul);
        void Add() => Arithmetic(OpCodes.Add, Kernels.Add);
        void Subtract() => Arithmetic(OpCodes.Sub, Kernels.Sub);
        void Call(MethodInfo method) => il.Emit(OpCodes.Call, method);

        switch (i.Op)
        {
            case Op.Add:
                A();
                B();
                Add();
                break;
            case Op.Sub:
                A();
                B();
                Subtract();
                break;
            case Op.Mul:
                A();
                B();
                Multiply();
                break;
            case Op.Div:
                A();
                B();
                Arithmetic(OpCodes.Div, Kernels.Div);
                break;
            case Op.MulAdd:
                A();
                B();
                Multiply();
                C();
                Add();
                break;
            case Op.MulSub:
                A();
                B();
                Multiply();
                C();
                Subtract();
                break;
            case Op.NegMulAdd:
                C();
                A();
                B();
                Multiply();
                Subtract();
                break;
            case Op.Fma or Op.Fms or Op.Fnma:
                A();
                if (i.Op == Op.Fnma)
                {
                    Negate();
                }

                B();
                C();
                if (i.Op == Op.Fms)
                {
                    Negate();
                }

                Call(((Func<T, T, T, T>)T.FusedMultiplyAdd).Method);
                break;
            case Op.Neg:
                A();
                Negate();
                break;
            case Op.Square:
                A();
                A();
                Multiply();
                break;
            case Op.Cube:
                A();
                A();
                Multiply();
                A();
                Multiply();
                break;
            case Op.Reciprocal:
                Constant(il, T.One);
                A();
                Arithmetic(OpCodes.Div, Kernels.Div);
                break;
            case Op.Pow:
                A();
                B();
                Call(((Func<T, T, T>)Kernels.Pow).Method);
                break;
            case Op.RootPow:
                A();
                B();
                il.Emit(i.C != 0 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);
                Call(((Func<T, T, bool, T>)IeeeEngine<T>.RootPow).Method);
                break;
            case Op.EvenPow:
                A();
                B();
                Call(((Func<T, T, T>)IeeeEngine<T>.EvenPow).Method);
                break;
            case Op.Call:
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldc_I4, i.B);
                il.Emit(OpCodes.Ldelem_Ref);
                A();
                il.Emit(OpCodes.Callvirt, typeof(Func<,>).MakeGenericType(typeof(T), typeof(T)).GetMethod("Invoke")!);
                break;
            default:
                A();
                Call(Unary(i.Op).Method);
                break;
        }
    }

    private static Func<T, T> Unary(Op op) => op switch
    {
        Op.Sqrt => Kernels.Sqrt,
        Op.Cbrt => Kernels.Cbrt,
        Op.Abs => Kernels.Abs,
        Op.Sign => IeeeEngine<T>.Sign,
        Op.Floor => Kernels.Floor,
        Op.Ceiling => Kernels.Ceiling,
        Op.Kronecker => IeeeEngine<T>.Kronecker,
        Op.Exp => Kernels.Exp,
        Op.Log => Kernels.Log,
        Op.Log10 => Kernels.Log10,
        Op.Log2 => Kernels.Log2,
        Op.Sin => Kernels.Sin,
        Op.Cos => Kernels.Cos,
        Op.Tan => Kernels.Tan,
        Op.Cot => Kernels.Cot,
        Op.Sec => Kernels.Sec,
        Op.Csc => Kernels.Csc,
        Op.Asin => Kernels.Asin,
        Op.Acos => Kernels.Acos,
        Op.Atan => Kernels.Atan,
        Op.Acot => IeeeEngine<T>.ArcCot,
        Op.Sinh => Kernels.Sinh,
        Op.Cosh => Kernels.Cosh,
        Op.Tanh => Kernels.Tanh,
        Op.Coth => Kernels.Coth,
        Op.Sech => Kernels.Sech,
        Op.Csch => Kernels.Csch,
        Op.Asinh => Kernels.Asinh,
        Op.Acosh => Kernels.Acosh,
        Op.Atanh => Kernels.Atanh,
        _ => throw new InvalidOperationException($"Unknown operation {op}."),
    };

    // ordinary methods for the generic static members; the JIT inlines them into the dynamic method
    private static class Kernels
    {
        public static T Add(T a, T b) => a + b;

        public static T Sub(T a, T b) => a - b;

        public static T Mul(T a, T b) => a * b;

        public static T Div(T a, T b) => a / b;

        public static T Neg(T x) => -x;

        public static T Pow(T x, T y) => T.Pow(x, y);

        public static T Sqrt(T x) => T.Sqrt(x);

        public static T Cbrt(T x) => T.Cbrt(x);

        public static T Abs(T x) => T.Abs(x);

        public static T Floor(T x) => T.Floor(x);

        public static T Ceiling(T x) => T.Ceiling(x);

        public static T Exp(T x) => T.Exp(x);

        public static T Log(T x) => T.Log(x);

        public static T Log10(T x) => T.Log10(x);

        public static T Log2(T x) => T.Log2(x);

        public static T Sin(T x) => T.Sin(x);

        public static T Cos(T x) => T.Cos(x);

        public static T Tan(T x) => T.Tan(x);

        public static T Cot(T x) => T.One / T.Tan(x);

        public static T Sec(T x) => T.One / T.Cos(x);

        public static T Csc(T x) => T.One / T.Sin(x);

        public static T Asin(T x) => T.Asin(x);

        public static T Acos(T x) => T.Acos(x);

        public static T Atan(T x) => T.Atan(x);

        public static T Sinh(T x) => T.Sinh(x);

        public static T Cosh(T x) => T.Cosh(x);

        public static T Tanh(T x) => T.Tanh(x);

        public static T Coth(T x) => T.One / T.Tanh(x);

        public static T Sech(T x) => T.One / T.Cosh(x);

        public static T Csch(T x) => T.One / T.Sinh(x);

        public static T Asinh(T x) => T.Asinh(x);

        public static T Acosh(T x) => T.Acosh(x);

        public static T Atanh(T x) => T.Atanh(x);
    }
}
