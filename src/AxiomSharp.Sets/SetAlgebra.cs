using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Sets;

/// <summary>
/// Set laws verified on concrete <see cref="ISet{T}"/> instances, plus power set and Cartesian product.
/// </summary>
public static class SetAlgebra
{
    /// <summary>
    /// Verifies commutative law: A ∪ B = B ∪ A, A ∩ B = B ∩ A
    /// </summary>
    public static bool VerifyCommutativeLaw<T>(ISet<T> setA, ISet<T> setB)
        where T : IEquatable<T>
    {
        var unionAB = setA.Union(setB);
        var unionBA = setB.Union(setA);
        var intersectionAB = setA.Intersect(setB);
        var intersectionBA = setB.Intersect(setA);

        return unionAB.SetEquals(unionBA) && intersectionAB.SetEquals(intersectionBA);
    }

    /// <summary>
    /// Verifies associative law: (A ∪ B) ∪ C = A ∪ (B ∪ C)
    /// </summary>
    public static bool VerifyAssociativeLaw<T>(ISet<T> setA, ISet<T> setB, ISet<T> setC)
        where T : IEquatable<T>
    {
        var leftUnion = setA.Union(setB).Union(setC);
        var rightUnion = setA.Union(setB.Union(setC));
        var leftIntersection = setA.Intersect(setB).Intersect(setC);
        var rightIntersection = setA.Intersect(setB.Intersect(setC));

        return leftUnion.SetEquals(rightUnion) && leftIntersection.SetEquals(rightIntersection);
    }

    /// <summary>
    /// Verifies distributive law: A ∩ (B ∪ C) = (A ∩ B) ∪ (A ∩ C)
    /// </summary>
    public static bool VerifyDistributiveLaw<T>(ISet<T> setA, ISet<T> setB, ISet<T> setC)
        where T : IEquatable<T>
    {
        var leftSide = setA.Intersect(setB.Union(setC));
        var rightSide = setA.Intersect(setB).Union(setA.Intersect(setC));

        var leftSide2 = setA.Union(setB.Intersect(setC));
        var rightSide2 = setA.Union(setB).Intersect(setA.Union(setC));

        return leftSide.SetEquals(rightSide) && leftSide2.SetEquals(rightSide2);
    }

    /// <summary>
    /// Verifies De Morgan's law: complement(A ∩ B) = complement(A) ∪ complement(B)
    /// </summary>
    public static bool VerifyDeMorganLaw<T>(ISet<T> setA, ISet<T> setB, ISet<T> universalSet)
        where T : IEquatable<T>
    {
        var complementA = universalSet.Except(setA);
        var complementB = universalSet.Except(setB);
        var complementIntersection = universalSet.Except(setA.Intersect(setB));
        var complementUnion = universalSet.Except(setA.Union(setB));

        var deMorgan1 = complementIntersection.SetEquals(complementA.Union(complementB));
        var deMorgan2 = complementUnion.SetEquals(complementA.Intersect(complementB));

        return deMorgan1 && deMorgan2;
    }

    /// <summary>
    /// Verifies absorption law: A ∩ (A ∪ B) = A
    /// </summary>
    public static bool VerifyAbsorptionLaw<T>(ISet<T> setA, ISet<T> setB)
        where T : IEquatable<T>
    {
        var absorption1 = setA.Intersect(setA.Union(setB));
        var absorption2 = setA.Union(setA.Intersect(setB));

        return absorption1.SetEquals(setA) && absorption2.SetEquals(setA);
    }

    /// <summary>
    /// Computes the power set P(A) = {X | X ⊆ A}
    /// Returns all possible subsets of the given set
    /// </summary>
    /// <remarks>
    /// Materializes all $2^n$ subsets, so $n$ is limited to 26 (<see cref="ArgumentException"/> beyond); use
    /// <see cref="EnumeratePowerSet{T}"/> to iterate lazily.
    /// </remarks>
    public static ISet<ISet<T>> PowerSet<T>(ISet<T> set) where T : IEquatable<T>
    {
        if (set.Count > 26)
        {
            throw new ArgumentException("The power set of more than 26 elements cannot be materialized; use EnumeratePowerSet", nameof(set));
        }

        var powerSet = new HashSet<ISet<T>>(new SetEqualityComparer<T>());
        foreach (var subset in EnumeratePowerSet(set))
        {
            powerSet.Add(subset);
        }

        return powerSet;
    }

    /// <summary>Lazily enumerates the $2^n$ subsets (up to $n = 62$) in the order of their binary masks.</summary>
    public static IEnumerable<ISet<T>> EnumeratePowerSet<T>(ISet<T> set) where T : IEquatable<T>
    {
        var elements = set.ToList();
        var n = elements.Count;
        if (n > 62)
        {
            throw new ArgumentException("At most 62 elements are supported", nameof(set));
        }

        for (long mask = 0; mask < (1L << n); mask++)
        {
            var subset = new HashSet<T>();
            for (int j = 0; j < n; j++)
            {
                if ((mask >> j & 1) == 1)
                {
                    subset.Add(elements[j]);
                }
            }

            yield return subset;
        }
    }

    /// <summary>
    /// Computes Cartesian product A × B = {(x,y) | x ∈ A ∧ y ∈ B}
    /// </summary>
    public static ISet<(T1, T2)> CartesianProduct<T1, T2>(ISet<T1> setA, ISet<T2> setB)
        where T1 : IEquatable<T1>
        where T2 : IEquatable<T2>
    {
        var product = new HashSet<(T1, T2)>();
        foreach (var a in setA)
        {
            foreach (var b in setB)
            {
                product.Add((a, b));
            }
        }
        return product;
    }
}

/// <summary>
/// Properties of binary relations $R \subseteq A \times A$: reflexive, symmetric, transitive, antisymmetric.
/// </summary>
public static class RelationAlgebra
{
    /// <summary>
    /// Checks if a relation is reflexive: ∀x ∈ A: (x,x) ∈ R
    /// </summary>
    public static bool IsReflexive<T>(ISet<(T, T)> relation, ISet<T> domain)
        where T : IEquatable<T>
    {
        return domain.All(x => relation.Contains((x, x)));
    }

    /// <summary>
    /// Checks if a relation is symmetric: ∀x,y ∈ A: (x,y) ∈ R ⇒ (y,x) ∈ R
    /// </summary>
    public static bool IsSymmetric<T>(ISet<(T, T)> relation)
        where T : IEquatable<T>
    {
        return relation.All(pair => relation.Contains((pair.Item2, pair.Item1)));
    }

    /// <summary>
    /// Checks if a relation is transitive: ∀x,y,z ∈ A: (x,y) ∈ R ∧ (y,z) ∈ R ⇒ (x,z) ∈ R
    /// </summary>
    public static bool IsTransitive<T>(ISet<(T, T)> relation)
        where T : IEquatable<T>
    {
        var relPairs = relation.ToList();

        for (int i = 0; i < relPairs.Count; i++)
        {
            for (int j = 0; j < relPairs.Count; j++)
            {
                var (x, y) = relPairs[i];
                var (y2, z) = relPairs[j];

                if (y.Equals(y2) && !relation.Contains((x, z)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if a relation is antisymmetric: ∀x,y ∈ A: (x,y) ∈ R ∧ (y,x) ∈ R ⇒ x = y
    /// </summary>
    public static bool IsAntisymmetric<T>(ISet<(T, T)> relation)
        where T : IEquatable<T>
    {
        return relation.All(pair =>
            !relation.Contains((pair.Item2, pair.Item1)) || pair.Item1.Equals(pair.Item2));
    }

    /// <summary>
    /// Checks if a relation is an equivalence relation (reflexive + symmetric + transitive)
    /// </summary>
    public static bool IsEquivalenceRelation<T>(ISet<(T, T)> relation, ISet<T> domain)
        where T : IEquatable<T>
    {
        return IsReflexive(relation, domain) &&
               IsSymmetric(relation) &&
               IsTransitive(relation);
    }

    /// <summary>
    /// Checks if a relation is an order relation (reflexive + antisymmetric + transitive)
    /// </summary>
    public static bool IsOrderRelation<T>(ISet<(T, T)> relation, ISet<T> domain)
        where T : IEquatable<T>
    {
        return IsReflexive(relation, domain) &&
               IsAntisymmetric(relation) &&
               IsTransitive(relation);
    }
}

/// <summary>
/// Real intervals with exact rational bounds.
/// </summary>
public static class IntervalAlgebra
{
    /// <summary>
    /// Represents a real interval [a,b], (a,b), [a,b), or (a,b]
    /// </summary>
    /// <param name="Lower">Lower bound $a$.</param>
    /// <param name="Upper">Upper bound $b$.</param>
    /// <param name="LeftClosed"><c>true</c> if the lower bound belongs to the interval.</param>
    /// <param name="RightClosed"><c>true</c> if the upper bound belongs to the interval.</param>
    public record Interval(Rational Lower, Rational Upper, bool LeftClosed, bool RightClosed)
    {
        /// <summary>
        /// Open interval (a,b)
        /// </summary>
        public static Interval Open(Rational lower, Rational upper) =>
            new(lower, upper, false, false);

        /// <summary>
        /// Closed interval [a,b]
        /// </summary>
        public static Interval Closed(Rational lower, Rational upper) =>
            new(lower, upper, true, true);

        /// <summary>
        /// Half-open interval (a,b] (open at the lower end); same name as <c>RealInterval.OpenClosed</c>
        /// </summary>
        public static Interval OpenClosed(Rational lower, Rational upper) =>
            new(lower, upper, false, true);

        /// <summary>
        /// Half-open interval [a,b) (open at the upper end); same name as <c>RealInterval.ClosedOpen</c>
        /// </summary>
        public static Interval ClosedOpen(Rational lower, Rational upper) =>
            new(lower, upper, true, false);

        /// <summary>
        /// Checks if a value is contained in the interval
        /// </summary>
        public bool Contains(Rational value)
        {
            var lowerCondition = LeftClosed ? value >= Lower : value > Lower;
            var upperCondition = RightClosed ? value <= Upper : value < Upper;
            return lowerCondition && upperCondition;
        }

        /// <summary>
        /// Computes the length of the interval
        /// </summary>
        public Rational Length => Upper - Lower;

        /// <summary>Whether the interval contains no point: $a > b$, or $a = b$ and an endpoint is excluded.</summary>
        public bool IsEmpty => Lower > Upper || (Lower == Upper && !(LeftClosed && RightClosed));

        /// <summary>
        /// Union of two intervals if it is again an interval, otherwise <c>null</c>: the intervals overlap, or they touch
        /// at an endpoint that at least one of them contains ($[0,1] \cup (1,2) = [0,2)$, but $(0,1) \cup (1,2)$ is not an
        /// interval because the point $1$ is missing).
        /// </summary>
        public Interval? Union(Interval other)
        {
            if (IsEmpty)
            {
                return other.IsEmpty ? null : other;
            }

            if (other.IsEmpty)
            {
                return this;
            }

            if (Intersection(other) is null && !Touches(other))
            {
                return null;
            }

            var (lower, leftClosed) = Lower < other.Lower ? (Lower, LeftClosed)
                : Lower > other.Lower ? (other.Lower, other.LeftClosed)
                : (Lower, LeftClosed || other.LeftClosed);
            var (upper, rightClosed) = Upper > other.Upper ? (Upper, RightClosed)
                : Upper < other.Upper ? (other.Upper, other.RightClosed)
                : (Upper, RightClosed || other.RightClosed);

            return new Interval(lower, upper, leftClosed, rightClosed);
        }

        /// <summary>Union <c>a | b</c>, see <see cref="Union(Interval)"/>; <c>null</c> if the union is not an interval.</summary>
        public static Interval? operator |(Interval left, Interval right) => left.Union(right);

        /// <summary>Intersection <c>a &amp; b</c>, see <see cref="Intersection(Interval)"/>; <c>null</c> if empty.</summary>
        public static Interval? operator &(Interval left, Interval right) => left.Intersection(right);

        /// <summary>
        /// Intersection of two intervals, or <c>null</c> if it is empty. At a common bound the endpoint belongs to the
        /// intersection only if it belongs to both intervals: $[0,2] \cap (0,1) = (0,1)$, $[0,1] \cap [1,2] = [1,1]$,
        /// $[0,1) \cap [1,2]$ is empty.
        /// </summary>
        public Interval? Intersection(Interval other)
        {
            var (lower, leftClosed) = Lower > other.Lower ? (Lower, LeftClosed)
                : Lower < other.Lower ? (other.Lower, other.LeftClosed)
                : (Lower, LeftClosed && other.LeftClosed);
            var (upper, rightClosed) = Upper < other.Upper ? (Upper, RightClosed)
                : Upper > other.Upper ? (other.Upper, other.RightClosed)
                : (Upper, RightClosed && other.RightClosed);

            var result = new Interval(lower, upper, leftClosed, rightClosed);
            return result.IsEmpty ? null : result;
        }

        /// <summary>
        /// Difference $A \setminus B$ as a list of at most two disjoint intervals (empty if $A \subseteq B$).
        /// </summary>
        public IReadOnlyList<Interval> Difference(Interval other)
        {
            if (IsEmpty)
            {
                return [];
            }

            if (Intersection(other) is null)
            {
                return [this];
            }

            var parts = new List<Interval>();
            // the part of A left of B
            if (Lower < other.Lower || (Lower == other.Lower && LeftClosed && !other.LeftClosed))
            {
                var part = new Interval(Lower, other.Lower, LeftClosed, !other.LeftClosed);
                if (!part.IsEmpty)
                {
                    parts.Add(part);
                }
            }
            // the part of A right of B
            if (Upper > other.Upper || (Upper == other.Upper && RightClosed && !other.RightClosed))
            {
                var part = new Interval(other.Upper, Upper, !other.RightClosed, RightClosed);
                if (!part.IsEmpty)
                {
                    parts.Add(part);
                }
            }
            return parts;
        }

        /// <summary>Whether every point of this interval lies in <paramref name="other"/>.</summary>
        public bool IsSubsetOf(Interval other) => IsEmpty || Difference(other).Count == 0;

        private bool Touches(Interval other)
            => (Upper == other.Lower && (RightClosed || other.LeftClosed)) ||
               (other.Upper == Lower && (other.RightClosed || LeftClosed));

        /// <inheritdoc/>
        public override string ToString()
        {
            var left = LeftClosed ? "[" : "(";
            var right = RightClosed ? "]" : ")";
            return $"{left}{Lower},{Upper}{right}";
        }
    }
}

/// <summary>
/// Fuzzy set $A = \{(x, m_A(x))\}$ with membership degrees $m_A(x) \in [0,1]$.
/// Union is the pointwise maximum, intersection the pointwise minimum, complement $1 - m_A$.
/// </summary>
public class FuzzySet<T> where T : IEquatable<T>
{
    private readonly Dictionary<T, decimal> _membershipFunction;

    /// <summary>Creates a fuzzy set from its membership function $m_A: X \to [0,1]$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A membership degree lies outside $[0,1]$.</exception>
    public FuzzySet(Dictionary<T, decimal> membershipFunction)
    {
        foreach (var (key, degree) in membershipFunction)
        {
            if (degree < 0 || degree > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(membershipFunction), $"Membership degree {degree} of {key} is outside [0,1].");
            }
        }

        _membershipFunction = new Dictionary<T, decimal>(membershipFunction);
    }

    /// <summary>
    /// Union with a chosen t-conorm $S$: $m_{A \cup B}(x) = S(m_A(x), m_B(x))$; see <see cref="TConorms"/>.
    /// </summary>
    public FuzzySet<T> Union(FuzzySet<T> other, Func<decimal, decimal, decimal> tConorm)
    {
        var all = _membershipFunction.Keys.Union(other._membershipFunction.Keys);
        return new FuzzySet<T>(all.ToDictionary(x => x, x => tConorm(MembershipDegree(x), other.MembershipDegree(x))));
    }

    /// <summary>
    /// Intersection with a chosen t-norm $T$: $m_{A \cap B}(x) = T(m_A(x), m_B(x))$; see <see cref="TNorms"/>.
    /// </summary>
    public FuzzySet<T> Intersection(FuzzySet<T> other, Func<decimal, decimal, decimal> tNorm)
    {
        var all = _membershipFunction.Keys.Union(other._membershipFunction.Keys);
        return new FuzzySet<T>(all.ToDictionary(x => x, x => tNorm(MembershipDegree(x), other.MembershipDegree(x))));
    }

    /// <summary>$\alpha$-cut $\{x \mid m_A(x) \ge \alpha\}$ for $\alpha \in (0,1]$.</summary>
    public ISet<T> AlphaCut(decimal alpha) => _membershipFunction.Where(kv => kv.Value >= alpha).Select(kv => kv.Key).ToHashSet();

    /// <summary>
    /// Membership function: m_A: X → [0,1]
    /// </summary>
    public decimal MembershipDegree(T element)
    {
        return _membershipFunction.TryGetValue(element, out var degree) ? degree : 0;
    }

    /// <summary>
    /// Support: supp(A) = {x | m_A(x) > 0}
    /// </summary>
    public ISet<T> Support => _membershipFunction
        .Where(kvp => kvp.Value > 0)
        .Select(kvp => kvp.Key)
        .ToHashSet();

    /// <summary>
    /// Height: hgt(A) = sup_{x∈X} m_A(x)
    /// </summary>
    public decimal Height => _membershipFunction.Values.DefaultIfEmpty(0).Max();

    /// <summary>
    /// Cardinality: card(A) = Σ_{x∈X} m_A(x)
    /// </summary>
    public decimal Cardinality => _membershipFunction.Values.Sum();

    /// <summary>Fuzzy union <c>a | b</c>, see <see cref="Union(FuzzySet{T})"/> (maximum).</summary>
    public static FuzzySet<T> operator |(FuzzySet<T> left, FuzzySet<T> right) => left.Union(right);

    /// <summary>Fuzzy intersection <c>a &amp; b</c>, see <see cref="Intersection(FuzzySet{T})"/> (minimum).</summary>
    public static FuzzySet<T> operator &(FuzzySet<T> left, FuzzySet<T> right) => left.Intersection(right);

    /// <summary>
    /// Fuzzy union: μ_{A∪B}(x) = max(μ_A(x), μ_B(x))
    /// </summary>
    public FuzzySet<T> Union(FuzzySet<T> other)
    {
        var allElements = this.Support.Union(other.Support);
        var newMembership = allElements.ToDictionary(
            element => element,
            element => Math.Max(this.MembershipDegree(element), other.MembershipDegree(element))
        );
        return new FuzzySet<T>(newMembership);
    }

    /// <summary>
    /// Fuzzy intersection: μ_{A∩B}(x) = min(μ_A(x), μ_B(x))
    /// </summary>
    public FuzzySet<T> Intersection(FuzzySet<T> other)
    {
        var allElements = this.Support.Union(other.Support);
        var newMembership = allElements.ToDictionary(
            element => element,
            element => Math.Min(this.MembershipDegree(element), other.MembershipDegree(element))
        ).Where(kvp => kvp.Value > 0)
         .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        return new FuzzySet<T>(newMembership);
    }

    /// <summary>
    /// Fuzzy complement: μ_{Ā}(x) = 1 - μ_A(x)
    /// </summary>
    public FuzzySet<T> Complement(ISet<T> universalSet)
    {
        var newMembership = universalSet.ToDictionary(
            element => element,
            element => 1m - this.MembershipDegree(element)
        );
        return new FuzzySet<T>(newMembership);
    }
}

/// <summary>Triangular norms for fuzzy intersection: minimum (default), product, Lukasiewicz and drastic.</summary>
public static class TNorms
{
    /// <summary>$T(a,b) = \min(a,b)$.</summary>
    public static decimal Minimum(decimal a, decimal b) => Math.Min(a, b);
    /// <summary>$T(a,b) = ab$.</summary>
    public static decimal Product(decimal a, decimal b) => a * b;
    /// <summary>$T(a,b) = \max(0, a + b - 1)$.</summary>
    public static decimal Lukasiewicz(decimal a, decimal b) => Math.Max(0m, a + b - 1m);
    /// <summary>$T(a,b) = b$ if $a = 1$, $a$ if $b = 1$, otherwise $0$.</summary>
    public static decimal Drastic(decimal a, decimal b) => a == 1m ? b : b == 1m ? a : 0m;
}

/// <summary>Triangular conorms for fuzzy union: maximum (default), probabilistic sum, bounded sum and drastic.</summary>
public static class TConorms
{
    /// <summary>$S(a,b) = \max(a,b)$.</summary>
    public static decimal Maximum(decimal a, decimal b) => Math.Max(a, b);
    /// <summary>$S(a,b) = a + b - ab$.</summary>
    public static decimal ProbabilisticSum(decimal a, decimal b) => a + b - a * b;
    /// <summary>$S(a,b) = \min(1, a + b)$.</summary>
    public static decimal BoundedSum(decimal a, decimal b) => Math.Min(1m, a + b);
    /// <summary>$S(a,b) = b$ if $a = 0$, $a$ if $b = 0$, otherwise $1$.</summary>
    public static decimal Drastic(decimal a, decimal b) => a == 0m ? b : b == 0m ? a : 1m;
}

/// <summary>
/// Helper class for set equality comparison
/// </summary>
public class SetEqualityComparer<T> : IEqualityComparer<ISet<T>> where T : IEquatable<T>
{
    /// <summary>Two sets are equal iff they contain the same elements ($A \subseteq B \wedge B \subseteq A$).</summary>
    public bool Equals(ISet<T>? x, ISet<T>? y)
    {
        if (x is null && y is null)
        {
            return true;
        }

        if (x is null || y is null)
        {
            return false;
        }

        return x.SetEquals(y);
    }

    /// <summary>Order-independent hash code from the elements (consistent with set equality).</summary>
    public int GetHashCode(ISet<T> obj)
    {
        int hash = obj.Count;
        foreach (var element in obj)
        {
            hash += element?.GetHashCode() ?? 0;
        }

        return hash;
    }
}
