#nullable enable

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AxiomSharp.Visualization;

/// <summary>Source-generated JSON metadata for <see cref="JavaScriptTranslator.StringLiteral"/> (no reflection, so the library stays trimmable and AOT-compatible).</summary>
[JsonSerializable(typeof(string))]
internal sealed partial class StringLiteralJson : JsonSerializerContext { }

/// <summary>
/// Translates an <see cref="Expression"/> into a JavaScript expression in IEEE double arithmetic, so that the
/// interactive pages can re-evaluate a function in the browser (new ranges, slider values).
/// </summary>
/// <remarks>
/// <para>Variables are read from an object, <c>v["x"]</c>; the key is written as a JSON string literal, so any
/// variable name (quotes, backslashes, <c>&lt;/script&gt;</c>) is safe inside the generated script.</para>
/// <para>Supported: the arithmetic operators, powers and the functions of Core's <c>FunctionRegistry</c> (roots,
/// <c>abs</c>, <c>sign</c>, <c>floor</c>, <c>ceil</c>, <c>exp</c>, logarithms, the trigonometric and hyperbolic
/// functions and their inverses, <c>pi</c>, <c>e</c>), the impulse functions (<c>heaviside</c>/<c>step</c>, <c>rect</c>,
/// <c>kronecker</c>, <c>delta</c>) and the special functions registered by AdvancedFunctions (<c>gamma</c>,
/// <c>factorial</c>, <c>lngamma</c>, <c>digamma</c>, <c>erf</c>, <c>erfc</c>, <c>zeta</c>, <c>elliptick</c>,
/// <c>elliptice</c>, the Bessel functions <c>besselj0</c> … <c>besselk20</c>), which <see cref="Runtime"/> evaluates in
/// double precision (Lanczos approximation with reflection, series and continued fractions, the alternating-series
/// acceleration for $\zeta$ with the functional equation for $s \lt \tfrac12$, the arithmetic-geometric mean, and the
/// integral representations of the Bessel functions by the trapezoidal and Gauss–Legendre rules). A power $x^{p/q}$ with a constant exponent and odd $q$ is the real
/// root $\operatorname{sign}(x)\,\lvert x\rvert^{p/q}$ for $x \lt 0$, as in Core's exact evaluation (JavaScript's
/// <c>Math.pow</c> would return <c>NaN</c>). Other functions and matrix or vector expressions cannot be translated
/// (<see cref="TryTranslate"/> returns <c>false</c>).</para>
/// <para>Constants are rounded to the nearest <c>double</c>; the generated code is therefore an approximation in the same
/// sense as the plotted samples.</para>
/// </remarks>
public static class JavaScriptTranslator
{
    /// <summary>
    /// Helper functions the generated code calls (<c>AX.pow</c>, <c>AX.sign</c>, ...). Include this once in every page
    /// before evaluating translated code.
    /// </summary>
    public const string Runtime =
        "const AX = {" +
        "pow(a, b) { return Math.pow(a, b); }," +
        "rpow(a, p, q) { if (a >= 0 || q % 2 === 0) return Math.pow(a, p / q); const r = Math.pow(-a, p / q); return (p % 2 === 0) ? r : -r; }," +
        "sign(a) { return a > 0 ? 1 : (a < 0 ? -1 : 0); }," +
        "acot(a) { return a === 0 ? Math.PI / 2 : Math.atan(1 / a) + (a < 0 ? Math.PI : 0); }," +
        "num(f) { try { const y = f(); return Number.isFinite(y) ? y : null; } catch (e) { return null; } }," +
        "step(a) { return a < 0 ? 0 : 1; }," +
        "rect(a) { const b = Math.abs(a); return b < 0.5 ? 1 : (b === 0.5 ? 0.5 : 0); }," +
        "kron(a) { return a === 0 ? 1 : 0; }," +
        "delta(a) { return a === 0 ? 0 / 0 : 0; }," +
        "L: [0.99999999999980993, 676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059, 12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7]," +
        "lsum(x) { let a = AX.L[0]; for (let i = 1; i < 9; i++) a += AX.L[i] / (x + i); return a; }," +
        "gamma(x) { if (x < 0.5) { const s = Math.sin(Math.PI * x); return (x === Math.floor(x)) ? 0 / 0 : Math.PI / (s * AX.gamma(1 - x)); } if (x === Math.floor(x) && x <= 171) { let f = 1; for (let k = 2; k < x; k++) f *= k; return f; } x -= 1; const t = x + 7.5; return Math.sqrt(2 * Math.PI) * Math.pow(t, (x + 0.5) / 2) * Math.exp(-t) * Math.pow(t, (x + 0.5) / 2) * AX.lsum(x); }," +
        "lngamma(x) { if (x <= 0) return 0 / 0; if (x < 0.5) return Math.log(Math.PI / Math.sin(Math.PI * x)) - AX.lngamma(1 - x); x -= 1; const t = x + 7.5; return 0.5 * Math.log(2 * Math.PI) + (x + 0.5) * Math.log(t) - t + Math.log(AX.lsum(x)); }," +
        "digamma(x) { if (x <= 0 && x === Math.floor(x)) return 0 / 0; if (x < 0.5) return AX.digamma(1 - x) - Math.PI / Math.tan(Math.PI * x); let r = 0; while (x < 12) { r -= 1 / x; x += 1; } const f = 1 / (x * x); return r + Math.log(x) - 0.5 / x - f * (1 / 12 - f * (1 / 120 - f * (1 / 252 - f * (1 / 240 - f / 132)))); }," +
        "erf(x) { if (Math.abs(x) < 2.5) { const x2 = x * x; let t = x, s = x; for (let n = 1; n < 200; n++) { t *= -x2 / n; const d = t / (2 * n + 1); s += d; if (Math.abs(d) < 1e-17 * Math.abs(s)) break; } return 2 / Math.sqrt(Math.PI) * s; } return x > 0 ? 1 - AX.erfc(x) : AX.erfc(-x) - 1; }," +
        "erfc(x) { if (x < 2.5) return 1 - AX.erf(x); let f = 0; for (let n = 150; n >= 1; n--) f = (n / 2) / (x + f); return Math.exp(-x * x) / Math.sqrt(Math.PI) / (x + f); }," +
        "zeta(s) { if (s === 1) return 0 / 0; if (s < 0.5) return 2 * Math.pow(2 * Math.PI, s - 1) * Math.sin(Math.PI * s / 2) * AX.gamma(1 - s) * AX.zeta(1 - s); const n = 32; const d = new Array(n + 1); let t = 1 / n, acc = t; d[0] = n * acc; for (let i = 1; i <= n; i++) { t *= 4 * (n + i - 1) * (n - i + 1) / ((2 * i) * (2 * i - 1)); acc += t; d[i] = n * acc; } let sum = 0; for (let k = 0; k < n; k++) sum += (k % 2 === 0 ? 1 : -1) * (d[k] - d[n]) / Math.pow(k + 1, s); return -sum / (d[n] * (1 - Math.pow(2, 1 - s))); }," +
        "agm(k) { let a = 1, b = Math.sqrt(1 - k * k), c = Math.abs(k), p = 0.5, s = p * c * c; for (let i = 0; i < 40 && c > 1e-17 * a; i++) { const an = (a + b) / 2; c = (a - b) / 2; b = Math.sqrt(a * b); a = an; p *= 2; s += p * c * c; } return [a, s]; }," +
        "ellk(k) { if (Math.abs(k) >= 1) return 0 / 0; return Math.PI / (2 * AX.agm(k)[0]); }," +
        "elle(k) { if (Math.abs(k) > 1) return 0 / 0; if (Math.abs(k) === 1) return 1; const [a, s] = AX.agm(k); return Math.PI / (2 * a) * (1 - s); }," +
        "GX: [0.1834346424956498, 0.5255324099163290, 0.7966664774136267, 0.9602898564975363]," +
        "GW: [0.3626837833783620, 0.3137066458778873, 0.2223810344533745, 0.1012285362903763]," +
        "gl(f, a, b, m) { const h = (b - a) / m; let s = 0; for (let j = 0; j < m; j++) { const c = a + (j + 0.5) * h, r = h / 2; for (let i = 0; i < 4; i++) s += AX.GW[i] * (f(c - r * AX.GX[i]) + f(c + r * AX.GX[i])); } return s * h / 2; }," +
        "trap(f, n) { let s = (f(0) + f(Math.PI)) / 2; for (let j = 1; j < n; j++) s += f(Math.PI * j / n); return s / n; }," +
        "bj(n, x) { const m = Math.ceil(Math.abs(x)) + n + 32; return AX.trap((t) => Math.cos(n * t - x * Math.sin(t)), m); }," +
        "bi(n, x) { const m = Math.ceil(Math.abs(x)) + n + 32; return AX.trap((t) => Math.exp(x * Math.cos(t)) * Math.cos(n * t), m); }," +
        "bk(n, x) { if (x <= 0) return 0 / 0; const h = 1 / 32; let s = Math.exp(-x) / 2; for (let j = 1; j < 4096; j++) { const t = j * h, d = Math.exp(-x * Math.cosh(t)) * Math.cosh(n * t); s += d; if (d < 1e-18 * s) break; } return s * h; }," +
        "by(n, x) { if (x <= 0) return 0 / 0; const p = AX.gl((t) => Math.sin(x * Math.sin(t) - n * t), 0, Math.PI, Math.ceil(x) + n + 8) / Math.PI; let T = 1; while (n * T - x * Math.sinh(T) > -45) T += 1; const q = AX.gl((t) => (Math.exp(n * t) + (n % 2 === 0 ? 1 : -1) * Math.exp(-n * t)) * Math.exp(-x * Math.sinh(t)), 0, T, 16 * Math.ceil(T) + 8) / Math.PI; return p - q; }" +
        "};";

    /// <summary>Translates <paramref name="expression"/>; throws <see cref="NotSupportedException"/> if a node has no translation.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="scope">Name of the JavaScript object holding the variable values (default <c>v</c>).</param>
    public static string Translate(Expression expression, string scope = "v")
    {
        ArgumentNullException.ThrowIfNull(expression);
        if (!IsIdentifier(scope))
        {
            throw new ArgumentException("The scope must be a JavaScript identifier.", nameof(scope));
        }

        var sb = new StringBuilder();
        Write(expression, scope, sb);
        return sb.ToString();
    }

    /// <summary>Translates <paramref name="expression"/>, or returns <c>false</c> if it contains a node without translation.</summary>
    public static bool TryTranslate(Expression expression, out string code, string scope = "v")
    {
        try
        {
            code = Translate(expression, scope);
            return true;
        }
        catch (NotSupportedException)
        {
            code = "";
            return false;
        }
    }

    /// <summary>A JSON/JavaScript string literal for <paramref name="text"/> that is also safe inside an HTML <c>&lt;script&gt;</c> element.</summary>
    public static string StringLiteral(string text) => JsonSerializer.Serialize(text, StringLiteralJson.Default.String); // escapes quotes, \, <, >, & and control characters

    /// <summary>A JavaScript number literal (invariant culture, round-trip); <c>NaN</c> and infinities become <c>null</c>.</summary>
    public static string Number(double value) =>
        double.IsFinite(value) ? value.ToString("R", CultureInfo.InvariantCulture) : "null";

    private static void Write(Expression e, string scope, StringBuilder sb)
    {
        switch (e)
        {
            case ConstantExpression c:
                sb.Append('(').Append(Number(c.Value.ToDouble())).Append(')');
                break;
            case VariableExpression v:
                sb.Append(scope).Append('[').Append(StringLiteral(v.Name)).Append(']');
                break;
            case AddExpression a: Binary(a.Left, "+", a.Right, scope, sb); break;
            case SubtractExpression s: Binary(s.Left, "-", s.Right, scope, sb); break;
            case MultiplyExpression m: Binary(m.Left, "*", m.Right, scope, sb); break;
            case DivideExpression d: Binary(d.Left, "/", d.Right, scope, sb); break;
            case NegateExpression n:
                sb.Append("(-");
                Write(n.Operand, scope, sb);
                sb.Append(')');
                break;
            case PowerExpression p:
                if (p.Exponent is ConstantExpression { Value: var q } && !q.IsInteger
                    && BigInteger.Abs(q.Numerator) <= int.MaxValue && q.Denominator <= int.MaxValue)
                {
                    sb.Append("AX.rpow(");
                    Write(p.Base, scope, sb);
                    sb.Append(',').Append(q.Numerator.ToString(CultureInfo.InvariantCulture))
                      .Append(',').Append(q.Denominator.ToString(CultureInfo.InvariantCulture)).Append(')');
                }
                else
                {
                    sb.Append("AX.pow(");
                    Write(p.Base, scope, sb);
                    sb.Append(',');
                    Write(p.Exponent, scope, sb);
                    sb.Append(')');
                }
                break;
            case FunctionExpression f:
                WriteFunction(f, scope, sb);
                break;
            default:
                throw new NotSupportedException($"{e.GetType().Name} has no JavaScript translation.");
        }
    }

    private static void Binary(Expression left, string op, Expression right, string scope, StringBuilder sb)
    {
        sb.Append('(');
        Write(left, scope, sb);
        sb.Append(op);
        Write(right, scope, sb);
        sb.Append(')');
    }

    private static void WriteFunction(FunctionExpression f, string scope, StringBuilder sb)
    {
        var name = f.FunctionName.ToLowerInvariant();
        switch (name)
        {
            case "pi": sb.Append("(Math.PI)"); return;
            case "e": sb.Append("(Math.E)"); return;
        }

        // several arguments: only what has a counterpart is translated, never just the first argument
        var operands = f.GetChildren();
        if (operands.Count != 1)
        {
            var call = name switch
            {
                "atan2" when operands.Count == 2 => "Math.atan2(",
                "max" when operands.Count == 2 => "Math.max(",
                "min" when operands.Count == 2 => "Math.min(",
                _ => throw new NotSupportedException($"The function '{f.FunctionName}' with {operands.Count} arguments has no JavaScript translation.")
            };
            sb.Append(call);
            Write(operands[0], scope, sb);
            sb.Append(',');
            Write(operands[1], scope, sb);
            sb.Append(')');
            return;
        }

        var arg = new StringBuilder();
        Write(f.Argument, scope, arg);
        var a = arg.ToString();
        string code = name switch
        {
            "sqrt" => $"Math.sqrt({a})",
            "cbrt" => $"Math.cbrt({a})",
            "abs" => $"Math.abs({a})",
            "sign" or "sgn" => $"AX.sign({a})",
            "floor" => $"Math.floor({a})",
            "ceil" or "ceiling" => $"Math.ceil({a})",
            "exp" => $"Math.exp({a})",
            "ln" or "log" => $"Math.log({a})",
            "lg" or "log10" => $"Math.log10({a})",
            "ld" or "lb" or "log2" => $"Math.log2({a})",
            "sin" => $"Math.sin({a})",
            "cos" => $"Math.cos({a})",
            "tan" => $"Math.tan({a})",
            "cot" => $"(1/Math.tan({a}))",
            "sec" => $"(1/Math.cos({a}))",
            "csc" => $"(1/Math.sin({a}))",
            "arcsin" or "asin" => $"Math.asin({a})",
            "arccos" or "acos" => $"Math.acos({a})",
            "arctan" or "atan" => $"Math.atan({a})",
            "arccot" or "acot" => $"AX.acot({a})",
            "asec" or "arcsec" => $"Math.acos(1/({a}))",
            "acsc" or "arccsc" => $"Math.asin(1/({a}))",
            "arcoth" or "acoth" or "arccoth" => $"Math.atanh(1/({a}))",
            "arsech" or "asech" or "arcsech" => $"Math.acosh(1/({a}))",
            "arcsch" or "acsch" or "arccsch" => $"Math.asinh(1/({a}))",
            "frac" => $"(({a})-Math.floor({a}))",
            "signum" => $"AX.sign({a})",
            "sinh" => $"Math.sinh({a})",
            "cosh" => $"Math.cosh({a})",
            "tanh" => $"Math.tanh({a})",
            "coth" => $"(1/Math.tanh({a}))",
            "sech" => $"(1/Math.cosh({a}))",
            "csch" => $"(1/Math.sinh({a}))",
            "arsinh" or "asinh" or "arcsinh" => $"Math.asinh({a})",
            "arcosh" or "acosh" or "arccosh" => $"Math.acosh({a})",
            "artanh" or "atanh" or "arctanh" => $"Math.atanh({a})",
            "gamma" => $"AX.gamma({a})",
            "factorial" => $"AX.gamma(({a})+1)",
            "lngamma" or "loggamma" or "ln_gamma" => $"AX.lngamma({a})",
            "digamma" or "psi" => $"AX.digamma({a})",
            "erf" => $"AX.erf({a})",
            "erfc" => $"AX.erfc({a})",
            "zeta" => $"AX.zeta({a})",
            "elliptick" => $"AX.ellk({a})",
            "elliptice" => $"AX.elle({a})",
            "heaviside" or "step" => $"AX.step({a})",
            "rect" => $"AX.rect({a})",
            "kronecker" => $"AX.kron({a})",
            "delta" => $"AX.delta({a})",
            _ when TryBessel(name, out var kind, out var order) => $"AX.b{kind}({order},{a})",
            _ => throw new NotSupportedException($"The function '{f.FunctionName}' has no JavaScript translation.")
        };
        sb.Append(code);
    }

    /// <summary>Recognises <c>besselj3</c>, <c>besselj[3]</c> (likewise <c>bessely</c>, <c>besseli</c>, <c>besselk</c>), order 0..20.</summary>
    private static bool TryBessel(string name, out char kind, out int order)
    {
        kind = '\0';
        order = -1;
        if (name.Length < 7 || !name.StartsWith("bessel", StringComparison.Ordinal) || name[6] is not ('j' or 'y' or 'i' or 'k'))
        {
            return false;
        }

        kind = name[6];
        var rest = name.AsSpan(7);
        if (rest.Length >= 2 && rest[0] == '[' && rest[^1] == ']')
        {
            rest = rest[1..^1];
        }

        return rest.Length is >= 1 and <= 2 && int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out order)
            && order <= 20;
    }

    private static bool IsIdentifier(string s) =>
        s.Length > 0 && (char.IsAsciiLetter(s[0]) || s[0] is '_' or '$') && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '$');
}
