using AxiomSharp.Combinatorics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
// Inside the AxiomSharp.* namespaces the name "Combinatorics" resolves to the namespace, so the static
// class is imported under an alias here. Client code outside AxiomSharp.* can write Combinatorics.Factorial(n).
using Comb = AxiomSharp.Combinatorics.Combinatorics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/combinatorics.md.</summary>
public class CombinatoricsExamples
{
    [Fact]
    public void CountingFormulas()
    {
        #region CountingFormulas
        // Permutations P_n = n!  and with repetition P_n^(n1,...,nr) = n! / (n1! ... nr!)
        BigInteger p3 = Permutations.WithoutRepetition(3);                    // 6
        BigInteger mississippi = Permutations.WithRepetition(1, 4, 4, 2);     // 11! / (1! 4! 4! 2!) = 34650

        // Variations V_n^k = n!/(n-k)!  and  n^k with repetition
        BigInteger v63 = Variations.WithoutRepetition(6, 3);                  // 6·5·4 = 120
        BigInteger toto = Variations.WithRepetition(3, 11);                   // 3^11 = 177147

        // Combinations C(n,k) = n!/(k!(n-k)!)  and  C(n+k-1, k) with repetition
        BigInteger lotto = Combinations.WithoutRepetition(49, 6);             // 13983816
        BigInteger multiset = Combinations.WithRepetition(3, 2);              // C(4,2) = 6
        #endregion

        Assert.Equal(6, p3);
        Assert.Equal(34650, mississippi);
        Assert.Equal(120, v63);
        Assert.Equal(177147, toto);
        Assert.Equal(13983816, lotto);
        Assert.Equal(6, multiset);
    }

    [Fact]
    public void BinomialCoefficients()
    {
        #region BinomialCoefficients
        BigInteger c10_6 = Comb.BinomialCoefficient(10, 6);              // 210 = C(10,4) (symmetry)
        BigInteger outOfRange = Comb.BinomialCoefficient(5, 7);          // 0, no exception
        BigInteger big = Comb.BinomialCoefficient(100, 50);              // exact, 30 digits

        // Pascal's triangle: row n holds C(n,0), ..., C(n,n); also the coefficients of (a+b)^n
        var triangle = new PascalsTriangle(maxRows: 10);
        IReadOnlyList<BigInteger> row4 = triangle.GetRow(4);             // 1, 4, 6, 4, 1
        BigInteger entry = triangle.GetBinomialCoefficient(9, 4);        // 126 = C(8,3) + C(8,4)
        #endregion

        Assert.Equal(210, c10_6);
        Assert.Equal(0, outOfRange);
        Assert.Equal(BigInteger.Parse("100891344545564193334812497256"), big);
        Assert.Equal(new BigInteger[] { 1, 4, 6, 4, 1 }, row4);
        Assert.Equal(126, entry);
        Assert.Equal(triangle.GetBinomialCoefficient(8, 3) + triangle.GetBinomialCoefficient(8, 4), entry);
    }

    [Fact]
    public void Enumeration()
    {
        #region Enumeration
        // Lazy enumeration of the arrangements counted above (immutable lists, input order = lexicographic order)
        var perms = Permutations.Generate(new[] { 1, 2, 3 })
            .Select(p => string.Concat(p)).ToList();                      // 123, 132, 213, 231, 312, 321

        var variations = Variations.GenerateWithoutRepetition(new[] { 1, 2, 3 }, 2)
            .Select(v => string.Concat(v)).ToList();                      // 12, 13, 21, 23, 31, 32

        var combinations = Combinations.GenerateWithoutRepetition(new[] { 1, 2, 3, 4 }, 2)
            .Select(c => string.Concat(c)).ToList();                      // 12, 13, 14, 23, 24, 34
        #endregion

        Assert.Equal(new[] { "123", "132", "213", "231", "312", "321" }, perms);
        Assert.Equal(new[] { "12", "13", "21", "23", "31", "32" }, variations);
        Assert.Equal(new[] { "12", "13", "14", "23", "24", "34" }, combinations);
    }

    [Fact]
    public void SpecialNumbers()
    {
        #region SpecialNumbers
        // Stirling numbers of the second kind S(5,k): partitions of a 5-set into k blocks
        var stirling = Enumerable.Range(1, 5).Select(k => Comb.StirlingSecondKind(5, k)).ToArray(); // 1, 15, 25, 10, 1

        // Bell numbers B(n) = Σ_k S(n,k): partitions of an n-set
        BigInteger bell5 = Comb.BellNumber(5);               // 52

        // Catalan numbers C_n = C(2n,n)/(n+1)
        var catalan = Enumerable.Range(0, 6).Select(Comb.CatalanNumber).ToArray(); // 1, 1, 2, 5, 14, 42

        // Fibonacci and Lucas numbers, exact for any n
        BigInteger fib50 = Comb.FibonacciNumber(50);         // 12586269025
        BigInteger lucas10 = DiscreteStructures.LucasNumber(10); // 123
        #endregion

        Assert.Equal(new BigInteger[] { 1, 15, 25, 10, 1 }, stirling);
        Assert.Equal(52, bell5);
        Assert.Equal(new BigInteger[] { 1, 1, 2, 5, 14, 42 }, catalan);
        Assert.Equal(12586269025, fib50);
        Assert.Equal(123, lucas10);
    }

    [Fact]
    public void PartitionsAndDerangements()
    {
        #region PartitionsAndDerangements
        BigInteger p10 = DiscreteStructures.PartitionCount(10);              // 42 partitions of 10
        var partitions4 = DiscreteStructures.GeneratePartitions(4)
            .Select(p => string.Join("+", p)).ToList();                      // 4, 3+1, 2+2, 2+1+1, 1+1+1+1

        BigInteger compositions = DiscreteStructures.CompositionCount(5, 3); // C(4,2) = 6 ordered splits

        // Derangements D(n) = (n-1)(D(n-1) + D(n-2)): permutations without fixed points
        var derangements = Enumerable.Range(0, 7).Select(DiscreteStructures.DerangementCount).ToArray();
        // 1, 0, 1, 2, 9, 44, 265
        #endregion

        Assert.Equal(42, p10);
        Assert.Equal(new[] { "4", "3+1", "2+2", "2+1+1", "1+1+1+1" }, partitions4);
        Assert.Equal(6, compositions);
        Assert.Equal(new BigInteger[] { 1, 0, 1, 2, 9, 44, 265 }, derangements);
    }

    [Fact]
    public void RecurrencesAndPaths()
    {
        #region RecurrencesAndPaths
        // a(n) = 1·a(n-1) + 1·a(n-2) with a(0)=0, a(1)=1 is the Fibonacci sequence
        BigInteger a10 = DiscreteStructures.SolveLinearRecurrence(
            10, new BigInteger[] { 0, 1 }, new BigInteger[] { 1, 1 });       // 55

        // Lattice paths (right/up) from (0,0) to (m,n): C(m+n, m); Dyck paths of length 2n: Catalan C_n
        BigInteger lattice = DiscreteStructures.LatticePathCount(3, 3);       // 20
        BigInteger dyck = DiscreteStructures.DyckPathCount(4);                // 14
        var paths = DiscreteStructures.GenerateLatticePaths(2, 1);            // RRU, RUR, URR

        // [x^n] (1-x)^(-k) = C(n+k-1, k-1)
        BigInteger coefficient = DiscreteStructures.NegativeBinomialCoefficient(3, 2); // 4
        #endregion

        Assert.Equal(55, a10);
        Assert.Equal(20, lattice);
        Assert.Equal(14, dyck);
        Assert.Equal(new[] { "RRU", "RUR", "URR" }, paths);
        Assert.Equal(4, coefficient);
    }

    [Fact]
    public void InclusionExclusionWithSteps()
    {
        #region InclusionExclusionWithSteps
        var sets = new ISet<int>[] { new HashSet<int> { 1, 2, 3 }, new HashSet<int> { 3, 4 }, new HashSet<int> { 3, 5 } };
        // |A| + |B| + |C| - (|A∩B| + |A∩C| + |B∩C|) + |A∩B∩C| = 7 - 3 + 1
        Solution<int> union = Steps.Capture(() => DiscreteStructures.InclusionExclusionUnion(sets));
        // union.Value == 5; union.Steps has one step per subset size and the final size
        #endregion

        Assert.Equal(5, union.Value);
        Assert.Equal(4, union.Steps.Count);
    }

    [Fact]
    public void GeneratingFunctionsAndMultisets()
    {
        #region GeneratingFunctionsAndMultisets
        // [x^n] x / (1 - x - x^2): the Fibonacci numbers
        var fib = DiscreteStructures.ExtractCoefficients(
            [Rational.Zero, Rational.One], [Rational.One, -1, -1], terms: 8); // 0, 1, 1, 2, 3, 5, 8, 13

        // Distinct arrangements of the multiset {a, a, b}: 3!/(2!1!) = 3
        var words = Permutations.GenerateDistinct("aab").Select(w => string.Concat(w)).ToList(); // aab, aba, baa
        #endregion

        Assert.Equal(new BigInteger[] { 0, 1, 1, 2, 3, 5, 8, 13 }, fib);
        Assert.Equal(new[] { "aab", "aba", "baa" }, words);
    }

    [Fact]
    public void SumsAndMeans()
    {
        #region SumsAndMeans
        // Faulhaber: 1^3 + ... + 10^3 = (10·11/2)^2
        Rational cubes = FiniteSums.PowerSum(3, 10);                      // 3025
        Rational geometric = FiniteSums.Geometric(1, 2, 10);              // 1 + 2 + ... + 512 = 1023

        // Sum over an expression, one recorded step per term
        var k = Expression.Variable("k");
        Solution<Rational> squares = Steps.Capture(() => FiniteSums.Sum(k * k, k, 1, 4)); // 30

        // Means of 1, 2, 4 and the exact order H <= G <= A <= Q
        Rational[] x = [1, 2, 4];
        MeanChain chain = Means.Chain(x);   // H = 12/7, G = 2, A = 7/3, Q = sqrt(7) (approximate)
        #endregion

        Assert.Equal(3025, cubes);
        Assert.Equal(1023, geometric);
        Assert.Equal(30, squares.Value);
        Assert.Equal(new Rational(12, 7), chain.Harmonic);
        Assert.Equal(new Rational(2), chain.Geometric);
        Assert.Equal(new Rational(7, 3), chain.Arithmetic);
        Assert.True(chain.IsOrdered);
        Assert.True(Rational.Abs(chain.Quadratic * chain.Quadratic - 7) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void AlgebraicProducts()
    {
        var (k, n) = (Expression.Variable("k"), Expression.Variable("n"));

        #region AlgebraicProducts
        // k^2 + 1 has complex zeros: exp of log-gamma sums over its roots
        ClosedProduct finite = FiniteProducts.ClosedForm(k * k + 1, k, 1, n)!;
        InfiniteProduct cubic = InfiniteProducts.Evaluate(1 - 2 / (k * k * k), k, 1)!;
        Rational value = cubic.Value!.Evaluate(EvaluationContext.Empty.WithDigits(30));   // negative: the first factor is -1
        #endregion

        // 2 * 5 * 10 * 17
        Assert.Equal(1700.0, finite.Value.Evaluate(EvaluationContext.Empty.With("n", 4).WithDigits(30)).ToDouble(), 1e-9);
        double partial = 1;
        for (int i = 1; i <= 100_000; i++)
        {
            partial *= 1 - 2 / Math.Pow(i, 3);
        }

        Assert.Equal(partial, value.ToDouble(), 1e-8);
    }

    [Fact]
    public void ClosedForms()
    {
        #region ClosedForms
        var k = Expression.Variable("k");
        var n = Expression.Variable("n");
        var x = Expression.Variable("x");

        // polynomials: 1^8 + 2^8 + ... + n^8
        ClosedSum powers = FiniteSums.ClosedForm(Expression.Pow(k, 8), k, 1, n)!;

        // polynomial times q^k with a parameter q = x; q = 1 is listed as an exception
        ClosedSum weighted = FiniteSums.ClosedForm(k * Expression.Pow(x, k), k, 1, n)!;
        SumCase atOne = weighted.Exceptions[0];                          // bases [x], value n(n+1)/2

        // Gosper's algorithm: telescoping quotients and factorials
        ClosedSum reciprocals = FiniteSums.ClosedForm(1 / (k * (k + 1)), k, 1, n)!;   // 1 - 1/(n+1)
        ClosedSum factorials = FiniteSums.ClosedForm(k * Fn.Factorial(k), k, 1, n)!; // (n+1)! - 1

        // integer and half-integer poles: harmonic numbers, here 2 H_n - 1 + 1/(n+1)
        ClosedSum harmonic = FiniteSums.ClosedForm(1 / k + 1 / (k + 1), k, 1, n)!;

        // binomial coefficients: n 2^(n-1) and C(2n, n)
        var binomial = Fn.Factorial(n)
            / (Fn.Factorial(k) * Fn.Factorial(n - k));
        ClosedSum mean = FiniteSums.ClosedForm(k * binomial, k, 0, n)!;
        ClosedSum vandermonde = FiniteSums.ClosedForm(binomial * binomial, k, 0, n)!;

        // alternating squares: 0 for odd n, (-1)^m C(2m, m) for n = 2m
        ClosedSum alternating = FiniteSums.ClosedForm(Expression.Pow(-1, k) * binomial * binomial, k, 0, n)!;

        // no closed form of this kind
        ClosedSum? none = FiniteSums.ClosedForm(Expression.Pow(2, k) / k, k, 1, n);   // null

        // other rational and parameter poles: (psi'(a/2) - psi'(n + 1 + a/2)) / 4
        var a = Expression.Variable("a");
        ClosedSum trigamma = FiniteSums.ClosedForm(1 / Expression.Pow(2 * k + a, 2), k, 0, n)!;
        #endregion

        // 1/9 + 1/25 for a = 3 and n = 1
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        var two = trigamma.Value.Evaluate(EvaluationContext.Empty.WithDigits(30).With(n.Is(1), a.Is(3)));
        Assert.True(Rational.Abs(two - new Rational(34, 225)) < Rational.Pow(10, -25));

        Assert.Equal(FiniteSums.PowerSum(8, 20), powers.Value.Evaluate(n.Is(20)));
        Assert.Equal(1538, weighted.Value.Evaluate(n.Is(7), x.Is(2)));      // 6·2^8 + 2
        Assert.Equal(x, Assert.Single(atOne.Bases));
        Assert.Equal(28, atOne.Value.Evaluate(n.Is(7), x.Is(1)));
        Assert.Equal(new Rational(9, 10), reciprocals.Value.Evaluate(n.Is(9)));
        Assert.Equal(719, factorials.Value.Evaluate(n.Is(5)));              // 6! - 1
        Assert.Equal(new Rational(56, 15), harmonic.Value.Evaluate(n.Is(5)));  // 2·137/60 - 1 + 1/6
        Assert.Equal(80, mean.Value.Evaluate(n.Is(5)));                     // 5·2^4
        Assert.Equal(252, vandermonde.Value.Evaluate(n.Is(5)));             // C(10, 5)
        Assert.Equal(-20, alternating.Value.Evaluate(n.Is(6)));             // -C(6, 3)
        Assert.Null(none);
    }

    [Fact]
    public void Products()
    {
        #region Products
        var k = Expression.Variable("k");
        var n = Expression.Variable("n");

        // telescoping: (n + 1)/(2n)
        ClosedProduct telescoping = FiniteProducts.ClosedForm(1 - 1 / (k * k), k, 2, n)!;

        // factorials and powers: 2^(n(n+1)/2) n!
        ClosedProduct mixed = FiniteProducts.ClosedForm(Expression.Pow(Expression.Constant(2), k) * k, k, 1, n)!;

        // a parameter shift: Gamma(n + 1 + a) / Gamma(1 + a)
        var a = Expression.Variable("a");
        ClosedProduct shifted = FiniteProducts.ClosedForm(k + a, k, 1, n)!;

        // parameter coefficients: a^n Gamma(n + 1 + b/a) / Gamma(1 + b/a), for a != 0
        var b = Expression.Variable("b");
        ClosedProduct linear = FiniteProducts.ClosedForm(a * k + b, k, 1, n)!;

        // real irrational zeros: gamma values at n + 1 -+ sqrt 2
        ClosedProduct surds = FiniteProducts.ClosedForm(k * k - 2, k, 1, n)!;

        // factors of higher degree telescope: n^2 + n + 1 and (1 + a)/((n + 1)^2 + a)
        ClosedProduct quadratics = FiniteProducts.ClosedForm((k * k + k + 1) / (k * k - k + 1), k, 1, n)!;
        ClosedProduct letters = FiniteProducts.ClosedForm((k * k + a) / ((k + 1) * (k + 1) + a), k, 1, n)!;

        // infinite products: the value 2/pi (Wallis) and a divergent one
        InfiniteProduct wallis = InfiniteProducts.Evaluate(1 - 1 / (4 * k * k), k, 1)!;
        InfiniteProduct divergent = InfiniteProducts.Evaluate(1 + 1 / k, k, 1)!;       // DivergesToInfinity, no value

        // complex zeros pair up by the reflection formula: sinh(pi)/pi
        InfiniteProduct hyperbolic = InfiniteProducts.Evaluate(1 + 1 / (k * k), k, 1)!;

        // with a letter: sin(pi a)/(pi a)
        InfiniteProduct sine = InfiniteProducts.Evaluate(1 - a * a / (k * k), k, 1)!;
        #endregion

        Assert.Equal(new Rational(111), quadratics.Value.Evaluate(n.Is(10)));
        Assert.Equal(new Rational(3, 102), letters.Value.Evaluate(n.Is(9), a.Is(2)));
        Assert.Equal(2 / Math.PI, sine.Value!.Evaluate(a.Is(new Rational(1, 2))).ToDouble(), 1e-12);
        Assert.Equal(Math.Sinh(Math.PI) / Math.PI, hyperbolic.Value!.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(new Rational(11, 20), telescoping.Value.Evaluate(n.Is(10)));
        Assert.Equal(1024 * 24, mixed.Value.Evaluate(n.Is(4)));
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        // 3 * 4 * 5 for a = 2 and n = 3
        Assert.Equal(60, shifted.Value.Evaluate(n.Is(3), a.Is(2)).ToDouble(), 1e-9);
        // (2*1 + 1)(2*2 + 1)(2*3 + 1) = 3 * 5 * 7
        Assert.Equal(105, linear.Value.Evaluate(n.Is(3), a.Is(2), b.Is(1)).ToDouble(), 1e-9);
        // (1 - 2)(4 - 2)(9 - 2) = -14
        Assert.Equal(-14, surds.Value.Evaluate(n.Is(3)).ToDouble(), 1e-9);
        Assert.Equal(ProductBehaviour.Converges, wallis.Behaviour);
        Assert.Equal(2 / Math.PI, wallis.Value!.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(ProductBehaviour.DivergesToInfinity, divergent.Behaviour);
        Assert.Null(divergent.Value);
    }

    [Fact]
    public void Telescoping()
    {
        #region Telescoping
        var k = Expression.Variable("k");
        var n = Expression.Variable("n");
        static Expression Factorial(Expression a) => Fn.Factorial(a);
        var binomial = Factorial(n) / (Factorial(k) * Factorial(n - k));

        // Franel numbers, the sum of C(n,k)^3: a recurrence of order two
        SumRecurrence franel = FiniteSums.Telescope(Expression.Pow(binomial, 3), k, n)!;

        // Vandermonde: sum of C(n,k) C(2n,k) = C(3n,n), from a recurrence of order one
        var other = Factorial(2 * n) / (Factorial(k) * Factorial(2 * n - k));
        ClosedSum vandermonde = FiniteSums.ClosedForm(binomial * other, k, 0, n)!;

        // a parameter: S(n+1) = (x+1) S(n) for the sum of C(n,k) x^k
        var x = Expression.Variable("x");
        SumRecurrence binomialTheorem = FiniteSums.Telescope(binomial * Expression.Pow(x, k), k, n)!;

        // the terms beyond the support vanish: the sum of C(n,k) over 0 <= k <= 2n is 2^n
        ClosedSum beyond = FiniteSums.ClosedForm(binomial, k, 0, 2 * n)!;

        // a parameter in the closed form, C(m+n, n), written with gamma quotients
        var m = Expression.Variable("m");
        var choose = Factorial(m) / (Factorial(n - k) * Factorial(m - n + k));
        ClosedSum chu = FiniteSums.ClosedForm(binomial * choose, k, 0, n)!;

        // Fibonacci: the sum of C(n-k,k) over the range 0 <= k <= n/2 satisfies S(n+2) = S(n+1) + S(n)
        var diagonal = Factorial(n - k) / (Factorial(k) * Factorial(n - 2 * k));
        SumRecurrence fibonacci = FiniteSums.Telescope(diagonal, k, n)!;
        #endregion

        Assert.Equal(2, fibonacci.Order);
        Assert.Equal(-fibonacci.Coefficients[2], fibonacci.Coefficients[1]);
        Assert.Equal(-fibonacci.Coefficients[2], fibonacci.Coefficients[0]);

        // (n+2)^2 S(n+2) = (7n^2 + 21n + 16) S(n+1) + 8 (n+1)^2 S(n)
        Assert.Equal(2, franel.Order);
        Assert.Equal(Polynomial.Of(-8, -16, -8), franel.Coefficients[0]);
        Assert.Equal(Polynomial.Of(-16, -21, -7), franel.Coefficients[1]);
        Assert.Equal(Polynomial.Of(4, 4, 1), franel.Coefficients[2]);
        Assert.Equal(84, vandermonde.Value.Evaluate(n.Is(3)));                 // C(9, 3)
        Assert.Equal(32, beyond.Value.Evaluate(n.Is(5)));
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        Assert.Equal(35, chu.Value.Evaluate([n.Is(3), m.Is(4)]));             // C(7, 3)
        Assert.Equal(["x"], binomialTheorem.Parameters);
        Assert.Equal(-3, binomialTheorem.ParameterCoefficients[0].ToExpression().Evaluate(x.Is(2)));
        Assert.Equal(1, binomialTheorem.ParameterCoefficients[1].ToExpression().Evaluate(x.Is(2)));
    }

    [Fact]
    public void HypergeometricClosedForm()
    {
        #region HypergeometricClosedForm
        var n = Expression.Variable("n");
        var k = Expression.Variable("k");
        static Expression F(Expression a) => Fn.Factorial(a);

        // sum_k binom(n, 2k) 4^k has a recurrence of order two: (3^n + (-1)^n)/2
        var even = FiniteSums.ClosedForm(F(n) / (F(2 * k) * F(n - 2 * k)) * Expression.Pow(4, k), k, 0, n)!;

        // Franel numbers: a recurrence of order two, but no hypergeometric solution
        var cubes = Expression.Pow(F(n) / (F(k) * F(n - k)), 3);
        var none = FiniteSums.ClosedForm(cubes, k, 0, n);          // null
        var recurrence = FiniteSums.Telescope(cubes, k, n)!;       // order 2
        #endregion

        Assert.Equal(new Rational(121), even.Value.Evaluate(new Dictionary<string, Rational> { ["n"] = 5 }));
        Assert.Null(none);
        Assert.Equal(2, recurrence.Order);
    }

    [Fact]
    public void BinomialExpression()
    {
        #region BinomialExpression
        var n = Expression.Variable("n");
        var k = Expression.Variable("k");

        var third = Expression.Binomial(n, 3);                       // n (n-1) (n-2) / 6
        var half = Expression.Binomial(1.Over(2), 2);                // -1/8
        var row = FiniteSums.ClosedForm(Expression.Binomial(n, k), k, 0, n);   // 2^n
        #endregion

        Assert.Equal(35.Over(16), third.Evaluate(n.Is(7.Over(2))));
        Assert.Equal(Expression.Constant(-1.Over(8)), half);
        Assert.Equal(32, row!.Value.Evaluate(n.Is(5)));
    }

    [Fact]
    public void ExpandedAndLetters()
    {
        #region ExpandedAndLetters
        var n = Expression.Variable("n");
        var k = Expression.Variable("k");
        var a = Expression.Variable("a");
        var x = Expression.Variable("x");

        // the denominator is (k + a)^2: digamma and trigamma terms
        var sum = FiniteSums.ClosedForm(k / (Expression.Pow(k, 2) + 2 * a * k + Expression.Pow(a, 2)), k, 1, n);

        // three factors (k + a)(k + a + 1)(k + a + 2), written expanded
        var cubic = Expression.Pow(k, 3) + (3 * a + 3) * Expression.Pow(k, 2) + (3 * a * a + 6 * a + 2) * k + a * (a + 1) * (a + 2);
        var three = FiniteSums.ClosedForm(1 / cubic, k, 1, n);

        // S(n+1) = (1 + x^a) S(n)
        var r = FiniteSums.Telescope(Expression.Binomial(n, k) * Expression.Pow(x, a * k), k, n)!;
        var ratio = -r.Coefficient(0).Evaluate(x.Is(2), a.Is(3), n.Is(0)) / r.Coefficient(1).Evaluate(x.Is(2), a.Is(3), n.Is(0));
        #endregion

        Assert.NotNull(sum);
        Assert.NotNull(three);
        Assert.Equal(1.0 / 24, three.Value.Evaluate(("n", 1), ("a", 1)).ToDouble(), 12);
        Assert.Equal(9, ratio);
    }

    [Fact]
    public void TrigonometricSums()
    {
        #region TrigonometricSums
        var k = Expression.Variable("k");
        var n = Expression.Variable("n");
        var x = Expression.Variable("x");

        ClosedSum sum = FiniteSums.ClosedForm(k * Fn.Sin(k * x) + 3 * Fn.Cos(2 * k * x), k, 1, n)!;

        // the formula divides by sin(x/2) and sin(x); the cases cover x, 2x or both being multiples of 2 pi
        SumAngleCase both = sum.AngleCases.Single(c => c.Frequencies.Count == 2);   // 3 n
        #endregion

        var at = EvaluationContext.Empty.WithDigits(30).With("n", 5).With("x", new Rational(1, 2));
        var expected = Enumerable.Range(1, 5).Sum(i => i * Math.Sin(i * 0.5) + 3 * Math.Cos(i));
        Assert.Equal(expected, sum.Value.Evaluate(at).ToDouble(), 9);
        Assert.Equal(new Rational(15), both.Value.Evaluate(at.With("x", 0)));
    }

    [Fact]
    public void TelescopingFamilies()
    {
        #region TelescopingFamilies
        var k = Expression.Variable("k");
        var x = Expression.Variable("x");
        var halved = x / Fn.Pow(2, k);

        InfiniteProduct cosines = InfiniteProducts.Evaluate(Fn.Cos(halved), k, 1)!;   // sin(x)/x, sin(x) != 0
        InfiniteProduct powers = InfiniteProducts.Evaluate(1 + Fn.Pow(x, Fn.Pow(2, k)), k, 0)!;   // 1/(1-x), |x| < 1
        #endregion

        Assert.Equal(Math.Sin(2) / 2, cosines.Value!.Evaluate(("x", 2)).ToDouble(), 12);
        Assert.Equal(2, cosines.Requirements.Length);   // 2x != 0 and sin(2x) != 0
        Assert.Equal(new Rational(3), powers.Value!.Evaluate(("x", new Rational(2, 3))));
        Assert.Equal(2, powers.Requirements.Length);
    }

    [Fact]
    public void RestrictedPartitionCounts()
    {
        #region RestrictedPartitionCounts
        var x = Expression.Variable("x");

        var ways = RestrictedPartitions.Count(100, [1, 2, 5]);          // 541
        var odd = RestrictedPartitions.DistinctCount(10);              // 10
        var ordered = RestrictedPartitions.CompositionCount(10, [1, 2]); // 89
        Expression generating = RestrictedPartitions.GeneratingFunction([1, 2, 5], x);
        QuasiPolynomial formula = RestrictedPartitions.Formula([1, 2, 3]);   // period 6, degree 2
        var large = formula[1_000_000];                                 // 83333833334
        #endregion

        Assert.Equal(541, ways);
        Assert.Equal(10, odd);
        Assert.Equal(89, ordered);
        Assert.Equal(6, formula.Period);
        Assert.Equal(83333833334, large);
        Assert.Equal(new Rational(256, 93), generating.Evaluate(("x", new Rational(1, 2))));
    }
}
