using System.Collections.Immutable;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.GraphTheory;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Logic;
using AxiomSharp.NumberTheory;
using AxiomSharp.Sets;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Solving;

namespace AxiomSharp.Samples.AdvancedMath;

/// <summary>
/// Advanced mathematical demonstrations showcasing sophisticated AxiomSharp capabilities
/// </summary>
public class Program
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("🔬 AxiomSharp Advanced Mathematics Samples");
        Console.WriteLine("==========================================\n");

        if (args.Length > 0)
        {
            await RunSpecificDemoAsync(args[0]);
        }
        else
        {
            await RunAllDemosAsync();
        }
    }

    private static async Task RunAllDemosAsync()
    {
        Console.WriteLine("Running all advanced mathematics demos...\n");

        await NumberTheoryDemoAsync();
        await GroupTheoryDemoAsync();
        await GraphTheoryDemoAsync();
        await TopologyDemoAsync();
        await LinearAlgebraDemoAsync();
        await AdvancedSetTheoryDemoAsync();
        await ComplexAnalysisDemoAsync();
        await AbstractAlgebraDemoAsync();
        await GenericAlgebraDemoAsync();
        await SolverDemoAsync();

        Console.WriteLine("\n🎓 All advanced mathematics demos completed!");
    }

    private static async Task RunSpecificDemoAsync(string demoName)
    {
        Console.WriteLine($"Running demo: {demoName}\n");

        switch (demoName.ToLowerInvariant())
        {
            case "numbertheory":
                await NumberTheoryDemoAsync();
                break;
            case "grouptheory":
                await GroupTheoryDemoAsync();
                break;
            case "graphtheory":
                await GraphTheoryDemoAsync();
                break;
            case "topology":
                await TopologyDemoAsync();
                break;
            case "linearalgebra":
                await LinearAlgebraDemoAsync();
                break;
            case "settheory":
                await AdvancedSetTheoryDemoAsync();
                break;
            case "complex":
                await ComplexAnalysisDemoAsync();
                break;
            case "algebra":
                await AbstractAlgebraDemoAsync();
                break;
            case "generic":
                await GenericAlgebraDemoAsync();
                break;
            case "solver":
                await SolverDemoAsync();
                break;
            default:
                Console.WriteLine($"Unknown demo: {demoName}");
                Console.WriteLine("Available demos: numbertheory, grouptheory, graphtheory, topology, linearalgebra, settheory, complex, algebra, generic, solver");
                break;
        }
    }

    #region Solver Demo

    private static async Task SolverDemoAsync()
    {
        PrintDemoHeader("One Solver for Equations, Systems and Conditions");

        var scope = new SymbolScope();
        scope.Variables(out var x, out var y, out var z);

        Show("x + y = 10, xy = 21, x > y", Solver.Solve([(x + y, 10), (x * y, 21)], [x, y], x > y));
        Show("x + y = 10", Solver.Solve([(x + y, 10)], [x, y]));
        Show("x² + y² = 5, xy = 2", Solver.Solve([(x * x + y * y, 5), (x * y, 2)], [x, y]));
        Show("x² + y² = 1, x + y = 3", Solver.Solve([(x * x + y * y, 1), (x + y, 3)], [x, y]));
        Show("x = cos y, y = sin x", Solver.Solve([(x, Expression.Cos(y)), (y, Expression.Sin(x))], [x, y]));
        scope.Integer(out var m);
        scope.Integer(out var n);
        Show("m² + n² = 25 with integers 0 < m < n", Solver.Solve([(m * m + n * n, 25)], [m, n], m > 0, n > m));
        Show("m² - 3n² = 2 with integers", Solver.Solve(m * m - 3 * n * n - 2, m, n));
        var pell = Solver.Solve([(m * m - 2 * n * n, 1)], [m, n], m > 0, n > 0);
        Console.WriteLine($"m² - 2n² = 1 with positive integers: the first of infinitely many\n  {pell.Point.At(0)}; {pell.Point.At(1)}; {pell.Point.At(2)}\n  [{pell.Method}, {pell.Status}]");
        var golden = Solver.Solve([(m * m + m * n - n * n, 1)], [m, n], m > 0, n > 0).Point;
        Console.WriteLine($"m² + mn - n² = 1 with positive integers: Fibonacci numbers\n  {golden.At(0)}; {golden.At(1)}; {golden.At(2)}; {golden.At(3)}");
        Show("3m + 5n = 1 (integers)", Solver.Solve([(3 * m + 5 * n, 1)], [m, n]));
        Show("5m + 3n = 29 (integers, not negative)", Solver.Solve([(5 * m + 3 * n, 29)], [m, n], m >= 0, n >= 0));
        Show("xy as large as possible, x + y = 20", Solver.Maximize(x * y, [x, y], (x + y).EqualTo(20)));
        Show("xy(6 - x - y) as large as possible in the triangle x, y >= 0, x + y <= 6", Solver.Maximize(x * y * (6 - x - y), [x, y], x >= 0 & y >= 0 & x + y <= 6));
        Show("open box with the surface 12 and the largest volume", Solver.Maximize(x * y * z, [x, y, z], (x * y + 2 * x * z + 2 * y * z).EqualTo(12), x > 0 & y > 0 & z > 0));
        Show("x + 1/x as small as possible, x > 0", Solver.Minimize(x + 1 / x, [x], x > 0));
        Show("x/y + y/x as small as possible, x, y > 0 (one point of the ray x = y)", Solver.Minimize(x / y + y / x, [x, y], x > 0 & y > 0));
        Show("x² < 4 and x > 0", Solver.Solve(x * x < 4 & x > 0, x));
        Show("two jobs (3 h, 2 h) on one machine, x not before 1 h: earliest end z", Solver.Minimize(z, [x, y, z],
            x + 3 <= y | y + 2 <= x, x >= 1 & y >= 0, x + 3 <= z & y + 2 <= z));
        scope.Binary(out var big);
        scope.Binary(out var small);
        Show("10 pieces, at most 8 per machine; switching on costs 10 or 2, a piece 1 or 3: cheapest plan",
            Solver.Minimize(10 * big + x + 2 * small + 3 * y, [big, small, x, y],
                (x + y).EqualTo(10) & x >= 0 & y >= 0 & x <= 8 * big & (!small).Implies(y.EqualTo(0)) & y <= 8));
        scope.Integer(out var i);
        scope.Integer(out var j);
        Show("2j = i² + i in integers (triangular numbers)", Solver.Solve([(2 * j, i * i + i)], [i, j]));
        ShowOde("y' + y/x = x", Solver.Differential((x, y, dy) => dy + y / x - x));
        ShowOde("y'' + y = 0, y(0) = 1, y'(0) = 0", Solver.Differential((x, y, dy, d2y) => d2y + y).At(0, 1, 0));
        var (stiffness, mass, damping) = (Expression.Variable("k"), Expression.Variable("m"), Expression.Variable("c"));
        ShowOde("y'' + k y = 0 with any number k", Solver.Differential((x, y, dy, d2y) => d2y + stiffness * y));
        ShowOde("m y'' + c y' + k y = 0 for m = 1, c = 2, k = 5, y(0) = 1, y'(0) = 0",
            Solver.Differential((x, y, dy, d2y) => mass * d2y + damping * dy + stiffness * y).For(mass.Is(1), damping.Is(2), stiffness.Is(5)).At(0, 1, 0));
        ShowOde("y' = y², y(0) = 1", Solver.Differential((x, y, dy) => dy - y * y).At(0, 1));
        var rotation = Solver.DifferentialSystem((t, u, v) => [v, -u]).At(0, 1, 0);
        Console.WriteLine($"x' = y, y' = -x, start (1, 0)\n  {rotation}\n  [{rotation.Method}, {rotation.Status}]");
        var decay = Solver.DifferentialSystem((t, u, v) => [-stiffness * u, stiffness * u - damping * v]).At(0, 1, 0);
        Console.WriteLine($"x' = -k x, y' = k x - c y, start (1, 0)\n  {decay}\n  [{decay.Method}, {decay.Status}]");
        scope.Variable(out var way); scope.Variable(out var speed); scope.Variable(out var time);
        Console.WriteLine($"36 km at 72 km/h: {Solver.Solve(speed * time - way, time, speed.Is(72.KilometersPerHour()), way.Is(36.Kilometers()))}");
        try { Solver.Solve(speed + time - way, time, speed.Is(72.KilometersPerHour()), way.Is(36.Kilometers())); }
        catch (DimensionalAnalysisException e) { Console.WriteLine($"speed + time = way: {e.Message}"); }
        var swing = Solver.Differential((t, y, dy, d2y) => mass * d2y + stiffness * y).For(mass.Is(2.Kilograms()), stiffness.Is(Quantity.Parse("8 N/m")))
            .At(0.Seconds(), Quantity.Parse("10 cm"), 0.MetersPerSecond()).ValueAt(1.Seconds());
        Console.WriteLine($"2 kg on a spring with 8 N/m, 10 cm at the start, after 1 s: {swing.Value.ToDouble():F3} {swing.Unit}");
        scope.Variable(out var minutes, PhysicalUnit.Parse("min"), Domain.Integers);
        Console.WriteLine($"whole minutes for 400 m at 1 m/s: {Solver.Minimize(minutes, [minutes], speed * minutes >= way, speed.Is(1.MetersPerSecond()), way.Is(400.Meters()))}");
        ShowQueens(8);
        ShowSudoku("53..7.... 6..195... .98....6. 8...6...3 4..8.3..1 7...2...6 .6....28. ...419..5 ....8..79");

        await Task.CompletedTask;

        // one queen per row and column, at most one per diagonal: variable r * n + c + 1 is "queen in row r, column c"
        static void ShowQueens(int n)
        {
            var sat = new AxiomSharp.Logic.SatSolver();
            var cells = (from r in Enumerable.Range(0, n) from c in Enumerable.Range(0, n) select (r, c, v: r * n + c + 1)).ToList();
            foreach (var line in cells.GroupBy(p => p.r).Concat(cells.GroupBy(p => p.c)))
            {
                sat.AddExactlyOne([.. line.Select(p => p.v)]);
            }

            foreach (var line in cells.GroupBy(p => p.r - p.c).Concat(cells.GroupBy(p => p.r + p.c)))
            {
                sat.AddAtMostOne([.. line.Select(p => p.v)]);
            }

            Console.WriteLine($"{n} queens that do not attack each other (SAT, {sat.ClauseCount} clauses)");
            if (sat.Solve())
            {
                foreach (var row in cells.GroupBy(p => p.r))
                {
                    Console.WriteLine("  " + string.Join(" ", row.Select(p => sat[p.v] ? "Q" : ".")));
                }
            }
        }

        // x[9r + c] is the digit in row r, column c
        static void ShowSudoku(string given)
        {
            var x = new SymbolScope().Variables("x", 81, Domain.Between(1, 9));
            var rules = Condition.True;
            foreach (int i in Enumerable.Range(0, 9))
            {
                rules &= Condition.AllDifferent(Enumerable.Range(0, 9).Select(j => x[9 * i + j]))
                    & Condition.AllDifferent(Enumerable.Range(0, 9).Select(j => x[9 * j + i]))
                    & Condition.AllDifferent(Enumerable.Range(0, 9).Select(j => x[9 * (3 * (i / 3) + j / 3) + 3 * (i % 3) + j % 3]));
            }

            foreach (var (i, digit) in given.Replace(" ", "").Index())
            {
                if (digit != '.')
                {
                    rules &= x[i].EqualTo(digit - '0');
                }
            }

            var s = Solver.Solve(rules, x);
            Console.WriteLine($"Sudoku [{s.Method}, {s.Status}]");
            foreach (var row in s.Point.Values.Chunk(9))
            {
                Console.WriteLine("  " + string.Join(" ", row.AsEnumerable()));
            }
        }

        static void ShowOde(string equation, DifferentialSolution s) => Console.WriteLine($"{equation}\n  {s}\n  [{s.Method}, {s.Status}]");

        static void Show(string problem, ProblemSolution s)
            => Console.WriteLine($"{problem}\n  {s}\n  [{s.Method}, {s.Status}, {(s.IsExact ? "exact" : "approximate")}]");
    }

    #endregion

    #region Number Theory Demo

    private static async Task NumberTheoryDemoAsync()
    {
        PrintDemoHeader("Number Theory Applications");

        Console.WriteLine("🔢 Prime Number Analysis");

        // Generate primes using sieve
        var primes = await GeneratePrimesUpToAsync(100);
        Console.WriteLine($"  Primes up to 100: {string.Join(", ", primes.Take(10))}... ({primes.Count} total)");

        // Prime factorization
        var number = 315;
        var factors = await PrimeFactorizationAsync(number);
        Console.WriteLine($"\n  Prime factorization of {number}:");
        Console.WriteLine($"  {number} = {string.Join(" × ", factors)}");

        // GCD and LCM calculations
        var a = 48;
        var b = 18;
        var gcd = CalculateGCD(a, b);
        var lcm = CalculateLCM(a, b);

        Console.WriteLine($"\n  GCD({a}, {b}) = {gcd}");
        Console.WriteLine($"  LCM({a}, {b}) = {lcm}");

        // Modular arithmetic
        Console.WriteLine($"\n📐 Modular Arithmetic:");
        var modBase = 13;
        var modExp = 10;
        var modResult = ModularExponentiation(2, modExp, modBase);
        Console.WriteLine($"  2^{modExp} mod {modBase} = {modResult}");

        // Euler's totient function
        var n = 12;
        var phi = EulerTotient(n);
        Console.WriteLine($"\n  φ({n}) = {phi} (numbers coprime to {n})");

        // Twin primes
        Console.WriteLine($"\n🔍 Twin Primes (up to 50):");
        var twinPrimes = await FindTwinPrimesAsync(50);
        foreach (var (p1, p2) in twinPrimes)
        {
            Console.WriteLine($"  ({p1}, {p2})");
        }
    }

    #endregion

    #region Group Theory Demo

    private static async Task GroupTheoryDemoAsync()
    {
        PrintDemoHeader("Group Theory Structures");

        Console.WriteLine("⚙️ Cyclic Groups");

        // Demonstrate Z_6 (integers modulo 6)
        Console.WriteLine("  Cayley table for Z₆ (addition modulo 6):");
        Console.WriteLine("    + | 0 1 2 3 4 5");
        Console.WriteLine("    --|------------");

        for (int i = 0; i < 6; i++)
        {
            Console.Write($"    {i} |");
            for (int j = 0; j < 6; j++)
            {
                Console.Write($" {(i + j) % 6}");
            }
            Console.WriteLine();
        }

        // Demonstrate group properties
        Console.WriteLine("\n  Group properties for Z₆:");
        Console.WriteLine("  • Closure: ✓ (all operations stay within the set)");
        Console.WriteLine("  • Associativity: ✓ ((a + b) + c = a + (b + c))");
        Console.WriteLine("  • Identity: 0 (a + 0 = a for all a)");
        Console.WriteLine("  • Inverse: each element has an additive inverse");

        // Subgroups
        Console.WriteLine("\n🔍 Subgroups of Z₆:");
        var subgroups = new[]
        {
            new[] { 0 },           // Trivial subgroup
            new[] { 0, 2, 4 },     // Even elements
            new[] { 0, 3 },        // Multiples of 3
            Enumerable.Range(0, 6).ToArray() // Whole group
        };

        foreach (var subgroup in subgroups)
        {
            Console.WriteLine($"  {{{string.Join(", ", subgroup)}}} - Order: {subgroup.Length}");
        }

        // Permutation groups
        Console.WriteLine("\n🔄 Symmetric Group S₃ (permutations of 3 elements):");
        var s3Elements = new[]
        {
            "e (identity)",
            "(1 2) (swap 1,2)",
            "(1 3) (swap 1,3)",
            "(2 3) (swap 2,3)",
            "(1 2 3) (cycle)",
            "(1 3 2) (cycle)"
        };

        Console.WriteLine($"  Elements: {string.Join(", ", s3Elements)}");
        Console.WriteLine($"  Order: 6 (3! = 6 permutations)");
        Console.WriteLine($"  Non-abelian: (1 2)(1 3) ≠ (1 3)(1 2)");
    }

    #endregion

    #region Graph Theory Demo

    private static async Task GraphTheoryDemoAsync()
    {
        PrintDemoHeader("Graph Theory Algorithms");

        Console.WriteLine("🕸️ Graph Construction and Analysis");

        // Create a sample graph
        var vertices = new[] { "A", "B", "C", "D", "E", "F" };
        var edges = new[]
        {
            ("A", "B", 4), ("A", "C", 2),
            ("B", "C", 1), ("B", "D", 5),
            ("C", "D", 8), ("C", "E", 10),
            ("D", "E", 2), ("D", "F", 6),
            ("E", "F", 3)
        };

        Console.WriteLine("  Graph representation:");
        Console.WriteLine("  Vertices: {" + string.Join(", ", vertices) + "}");
        Console.WriteLine("  Edges:");
        foreach (var (from, to, weight) in edges)
        {
            Console.WriteLine($"    {from} -- {to} (weight: {weight})");
        }

        // Graph properties
        Console.WriteLine($"\n📊 Graph Properties:");
        await Task.Yield(); // Yield control
        Console.WriteLine($"  Vertices: {vertices.Length}");
        Console.WriteLine($"  Edges: {edges.Length}");
        Console.WriteLine($"  Density: {2.0 * edges.Length / (vertices.Length * (vertices.Length - 1)):F3}");

        // Shortest path simulation (conceptual)
        Console.WriteLine($"\n🔍 Shortest Path Analysis (A to F):");
        Console.WriteLine($"  Using Dijkstra's algorithm:");
        Console.WriteLine($"  Path: A → C → D → E → F");
        Console.WriteLine($"  Total distance: 2 + 8 + 2 + 3 = 15");

        // Minimum spanning tree simulation
        Console.WriteLine($"\n🌳 Minimum Spanning Tree (Kruskal's algorithm):");
        var mstEdges = new[] { ("B", "C", 1), ("A", "C", 2), ("D", "E", 2), ("E", "F", 3), ("A", "B", 4) };
        Console.WriteLine($"  MST edges:");
        var totalWeight = 0;
        foreach (var (from, to, weight) in mstEdges)
        {
            Console.WriteLine($"    {from} -- {to} (weight: {weight})");
            totalWeight += weight;
        }
        Console.WriteLine($"  Total MST weight: {totalWeight}");

        // Graph coloring
        Console.WriteLine($"\n🎨 Graph Coloring:");
        var coloring = new Dictionary<string, string>
        {
            ["A"] = "Red",
            ["B"] = "Blue",
            ["C"] = "Green",
            ["D"] = "Red",
            ["E"] = "Blue",
            ["F"] = "Green"
        };

        Console.WriteLine($"  Vertex coloring (3 colors):");
        foreach (var vertex in vertices)
        {
            Console.WriteLine($"    {vertex}: {coloring[vertex]}");
        }
        Console.WriteLine($"  Chromatic number: 3");
    }

    #endregion

    #region Topology Demo

    private static async Task TopologyDemoAsync()
    {
        PrintDemoHeader("Topological Concepts");

        Console.WriteLine("🌐 Topological Spaces and Properties");

        // Metric spaces
        Console.WriteLine("📏 Metric Spaces:");
        Console.WriteLine("  Euclidean space R²:");
        var points = new[] { (0.0, 0.0), (3.0, 4.0), (1.0, 1.0) };

        Console.WriteLine("  Points: " + string.Join(", ", points.Select(p => $"({p.Item1}, {p.Item2})")));

        for (int i = 0; i < points.Length; i++)
        {
            for (int j = i + 1; j < points.Length; j++)
            {
                var p1 = points[i];
                var p2 = points[j];
                var distance = Math.Sqrt(Math.Pow(p2.Item1 - p1.Item1, 2) + Math.Pow(p2.Item2 - p1.Item2, 2));
                Console.WriteLine($"  d({p1}, {p2}) = {distance:F3}");
            }
        }

        // Open and closed sets
        Console.WriteLine("\n🔓 Open and Closed Sets in R:");
        var intervals = new[]
        {
            ("(0, 1)", "Open interval - boundary points not included"),
            ("[0, 1]", "Closed interval - boundary points included"),
            ("(0, 1]", "Half-open interval"),
            ("R", "Both open and closed (clopen)")
        };

        foreach (var (interval, description) in intervals)
        {
            Console.WriteLine($"  {interval}: {description}");
        }

        // Compactness
        Console.WriteLine("\n📦 Compactness:");
        Console.WriteLine("  Compact sets in R:");
        Console.WriteLine("  • [0, 1] - closed and bounded ✓");
        Console.WriteLine("  • (0, 1) - bounded but not closed ✗");
        Console.WriteLine("  • [0, ∞) - closed but not bounded ✗");
        Console.WriteLine("  • R - neither closed nor bounded ✗");

        // Connectedness
        Console.WriteLine("\n🔗 Connectedness:");
        Console.WriteLine("  Connected sets:");
        Console.WriteLine("  • [0, 1] - single interval ✓");
        Console.WriteLine("  • [0, 1] ∪ [2, 3] - two separate intervals ✗");
        Console.WriteLine("  • {0, 1, 2, ...} - discrete points ✗");

        // Homeomorphisms
        Console.WriteLine("\n↔️ Homeomorphisms (topological equivalence):");
        var homeomorphisms = new[]
        {
            ("Circle S¹", "Square boundary", "Both are simple closed curves"),
            ("Open interval (0,1)", "Real line R", "Via f(x) = tan(π(x-1/2))"),
            ("Sphere S²", "Cube surface", "Both are closed 2-manifolds")
        };

        foreach (var (space1, space2, reason) in homeomorphisms)
        {
            Console.WriteLine($"  {space1} ≅ {space2}");
            Console.WriteLine($"    Reason: {reason}");
        }
    }

    #endregion

    #region Linear Algebra Demo

    private static async Task LinearAlgebraDemoAsync()
    {
        PrintDemoHeader("Linear Algebra Operations");

        Console.WriteLine("🔢 Vector and Matrix Operations");

        // Vector operations
        Console.WriteLine("📐 Vector Operations:");
        var v1 = new double[] { 1, 2, 3 };
        var v2 = new double[] { 4, 5, 6 };

        Console.WriteLine($"  v₁ = [{string.Join(", ", v1)}]");
        Console.WriteLine($"  v₂ = [{string.Join(", ", v2)}]");

        // Vector addition
        var sum = v1.Zip(v2, (a, b) => a + b).ToArray();
        Console.WriteLine($"  v₁ + v₂ = [{string.Join(", ", sum)}]");

        // Dot product
        var dotProduct = v1.Zip(v2, (a, b) => a * b).Sum();
        Console.WriteLine($"  v₁ · v₂ = {dotProduct}");

        // Vector magnitude
        var magnitude1 = Math.Sqrt(v1.Sum(x => x * x));
        var magnitude2 = Math.Sqrt(v2.Sum(x => x * x));
        Console.WriteLine($"  |v₁| = {magnitude1:F3}");
        Console.WriteLine($"  |v₂| = {magnitude2:F3}");

        // Matrix operations
        Console.WriteLine("\n🔲 Matrix Operations:");
        var matrix = new double[,]
        {
            { 1, 2, 3 },
            { 4, 5, 6 },
            { 7, 8, 9 }
        };

        Console.WriteLine("  Matrix A:");
        PrintMatrix(matrix);

        // Matrix properties
        Console.WriteLine($"  Trace(A) = {matrix[0, 0] + matrix[1, 1] + matrix[2, 2]}");
        Console.WriteLine($"  Determinant(A) = 0 (singular matrix)");

        // Linear transformations
        Console.WriteLine("\n🔄 Linear Transformations:");
        var transformations = new[]
        {
            ("Rotation (90°)", "[[0, -1], [1, 0]]"),
            ("Scaling (2x)", "[[2, 0], [0, 2]]"),
            ("Reflection (x-axis)", "[[1, 0], [0, -1]]"),
            ("Shear", "[[1, 1], [0, 1]]")
        };

        foreach (var (name, matrix_str) in transformations)
        {
            Console.WriteLine($"  {name}: {matrix_str}");
        }

        // Eigenvalues and eigenvectors (conceptual)
        Console.WriteLine("\n🔍 Eigenvalue Analysis:");
        Console.WriteLine("  For matrix [[3, 1], [0, 2]]:");
        Console.WriteLine("  Eigenvalues: λ₁ = 3, λ₂ = 2");
        Console.WriteLine("  Eigenvectors: v₁ = [1, 0], v₂ = [1, -1]");
        Console.WriteLine("  Characteristic polynomial: (λ - 3)(λ - 2) = λ² - 5λ + 6");
    }

    #endregion

    #region Advanced Set Theory Demo

    private static async Task AdvancedSetTheoryDemoAsync()
    {
        PrintDemoHeader("Advanced Set Theory");

        Console.WriteLine("∞ Infinite Sets and Cardinality");

        // Cardinality comparisons
        Console.WriteLine("📊 Cardinality Analysis:");
        var cardinalityComparisons = new[]
        {
            ("ℕ (Natural numbers)", "ℵ₀", "Countably infinite"),
            ("ℤ (Integers)", "ℵ₀", "Same cardinality as ℕ"),
            ("ℚ (Rationals)", "ℵ₀", "Countably infinite (surprising!)"),
            ("ℝ (Real numbers)", "𝔠", "Uncountably infinite"),
            ("𝒫(ℕ) (Power set of ℕ)", "𝔠", "Same as reals"),
            ("[0,1] interval", "𝔠", "Same as all reals")
        };

        foreach (var (set, cardinality, description) in cardinalityComparisons)
        {
            Console.WriteLine($"  |{set}| = {cardinality} - {description}");
        }

        // Cantor's diagonal argument
        Console.WriteLine("\n🔄 Cantor's Diagonal Argument:");
        Console.WriteLine("  Proof that ℝ is uncountable:");
        Console.WriteLine("  1. Assume ℝ is countable");
        Console.WriteLine("  2. List all reals: r₁, r₂, r₃, ...");
        Console.WriteLine("  3. Construct new real by diagonal method");
        Console.WriteLine("  4. New real differs from every listed real");
        Console.WriteLine("  5. Contradiction → ℝ is uncountable");

        // Set operations with infinite sets
        Console.WriteLine("\n♾️ Infinite Set Operations:");
        var infiniteSetOps = new[]
        {
            ("ℕ ∪ ℤ", "ℤ", "Union with subset gives the larger set"),
            ("ℚ ∩ [0,1]", "ℚ ∩ [0,1]", "Countable dense subset"),
            ("ℝ \\ ℚ", "Irrationals", "Uncountably infinite"),
            ("ℕ × ℕ", "ℵ₀", "Cartesian product still countable")
        };

        foreach (var (operation, result, description) in infiniteSetOps)
        {
            Console.WriteLine($"  {operation} = {result} - {description}");
        }

        // Zermelo-Fraenkel axioms (conceptual)
        Console.WriteLine("\n📜 ZFC Axiom System:");
        var zfcAxioms = new[]
        {
            "Extensionality: Sets equal if same elements",
            "Empty set: ∅ exists",
            "Pairing: {a, b} exists for any a, b",
            "Union: ⋃A exists for any set A",
            "Power set: 𝒫(A) exists for any set A",
            "Infinity: ℕ exists",
            "Replacement: Images under functions exist",
            "Foundation: No infinite descending chains",
            "Choice: Every family has choice function"
        };

        foreach (var axiom in zfcAxioms)
        {
            Console.WriteLine($"  • {axiom}");
        }
    }

    #endregion

    #region ComplexOf<Rational> Analysis Demo

    private static async Task ComplexAnalysisDemoAsync()
    {
        PrintDemoHeader("Complex Analysis");

        Console.WriteLine("ℂ Complex Number Operations");

        // Complex number representations
        var z1 = new ComplexOf<Rational>(new Rational(3, 1), new Rational(4, 1)); // 3 + 4i
        var z2 = new ComplexOf<Rational>(new Rational(1, 1), new Rational(-2, 1)); // 1 - 2i

        Console.WriteLine("🔢 Complex Number Forms:");
        Console.WriteLine($"  z₁ = {z1} (rectangular form)");
        Console.WriteLine($"  |z₁| = {z1.Magnitude} (modulus)");
        Console.WriteLine($"  arg(z₁) = {z1.Argument:F3} radians (argument)");
        Console.WriteLine($"  z₁ = {z1.Magnitude:F3} · e^(i·{z1.Argument:F3}) (polar form)");

        // Complex operations
        Console.WriteLine("\n➕ Complex Operations:");
        var sum = z1 + z2;
        var product = z1 * z2;
        var quotient = z1 / z2;
        var conjugate = z1.Conjugate;

        Console.WriteLine($"  z₁ + z₂ = {sum}");
        Console.WriteLine($"  z₁ × z₂ = {product}");
        Console.WriteLine($"  z₁ ÷ z₂ = {quotient}");
        Console.WriteLine($"  z̄₁ = {conjugate} (conjugate)");

        // Complex functions (conceptual)
        Console.WriteLine("\n📊 Complex Functions:");
        var complexFunctions = new[]
        {
            ("f(z) = z²", "Squaring function - maps circles to cardioids"),
            ("f(z) = 1/z", "Inversion - maps lines/circles to lines/circles"),
            ("f(z) = eᶻ", "Complex exponential - periodic with period 2πi"),
            ("f(z) = log(z)", "Complex logarithm - multivalued function"),
            ("f(z) = sin(z)", "Complex sine - extends real sine to complex plane")
        };

        foreach (var (function, description) in complexFunctions)
        {
            Console.WriteLine($"  {function}: {description}");
        }

        // Cauchy-Riemann equations
        Console.WriteLine("\n🔄 Analytic Functions:");
        Console.WriteLine("  Cauchy-Riemann equations for f(z) = u + iv:");
        Console.WriteLine("  ∂u/∂x = ∂v/∂y  and  ∂u/∂y = -∂v/∂x");
        Console.WriteLine("  Example: f(z) = z² where u = x² - y², v = 2xy");
        Console.WriteLine("  ∂u/∂x = 2x = ∂v/∂y ✓");
        Console.WriteLine("  ∂u/∂y = -2y = -∂v/∂x ✓");

        // Complex integration
        Console.WriteLine("\n∮ Complex Integration:");
        Console.WriteLine("  Cauchy's theorem: ∮_C f(z) dz = 0 for analytic f");
        Console.WriteLine("  Residue theorem: ∮_C f(z) dz = 2πi · Σ Res(f, poles)");
        Console.WriteLine("  Example: ∮_{|z|=1} 1/z dz = 2πi (simple pole at origin)");
    }

    #endregion

    #region Abstract Algebra Demo

    private static async Task AbstractAlgebraDemoAsync()
    {
        PrintDemoHeader("Abstract Algebra Structures");

        Console.WriteLine("🏗️ Algebraic Structures Hierarchy");

        // Structure hierarchy
        Console.WriteLine("📊 Structure Classifications:");
        var structures = new[]
        {
            ("Magma", "Set + closed binary operation"),
            ("Semigroup", "Magma + associativity"),
            ("Monoid", "Semigroup + identity element"),
            ("Group", "Monoid + inverse elements"),
            ("Abelian Group", "Group + commutativity"),
            ("Ring", "Abelian group + multiplication"),
            ("Field", "Ring + multiplicative inverses"),
            ("Vector Space", "Field + scalar multiplication")
        };

        foreach (var (structure, definition) in structures)
        {
            Console.WriteLine($"  {structure}: {definition}");
        }

        // Ring examples
        Console.WriteLine("\n💍 Ring Examples:");
        var rings = new[]
        {
            ("ℤ", "Integers", "Commutative ring with unity"),
            ("ℤ/nℤ", "Integers mod n", "Finite ring"),
            ("ℚ[x]", "Polynomials over rationals", "Principal ideal domain"),
            ("M₂(ℝ)", "2×2 real matrices", "Non-commutative ring"),
            ("ℂ", "Complex numbers", "Field (division ring)")
        };

        foreach (var (notation, name, type) in rings)
        {
            Console.WriteLine($"  {notation} ({name}): {type}");
        }

        // Field extensions
        Console.WriteLine("\n🔢 Field Extensions:");
        Console.WriteLine("  ℚ ⊆ ℚ(√2) ⊆ ℝ ⊆ ℂ");
        Console.WriteLine("  [ℚ(√2) : ℚ] = 2 (degree of extension)");
        Console.WriteLine("  Minimal polynomial of √2 over ℚ: x² - 2");
        Console.WriteLine("  ℚ(√2) = {a + b√2 : a, b ∈ ℚ}");

        // Galois theory preview
        Console.WriteLine("\n🔄 Galois Theory (Preview):");
        Console.WriteLine("  Studies symmetries of field extensions");
        Console.WriteLine("  Galois group Gal(ℚ(√2)/ℚ) ≅ ℤ/2ℤ");
        Console.WriteLine("  Fundamental theorem links subfields and subgroups");
        Console.WriteLine("  Applications: solvability of polynomial equations");

        // Ideals and quotients
        Console.WriteLine("\n💡 Ideals and Quotient Structures:");
        Console.WriteLine("  In ℤ: (n) = nℤ = {nk : k ∈ ℤ}");
        Console.WriteLine("  Quotient ring: ℤ/(n) ≅ ℤ/nℤ");
        Console.WriteLine("  Prime ideals correspond to integral domains");
        Console.WriteLine("  Maximal ideals correspond to fields");
        Console.WriteLine("  Example: (p) is maximal in ℤ iff p is prime");
    }

    #endregion

    #region Generic Algebra Demo

    private static Task GenericAlgebraDemoAsync()
    {
        PrintDemoHeader("Generic Algebra over Any Coefficient Domain");

        // one coefficient witness drives polynomials, ideals, expressions and power series
        var f7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));

        Console.WriteLine("🔢 Polynomials over GF(7)");
        Console.WriteLine($"  (x + y)^7 = {(x + y).Power(7)}   (Frobenius: middle terms vanish)");
        var f = (GF<P7>)3 * (x + y) * (x + y) * (y - (GF<P7>)3);
        var factors = MultivariatePolynomials.Factor(f);
        Console.WriteLine($"  factor {f}: unit {factors.Unit}, " +
            string.Join(" · ", factors.Factors.Select(p => p.Multiplicity > 1 ? $"({p.Factor})^{p.Multiplicity}" : $"({p.Factor})")));
        Console.WriteLine($"  Gröbner basis of <x^2 + y^2 - 1, x - y>: {string.Join(", ", Groebner.Basis([x * x + y * y - (GF<P7>)1, x - y]))}");

        Console.WriteLine("\n🌳 Expressions over GF(7)");
        var t = f7.Variable("t");
        var e = t.Pow(2) + t * (GF<P7>)3 + (GF<P7>)1;
        Console.WriteLine($"  e = {e}, e(4) = {e.Evaluate(("t", (GF<P7>)4))}, e' = {e.Differentiate("t").Simplify()}");

        Console.WriteLine("\n♾️ Lazy power series over ℚ");
        var s = PowerSeries.X;
        Console.WriteLine($"  exp(x) = {s.Exp()}");
        Console.WriteLine($"  1/(1 - x - x^2) = {1 / (1 - s - s * s)}   (Fibonacci numbers)");
        return Task.CompletedTask;
    }

    #endregion

    #region Utility Methods

    private static void PrintDemoHeader(string title)
    {
        Console.WriteLine($"\n🔬 {title}");
        Console.WriteLine(new string('=', title.Length + 4));
    }

    // Number theory utilities
    private static async Task<List<int>> GeneratePrimesUpToAsync(int limit)
    {
        return await Task.Run(() =>
        {
            var sieve = new bool[limit + 1];
            Array.Fill(sieve, true);
            sieve[0] = sieve[1] = false;

            for (int i = 2; i * i <= limit; i++)
            {
                if (sieve[i])
                {
                    for (int j = i * i; j <= limit; j += i)
                    {
                        sieve[j] = false;
                    }
                }
            }

            return Enumerable.Range(2, limit - 1).Where(i => sieve[i]).ToList();
        }).ConfigureAwait(false);
    }

    private static async Task<List<int>> PrimeFactorizationAsync(int n)
    {
        return await Task.Run(() =>
        {
            var factors = new List<int>();
            for (int i = 2; i * i <= n; i++)
            {
                while (n % i == 0)
                {
                    factors.Add(i);
                    n /= i;
                }
            }
            if (n > 1)
            {
                factors.Add(n);
            }

            return factors;
        }).ConfigureAwait(false);
    }

    private static int CalculateGCD(int a, int b)
    {
        while (b != 0)
        {
            var temp = b;
            b = a % b;
            a = temp;
        }
        return a;
    }

    private static int CalculateLCM(int a, int b) => a * b / CalculateGCD(a, b);

    private static long ModularExponentiation(long baseValue, long exponent, long modulus)
    {
        long result = 1;
        baseValue %= modulus;
        while (exponent > 0)
        {
            if (exponent % 2 == 1)
            {
                result = (result * baseValue) % modulus;
            }

            exponent >>= 1;
            baseValue = (baseValue * baseValue) % modulus;
        }
        return result;
    }

    private static int EulerTotient(int n)
    {
        int result = n;
        for (int p = 2; p * p <= n; p++)
        {
            if (n % p == 0)
            {
                while (n % p == 0)
                {
                    n /= p;
                }

                result -= result / p;
            }
        }
        if (n > 1)
        {
            result -= result / n;
        }

        return result;
    }

    private static async Task<List<(int, int)>> FindTwinPrimesAsync(int limit)
    {
        var primes = await GeneratePrimesUpToAsync(limit).ConfigureAwait(false);

        return await Task.Run(() =>
        {
            var twinPrimes = new List<(int, int)>();

            for (int i = 0; i < primes.Count - 1; i++)
            {
                if (primes[i + 1] - primes[i] == 2)
                {
                    twinPrimes.Add((primes[i], primes[i + 1]));
                }
            }

            return twinPrimes;
        }).ConfigureAwait(false);
    }

    private static void PrintMatrix(double[,] matrix)
    {
        int rows = matrix.GetLength(0);
        int cols = matrix.GetLength(1);

        for (int i = 0; i < rows; i++)
        {
            Console.Write("  [");
            for (int j = 0; j < cols; j++)
            {
                Console.Write($"{matrix[i, j],3:F0}");
                if (j < cols - 1)
                {
                    Console.Write(",");
                }
            }
            Console.WriteLine("]");
        }
    }

    #endregion
}
