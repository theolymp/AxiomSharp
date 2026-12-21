# AxiomSharp Sample Applications

This directory contains comprehensive sample applications demonstrating the capabilities of the AxiomSharp mathematical framework across various domains.

## Available Samples

### 1. 🧮 Console Samples (`AxiomSharp.Samples.Console`)
**Basic framework demonstration covering all core features**

**Run with:**
```bash
cd samples/AxiomSharp.Samples.Console
dotnet run [sample-name]
```

**Available demonstrations:**
- `basic` - Basic expression operations and evaluation
- `advanced` - Complex expressions and mathematical functions  
- `numbers` - Number system operations (Rational, Complex, Fixed-point)
- `sets` - Set theory operations and pattern matching
- `logic` - Boolean logic and propositional calculus
- `calculus` - Symbolic differentiation and integration concepts
- `applications` - Practical real-world applications

**Example:**
```bash
dotnet run basic        # Run basic expressions demo
dotnet run              # Run all demos
```

### 2. 🔬 Advanced Mathematics (`AxiomSharp.Samples.AdvancedMath`)
**Sophisticated mathematical concepts and theoretical applications**

**Run with:**
```bash
cd samples/AxiomSharp.Samples.AdvancedMath
dotnet run [demo-name]
```

**Available demonstrations:**
- `numbertheory` - Prime numbers, factorization, modular arithmetic
- `grouptheory` - Group structures, Cayley tables, subgroups
- `graphtheory` - Graph algorithms, shortest paths, MST
- `topology` - Topological spaces, compactness, connectedness
- `linearalgebra` - Vector operations, matrices, transformations
- `settheory` - Advanced set theory, cardinality, ZFC axioms
- `complex` - Complex analysis, analytic functions, integration
- `algebra` - Abstract algebra structures, rings, fields
- `solver` - Common solver: linear, polynomial and transcendental systems, conditions, unsolvable problems, optima, integers, yes-or-no unknowns, Sudoku, differential equations (also with letters as coefficients), satisfiability
- `generic` - Generic algebra over GF(7): polynomials, factorisation, Gröbner bases, `Expression<R>`, lazy power series

**Example:**
```bash
dotnet run numbertheory # Run number theory demonstrations
dotnet run              # Run all advanced math demos
```

### 3. 📊 Data Science & Engineering (`AxiomSharp.Samples.DataScience`)
**Applied mathematics for data science and engineering applications**

**Run with:**
```bash
cd samples/AxiomSharp.Samples.DataScience
dotnet run [application-name]
```

**Available applications:**
- `statistics` - Statistical analysis, descriptive statistics, distributions
- `regression` - Linear/multiple regression, correlation analysis
- `optimization` - Linear programming, gradient descent, Lagrange multipliers
- `signals` - Digital signal processing, FFT, filtering
- `numerical` - Root finding, numerical integration, ODEs
- `ml` - Machine learning fundamentals, neural networks
- `finance` - Quantitative finance, option pricing, portfolio optimization
- `engineering` - Structural analysis, control systems, fluid mechanics

**Example:**
```bash
dotnet run statistics   # Run statistical analysis demo
dotnet run              # Run all data science applications
```

### 4. ⚡ Physics Simulations (`AxiomSharp.Samples.Physics`)
**Physics-based mathematical modeling and simulations**

**Features:**
- Classical mechanics simulations
- Electromagnetic field calculations
- Quantum mechanics demonstrations
- Statistical physics models

## Key Features Demonstrated

### 🔢 Core Mathematics
- **Expression System**: Symbolic mathematical expressions with automatic simplification
- **Number Systems**: Rational numbers, complex numbers, fixed-point arithmetic
- **Set Theory**: Finite/infinite sets, operations, pattern matching, normalization
- **Boolean Logic**: Propositional calculus, truth tables, CNF/DNF conversion

### 📐 Advanced Topics
- **Number Theory**: Prime generation, factorization, modular arithmetic, cryptographic applications
- **Abstract Algebra**: Groups, rings, fields, Galois theory concepts
- **Topology**: Metric spaces, compactness, connectedness, homeomorphisms
- **Complex Analysis**: Analytic functions, Cauchy-Riemann equations, residue calculus

### 📊 Applied Mathematics
- **Statistics**: Descriptive statistics, probability distributions, hypothesis testing
- **Optimization**: Linear programming, nonlinear optimization, multi-objective problems
- **Numerical Analysis**: Root finding, integration, differential equations, interpolation
- **Signal Processing**: FFT, digital filtering, spectral analysis, window functions

### 🤖 Data Science
- **Machine Learning**: Linear/logistic regression, neural networks, clustering
- **Financial Modeling**: Option pricing, portfolio optimization, risk analysis
- **Engineering**: Structural analysis, control systems, heat transfer, fluid dynamics

## Usage Examples

### Basic Expression Manipulation
```csharp
using AxiomSharp.Core.Expressions;

var x = Expression.Variable("x");
var y = Expression.Variable("y");
var expr = (x + y).Power(2);
var expanded = expr.Expand();  // x² + 2xy + y²
var simplified = expanded.Simplify();
```

### Set Theory Operations
```csharp
using AxiomSharp.Sets;

var primes = FiniteSetExpression.Create(2, 3, 5, 7, 11);
var evens = FiniteSetExpression.Create(2, 4, 6, 8, 10);
var intersection = primes.Intersect(evens);  // {2}
```

### Boolean Logic
```csharp
using AxiomSharp.Logic;

var p = BooleanVariable.Create("p");
var q = BooleanVariable.Create("q");
var formula = p.And(q).Or(p.Not());
var truthTable = PropositionalLogic.GenerateTruthTable(formula);
```

### Statistical Analysis
```csharp
var data = new double[] { 1.2, 2.3, 1.9, 2.8, 2.1 };
var mean = data.Average();
var variance = data.Select(x => Math.Pow(x - mean, 2)).Average();
var stdDev = Math.Sqrt(variance);
```

## Building and Running

### Prerequisites
- .NET 8.0 SDK or later
- AxiomSharp framework (built from source)

### Build All Samples
```bash
# From repository root
dotnet build samples/
```

### Run Specific Sample
```bash
# Console samples
cd samples/AxiomSharp.Samples.Console
dotnet run

# Advanced mathematics
cd samples/AxiomSharp.Samples.AdvancedMath
dotnet run

# Data science applications
cd samples/AxiomSharp.Samples.DataScience
dotnet run
```

### Build for Release
```bash
dotnet build samples/ --configuration Release
```

## Sample Output Examples

### Expression Simplification
```
📝 Creating basic expressions:
x = x
y = y
3 = 3

🔢 Basic arithmetic:
x + y = (x + y)
x * y = (x * y)

🔧 Simplification:
Before: (((x + 0) + (y * 1)) - (0 * x))
After:  (x + y)
```

### Set Operations
```
📚 Finite Sets:
  Primes: {2, 3, 5, 7, 11, 13, 17, 19}
  Evens:  {2, 4, 6, 8, 10, 12, 14, 16, 18, 20}

🔗 Set Operations:
  Primes ∩ Evens = {2}
  Primes ∪ Evens = {2, 3, 4, 5, 6, 7, 8, 10, 11, 12, 13, 14, 16, 17, 18, 19, 20}
```

### Statistical Analysis
```
📊 Descriptive Statistics
  Dataset: Test scores (n = 15)
  
  📈 Central Tendency:
    Mean (μ): 85.67
    Median: 86.00
    
  📏 Dispersion:
    Variance (σ²): 29.83
    Standard Deviation (σ): 5.46
```

## Educational Value

These samples serve as:

1. **Learning Resources**: Comprehensive examples for students and developers
2. **Reference Implementation**: Best practices for using AxiomSharp
3. **Testing Ground**: Validation of framework capabilities
4. **Inspiration Source**: Starting points for custom applications

## Contributing

To add new samples:

1. Create a new directory under `samples/`
2. Follow the naming convention: `AxiomSharp.Samples.[Domain]`
3. Include comprehensive examples with clear documentation
4. Add appropriate project references to AxiomSharp modules
5. Update this README with the new sample description

## License

These samples are provided under the same MIT license as the AxiomSharp framework. See the main repository LICENSE file for details.