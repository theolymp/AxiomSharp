using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    // x^(a k) with a letter a is replaced by w^k with a new parameter w that stands for x^a (likewise for n). A power
    // whose exponent has another form is left as it is.
    private sealed class LetterExponents(string index, string bound, IEnumerable<string> used)
    {
        private readonly HashSet<string> _used = [.. used];
        private readonly Dictionary<(Expression Base, string Letter), string> _names = [];

        public List<(string Parameter, Expression Value)> Substitutions { get; } = [];

        public Expression Rewrite(Expression e)
        {
            if (e is PowerExpression power && Split(power) is { } split)
            {
                return split;
            }

            var children = e.GetChildren();
            var rewritten = new Expression[children.Count];
            bool changed = false;
            for (int i = 0; i < children.Count; i++)
            {
                rewritten[i] = Rewrite(children[i]);
                changed |= !ReferenceEquals(rewritten[i], children[i]);
            }

            return changed ? e.WithChildren(rewritten) : e;
        }

        private Expression? Split(PowerExpression power)
        {
            var variables = power.Exponent.GetVariables();
            var inBase = power.Base.GetVariables();
            if (inBase.Contains(index) || inBase.Contains(bound) || !(variables.Contains(index) || variables.Contains(bound))
                || !variables.Any(v => v != index && v != bound))
            {
                return null;
            }

            var ring = new MultivariatePolynomialRing([.. variables.Order(StringComparer.Ordinal)]);
            if (ring.TryFromExpression(power.Exponent) is not { } exponent)
            {
                return null;
            }

            var rest = ring.Zero;
            var powers = new List<(string Letter, string Variable, int Multiple)>();
            foreach (var (monomial, coefficient) in exponent.Terms)
            {
                var term = ring.One * coefficient;
                var letters = new List<string>();
                string? running = null;
                int degree = 0, letterDegree = 0;
                for (int v = 0; v < ring.Variables.Count; v++)
                {
                    if (monomial[v] == 0)
                    {
                        continue;
                    }

                    var name = ring.Variables[v];
                    term *= ring.Variable(v).Power(monomial[v]);
                    if (name == index || name == bound)
                    {
                        running = name;
                        degree += monomial[v];
                    }
                    else
                    {
                        letters.Add(name);
                        letterDegree += monomial[v];
                    }
                }

                if (degree == 0 || (degree == 1 && letterDegree == 0))
                {
                    rest += term;
                }
                else if (degree == 1 && letterDegree == 1 && coefficient.IsInteger && Rational.Abs(coefficient) <= 50)
                {
                    powers.Add((letters[0], running!, (int)coefficient.Numerator));
                }
                else
                {
                    return null;
                }
            }

            if (powers.Count == 0)
            {
                return null;
            }

            Expression result = rest.IsZero ? Expression.Constant(Rational.One) : Expression.Pow(power.Base, rest.ToExpression());
            foreach (var (letter, variable, multiple) in powers)
            {
                var name = Name(power.Base, letter);
                Expression times = Expression.Variable(variable);
                var factor = Expression.Pow(Expression.Variable(name), multiple == 1 ? times : Expression.Constant(multiple) * times);
                result = rest.IsZero && result is ConstantExpression ? factor : result * factor;
            }

            return result;
        }

        private string Name(Expression power, string letter)
        {
            if (_names.TryGetValue((power, letter), out var name))
            {
                return name;
            }

            int i = 1;
            while (!_used.Add(name = $"w{i}"))
            {
                i++;
            }

            _names[(power, letter)] = name;
            Substitutions.Add((name, Expression.Pow(power, Expression.Variable(letter))));
            return name;
        }
    }
}
