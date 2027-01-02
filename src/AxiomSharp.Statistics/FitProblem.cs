using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Compilation;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Statistics;

// what the solvers hand to the result
internal sealed class FitSolution
{
    public required Rational[] Parameters { get; init; }

    // (J^T W J)^-1 for the determined parameters; null entries elsewhere
    public required Rational?[,] Inverse { get; init; }

    public required bool[] Identified { get; init; }

    // the number of directions in parameter space that the data determine; a product a*b has one, although neither factor is identified
    public int? Rank { get; init; }

    public required bool[] AtBound { get; init; }

    public required FitStatus Status { get; init; }

    public required bool IsLinear { get; init; }

    public required bool IsExact { get; init; }

    public int Iterations { get; init; }
}

internal sealed class FitProblem
{
    private const int Digits = 40;
    private const int NonlinearDigits = 12;

    public FitProblem(Expression model, VariableExpression x, FitParameter[] parameters, FitData data)
    {
        (Model, X, Parameters, Data) = (model, x, parameters, data);
        Gradient = [.. parameters.Select(p => model.Differentiate(p.Variable).Simplify())];
    }

    public Expression Model { get; }

    public VariableExpression X { get; }

    public FitParameter[] Parameters { get; }

    public FitData Data { get; }

    public Expression[] Gradient { get; }

    public Rational Weight(int i) => Data.Uncertainties.IsEmpty ? Rational.One : Rational.One / (Data.Uncertainties[i] * Data.Uncertainties[i]);

    // the value of e at x = the point, and whether it is exact
    public static (Rational Value, bool Exact) Value(Expression e, VariableExpression x, Rational point)
    {
        var at = e.Substitute(x, Expression.Constant(point)).Simplify();
        return at is ConstantExpression c ? (c.Value, !c.IsApproximate) : (at.Evaluate(Digits), false);
    }

    #region Linear

    // null if the model is not linear in its parameters
    public FitSolution? Linear()
    {
        int m = Parameters.Length, n = Data.Count;
        var symbols = Parameters.Select(p => p.Variable.Symbol).ToHashSet();
        if (Gradient.Any(g => g.GetSymbols().Any(symbols.Contains)))
        {
            return null;
        }

        var offset = Model;
        foreach (var p in Parameters)
        {
            offset = offset.Substitute(p.Variable, Expression.Constant(Rational.Zero));
        }

        offset = offset.Simplify();
        var design = new Rational[n, m];
        var target = new Rational[n];
        bool exact = true;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                (design[i, j], var ok) = Value(Gradient[j], X, Data.X[i]);
                exact &= ok;
            }

            var (f0, fine) = Value(offset, X, Data.X[i]);
            exact &= fine;
            target[i] = Data.Y[i] - f0;
        }

        var a = new Rational[m, m];
        var b = new Rational[m];
        for (int i = 0; i < n; i++)
        {
            var w = Weight(i);
            for (int j = 0; j < m; j++)
            {
                var wx = w * design[i, j];
                for (int k = 0; k < m; k++)
                {
                    a[j, k] += wx * design[i, k];
                }

                b[j] += wx * target[i];
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("The model is linear in its parameters: normal equations", @"G^{\mathsf T}WG\,p = G^{\mathsf T}W(y-f_0)", "normal equations");
        }

        // independent columns; with rounded entries a pivot that is tiny against its column counts as 0
        var independent = Independent(a, exact);
        var identified = Identified(a, independent);
        var (lower, upper) = Bounds();

        // bounded least squares: the minimum is the best feasible solution over all choices of parameters on their bounds
        var bounded = Enumerable.Range(0, m).Where(j => lower[j] is not null || upper[j] is not null).ToArray();
        if (bounded.Length > 10)
        {
            return null;
        }

        var state = new int[bounded.Length]; // 0 free, 1 lower, 2 upper
        Rational[]? best = null;
        Rational?[,]? bestInverse = null;
        var bestAtBound = new bool[m];
        var bestValue = Rational.Zero;
        while (true)
        {
            var fixedAt = new Rational?[m];
            bool possible = true;
            for (int k = 0; k < bounded.Length; k++)
            {
                if (state[k] != 0)
                {
                    var limit = state[k] == 1 ? lower[bounded[k]] : upper[bounded[k]];
                    possible &= limit is not null;
                    fixedAt[bounded[k]] = limit;
                }
            }

            if (possible)
            {
                var free = independent.Where(j => fixedAt[j] is null).ToArray();
                // dependent columns are 0 unless a bound says otherwise
                var p = new Rational[m];
                for (int j = 0; j < m; j++)
                {
                    p[j] = fixedAt[j] ?? Rational.Zero;
                }

                var inverse = free.Length == 0 ? null : Invert(a, free);
                if (inverse is not null)
                {
                    var rhs = free.Select(j => b[j] - Enumerable.Range(0, m).Aggregate(Rational.Zero, (s, k) => s + a[j, k] * p[k])).ToArray();
                    for (int r = 0; r < free.Length; r++)
                    {
                        var sum = Rational.Zero;
                        for (int c = 0; c < free.Length; c++)
                        {
                            sum += inverse[r, c] * rhs[c];
                        }

                        p[free[r]] = sum;
                    }
                }

                if (Enumerable.Range(0, m).All(j => (lower[j] is not { } lo || p[j] >= lo || !identified[j]) && (upper[j] is not { } hi || p[j] <= hi || !identified[j])))
                {
                    var value = Rational.Zero;
                    for (int i = 0; i < n; i++)
                    {
                        var r = target[i];
                        for (int j = 0; j < m; j++)
                        {
                            r -= design[i, j] * p[j];
                        }

                        value += Weight(i) * r * r;
                    }

                    if (best is null || value < bestValue)
                    {
                        best = p;
                        bestValue = value;
                        bestInverse = new Rational?[m, m];
                        for (int r = 0; r < free.Length; r++)
                        {
                            for (int c = 0; c < free.Length; c++)
                            {
                                bestInverse[free[r], free[c]] = inverse![r, c];
                            }
                        }

                        bestAtBound = [.. fixedAt.Select(v => v is not null)];
                    }
                }
            }

            int d = 0;
            while (d < state.Length && state[d] == 2)
            {
                state[d++] = 0;
            }

            if (d == state.Length)
            {
                break;
            }

            state[d]++;
        }

        var status = identified.Contains(false) ? FitStatus.NotIdentifiable
            : bestAtBound.Contains(true) ? FitStatus.AtBound
            : n == m ? FitStatus.ExactlyDetermined
            : FitStatus.Converged;
        return new()
        {
            Parameters = best ?? throw new InvalidOperationException("No parameters satisfy the bounds."),
            Inverse = bestInverse!,
            Identified = identified,
            AtBound = bestAtBound,
            Status = status,
            IsLinear = true,
            IsExact = exact,
        };
    }

    // a greedy maximal set of independent columns of the symmetric positive semidefinite matrix a (Cholesky pivots)
    private static List<int> Independent(Rational[,] a, bool exact)
    {
        var chosen = new List<int>();
        var tolerance = exact ? Rational.Zero : Rational.Pow(new Rational(10), -Digits / 2);
        for (int j = 0; j < a.GetLength(0); j++)
        {
            var pivot = a[j, j];
            if (chosen.Count > 0)
            {
                var inverse = Invert(a, [.. chosen])!;
                for (int r = 0; r < chosen.Count; r++)
                {
                    for (int c = 0; c < chosen.Count; c++)
                    {
                        pivot -= a[j, chosen[r]] * inverse[r, c] * a[chosen[c], j];
                    }
                }
            }

            if (pivot > tolerance * a[j, j])
            {
                chosen.Add(j);
            }
        }

        return chosen;
    }

    // a parameter is determined if no vector of the null space moves it
    private static bool[] Identified(Rational[,] a, List<int> independent)
    {
        int m = a.GetLength(0);
        var identified = new bool[m];
        foreach (var j in independent)
        {
            identified[j] = true;
        }

        if (independent.Count == 0)
        {
            return identified;
        }

        var inverse = Invert(a, [.. independent])!;
        for (int dependent = 0; dependent < m; dependent++)
        {
            if (independent.Contains(dependent))
            {
                continue;
            }

            // column(dependent) = sum of the coefficients times the independent columns
            for (int r = 0; r < independent.Count; r++)
            {
                var coefficient = Rational.Zero;
                for (int c = 0; c < independent.Count; c++)
                {
                    coefficient += inverse[r, c] * a[independent[c], dependent];
                }

                if (Rational.Abs(coefficient) > Rational.Pow(new Rational(10), -Digits / 2))
                {
                    identified[independent[r]] = false;
                }
            }
        }

        return identified;
    }

    private static Matrix<Rational>? Invert(Rational[,] a, int[] columns)
    {
        var part = new Rational[columns.Length, columns.Length];
        for (int r = 0; r < columns.Length; r++)
        {
            for (int c = 0; c < columns.Length; c++)
            {
                part[r, c] = a[columns[r], columns[c]];
            }
        }

        return new Matrix<Rational>(part).TryInverse();
    }

    private (Rational?[], Rational?[]) Bounds()
        => ([.. Parameters.Select(p => p.Lower?.Number)], [.. Parameters.Select(p => p.Upper?.Number)]);

    #endregion

    #region Nonlinear

    public FitSolution Nonlinear()
    {
        int m = Parameters.Length, n = Data.Count;
        var compiled = CompiledFunction.Create<double>([Model, .. Gradient], [(Expression)X, .. Parameters.Select(p => (Expression)p.Variable)]);
        var x = Data.X.Select(v => v.ToDouble()).ToArray();
        var y = Data.Y.Select(v => v.ToDouble()).ToArray();
        var w = Enumerable.Range(0, n).Select(i => Data.Uncertainties.IsEmpty ? 1.0 : 1.0 / Data.Uncertainties[i].ToDouble()).ToArray();
        var (lowerExact, upperExact) = Bounds();
        var lower = lowerExact.Select(v => v?.ToDouble() ?? double.NegativeInfinity).ToArray();
        var upper = upperExact.Select(v => v?.ToDouble() ?? double.PositiveInfinity).ToArray();

        var arguments = new double[m + 1];
        var outputs = new double[m + 1];

        // residuals (y - f)/sigma and their Jacobian; false where the model has no finite value
        bool Evaluate(double[] p, double[] r, double[,] j, out double sum)
        {
            sum = 0;
            p.CopyTo(arguments, 1);
            for (int i = 0; i < n; i++)
            {
                arguments[0] = x[i];
                compiled.InvokeInto(arguments, outputs);
                r[i] = (y[i] - outputs[0]) * w[i];
                sum += r[i] * r[i];
                for (int k = 0; k < m; k++)
                {
                    j[i, k] = outputs[k + 1] * w[i];
                    if (!double.IsFinite(j[i, k]))
                    {
                        // 0 * inf at the edge of a domain, as x^b ln x at x = 0
                        if (x[i] != 0)
                        {
                            return false;
                        }

                        j[i, k] = 0;
                    }
                }
            }

            return double.IsFinite(sum);
        }

        var start = Start();
        var current = new double[m];
        for (int k = 0; k < m; k++)
        {
            current[k] = Math.Clamp(start[k], lower[k], upper[k]);
        }

        var residual = new double[n];
        var jacobian = new double[n, m];
        if (!Evaluate(current, residual, jacobian, out var cost))
        {
            throw new ArgumentException("The model has no finite value at the start values: give others.");
        }

        var trialResidual = new double[n];
        var trialJacobian = new double[n, m];
        var scale = new double[m];
        double lambda = 1e-3, size = y.Select((v, i) => v * w[i] * v * w[i]).Sum();
        int iterations = 0;
        bool converged = false;
        var trial = new double[m];
        while (iterations < 500 && !converged)
        {
            // parameters on a bound that the gradient pushes outwards stay there
            var free = new List<int>();
            double cosine = 0;
            for (int k = 0; k < m; k++)
            {
                double gradient = 0, norm = 0;
                for (int i = 0; i < n; i++)
                {
                    gradient += jacobian[i, k] * residual[i];
                    norm += jacobian[i, k] * jacobian[i, k];
                }

                norm = Math.Sqrt(norm);
                scale[k] = Math.Max(scale[k], norm);
                if (!(current[k] <= lower[k] && gradient < 0 || current[k] >= upper[k] && gradient > 0))
                {
                    free.Add(k);
                    if (norm > 0 && cost > 0)
                    {
                        cosine = Math.Max(cosine, Math.Abs(gradient) / (norm * Math.Sqrt(cost)));
                    }
                }
            }

            if (free.Count == 0 || cost <= 1e-28 * size || cosine <= 1e-10)
            {
                converged = true;
                break;
            }

            // the step (J^T J + lambda D^2) d = J^T r from the singular value decomposition of J D^-1
            var scaled = new double[n, free.Count];
            for (int i = 0; i < n; i++)
            {
                for (int c = 0; c < free.Count; c++)
                {
                    scaled[i, c] = scale[free[c]] == 0 ? 0 : jacobian[i, free[c]] / scale[free[c]];
                }
            }

            var svd = new Matrix<double>(scaled).SVD();
            var projected = new double[svd.S.Length];
            for (int s = 0; s < svd.S.Length; s++)
            {
                for (int i = 0; i < n; i++)
                {
                    projected[s] += svd.U[i, s] * residual[i];
                }
            }

            bool accepted = false;
            while (!accepted && lambda < 1e20)
            {
                current.CopyTo(trial, 0);
                for (int c = 0; c < free.Count; c++)
                {
                    double step = 0;
                    for (int s = 0; s < svd.S.Length; s++)
                    {
                        if (svd.S[s] > 0)
                        {
                            step += svd.V[c, s] * svd.S[s] / (svd.S[s] * svd.S[s] + lambda) * projected[s];
                        }
                    }

                    int k = free[c];
                    trial[k] = scale[k] == 0 ? current[k] : Math.Clamp(current[k] + step / scale[k], lower[k], upper[k]);
                }

                if (Evaluate(trial, trialResidual, trialJacobian, out var next) && next < cost)
                {
                    accepted = true;
                    // a step below the precision of the parameters ends the iteration
                    bool small = true;
                    for (int k = 0; k < m; k++)
                    {
                        small &= Math.Abs(trial[k] - current[k]) <= 1e-13 * (Math.Abs(current[k]) + 1e-13);
                    }

                    converged = small || cost - next <= 1e-15 * cost && cosine <= 1e-6;
                    trial.CopyTo(current, 0);
                    (residual, trialResidual) = (trialResidual, residual);
                    (jacobian, trialJacobian) = (trialJacobian, jacobian);
                    cost = next;
                    lambda = Math.Max(lambda / 10, 1e-12);
                }
                else
                {
                    lambda *= 10;
                }
            }

            iterations++;
            if (Steps.IsRecording)
            {
                Steps.Add($"Iteration {iterations}: sum of squares {cost:R}", rule: "Levenberg-Marquardt step");
            }

            if (!accepted)
            {
                // no smaller value nearby: a minimum if the gradient is small, otherwise the iteration is stuck
                converged = cosine <= 1e-6;
                break;
            }
        }

        // the covariance and the rank at the solution, columns scaled to length 1
        var atBound = new bool[m];
        var inside = new List<int>();
        for (int k = 0; k < m; k++)
        {
            atBound[k] = current[k] <= lower[k] || current[k] >= upper[k];
            if (!atBound[k])
            {
                inside.Add(k);
            }
        }

        var identified = new bool[m];
        Array.Fill(identified, true);
        var inverse = new Rational?[m, m];
        int rank = 0;
        if (inside.Count > 0)
        {
            var norms = inside.Select(k => Math.Sqrt(Enumerable.Range(0, n).Sum(i => jacobian[i, k] * jacobian[i, k]))).ToArray();
            var scaled = new double[Math.Max(n, inside.Count), inside.Count];
            for (int i = 0; i < n; i++)
            {
                for (int c = 0; c < inside.Count; c++)
                {
                    scaled[i, c] = norms[c] == 0 ? 0 : jacobian[i, inside[c]] / norms[c];
                }
            }

            var svd = new Matrix<double>(scaled).SVD();
            double cut = 1e-9 * svd.S[0];
            foreach (var s in svd.S)
            {
                rank += s > cut ? 1 : 0;
            }

            for (int c = 0; c < inside.Count; c++)
            {
                for (int s = 0; s < svd.S.Length; s++)
                {
                    if (norms[c] == 0 || svd.S[s] <= cut && Math.Abs(svd.V[c, s]) > 1e-6)
                    {
                        identified[inside[c]] = false;
                    }
                }
            }

            for (int c = 0; c < inside.Count; c++)
            {
                for (int d = 0; d < inside.Count; d++)
                {
                    if (!identified[inside[c]] || !identified[inside[d]])
                    {
                        continue;
                    }

                    double sum = 0;
                    for (int s = 0; s < svd.S.Length; s++)
                    {
                        if (svd.S[s] > cut)
                        {
                            sum += svd.V[c, s] * svd.V[d, s] / (svd.S[s] * svd.S[s]);
                        }
                    }

                    inverse[inside[c], inside[d]] = Rounded(sum / norms[c] / norms[d], 15);
                }
            }
        }

        var status = !converged ? FitStatus.NoProgress
            : identified.Contains(false) ? FitStatus.NotIdentifiable
            : atBound.Contains(true) ? FitStatus.AtBound
            : n == m ? FitStatus.ExactlyDetermined
            : FitStatus.Converged;
        return new()
        {
            Parameters = [.. current.Select(v => Rounded(v, NonlinearDigits))],
            Inverse = inverse,
            Identified = identified,
            AtBound = atBound,
            Status = status,
            Rank = rank,
            IsLinear = false,
            IsExact = false,
            Iterations = iterations,
        };
    }

    // a floating-point result with the significant digits that it is good for
    private static Rational Rounded(double value, int digits)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidOperationException("The iteration left the range of finite numbers.");
        }

        var text = value.ToString("E" + (digits - 1), System.Globalization.CultureInfo.InvariantCulture);
        int split = text.IndexOf('E');
        var mantissa = Rational.FromDecimal(decimal.Parse(text.AsSpan(0, split), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture));
        return mantissa * Rational.Pow(new Rational(10), int.Parse(text.AsSpan(split + 1), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture));
    }

    #endregion

    #region Start values

    private double[] Start()
    {
        if (Parameters.All(p => p.Start is not null))
        {
            return [.. Parameters.Select(p => p.Start!.Value.Number.ToDouble())];
        }

        var guess = Parameters.Length == 2 ? Linearised() : null;
        var result = new double[Parameters.Length];
        for (int k = 0; k < Parameters.Length; k++)
        {
            result[k] = Parameters[k].Start?.Number.ToDouble() ?? guess?[k]
                ?? throw new ArgumentException($"Give a start value for {Parameters[k].Variable}: {Parameters[k].Variable}.Starting(...).", "parameters");
        }

        return result;
    }

    // start values of y = a e^(kx), y = a x^b and y = a x/(b + x) from a straight line through transformed data
    private double[]? Linearised()
    {
        var xs = Data.X.Select(v => v.ToDouble()).ToArray();
        var ys = Data.Y.Select(v => v.ToDouble()).ToArray();
        var compiled = CompiledFunction.Create<double>([Model], [(Expression)X, Parameters[0].Variable, Parameters[1].Variable]);
        double F(double x, int amplitude, double a, double p) => amplitude == 0 ? compiled.Invoke(x, a, p) : compiled.Invoke(x, p, a);
        double[] points = [.. xs.Where(v => v > 0).Distinct().Take(5)];
        if (points.Length < 2)
        {
            return null;
        }

        static bool Close(double u, double v) => Math.Abs(u - v) <= 1e-7 * (Math.Abs(u) + Math.Abs(v));

        for (int amplitude = 0; amplitude < 2; amplitude++)
        {
            int other = 1 - amplitude;
            // the model must be proportional to the amplitude
            var symbol = Parameters[amplitude].Variable.Symbol;
            if (Gradient[amplitude].GetSymbols().Contains(symbol))
            {
                continue;
            }

            double scale = 1 / points.Max();
            double H(double x, double p) => F(x, amplitude, 1, p);
            if (!points.All(x => Close(F(x, amplitude, 2, 0.7 * scale), 2 * H(x, 0.7 * scale))))
            {
                continue;
            }

            // what[kind](x, p) is constant in x and equals c p + d for the three forms
            Func<double, double, double>[] constant =
            [
                (x, p) => Math.Log(H(x * 1.001, p) / H(x, p)) / (x * 0.001),
                (x, p) => Math.Log(H(x * 1.001, p) / H(x, p)) / Math.Log(1.001),
                (x, p) => x / H(x, p) - x,
            ];
            for (int kind = 0; kind < 3; kind++)
            {
                double p1 = kind == 0 ? 0.3 * scale : 1.3, p2 = kind == 0 ? 0.7 * scale : 2.1;
                var q1 = points.Select(x => constant[kind](x, p1)).ToArray();
                var q2 = points.Select(x => constant[kind](x, p2)).ToArray();
                if (!q1.All(v => double.IsFinite(v) && Close(v, q1[0])) || !q2.All(v => double.IsFinite(v) && Close(v, q2[0])) || Close(q1[0], q2[0]))
                {
                    continue;
                }

                double c = (q2[0] - q1[0]) / (p2 - p1), d = q1[0] - c * p1;
                // the straight line through the transformed points
                var line = kind switch
                {
                    0 => Line(xs, ys, (x, y) => (x, Math.Log(Math.Abs(y)))),
                    1 => Line(xs, ys, (x, y) => (Math.Log(x), Math.Log(Math.Abs(y)))),
                    _ => Line(xs, ys, (x, y) => (x, x / y)),
                };
                if (line is not var (slope, intercept))
                {
                    continue;
                }

                var p = kind == 2 ? (intercept / slope - d) / c : (slope - d) / c;
                double top = 0, bottom = 0;
                for (int i = 0; i < xs.Length; i++)
                {
                    var h = H(xs[i], p);
                    if (double.IsFinite(h))
                    {
                        top += h * ys[i];
                        bottom += h * h;
                    }
                }

                if (bottom > 0 && double.IsFinite(p))
                {
                    var result = new double[2];
                    result[amplitude] = top / bottom;
                    result[other] = p;
                    return result;
                }
            }
        }

        return null;
    }

    private static (double Slope, double Intercept)? Line(double[] xs, double[] ys, Func<double, double, (double, double)> transform)
    {
        var points = xs.Zip(ys, transform).Where(p => double.IsFinite(p.Item1) && double.IsFinite(p.Item2)).ToList();
        if (points.Count < 2)
        {
            return null;
        }

        double mx = points.Average(p => p.Item1), my = points.Average(p => p.Item2);
        double sxx = points.Sum(p => (p.Item1 - mx) * (p.Item1 - mx)), sxy = points.Sum(p => (p.Item1 - mx) * (p.Item2 - my));
        return sxx > 0 ? (sxy / sxx, my - sxy / sxx * mx) : null;
    }

    #endregion
}
