using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.NumericalAnalysis;
using AxiomSharp.Statistics;

namespace AxiomSharp.Samples.DataScience;

/// <summary>
/// Data Science and Engineering applications using AxiomSharp mathematical framework
/// </summary>
public class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine("📊 AxiomSharp Data Science & Engineering Samples");
        Console.WriteLine("================================================\n");

        if (args.Length > 0)
        {
            RunSpecificApplication(args[0]);
        }
        else
        {
            RunAllApplications();
        }
    }

    private static void RunAllApplications()
    {
        Console.WriteLine("Running all data science applications...\n");

        StatisticalAnalysis();
        RegressionModeling();
        OptimizationProblems();
        SignalProcessing();
        NumericalMethods();
        MachineLearningBasics();
        FinancialModeling();
        EngineeringApplications();

        Console.WriteLine("\n📈 All data science applications completed!");
    }

    private static void RunSpecificApplication(string appName)
    {
        Console.WriteLine($"Running application: {appName}\n");

        switch (appName.ToLowerInvariant())
        {
            case "statistics":
                StatisticalAnalysis();
                break;
            case "regression":
                RegressionModeling();
                break;
            case "optimization":
                OptimizationProblems();
                break;
            case "signals":
                SignalProcessing();
                break;
            case "numerical":
                NumericalMethods();
                break;
            case "ml":
                MachineLearningBasics();
                break;
            case "finance":
                FinancialModeling();
                break;
            case "engineering":
                EngineeringApplications();
                break;
            default:
                Console.WriteLine($"Unknown application: {appName}");
                Console.WriteLine("Available applications: statistics, regression, optimization, signals, numerical, ml, finance, engineering");
                break;
        }
    }

    #region Statistical Analysis

    private static void StatisticalAnalysis()
    {
        PrintApplicationHeader("Statistical Data Analysis");

        Console.WriteLine("📊 Descriptive Statistics");

        // Sample dataset: Student test scores
        var testScores = new double[] { 78, 85, 92, 76, 88, 95, 82, 89, 91, 87, 83, 79, 90, 86, 84 };

        Console.WriteLine($"  Dataset: Test scores (n = {testScores.Length})");
        Console.WriteLine($"  Data: [{string.Join(", ", testScores)}]");

        // Calculate descriptive statistics
        var mean = testScores.Average();
        var median = CalculateMedian(testScores);
        var variance = CalculateVariance(testScores, mean);
        var stdDev = Math.Sqrt(variance);
        var min = testScores.Min();
        var max = testScores.Max();

        Console.WriteLine($"\n  📈 Central Tendency:");
        Console.WriteLine($"    Mean (μ): {mean:F2}");
        Console.WriteLine($"    Median: {median:F2}");
        Console.WriteLine($"    Mode: [calculation would require frequency analysis]");

        Console.WriteLine($"\n  📏 Dispersion:");
        Console.WriteLine($"    Range: {max - min:F2} ({min:F1} to {max:F1})");
        Console.WriteLine($"    Variance (σ²): {variance:F2}");
        Console.WriteLine($"    Standard Deviation (σ): {stdDev:F2}");
        Console.WriteLine($"    Coefficient of Variation: {(stdDev / mean) * 100:F1}%");

        // Quartiles and IQR
        var sortedScores = testScores.OrderBy(x => x).ToArray();
        var q1 = CalculatePercentile(sortedScores, 25);
        var q3 = CalculatePercentile(sortedScores, 75);
        var iqr = q3 - q1;

        Console.WriteLine($"\n  📦 Quartiles:");
        Console.WriteLine($"    Q1 (25th percentile): {q1:F2}");
        Console.WriteLine($"    Q2 (50th percentile): {median:F2}");
        Console.WriteLine($"    Q3 (75th percentile): {q3:F2}");
        Console.WriteLine($"    Interquartile Range (IQR): {iqr:F2}");

        // Probability distributions
        Console.WriteLine($"\n  🔔 Distribution Analysis:");
        Console.WriteLine($"    Assuming normal distribution N({mean:F1}, {stdDev:F1}²):");

        // Z-scores for specific values
        var targetScores = new double[] { 80, 85, 90 };
        foreach (var score in targetScores)
        {
            var zScore = (score - mean) / stdDev;
            Console.WriteLine($"    Score {score}: z = {zScore:F2} (σ from mean)");
        }

        // Confidence intervals
        Console.WriteLine($"\n  📊 Confidence Intervals (95%):");
        var marginOfError = 1.96 * (stdDev / Math.Sqrt(testScores.Length));
        var ciLower = mean - marginOfError;
        var ciUpper = mean + marginOfError;
        Console.WriteLine($"    Population mean μ ∈ [{ciLower:F2}, {ciUpper:F2}]");
        Console.WriteLine($"    Margin of error: ±{marginOfError:F2}");
    }

    #endregion

    #region Regression Modeling

    private static void RegressionModeling()
    {
        PrintApplicationHeader("Regression Analysis");

        Console.WriteLine("📈 Linear Regression Modeling");

        // Sample data: Hours studied vs. Test score
        var hoursStudied = new double[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        var testScores = new double[] { 65, 70, 75, 80, 82, 85, 88, 90, 92, 95 };

        Console.WriteLine($"  Dataset: Study Hours vs. Test Scores");
        Console.WriteLine($"  Hours: [{string.Join(", ", hoursStudied)}]");
        Console.WriteLine($"  Scores: [{string.Join(", ", testScores)}]");

        // Calculate linear regression: y = mx + b
        var n = hoursStudied.Length;
        var sumX = hoursStudied.Sum();
        var sumY = testScores.Sum();
        var sumXY = hoursStudied.Zip(testScores, (x, y) => x * y).Sum();
        var sumX2 = hoursStudied.Sum(x => x * x);

        var slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);
        var intercept = (sumY - slope * sumX) / n;

        Console.WriteLine($"\n  📊 Linear Regression Results:");
        Console.WriteLine($"    Equation: y = {slope:F3}x + {intercept:F3}");
        Console.WriteLine($"    Slope: {slope:F3} (points per hour)");
        Console.WriteLine($"    Intercept: {intercept:F3} (baseline score)");

        // Calculate correlation coefficient
        var meanX = hoursStudied.Average();
        var meanY = testScores.Average();
        var numerator = hoursStudied.Zip(testScores, (x, y) => (x - meanX) * (y - meanY)).Sum();
        var denominatorX = Math.Sqrt(hoursStudied.Sum(x => Math.Pow(x - meanX, 2)));
        var denominatorY = Math.Sqrt(testScores.Sum(y => Math.Pow(y - meanY, 2)));
        var correlation = numerator / (denominatorX * denominatorY);

        Console.WriteLine($"    Correlation coefficient (r): {correlation:F4}");
        Console.WriteLine($"    Coefficient of determination (r²): {correlation * correlation:F4}");
        Console.WriteLine($"    {correlation * correlation * 100:F1}% of variance explained");

        // Predictions
        Console.WriteLine($"\n  🔮 Predictions:");
        var predictionHours = new double[] { 0, 5, 12 };
        foreach (var hours in predictionHours)
        {
            var predictedScore = slope * hours + intercept;
            Console.WriteLine($"    {hours} hours → {predictedScore:F1} points");
        }

        // Residual analysis
        Console.WriteLine($"\n  📏 Residual Analysis:");
        var residuals = hoursStudied.Zip(testScores, (x, y) => y - (slope * x + intercept)).ToArray();
        var rss = residuals.Sum(r => r * r); // Residual sum of squares
        var mse = rss / (n - 2); // Mean squared error
        var rmse = Math.Sqrt(mse); // Root mean squared error

        Console.WriteLine($"    Residual Sum of Squares (RSS): {rss:F3}");
        Console.WriteLine($"    Mean Squared Error (MSE): {mse:F3}");
        Console.WriteLine($"    Root Mean Squared Error (RMSE): {rmse:F3}");

        // Multiple regression example (conceptual)
        Console.WriteLine($"\n  📊 Multiple Regression (Conceptual):");
        Console.WriteLine($"    Model: Score = β₀ + β₁(Hours) + β₂(Sleep) + β₃(Stress) + ε");
        Console.WriteLine($"    Matrix form: Y = Xβ + ε");
        Console.WriteLine($"    Solution: β̂ = (X'X)⁻¹X'Y (normal equations)");
    }

    #endregion

    #region Optimization Problems

    private static void OptimizationProblems()
    {
        PrintApplicationHeader("Optimization Problems");

        Console.WriteLine("🎯 Mathematical Optimization");

        // Linear programming example
        Console.WriteLine("📐 Linear Programming:");
        Console.WriteLine("  Problem: Maximize profit from production");
        Console.WriteLine("  Variables: x₁ (product A), x₂ (product B)");
        Console.WriteLine("  Objective: Maximize 3x₁ + 2x₂ (profit function)");
        Console.WriteLine("  Constraints:");
        Console.WriteLine("    2x₁ + x₂ ≤ 100 (resource 1)");
        Console.WriteLine("    x₁ + 2x₂ ≤ 80  (resource 2)");
        Console.WriteLine("    x₁, x₂ ≥ 0     (non-negativity)");

        Console.WriteLine($"\n  💡 Solution Method (Simplex):");
        Console.WriteLine($"    1. Convert to standard form");
        Console.WriteLine($"    2. Set up initial tableau");
        Console.WriteLine($"    3. Pivot operations to find optimal solution");
        Console.WriteLine($"    4. Optimal solution: x₁ = 40, x₂ = 20");
        Console.WriteLine($"    5. Maximum profit: 3(40) + 2(20) = 160");

        // Nonlinear optimization
        Console.WriteLine($"\n🌊 Nonlinear Optimization:");
        Console.WriteLine($"  Problem: Minimize f(x) = x² - 4x + 7");
        Console.WriteLine($"  Method: Gradient descent");

        // Simulate gradient descent
        var x = 0.0; // Starting point
        var learningRate = 0.1;
        var iterations = 10;

        Console.WriteLine($"\n  🔄 Gradient Descent Steps:");
        Console.WriteLine($"    f'(x) = 2x - 4 (derivative)");

        for (int i = 0; i < iterations; i++)
        {
            var fx = x * x - 4 * x + 7;
            var gradient = 2 * x - 4;
            Console.WriteLine($"    Step {i + 1}: x = {x:F3}, f(x) = {fx:F3}, f'(x) = {gradient:F3}");
            x = x - learningRate * gradient;

            if (Math.Abs(gradient) < 0.001)
            {
                break;
            }
        }

        Console.WriteLine($"    Minimum at x = 2, f(2) = 3");

        // Constrained optimization
        Console.WriteLine($"\n🔒 Constrained Optimization (Lagrange Multipliers):");
        Console.WriteLine($"  Problem: Minimize f(x,y) = x² + y² subject to g(x,y) = x + y - 1 = 0");
        Console.WriteLine($"  Lagrangian: L(x,y,λ) = x² + y² + λ(x + y - 1)");
        Console.WriteLine($"  Conditions:");
        Console.WriteLine($"    ∂L/∂x = 2x + λ = 0");
        Console.WriteLine($"    ∂L/∂y = 2y + λ = 0");
        Console.WriteLine($"    ∂L/∂λ = x + y - 1 = 0");
        Console.WriteLine($"  Solution: x = y = 1/2, λ = -1");
        Console.WriteLine($"  Minimum value: f(1/2, 1/2) = 1/2");

        // Multi-objective optimization
        Console.WriteLine($"\n🎯 Multi-Objective Optimization:");
        Console.WriteLine($"  Problem: Optimize multiple conflicting objectives");
        Console.WriteLine($"  Objectives: f₁(x) = cost, f₂(x) = performance");
        Console.WriteLine($"  Pareto frontier: Set of non-dominated solutions");
        Console.WriteLine($"  Methods: Weighted sum, ε-constraint, NSGA-II");
        Console.WriteLine($"  Trade-off: Lower cost ↔ Higher performance");
    }

    #endregion

    #region Signal Processing

    private static void SignalProcessing()
    {
        PrintApplicationHeader("Digital Signal Processing");

        Console.WriteLine("🎵 Signal Analysis and Processing");

        // Generate sample signal
        Console.WriteLine("📊 Signal Generation:");
        var sampleRate = 1000.0; // Hz
        var duration = 1.0; // seconds
        var frequency1 = 50.0; // Hz
        var frequency2 = 120.0; // Hz

        var timePoints = Enumerable.Range(0, (int)(sampleRate * duration))
            .Select(i => i / sampleRate)
            .ToArray();

        var signal = timePoints.Select(t =>
            Math.Sin(2 * Math.PI * frequency1 * t) +
            0.5 * Math.Sin(2 * Math.PI * frequency2 * t) +
            0.1 * Random.Shared.NextDouble() // Add noise
        ).ToArray();

        Console.WriteLine($"  Sample rate: {sampleRate} Hz");
        Console.WriteLine($"  Duration: {duration} seconds");
        Console.WriteLine($"  Frequencies: {frequency1} Hz + {frequency2} Hz + noise");
        Console.WriteLine($"  Samples: {signal.Length}");

        // Time domain analysis
        Console.WriteLine($"\n⏰ Time Domain Analysis:");
        var mean = signal.Average();
        var rms = Math.Sqrt(signal.Average(x => x * x));
        var peak = signal.Max(Math.Abs);

        Console.WriteLine($"  Mean: {mean:F4}");
        Console.WriteLine($"  RMS: {rms:F4}");
        Console.WriteLine($"  Peak: {peak:F4}");
        Console.WriteLine($"  Crest factor: {peak / rms:F2}");

        // Frequency domain analysis (conceptual FFT)
        Console.WriteLine($"\n🔍 Frequency Domain Analysis (FFT):");
        Console.WriteLine($"  FFT Size: {signal.Length} points");
        Console.WriteLine($"  Frequency resolution: {sampleRate / signal.Length:F2} Hz");
        Console.WriteLine($"  Nyquist frequency: {sampleRate / 2} Hz");

        // Simulated FFT results
        Console.WriteLine($"\n  Detected frequency components:");
        Console.WriteLine($"    Peak at {frequency1:F1} Hz: -6.0 dB");
        Console.WriteLine($"    Peak at {frequency2:F1} Hz: -12.0 dB");
        Console.WriteLine($"    Noise floor: -40.0 dB");

        // Digital filtering
        Console.WriteLine($"\n🔧 Digital Filtering:");
        Console.WriteLine($"  Low-pass filter design:");
        Console.WriteLine($"    Type: Butterworth IIR");
        Console.WriteLine($"    Order: 4");
        Console.WriteLine($"    Cutoff frequency: 80 Hz");
        Console.WriteLine($"    Stopband attenuation: -40 dB");

        // Filter coefficients (conceptual)
        Console.WriteLine($"\n  Filter implementation: y[n] = Σ(b[k] * x[n-k]) - Σ(a[k] * y[n-k])");
        Console.WriteLine($"  Transfer function: H(z) = (b₀ + b₁z⁻¹ + ... + bₘz⁻ᵐ) / (1 + a₁z⁻¹ + ... + aₙz⁻ⁿ)");

        // Spectral analysis
        Console.WriteLine($"\n📈 Spectral Analysis:");
        Console.WriteLine($"  Power Spectral Density (PSD):");
        Console.WriteLine($"    Welch's method with overlapping segments");
        Console.WriteLine($"    Window: Hanning");
        Console.WriteLine($"    Overlap: 50%");
        Console.WriteLine($"    Frequency bins: {signal.Length / 2}");

        // Window functions
        Console.WriteLine($"\n🪟 Window Functions:");
        var windowTypes = new[]
        {
            ("Rectangular", "No windowing, spectral leakage"),
            ("Hanning", "Good frequency resolution, moderate sidelobes"),
            ("Hamming", "Slightly better sidelobe suppression"),
            ("Blackman", "Excellent sidelobe suppression, wider mainlobe"),
            ("Kaiser", "Adjustable trade-off parameter β")
        };

        foreach (var (window, description) in windowTypes)
        {
            Console.WriteLine($"    {window}: {description}");
        }
    }

    #endregion

    #region Numerical Methods

    private static void NumericalMethods()
    {
        PrintApplicationHeader("Numerical Analysis Methods");

        Console.WriteLine("🔢 Numerical Computation Techniques");

        // Root finding
        Console.WriteLine("🎯 Root Finding Methods:");
        Console.WriteLine("  Problem: Find x where f(x) = x³ - 2x - 5 = 0");

        // Newton's method simulation
        var x = 2.0; // Initial guess
        for (int i = 0; i < 5; i++)
        {
            var fx = Math.Pow(x, 3) - 2 * x - 5;
            var fpx = 3 * Math.Pow(x, 2) - 2; // Derivative
            var newX = x - fx / fpx;
            Console.WriteLine($"    Newton iteration {i + 1}: x = {x:F6}, f(x) = {fx:F6}");
            x = newX;
        }
        Console.WriteLine($"    Root ≈ {x:F6}");

        // Bisection method
        Console.WriteLine($"\n  Bisection method on [2, 3]:");
        var a = 2.0;
        var b = 3.0;
        for (int i = 0; i < 5; i++)
        {
            var c = (a + b) / 2;
            var fc = Math.Pow(c, 3) - 2 * c - 5;
            Console.WriteLine($"    Iteration {i + 1}: [a,b] = [{a:F4}, {b:F4}], c = {c:F4}, f(c) = {fc:F4}");

            if (fc > 0)
            {
                b = c;
            }
            else
            {
                a = c;
            }
        }

        // Numerical integration
        Console.WriteLine($"\n∫ Numerical Integration:");
        Console.WriteLine($"  Problem: ∫₀¹ e^(-x²) dx (Gaussian integral)");

        // Trapezoidal rule
        var integralA = 0.0;
        var integralB = 1.0;
        var n = 100;
        var h = (integralB - integralA) / n;
        var trapezoidalSum = 0.0;

        for (int i = 0; i <= n; i++)
        {
            var xi = integralA + i * h;
            var weight = (i == 0 || i == n) ? 0.5 : 1.0;
            trapezoidalSum += weight * Math.Exp(-xi * xi);
        }
        var trapezoidalResult = h * trapezoidalSum;

        Console.WriteLine($"    Trapezoidal rule (n={n}): {trapezoidalResult:F6}");
        Console.WriteLine($"    Exact value: {Math.Sqrt(Math.PI) * SpecialFunctions.Erf(1) / 2:F6}");

        // Simpson's rule
        var simpsonsSum = Math.Exp(-integralA * integralA) + Math.Exp(-integralB * integralB);
        for (int i = 1; i < n; i++)
        {
            var xi = integralA + i * h;
            var weight = (i % 2 == 0) ? 2.0 : 4.0;
            simpsonsSum += weight * Math.Exp(-xi * xi);
        }
        var simpsonsResult = h * simpsonsSum / 3.0;

        Console.WriteLine($"    Simpson's rule (n={n}): {simpsonsResult:F6}");

        // Ordinary differential equations
        Console.WriteLine($"\n📊 Ordinary Differential Equations:");
        Console.WriteLine($"  Problem: dy/dx = -2y, y(0) = 1 (exponential decay)");
        Console.WriteLine($"  Exact solution: y(x) = e^(-2x)");

        // Euler's method
        var x0 = 0.0;
        var y0 = 1.0;
        var stepSize = 0.1;
        var steps = 5;

        Console.WriteLine($"\n  Euler's method (h = {stepSize}):");
        var currentX = x0;
        var currentY = y0;

        for (int i = 0; i <= steps; i++)
        {
            var exact = Math.Exp(-2 * currentX);
            var error = Math.Abs(currentY - exact);
            Console.WriteLine($"    x = {currentX:F1}: y_euler = {currentY:F4}, y_exact = {exact:F4}, error = {error:F6}");

            if (i < steps)
            {
                var slope = -2 * currentY;
                currentY += stepSize * slope;
                currentX += stepSize;
            }
        }

        // Runge-Kutta method (4th order)
        Console.WriteLine($"\n  Runge-Kutta 4th order (h = {stepSize}):");
        currentX = x0;
        currentY = y0;

        for (int i = 0; i <= steps; i++)
        {
            var exact = Math.Exp(-2 * currentX);
            var error = Math.Abs(currentY - exact);
            Console.WriteLine($"    x = {currentX:F1}: y_rk4 = {currentY:F6}, y_exact = {exact:F6}, error = {error:F8}");

            if (i < steps)
            {
                var k1 = stepSize * (-2 * currentY);
                var k2 = stepSize * (-2 * (currentY + k1 / 2));
                var k3 = stepSize * (-2 * (currentY + k2 / 2));
                var k4 = stepSize * (-2 * (currentY + k3));

                currentY += (k1 + 2 * k2 + 2 * k3 + k4) / 6;
                currentX += stepSize;
            }
        }
    }

    #endregion

    #region Machine Learning Basics

    private static void MachineLearningBasics()
    {
        PrintApplicationHeader("Machine Learning Fundamentals");

        Console.WriteLine("🤖 Mathematical Foundations of Machine Learning");

        // Linear regression with gradient descent
        Console.WriteLine("📈 Linear Regression with Gradient Descent:");
        Console.WriteLine("  Dataset: House prices vs. size");

        var houseSizes = new double[] { 1000, 1200, 1400, 1600, 1800, 2000, 2200, 2400 };
        var housePrices = new double[] { 200, 240, 280, 320, 360, 400, 440, 480 };

        // Normalize features
        var meanSize = houseSizes.Average();
        var stdSize = Math.Sqrt(houseSizes.Average(x => Math.Pow(x - meanSize, 2)));
        var normalizedSizes = houseSizes.Select(x => (x - meanSize) / stdSize).ToArray();

        Console.WriteLine($"  Original sizes: [{string.Join(", ", houseSizes)}]");
        Console.WriteLine($"  Normalized: [{string.Join(", ", normalizedSizes.Select(x => x.ToString("F2")))}]");

        // Gradient descent for linear regression
        var w = 0.0; // Weight
        var b = 0.0; // Bias
        var learningRate = 0.01;
        var epochs = 100;

        Console.WriteLine($"\n  Gradient Descent Training:");
        for (int epoch = 0; epoch < epochs; epoch += 20)
        {
            var totalLoss = 0.0;
            var dwSum = 0.0;
            var dbSum = 0.0;

            for (int i = 0; i < normalizedSizes.Length; i++)
            {
                var prediction = w * normalizedSizes[i] + b;
                var error = prediction - housePrices[i];
                totalLoss += error * error;
                dwSum += error * normalizedSizes[i];
                dbSum += error;
            }

            var avgLoss = totalLoss / normalizedSizes.Length;
            Console.WriteLine($"    Epoch {epoch}: Loss = {avgLoss:F2}, w = {w:F3}, b = {b:F3}");

            w -= learningRate * (2 * dwSum / normalizedSizes.Length);
            b -= learningRate * (2 * dbSum / normalizedSizes.Length);
        }

        // Logistic regression
        Console.WriteLine($"\n🎯 Logistic Regression (Binary Classification):");
        Console.WriteLine($"  Problem: Email spam detection");
        Console.WriteLine($"  Features: x₁ (word count), x₂ (link count)");
        Console.WriteLine($"  Model: P(spam|x) = σ(w₁x₁ + w₂x₂ + b)");
        Console.WriteLine($"  Sigmoid: σ(z) = 1 / (1 + e^(-z))");

        // Demonstrate sigmoid function
        var zValues = new double[] { -3, -1, 0, 1, 3 };
        Console.WriteLine($"\n  Sigmoid function values:");
        foreach (var z in zValues)
        {
            var sigmoid = 1.0 / (1.0 + Math.Exp(-z));
            Console.WriteLine($"    σ({z:F1}) = {sigmoid:F4}");
        }

        // Neural network basics
        Console.WriteLine($"\n🧠 Neural Network Fundamentals:");
        Console.WriteLine($"  Single layer perceptron:");
        Console.WriteLine($"    Input layer: x₁, x₂, ..., xₙ");
        Console.WriteLine($"    Weights: w₁, w₂, ..., wₙ");
        Console.WriteLine($"    Bias: b");
        Console.WriteLine($"    Output: y = σ(Σwᵢxᵢ + b)");

        Console.WriteLine($"\n  Multi-layer perceptron:");
        Console.WriteLine($"    Hidden layers with non-linear activations");
        Console.WriteLine($"    Backpropagation for training");
        Console.WriteLine($"    Universal approximation theorem");

        // K-means clustering
        Console.WriteLine($"\n🎨 K-Means Clustering:");
        Console.WriteLine($"  Algorithm steps:");
        Console.WriteLine($"    1. Initialize k cluster centroids randomly");
        Console.WriteLine($"    2. Assign each point to nearest centroid");
        Console.WriteLine($"    3. Update centroids to cluster means");
        Console.WriteLine($"    4. Repeat until convergence");

        Console.WriteLine($"\n  Distance metrics:");
        Console.WriteLine($"    Euclidean: d(x,y) = √Σ(xᵢ - yᵢ)²");
        Console.WriteLine($"    Manhattan: d(x,y) = Σ|xᵢ - yᵢ|");
        Console.WriteLine($"    Cosine: similarity = (x·y) / (|x||y|)");

        // Model evaluation
        Console.WriteLine($"\n📊 Model Evaluation Metrics:");
        var confusionMatrix = new[,] { { 85, 15 }, { 10, 90 } };
        var tp = confusionMatrix[1, 1]; // True positives
        var fp = confusionMatrix[0, 1]; // False positives
        var fn = confusionMatrix[1, 0]; // False negatives
        var tn = confusionMatrix[0, 0]; // True negatives

        var accuracy = (double)(tp + tn) / (tp + fp + fn + tn);
        var precision = (double)tp / (tp + fp);
        var recall = (double)tp / (tp + fn);
        var f1Score = 2 * precision * recall / (precision + recall);

        Console.WriteLine($"  Confusion Matrix: [[{tn}, {fp}], [{fn}, {tp}]]");
        Console.WriteLine($"  Accuracy: {accuracy:F3}");
        Console.WriteLine($"  Precision: {precision:F3}");
        Console.WriteLine($"  Recall: {recall:F3}");
        Console.WriteLine($"  F1-Score: {f1Score:F3}");
    }

    #endregion

    #region Financial Modeling

    private static void FinancialModeling()
    {
        PrintApplicationHeader("Quantitative Finance");

        Console.WriteLine("💰 Financial Mathematics and Risk Analysis");

        // Time value of money
        Console.WriteLine("⏰ Time Value of Money:");
        var principal = 10000.0;
        var rate = 0.05; // 5% annual rate
        var time = 10; // years

        var futureValue = principal * Math.Pow(1 + rate, time);
        var presentValue = futureValue / Math.Pow(1 + rate, time);

        Console.WriteLine($"  Principal: ${principal:N2}");
        Console.WriteLine($"  Interest rate: {rate:P}");
        Console.WriteLine($"  Time period: {time} years");
        Console.WriteLine($"  Future value: ${futureValue:N2}");
        Console.WriteLine($"  Present value: ${presentValue:N2}");

        // Compound interest vs simple interest
        var simpleInterest = principal * (1 + rate * time);
        Console.WriteLine($"\n  Simple interest: ${simpleInterest:N2}");
        Console.WriteLine($"  Compound interest: ${futureValue:N2}");
        Console.WriteLine($"  Difference: ${futureValue - simpleInterest:N2}");

        // Bond pricing
        Console.WriteLine($"\n💎 Bond Valuation:");
        var faceValue = 1000.0;
        var couponRate = 0.06; // 6% annual coupon
        var marketRate = 0.05; // 5% market rate
        var maturity = 5; // years
        var couponPayment = faceValue * couponRate;

        var bondPrice = 0.0;
        Console.WriteLine($"  Bond characteristics:");
        Console.WriteLine($"    Face value: ${faceValue:N2}");
        Console.WriteLine($"    Coupon rate: {couponRate:P}");
        Console.WriteLine($"    Market rate: {marketRate:P}");
        Console.WriteLine($"    Maturity: {maturity} years");

        // Present value of coupon payments
        for (int i = 1; i <= maturity; i++)
        {
            var pvCoupon = couponPayment / Math.Pow(1 + marketRate, i);
            bondPrice += pvCoupon;
            Console.WriteLine($"    Year {i} coupon PV: ${pvCoupon:N2}");
        }

        // Present value of face value
        var pvFaceValue = faceValue / Math.Pow(1 + marketRate, maturity);
        bondPrice += pvFaceValue;
        Console.WriteLine($"    Face value PV: ${pvFaceValue:N2}");
        Console.WriteLine($"    Bond price: ${bondPrice:N2}");

        var premium = bondPrice > faceValue ? "Premium" : "Discount";
        Console.WriteLine($"    Trading at: {premium}");

        // Black-Scholes option pricing
        Console.WriteLine($"\n📊 Black-Scholes Option Pricing:");
        var stockPrice = 100.0;
        var strikePrice = 105.0;
        var riskFreeRate = 0.03;
        var timeToExpiry = 0.25; // 3 months
        var volatility = 0.2; // 20% annualized

        Console.WriteLine($"  Option parameters:");
        Console.WriteLine($"    Stock price (S): ${stockPrice}");
        Console.WriteLine($"    Strike price (K): ${strikePrice}");
        Console.WriteLine($"    Risk-free rate (r): {riskFreeRate:P}");
        Console.WriteLine($"    Time to expiry (T): {timeToExpiry:F2} years");
        Console.WriteLine($"    Volatility (σ): {volatility:P}");

        // Black-Scholes formula components
        var d1 = (Math.Log(stockPrice / strikePrice) + (riskFreeRate + 0.5 * volatility * volatility) * timeToExpiry)
                / (volatility * Math.Sqrt(timeToExpiry));
        var d2 = d1 - volatility * Math.Sqrt(timeToExpiry);

        Console.WriteLine($"\n  Formula components:");
        Console.WriteLine($"    d₁ = {d1:F4}");
        Console.WriteLine($"    d₂ = {d2:F4}");
        Console.WriteLine($"    N(d₁) ≈ {NormalCDF(d1):F4}");
        Console.WriteLine($"    N(d₂) ≈ {NormalCDF(d2):F4}");

        // Portfolio optimization
        Console.WriteLine($"\n📈 Portfolio Optimization (Markowitz):");
        Console.WriteLine($"  Modern Portfolio Theory:");
        Console.WriteLine($"    Objective: Minimize risk for given return");
        Console.WriteLine($"    σₚ² = wᵀΣw (portfolio variance)");
        Console.WriteLine($"    μₚ = wᵀμ (expected return)");
        Console.WriteLine($"    Subject to: Σwᵢ = 1 (weights sum to 1)");

        var assets = new[] { "Stock A", "Stock B", "Bond C" };
        var expectedReturns = new[] { 0.12, 0.08, 0.04 };
        var risks = new[] { 0.20, 0.15, 0.05 };

        Console.WriteLine($"\n  Asset characteristics:");
        for (int i = 0; i < assets.Length; i++)
        {
            Console.WriteLine($"    {assets[i]}: μ = {expectedReturns[i]:P}, σ = {risks[i]:P}");
        }

        // Risk measures
        Console.WriteLine($"\n⚠️ Risk Measures:");
        var returns = new double[] { 0.05, -0.02, 0.08, -0.01, 0.03, -0.04, 0.06, 0.02 };
        var sortedReturns = returns.OrderBy(x => x).ToArray();

        Console.WriteLine($"  Historical returns: [{string.Join(", ", returns.Select(r => r.ToString("P1")))}]");

        // Value at Risk (VaR)
        var confidenceLevel = 0.95;
        var varIndex = (int)Math.Floor((1 - confidenceLevel) * returns.Length);
        var var95 = sortedReturns[varIndex];

        Console.WriteLine($"  Value at Risk (95%): {var95:P2}");
        Console.WriteLine($"  Expected Shortfall: {sortedReturns.Take(varIndex + 1).Average():P2}");

        var sharpeRatio = returns.Average() / CalculateStandardDeviation(returns);
        Console.WriteLine($"  Sharpe Ratio: {sharpeRatio:F3}");
    }

    #endregion

    #region Engineering Applications

    private static void EngineeringApplications()
    {
        PrintApplicationHeader("Engineering Mathematics");

        Console.WriteLine("⚙️ Mathematical Engineering Applications");

        // Structural analysis
        Console.WriteLine("🏗️ Structural Engineering:");
        Console.WriteLine("  Beam deflection analysis");
        Console.WriteLine("  Simply supported beam with uniform load");

        var beamLength = 10.0; // meters
        var uniformLoad = 5.0; // kN/m
        var elasticModulus = 200e9; // Pa (steel)
        var momentOfInertia = 8.33e-6; // m^4

        Console.WriteLine($"  Beam parameters:");
        Console.WriteLine($"    Length (L): {beamLength} m");
        Console.WriteLine($"    Uniform load (w): {uniformLoad} kN/m");
        Console.WriteLine($"    Elastic modulus (E): {elasticModulus / 1e9:F0} GPa");
        Console.WriteLine($"    Moment of inertia (I): {momentOfInertia * 1e6:F2} cm⁴");

        // Maximum deflection at center
        var maxDeflection = (5 * uniformLoad * 1000 * Math.Pow(beamLength, 4)) / (384 * elasticModulus * momentOfInertia);
        var maxMoment = uniformLoad * 1000 * Math.Pow(beamLength, 2) / 8;

        Console.WriteLine($"\n  Analysis results:");
        Console.WriteLine($"    Maximum deflection: {maxDeflection * 1000:F2} mm");
        Console.WriteLine($"    Maximum moment: {maxMoment / 1000:F1} kN⋅m");
        Console.WriteLine($"    Deflection equation: δ(x) = (wx/24EI)(L³ - 2Lx² + x³)");

        // Control systems
        Console.WriteLine($"\n🎛️ Control Systems:");
        Console.WriteLine($"  PID Controller design");
        Console.WriteLine($"  Transfer function: G(s) = Kₚ + Kᵢ/s + Kₐs");

        var kp = 1.0; // Proportional gain
        var ki = 0.5; // Integral gain
        var kd = 0.1; // Derivative gain

        Console.WriteLine($"  Controller parameters:");
        Console.WriteLine($"    Kₚ (Proportional): {kp}");
        Console.WriteLine($"    Kᵢ (Integral): {ki}");
        Console.WriteLine($"    Kₐ (Derivative): {kd}");

        Console.WriteLine($"\n  System response characteristics:");
        Console.WriteLine($"    Rise time: Time to reach 90% of final value");
        Console.WriteLine($"    Settling time: Time to stay within 2% of final value");
        Console.WriteLine($"    Overshoot: Maximum percentage above final value");
        Console.WriteLine($"    Steady-state error: Final error in tracking");

        // Circuit analysis
        Console.WriteLine($"\n⚡ Electrical Circuit Analysis:");
        Console.WriteLine($"  RC Circuit analysis");
        Console.WriteLine($"  First-order differential equation: RC(dv/dt) + v = Vᵢₙ");

        var resistance = 1000.0; // Ohms
        var capacitance = 1e-6; // Farads
        var timeConstant = resistance * capacitance;
        var inputVoltage = 5.0; // Volts

        Console.WriteLine($"  Circuit parameters:");
        Console.WriteLine($"    Resistance (R): {resistance:F0} Ω");
        Console.WriteLine($"    Capacitance (C): {capacitance * 1e6:F0} μF");
        Console.WriteLine($"    Time constant (τ): {timeConstant * 1000:F1} ms");
        Console.WriteLine($"    Input voltage: {inputVoltage} V");

        Console.WriteLine($"\n  Step response: v(t) = Vᵢₙ(1 - e^(-t/τ))");
        var timePoints = new[] { 0, 0.5, 1.0, 2.0, 5.0 };
        foreach (var t in timePoints)
        {
            var voltage = inputVoltage * (1 - Math.Exp(-t / timeConstant));
            Console.WriteLine($"    t = {t}τ: v = {voltage:F3} V ({voltage / inputVoltage:P1})");
        }

        // Fluid mechanics
        Console.WriteLine($"\n🌊 Fluid Mechanics:");
        Console.WriteLine($"  Pipe flow analysis (Darcy-Weisbach equation)");
        Console.WriteLine($"  Pressure drop: ΔP = f(L/D)(ρv²/2)");

        var pipeLength = 100.0; // meters
        var pipeDiameter = 0.1; // meters
        var fluidVelocity = 2.0; // m/s
        var fluidDensity = 1000.0; // kg/m³
        var frictionFactor = 0.02; // dimensionless

        var pressureDrop = frictionFactor * (pipeLength / pipeDiameter) * (fluidDensity * Math.Pow(fluidVelocity, 2) / 2);
        var reynoldsNumber = fluidDensity * fluidVelocity * pipeDiameter / 1e-3; // assuming μ = 1e-3 Pa⋅s

        Console.WriteLine($"  Flow parameters:");
        Console.WriteLine($"    Pipe length: {pipeLength} m");
        Console.WriteLine($"    Pipe diameter: {pipeDiameter} m");
        Console.WriteLine($"    Fluid velocity: {fluidVelocity} m/s");
        Console.WriteLine($"    Reynolds number: {reynoldsNumber:E2}");
        Console.WriteLine($"    Pressure drop: {pressureDrop / 1000:F1} kPa");

        // Heat transfer
        Console.WriteLine($"\n🔥 Heat Transfer:");
        Console.WriteLine($"  Conduction through a wall");
        Console.WriteLine($"  Fourier's law: q = -kA(dT/dx)");

        var thermalConductivity = 0.5; // W/m⋅K
        var wallThickness = 0.2; // meters
        var wallArea = 10.0; // m²
        var temperatureDiff = 30.0; // K

        var heatFlux = thermalConductivity * wallArea * temperatureDiff / wallThickness;
        var thermalResistance = wallThickness / (thermalConductivity * wallArea);

        Console.WriteLine($"  Parameters:");
        Console.WriteLine($"    Thermal conductivity (k): {thermalConductivity} W/m⋅K");
        Console.WriteLine($"    Wall thickness: {wallThickness} m");
        Console.WriteLine($"    Wall area: {wallArea} m²");
        Console.WriteLine($"    Temperature difference: {temperatureDiff} K");
        Console.WriteLine($"    Heat transfer rate: {heatFlux:F1} W");
        Console.WriteLine($"    Thermal resistance: {thermalResistance:F4} K/W");
    }

    #endregion

    #region Utility Methods

    private static void PrintApplicationHeader(string title)
    {
        Console.WriteLine($"\n📊 {title}");
        Console.WriteLine(new string('=', title.Length + 4));
    }

    private static double CalculateMedian(double[] data)
    {
        var sorted = data.OrderBy(x => x).ToArray();
        var n = sorted.Length;
        return n % 2 == 0 ? (sorted[n / 2 - 1] + sorted[n / 2]) / 2 : sorted[n / 2];
    }

    private static double CalculateVariance(double[] data, double mean)
    {
        return data.Average(x => Math.Pow(x - mean, 2));
    }

    private static double CalculatePercentile(double[] sortedData, double percentile)
    {
        var index = percentile / 100.0 * (sortedData.Length - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        var weight = index - lower;

        if (lower == upper)
        {
            return sortedData[lower];
        }

        return sortedData[lower] * (1 - weight) + sortedData[upper] * weight;
    }

    private static double CalculateStandardDeviation(double[] data)
    {
        var mean = data.Average();
        var variance = data.Average(x => Math.Pow(x - mean, 2));
        return Math.Sqrt(variance);
    }

    private static double NormalCDF(double x)
    {
        // Approximation of standard normal CDF
        return 0.5 * (1 + Math.Sign(x) * Math.Sqrt(1 - Math.Exp(-2 * x * x / Math.PI)));
    }

    // Special functions utility class
    private static class SpecialFunctions
    {
        public static double Erf(double x)
        {
            // Approximation of error function
            var a1 = 0.254829592;
            var a2 = -0.284496736;
            var a3 = 1.421413741;
            var a4 = -1.453152027;
            var a5 = 1.061405429;
            var p = 0.3275911;

            var sign = Math.Sign(x);
            x = Math.Abs(x);

            var t = 1.0 / (1.0 + p * x);
            var y = 1.0 - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Math.Exp(-x * x);

            return sign * y;
        }
    }

    #endregion
}
