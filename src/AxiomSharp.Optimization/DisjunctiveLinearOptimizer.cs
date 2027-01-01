using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Logic;
using Row = AxiomSharp.Optimization.LinearProblemOptimizer.Row;

namespace AxiomSharp.Optimization;

/// <summary>
/// Linear conditions joined with "and", "or", "not" and $\neq$ as a method of <see cref="Problem"/> (satisfiability modulo
/// linear arithmetic): <see cref="SatSolver"/> chooses which inequalities hold, the exact simplex method decides whether they can
/// hold together, and every contradiction goes back as a new clause. For a minimum, inequalities that cannot beat the best
/// value found so far are excluded in the same way.
/// </summary>
public sealed class DisjunctiveLinearOptimizer : IProblemOptimizer
{
    private const int MaxRounds = 5000;

    /// <inheritdoc/>
    public string Name => "SAT solver with simplex method";

    /// <inheritdoc/>
    public SolutionMethod Method => SolutionMethod.SatWithSimplex;

    /// <inheritdoc/>
    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        if (LinearForm.Read(ring, objective) is not var (cost, shift))
        {
            return null;
        }

        var search = new Search(ring, [.. unknowns.Select(x => Assumptions.DomainOf(x).IsInteger)], unknowns);
        var zero = Expression.Constant(Rational.Zero);
        var all = equations.Select(f => f.EqualTo(zero)).Concat(conditions)
            .Concat(unknowns.Where(x => !x.Domain.Range.IsAll).Select(x => x.Domain.ToCondition(x)));
        var formulas = new List<Node>();
        foreach (var c in all)
        {
            if (search.Read(c, false) is not { } node)
            {
                return null;
            }

            formulas.Add(node);
        }
        return search.Minimize(new Node.All(formulas), cost, shift);
    }

    // conditions in negation normal form; a literal is a variable of the SAT solver or its negative
    private abstract record Node
    {
        public sealed record Literal(int Code) : Node;
        public sealed record All(IReadOnlyList<Node> Parts) : Node;
        public sealed record Any(IReadOnlyList<Node> Parts) : Node;
    }

    private sealed class Search(MultivariatePolynomialRing ring, bool[] integer, IReadOnlyList<VariableExpression> unknowns)
    {
        private readonly SatSolver _sat = new();
        private readonly Dictionary<(string Direction, Rational Bound, bool IsStrict), int> _numbers = [];
        private readonly Dictionary<int, Row> _rows = [];           // by literal

        public Node? Read(Condition condition, bool negated)
        {
            switch (condition)
            {
                case Condition.Constant c: return c.Value != negated ? new Node.All([]) : new Node.Any([]);
                case Condition.Negation n: return Read(n.Operand, !negated);
                case Condition.Conjunction a: return Join(a.Left, a.Right, !negated);
                case Condition.Disjunction o: return Join(o.Left, o.Right, negated);
                case Condition.Relation r when LinearForm.Read(ring, r.Left - r.Right) is var (a, c): return Relation(r.Kind, a, -c, negated);
                default: return null;
            }

            Node? Join(Condition left, Condition right, bool isAnd)
                => Read(left, negated) is { } p && Read(right, negated) is { } q ? isAnd ? new Node.All([p, q]) : new Node.Any([p, q]) : null;
        }

        private static Node? Relation(RelationKind kind, bool negated, Func<bool, int> below) => (kind, negated) switch
        {
            // below(false) is a x <= b, below(true) is a x < b
            (RelationKind.LessOrEqual, false) or (RelationKind.Greater, true) => new Node.Literal(below(false)),
            (RelationKind.Less, false) or (RelationKind.GreaterOrEqual, true) => new Node.Literal(below(true)),
            (RelationKind.Greater, false) or (RelationKind.LessOrEqual, true) => new Node.Literal(-below(false)),
            (RelationKind.GreaterOrEqual, false) or (RelationKind.Less, true) => new Node.Literal(-below(true)),
            (RelationKind.Equal, false) or (RelationKind.NotEqual, true) => new Node.All([new Node.Literal(below(false)), new Node.Literal(-below(true))]),
            (RelationKind.NotEqual, false) or (RelationKind.Equal, true) => new Node.Any([new Node.Literal(below(true)), new Node.Literal(-below(false))]),
            _ => null,
        };

        private Node? Relation(RelationKind kind, Rational[] a, Rational b, bool negated)
        {
            int first = Array.FindIndex(a, v => !v.IsZero);
            if (first < 0)
            {
                int sign = Rational.Zero.CompareTo(b);
                bool holds = kind switch
                {
                    RelationKind.Less => sign < 0,
                    RelationKind.LessOrEqual => sign <= 0,
                    RelationKind.Greater => sign > 0,
                    RelationKind.GreaterOrEqual => sign >= 0,
                    RelationKind.Equal => sign == 0,
                    _ => sign != 0,
                };
                return holds != negated ? new Node.All([]) : new Node.Any([]);
            }
            // the same direction for 2x - 2y and y - x, so that related inequalities share their variables
            var lead = a[first];
            if (lead.IsNegative)
            {
                kind = kind switch
                {
                    RelationKind.Less => RelationKind.Greater,
                    RelationKind.Greater => RelationKind.Less,
                    RelationKind.LessOrEqual => RelationKind.GreaterOrEqual,
                    RelationKind.GreaterOrEqual => RelationKind.LessOrEqual,
                    _ => kind,
                };
            }

            a = [.. a.Select(v => v / lead)];
            b /= lead;
            return Relation(kind, negated, strict => Number(a, b, strict));
        }

        private int Number(Rational[] a, Rational b, bool strict)
        {
            // over the integers a x < b is a x <= c as well: the same variable for both
            var row = LinearProblemOptimizer.Tighten(new Row(a, b, strict), integer);
            (b, strict) = (row.B / row.A[Array.FindIndex(a, v => !v.IsZero)], row.IsStrict);
            var key = (string.Join(" ", a), b, strict);
            if (_numbers.TryGetValue(key, out int v))
            {
                return v;
            }

            v = _sat.AddVariable();
            // a x <= b1 implies a x <= b2 for b1 < b2, and a x < b implies a x <= b
            foreach (var ((direction, bound, isStrict), w) in _numbers)
            {
                if (direction != key.Item1)
                {
                    continue;
                }

                int order = b.CompareTo(bound);
                bool first = order < 0 || (order == 0 && strict && !isStrict);
                _sat.AddClause(first ? [-v, w] : [-w, v]);
            }
            _numbers[key] = v;
            _rows[v] = row;
            _rows[-v] = LinearProblemOptimizer.Tighten(new Row([.. a.Select(c => -c)], -b, !strict), integer);
            return v;
        }

        // a literal that implies the node
        private int Define(Node node)
        {
            if (node is Node.Literal l)
            {
                return l.Code;
            }

            int r = _sat.AddVariable();
            if (node is Node.All all)
            {
                foreach (var p in all.Parts)
                {
                    _sat.AddClause(-r, Define(p));
                }
            }
            else
            {
                _sat.AddClause([-r, .. ((Node.Any)node).Parts.Select(Define)]);
            }

            return r;
        }

        private bool Holds(Node node) => node switch
        {
            Node.Literal l => _sat[Math.Abs(l.Code)] == l.Code > 0,
            Node.All all => all.Parts.All(Holds),
            _ => ((Node.Any)node).Parts.Any(Holds),
        };

        // inequalities of the model that are enough to make the node true
        private void Collect(Node node, HashSet<int> literals)
        {
            switch (node)
            {
                case Node.Literal l: literals.Add(l.Code); break;
                case Node.All all:
                    foreach (var p in all.Parts)
                    {
                        Collect(p, literals);
                    }

                    break;
                default: Collect(((Node.Any)node).Parts.First(Holds), literals); break;
            }
        }

        private static void CollectFacts(Node node, HashSet<int> facts)
        {
            if (node is Node.Literal l)
            {
                facts.Add(l.Code);
            }
            else if (node is Node.All all)
            {
                foreach (var p in all.Parts)
                {
                    CollectFacts(p, facts);
                }
            }
        }

        public OptimizationOutcome? Minimize(Node formula, Rational[] cost, Rational shift)
        {
            _sat.AddClause(Define(formula));
            // inequalities that must hold in any case stay in every linear problem: they keep integer unknowns in their range
            var facts = new HashSet<int>();
            CollectFacts(formula, facts);
            bool anyPoint = cost.All(c => c.IsZero);
            (OptimumKind Kind, Rational[] X, Rational Value)? best = null;
            int rounds = 0, clauses = 0;
            while (_sat.Solve())
            {
                if (++rounds > MaxRounds)
                {
                    return null;
                }

                var chosen = new HashSet<int>();
                Collect(formula, chosen);
                if (Solve(chosen) is not { } found)
                {
                    return null;
                }

                if (found.Kind == OptimumKind.Unbounded)
                {
                    return new(found.Kind, [], null);
                }

                if (!IsUseless(found))
                {
                    best = found;
                    Steps.Add($"These inequalities can hold together: {Describe(chosen)}" + (anyPoint ? "" : $"; smallest value {found.Value + shift}"), rule: "simplex method");
                    if (anyPoint)
                    {
                        break;
                    }
                }
                // a small part that is already contradictory, or cannot beat the best value, gives a strong clause
                var core = chosen.ToList();
                core.RemoveAll(facts.Contains);
                foreach (int l in core.ToArray())
                {
                    if (Solve(facts.Concat(core.Where(k => k != l))) is { } rest && IsUseless(rest))
                    {
                        core.Remove(l);
                    }
                }

                _sat.AddClause([.. core.Select(l => -l)]);
                if (++clauses <= 10)
                {
                    Steps.Add($"{(best is null ? "Contradiction" : "No better value")}, {(core.Count == 0 ? "whatever else is chosen" : $"so not all of: {Describe(core)}")}", rule: "new clause");
                }
            }
            Steps.Add($"{rounds} choices of inequalities, {clauses} new clauses", rule: "satisfiability modulo linear arithmetic");
            return best is not { } b ? new(OptimumKind.Infeasible, [], null)
                : new(b.Kind, b.Kind == OptimumKind.Attained ? [LinearProblemOptimizer.Point(unknowns, b.X)] : [], Expression.Constant(b.Value + shift));

            (OptimumKind Kind, Rational[] X, Rational Value)? Solve(IEnumerable<int> literals)
            {
                using (Steps.Suppress())
                {
                    return LinearProblemOptimizer.Minimize([.. literals.Select(l => _rows[l])], cost, integer);
                }
            }

            bool IsUseless((OptimumKind Kind, Rational[] X, Rational Value) found)
            {
                if (found.Kind == OptimumKind.Infeasible)
                {
                    return true;
                }

                if (found.Kind == OptimumKind.Unbounded || best is not { } b)
                {
                    return false;
                }

                int order = found.Value.CompareTo(b.Value);
                return order > 0 || (order == 0 && (b.Kind == OptimumKind.Attained || found.Kind == OptimumKind.NotAttained));
            }
        }

        private string Describe(IEnumerable<int> literals) => string.Join(", ", literals.Select(l =>
        {
            var row = _rows[l];
            Expression sum = Expression.Constant(Rational.Zero);
            for (int i = 0; i < row.A.Length; i++)
            {
                sum += Expression.Constant(row.A[i]) * unknowns[i];
            }

            return $"{sum.Simplify()} {(row.IsStrict ? "<" : "≤")} {row.B}";
        }));
    }
}
