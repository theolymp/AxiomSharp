#nullable enable

using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// A value bound to a variable name: the building block for evaluating expressions without a dictionary.
/// </summary>
/// <remarks>
/// Bindings are created implicitly from tuples, from symbolic variables, or from C# variables:
/// <code>
/// var x = Expression.Variable("x");
/// f.Evaluate(x.Is(2));                 // symbolic variable
/// f.Evaluate(("x", 2), ("y", 1.5m));   // name/value tuples
/// Rational a = 3;
/// f.Evaluate(Var.Of(a));               // name taken from the C# variable, like nameof(a)
/// </code>
/// </remarks>
/// <param name="Name">The variable name.</param>
/// <param name="Value">The bound value.</param>
/// <param name="Symbol">The symbol to bind (identity); <c>null</c> binds by name every symbol of that name in the expression.</param>
public readonly record struct Binding(string Name, Rational Value, Symbol? Symbol = null)
{
    /// <summary>Binds a name to a rational value.</summary>
    public static implicit operator Binding((string Name, Rational Value) t) => new(t.Name, t.Value);

    /// <summary>Binds a name to an integer.</summary>
    public static implicit operator Binding((string Name, int Value) t) => new(t.Name, t.Value);

    /// <summary>Binds a name to an integer.</summary>
    public static implicit operator Binding((string Name, long Value) t) => new(t.Name, t.Value);

    /// <summary>Binds a name to an integer.</summary>
    public static implicit operator Binding((string Name, BigInteger Value) t) => new(t.Name, t.Value);

    /// <summary>Binds a name to a decimal (converted exactly).</summary>
    public static implicit operator Binding((string Name, decimal Value) t) => new(t.Name, Rational.FromDecimal(t.Value));

    /// <summary>Binds a name to a double (converted to the nearest simple fraction, see <see cref="Rational.FromDouble(double)"/>).</summary>
    public static implicit operator Binding((string Name, double Value) t) => new(t.Name, Rational.FromDouble(t.Value));

    /// <summary>Binds a symbolic variable to a rational value.</summary>
    public static implicit operator Binding((Expression Variable, Rational Value) t) => Checked(t.Variable, t.Value);

    /// <summary>Binds a symbolic variable to an integer.</summary>
    public static implicit operator Binding((Expression Variable, int Value) t) => Checked(t.Variable, t.Value);

    /// <summary>Binds a symbolic variable to a double.</summary>
    public static implicit operator Binding((Expression Variable, double Value) t) => Checked(t.Variable, Rational.FromDouble(t.Value));

    /// <summary>Converts the binding to a dictionary entry.</summary>
    public static implicit operator KeyValuePair<string, Rational>(Binding b) => new(b.Name, b.Value);

    /// <summary>Binds a variable; a value outside the domain or a <c>Require</c> guard of its symbol is rejected.</summary>
    /// <exception cref="ValueOutsideDomainException">The value is not allowed for the symbol.</exception>
    internal static Binding Checked(Expression variable, Rational value)
    {
        var symbol = SymbolOf(variable);
        if (Assumptions.Violation(symbol, value) is { } why)
        {
            throw new ValueOutsideDomainException(symbol, value, why);
        }

        return new(NameOf(variable), value, symbol);
    }

    internal static Symbol SymbolOf(Expression variable) => variable is VariableExpression v
        ? v.Symbol
        : throw new ArgumentException($"Only variables can be bound, not '{variable}'.", nameof(variable));

    internal static string NameOf(Expression variable) => variable is VariableExpression v
        ? v.Name
        : throw new ArgumentException($"Only variables can be bound, not '{variable}'.", nameof(variable));

    /// <inheritdoc/>
    public override string ToString() => $"{Name} = {Value}";

}

/// <summary>
/// Creates <see cref="Binding"/>s whose name is taken from the C# argument expression – the
/// <c>nameof</c> pattern without repeating the name.
/// </summary>
/// <example>
/// <code>
/// Rational x = 2, y = new(1, 3);
/// var value = f.Evaluate(Var.Of(x), Var.Of(y));   // binds "x" = 2 and "y" = 1/3
/// </code>
/// </example>
public static class Var
{
    /// <summary>
    /// Binds <paramref name="value"/> to the name of the C# expression passed as argument
    /// (for <c>Var.Of(x)</c> the name is <c>"x"</c>; for <c>Var.Of(p.Speed)</c> it is <c>"Speed"</c>).
    /// </summary>
    public static Binding Of(Rational value, [CallerArgumentExpression(nameof(value))] string expression = "")
        => new(Identifier(expression), value);

    /// <summary>Binds an explicitly named value; equivalent to <c>new Binding(name, value)</c>.</summary>
    public static Binding Named(string name, Rational value) => new(name, value);

    /// <summary>
    /// A fresh variable named after the C# variable it is assigned to: <c>var x = Var.New();</c> is $x$. The name is
    /// supplied at compile time by the AxiomSharp source generator (an interceptor); a call that is not the initializer of
    /// a declaration or the right side of an assignment, or a build without the generator, gives an unnamed variable
    /// (shown as <c>#n</c>). Two <c>Var.New()</c> calls give two distinct variables even with the same name.
    /// Inside an ambient scope (<see cref="SymbolScope.Begin"/>) the variable is registered there and takes its default domain.
    /// </summary>
    /// <param name="domain">The set the variable ranges over (the ambient scope's default, else dynamic, if <c>null</c>).</param>
    public static VariableExpression New(Domain? domain = null)
        => SymbolScope.Local is { } scope ? scope.Add(Symbol.Unnamed(domain: scope.Resolve(domain, null, null)))
            : new(Symbol.Unnamed(domain: domain));

    /// <summary>A fresh variable with an explicit name (parsed into base, subscripts and accents: <c>"v_0"</c> is $v_0$).</summary>
    /// <param name="name">The display name.</param>
    /// <param name="domain">The set the variable ranges over (dynamic if <c>null</c>).</param>
    public static VariableExpression New(string name, Domain? domain = null)
        => SymbolScope.Local is { } scope ? scope.Fresh(name, domain) : new(Symbol.Create(name, domain: domain));

    /// <summary>
    /// The variable of this name in the current scope (<see cref="SymbolScope.Current"/>): inside a local scope
    /// (<see cref="SymbolScope.Begin"/>) the scope's variable, found in it or an enclosing one, otherwise declared there;
    /// outside any, the shared symbol of the name. Short for <c>SymbolScope.Current.GetOrAdd(name)</c>.
    /// Unlike the low-level <see cref="Expression.Variable(string)"/>, which always gives the shared symbol.
    /// </summary>
    /// <param name="name">The variable's name.</param>
    public static VariableExpression Get(string name) => SymbolScope.Current.GetOrAdd(name);

    // "x" → x, "this.x" / "p.Speed" → last identifier, "@class" → class
    internal static string Identifier(string expression)
    {
        var s = expression.Trim();
        int dot = s.LastIndexOf('.');
        if (dot >= 0)
        {
            s = s[(dot + 1)..];
        }

        s = s.TrimStart('@');
        if (s.Length == 0 || !(char.IsLetter(s[0]) || s[0] == '_') || !s.All(c => char.IsLetterOrDigit(c) || c == '_'))
        {
            throw new ArgumentException(
                $"Var.Of needs a variable or member access as argument, got '{expression}'. Use Var.Named(name, value) for other expressions.",
                nameof(expression));
        }

        return s;
    }
}
