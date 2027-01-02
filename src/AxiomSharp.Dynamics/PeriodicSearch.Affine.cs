using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Dynamics;

public sealed partial class IteratedMap
{
    // x -> Slope x + Shift on [Low, High]; null is an open end
    private readonly record struct AffinePiece(Rational? Low, Rational? High, Rational Slope, Rational Shift)
    {
        public Rational At(Rational x) => Slope * x + Shift;

        public bool Holds(Rational x) => (Low is not { } l || x >= l) && (High is not { } h || x <= h);

        // the part of [Low, High] within [low, high]; null if it is empty or a single point
        public AffinePiece? Within(Rational? low, Rational? high)
        {
            var l = Low is null || low > Low ? low ?? Low : Low;
            var h = High is null || high < High ? high ?? High : High;
            return l is { } a && h is { } b && a >= b ? null : this with { Low = l, High = h };
        }
    }

    // more pieces than this are left to the general search
    private const int MaxPieces = 4096;

    // continuous piecewise affine maps of one state: the pieces cover the line, neighbours share their end
    private bool PiecewiseAffine(int period, Collector found, List<Expression[]> iterates)
    {
        if (Pieces(_next[0]) is not { } map)
        {
            return false;
        }

        var powers = new List<List<AffinePiece>> { map };
        for (int k = 1; k < period; k++)
        {
            if (Compose(map, powers[^1]) is not { } next)
            {
                return false;
            }

            powers.Add(next);
        }

        static bool Identity(List<AffinePiece> f) => f.All(p => p.Slope == Rational.One && p.Shift.IsZero);
        var smaller = Enumerable.Range(1, period - 1).Where(d => period % d == 0).ToList();
        if (Identity(powers[^1]))
        {
            found.EveryPoint = !smaller.Any(d => Identity(powers[d - 1]));
            return true;
        }

        var seen = new HashSet<Rational>();
        foreach (var piece in powers[^1])
        {
            if (piece.Slope == Rational.One)
            {
                // a whole interval of points with this period or a smaller one: not listed
                if (piece.Shift.IsZero)
                {
                    found.Status = SolutionStatus.Partial;
                }

                continue;
            }

            var x = piece.Shift / (Rational.One - piece.Slope);
            if (!piece.Holds(x) || seen.Contains(x))
            {
                continue;
            }

            var orbit = new List<Rational> { x };
            for (int k = 1; k < period; k++)
            {
                orbit.Add(map.First(p => p.Holds(orbit[^1])).At(orbit[^1]));
            }

            seen.UnionWith(orbit);
            if (orbit.Distinct().Count() == period)
            {
                Add([.. orbit.Select(v => Point(Expression.Constant(v)))], [], iterates, found, null);
            }
        }

        return true;
    }

    // the pieces of an expression in the state built from numbers, +, -, *, / and abs; null for every other expression
    private List<AffinePiece>? Pieces(Expression e)
    {
        switch (e)
        {
            case ConstantExpression { IsApproximate: false } c:
                return [new(null, null, Rational.Zero, c.Value)];
            case VariableExpression v when v.Name == States[0].Name:
                return [new(null, null, Rational.One, Rational.Zero)];
            case NegateExpression n:
                return Pieces(n.Operand)?.Select(p => p with { Slope = -p.Slope, Shift = -p.Shift }).ToList();
            case AddExpression s:
                return Join(Pieces(s.Left), Pieces(s.Right), (p, q) => p with { Slope = p.Slope + q.Slope, Shift = p.Shift + q.Shift });
            case SubtractExpression s:
                return Join(Pieces(s.Left), Pieces(s.Right), (p, q) => p with { Slope = p.Slope - q.Slope, Shift = p.Shift - q.Shift });
            case MultiplyExpression m:
                return Join(Pieces(m.Left), Pieces(m.Right), (p, q) =>
                    p.Slope.IsZero ? p with { Slope = p.Shift * q.Slope, Shift = p.Shift * q.Shift }
                    : q.Slope.IsZero ? p with { Slope = p.Slope * q.Shift, Shift = p.Shift * q.Shift } : null);
            case DivideExpression d:
                return Join(Pieces(d.Left), Pieces(d.Right), (p, q) =>
                    q.Slope.IsZero && !q.Shift.IsZero ? p with { Slope = p.Slope / q.Shift, Shift = p.Shift / q.Shift } : null);
            case FunctionExpression { FunctionName: KnownFunctions.Abs } f:
                return Pieces(f.Argument) is { } inner ? Compose([new(null, Rational.Zero, -Rational.One, Rational.Zero),
                    new(Rational.Zero, null, Rational.One, Rational.Zero)], inner) : null;
            default:
                return null;
        }

        static List<AffinePiece>? Join(List<AffinePiece>? left, List<AffinePiece>? right, Func<AffinePiece, AffinePiece, AffinePiece?> with)
        {
            if (left is null || right is null || (long)left.Count * right.Count > (long)MaxPieces * MaxPieces)
            {
                return null;
            }

            var result = new List<AffinePiece>();
            foreach (var p in left)
            {
                foreach (var q in right)
                {
                    if (p.Within(q.Low, q.High) is not { } common)
                    {
                        continue;
                    }

                    if (with(common, q) is not { } piece || result.Count >= MaxPieces)
                    {
                        return null;
                    }

                    result.Add(piece);
                }
            }

            return result;
        }
    }

    // outer(inner(x)): on each piece of the inner map, the part that it sends into a piece of the outer one
    private static List<AffinePiece>? Compose(List<AffinePiece> outer, List<AffinePiece> inner)
    {
        var result = new List<AffinePiece>();
        foreach (var g in inner)
        {
            foreach (var f in outer)
            {
                var both = new AffinePiece(g.Low, g.High, f.Slope * g.Slope, f.Slope * g.Shift + f.Shift);
                if (g.Slope.IsZero)
                {
                    // a constant stays in one of the outer pieces (or their common end, where both agree)
                    if (f.Holds(g.Shift))
                    {
                        result.Add(both);
                        break;
                    }

                    continue;
                }

                Rational? Back(Rational? y) => y is { } v ? (v - g.Shift) / g.Slope : null;
                var (low, high) = g.Slope > Rational.Zero ? (Back(f.Low), Back(f.High)) : (Back(f.High), Back(f.Low));
                if (both.Within(low, high) is { } piece)
                {
                    result.Add(piece);
                }

                if (result.Count > MaxPieces)
                {
                    return null;
                }
            }
        }

        return result;
    }
}
