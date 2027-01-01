using System.Runtime.InteropServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>A solution of a system whose existence and uniqueness in the box $[\text{Lower}, \text{Upper}]$ is proved.</summary>
/// <param name="Value">The solution: exact if it is a short fraction that solves the system exactly, otherwise the midpoint of a box about $10^{-14}$ wide.</param>
/// <param name="Lower">Lower corner of the proved enclosure.</param>
/// <param name="Upper">Upper corner of the proved enclosure.</param>
/// <param name="IsExact"><c>true</c> if <paramref name="Value"/> solves the system exactly.</param>
public sealed partial record CertifiedPoint(ImmutableArray<Rational> Value, ImmutableArray<Rational> Lower, ImmutableArray<Rational> Upper, bool IsExact);

/// <summary>A box in which neither the presence nor the absence of a solution could be proved.</summary>
/// <param name="Lower">Lower corner.</param>
/// <param name="Upper">Upper corner.</param>
public sealed partial record UndecidedBox(ImmutableArray<Rational> Lower, ImmutableArray<Rational> Upper);

/// <summary>The proved solutions of a system in a box together with the boxes that stayed open.</summary>
/// <param name="Points">The solutions, ordered by their coordinates.</param>
/// <param name="Undecided">Boxes that may hold further solutions; empty if the list is proved to be complete.</param>
public sealed partial record CertifiedPointSet(IReadOnlyList<CertifiedPoint> Points, IReadOnlyList<UndecidedBox> Undecided)
{
    /// <summary><c>true</c> if it is proved that the box holds no other solutions.</summary>
    public bool IsComplete => Undecided.Count == 0;
}

/// <summary>
/// All solutions of a square system $f_1 = \dots = f_n = 0$ in a box, with a proof: interval arithmetic excludes boxes without a
/// solution, and the Krawczyk operator proves existence and uniqueness where there is one.
/// </summary>
/// <remarks>
/// <para><b>Exclusion.</b> If the enclosure of some $f_i(X)$ does not contain $0$, the box $X$ holds no solution.</para>
/// <para><b>Krawczyk operator.</b> With the midpoint $m$ of $X$, an enclosure $J(X)$ of the Jacobian matrix over $X$ and a matrix
/// $Y \approx J(m)^{-1}$,
/// $$K(X) = m - Y f(m) + (I - Y J(X))(X - m).$$
/// Every solution in $X$ lies in $K(X)$. If $K(X)$ lies in the interior of $X$, then $X$ holds exactly one solution
/// (Brouwer's fixed point theorem for $x \mapsto x - Y f(x)$, which contracts on $X$); if $K(X) \cap X$ is empty, it holds none.
/// Otherwise $X$ is cut in two along its widest side.</para>
/// <para>Solutions with a singular Jacobian matrix (double solutions, tangencies) are never proved unique; they stay in small
/// undecided boxes, as do boxes in which a function cannot be enclosed.</para>
/// </remarks>
public static class CertifiedSystems
{
    private const int MaxBoxes = 20000;

    /// <summary>All solutions of $f_1 = \dots = f_n = 0$ in the cube $[\text{lower}, \text{upper}]^n$.</summary>
    /// <param name="equations">The functions $f_i$ (one per unknown).</param>
    /// <param name="unknowns">The unknowns $x_1, \dots, x_n$.</param>
    /// <param name="lower">Lower end of every coordinate.</param>
    /// <param name="upper">Upper end of every coordinate.</param>
    public static CertifiedPointSet Find(Expression[] equations, Expression[] unknowns, Rational lower, Rational upper)
        => Find(equations, unknowns, lower, upper, MaxBoxes);

    // limit: the number of boxes tested before the rest stays undecided
    internal static CertifiedPointSet Find(Expression[] equations, Expression[] unknowns, Rational lower, Rational upper, int limit)
    {
        ArgumentNullException.ThrowIfNull(equations);
        ArgumentNullException.ThrowIfNull(unknowns);
        int n = unknowns.Length;
        if (equations.Length != n)
        {
            throw new ArgumentException($"{equations.Length} equations for {n} unknowns: the system must be square.");
        }

        if (lower >= upper)
        {
            throw new ArgumentException("The lower end must be below the upper end.");
        }

        var names = unknowns.Select(u => u is VariableExpression v ? v.Name : throw new ArgumentException($"{u} is not a variable.")).ToArray();
        var start = Enumerable.Repeat(new Bounds(Bounds.Around(lower).Lo, Bounds.Around(upper).Hi), n).ToArray();
        return new Search(equations, names, limit).Run(start);
    }

    private sealed class Search(Expression[] f, string[] x, int limit)
    {
        // a function without interval arithmetic: no box can be decided
        private bool unsupported;

        private readonly int n = x.Length;
        private readonly List<(Bounds[] Region, Bounds[] Box, CertifiedPoint Point)> found = [];

        private static bool Within(Bounds[] a, Bounds[] b) => a.Zip(b).All(t => t.Second.Contains(t.First));
        private readonly List<UndecidedBox> open = [];

        public CertifiedPointSet Run(Bounds[] start)
        {
            var work = new Stack<Bounds[]>();
            work.Push(start);
            int boxes = 0;
            while (work.Count > 0)
            {
                WorkBudget.Current?.Charge(SearchStage.Search, 16);
                var X = work.Pop();
                if (++boxes > limit || unsupported) { Open(X); continue; }
                switch (Test(ref X, out var region))
                {
                    case Verdict.Empty: break;
                    case Verdict.Unique:
                        // inflated regions overlap their neighbours: a solution whose enclosure lies in the other's region is the same one
                        var enclosure = X;
                        if (!found.Any(p => Within(p.Box, region) || Within(enclosure, p.Region)))
                        {
                            found.Add((region, X, Point(X)));
                        }

                        break;
                    default:
                        int k = Widest(X);
                        double w = X[k].Width;
                        if (!(w > 1e-9 * Math.Max(1, Math.Max(Math.Abs(X[k].Lo), Math.Abs(X[k].Hi))))) { Open(X); break; }
                        // cut a little off the middle, so that simple solutions such as 0 do not sit on a cut
                        double cut = X[k].Lo + w * 0.4921875;
                        var left = (Bounds[])X.Clone();
                        var right = (Bounds[])X.Clone();
                        left[k] = new(X[k].Lo, cut);
                        right[k] = new(cut, X[k].Hi);
                        work.Push(right);
                        work.Push(left);
                        break;
                }
            }
            var points = found.Select(p => p.Point).OrderBy(p => p.Value, Comparer<ImmutableArray<Rational>>.Create(Lexicographic)).ToList();
            Steps.Add($"Krawczyk test: {points.Count} solution(s) proved, {open.Count} box(es) undecided");
            return new(points, open);
        }

        private static int Lexicographic(ImmutableArray<Rational> a, ImmutableArray<Rational> b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].CompareTo(b[i]) is var c and not 0)
                {
                    return c;
                }
            }

            return 0;
        }

        private void Open(Bounds[] X) => open.Add(new([.. X.Select(b => Bounds.Exact(b.Lo) ?? Rational.Zero)], [.. X.Select(b => Bounds.Exact(b.Hi) ?? Rational.Zero)]));

        private int Widest(Bounds[] X)
        {
            int k = 0;
            for (int i = 1; i < n; i++)
            {
                if (X[i].Width > X[k].Width)
                {
                    k = i;
                }
            }

            return k;
        }

        private enum Verdict { Empty, Unique, Unknown }

        private Dictionary<string, Bounds> Box(Bounds[] X) => x.Select((name, i) => (name, X[i])).ToDictionary(t => t.name, t => t.Item2);

        // f_i over X; null if some f_i is defined nowhere on X; throws for functions without interval arithmetic
        private Bounds[]? Values(Bounds[] X)
        {
            var box = Box(X);
            var values = new Bounds[n];
            for (int i = 0; i < n; i++)
            {
                if (IntervalJet.Of(f[i], x[0], X[0], 0, box) is not { } j)
                {
                    return null;
                }

                values[i] = j[0];
            }
            return values;
        }

        // Unique: X is the proved enclosure of the solution and region a box in which it is the only one
        private Verdict Test(ref Bounds[] X, out Bounds[] region)
        {
            region = X;
            try
            {
                var values = Values(X);
                if (values is null || values.Any(v => !v.HasZero))
                {
                    return Verdict.Empty;
                }

                for (int round = 0; ; round++)
                {
                    if (Krawczyk(X) is not { } K)
                    {
                        return Verdict.Unknown;
                    }

                    if (Inside(K, X)) { region = X; X = Refine(Meet(K, X)!); return Verdict.Unique; }
                    if (Meet(K, X) is not { } next)
                    {
                        return Verdict.Empty;
                    }
                    // epsilon inflation: a side that has shrunk to a few units in the last place can never hold K strictly inside
                    var wide = next.Select(b => new Bounds(b.Lo - Inflation(b), b.Hi + Inflation(b))).ToArray();
                    if (Krawczyk(wide) is { } W && Inside(W, wide) && Meet(W, wide) is { } at)
                    {
                        // the only solution of the wider box lies in W; X holds a solution only if W meets X
                        if (Meet(at, X) is null)
                        {
                            return Verdict.Empty;
                        }

                        region = wide;
                        X = Refine(at);
                        return Verdict.Unique;
                    }
                    // a narrower box is still worth a second test before cutting
                    if (round >= 2 || next.Zip(X).All(t => t.First.Width > 0.9 * t.Second.Width)) { X = next; return Verdict.Unknown; }
                    X = next;
                }
            }
            catch (IntervalJet.UnknownFunctionException) { unsupported = true; return Verdict.Unknown; }
            catch (NotSupportedException) { return Verdict.Unknown; }
            catch (ArithmeticException) { return Verdict.Unknown; }
        }

        private static double Inflation(Bounds b) => 0.1 * b.Width + 1e-15 * Math.Max(Math.Abs(b.Lo), Math.Abs(b.Hi)) + 1e-300;

        private static bool Inside(Bounds[] K, Bounds[] X) => K.Zip(X).All(t => t.Second.Lo < t.First.Lo && t.First.Hi < t.Second.Hi);

        private static Bounds[]? Meet(Bounds[] a, Bounds[] b)
        {
            var m = new Bounds[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                double lo = Math.Max(a[i].Lo, b[i].Lo), hi = Math.Min(a[i].Hi, b[i].Hi);
                if (lo > hi)
                {
                    return null;
                }

                m[i] = new(lo, hi);
            }
            return m;
        }

        // the solution lies in K(X) for every box X that holds it; shrink until the enclosure stops getting narrower
        private Bounds[] Refine(Bounds[] X)
        {
            for (int r = 0; r < 60 && Krawczyk(X) is { } L && Meet(L, X) is { } narrower; r++)
            {
                if (narrower.Zip(X).All(t => t.First.Width >= t.Second.Width))
                {
                    break;
                }

                X = narrower;
            }
            return X;
        }

        // K(X) = m - Y f(m) + (I - Y J(X))(X - m), or null if the Jacobian cannot be enclosed or J(m) is singular
        private Bounds[]? Krawczyk(Bounds[] X)
        {
            var box = Box(X);
            var J = new Bounds[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < n; k++)
                {
                    if (IntervalJet.Of(f[i], x[k], X[k], 1, box) is not { Smooth: true } j || !j[1].IsFinite)
                    {
                        return null;
                    }

                    J[i, k] = j[1];
                }
            }

            var m = X.Select(b => b.Middle).ToArray();
            var point = m.Select(v => new Bounds(v, v)).ToArray();
            if (Values(point) is not { } fm || fm.Any(v => !v.IsFinite))
            {
                return null;
            }

            var mid = new double[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < n; k++)
                {
                    mid[i, k] = J[i, k].Middle;
                }
            }

            if (Inverse(mid) is not { } Y)
            {
                return null;
            }

            var K = new Bounds[n];
            for (int i = 0; i < n; i++)
            {
                var s = point[i];
                for (int k = 0; k < n; k++)
                {
                    s -= new Bounds(Y[i, k], Y[i, k]) * fm[k];
                }

                for (int k = 0; k < n; k++)
                {
                    var c = i == k ? Bounds.One : Bounds.Zero;
                    for (int l = 0; l < n; l++)
                    {
                        c -= new Bounds(Y[i, l], Y[i, l]) * J[l, k];
                    }

                    s += c * (X[k] - point[k]);
                }
                K[i] = s;
            }
            return K;
        }

        private static double[,]? Inverse(double[,] a)
        {
            int n = a.GetLength(0);
            var m = new double[n, 2 * n];
            for (int i = 0; i < n; i++) { for (int k = 0; k < n; k++) { m[i, k] = a[i, k]; } m[i, n + i] = 1; }
            for (int c = 0; c < n; c++)
            {
                int p = c;
                for (int r = c + 1; r < n; r++)
                {
                    if (Math.Abs(m[r, c]) > Math.Abs(m[p, c]))
                    {
                        p = r;
                    }
                }

                if (!(Math.Abs(m[p, c]) > 1e-300))
                {
                    return null;
                }

                for (int k = 0; k < 2 * n; k++)
                {
                    (m[c, k], m[p, k]) = (m[p, k], m[c, k]);
                }

                for (int r = 0; r < n; r++)
                {
                    if (r == c)
                    {
                        continue;
                    }

                    double q = m[r, c] / m[c, c];
                    for (int k = 0; k < 2 * n; k++)
                    {
                        m[r, k] -= q * m[c, k];
                    }
                }
            }
            var inv = new double[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < n; k++)
                {
                    inv[i, k] = m[i, n + k] / m[i, i];
                }
            }

            return inv;
        }

        private CertifiedPoint Point(Bounds[] X)
        {
            Rational[] lower = [.. X.Select(b => Bounds.Exact(b.Lo)!.Value)], upper = [.. X.Select(b => Bounds.Exact(b.Hi)!.Value)];
            // a short fraction inside the box that solves the system exactly is the solution (it is unique there)
            var snapped = X.Select(b => Rational.FromDouble(b.Middle, 1e-12)).ToArray();
            if (snapped.Select((v, i) => v >= lower[i] && v <= upper[i]).All(b => b) && Solves(snapped))
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(snapped), ImmutableCollectionsMarshal.AsImmutableArray(lower), ImmutableCollectionsMarshal.AsImmutableArray(upper), true);
            }

            return new([.. X.Select(b => Bounds.Exact(b.Middle)!.Value)], ImmutableCollectionsMarshal.AsImmutableArray(lower), ImmutableCollectionsMarshal.AsImmutableArray(upper), false);
        }

        private bool Solves(Rational[] p)
        {
            try
            {
                var values = x.Select((name, i) => (name, p[i])).ToDictionary(t => t.name, t => t.Item2);
                return f.All(e => e.Evaluate(values).IsZero);
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException or KeyNotFoundException) { return false; }
        }
    }
}
