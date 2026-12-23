#nullable enable

using System.Collections.Concurrent;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Optimization;

/// <summary>
/// Provides parallel processing capabilities for computationally intensive expression operations.
/// Automatically determines when parallel processing would be beneficial based on expression complexity.
/// </summary>
public static class ParallelExpressionProcessor
{
    private static readonly int MinComplexityForParallel = 100;
    private static readonly ParallelOptions DefaultParallelOptions = new()
    {
        MaxDegreeOfParallelism = Environment.ProcessorCount
    };

    /// <summary>
    /// Evaluates multiple expressions in parallel with the same variable context.
    /// </summary>
    public static Dictionary<Expression, T> EvaluateInParallel<T>(
        IEnumerable<Expression> expressions,
        IReadOnlyDictionary<string, object> variables,
        Func<Expression, IReadOnlyDictionary<string, object>, T> evaluator)
    {
        var expressionList = expressions.ToList();
        var errors = new ConcurrentQueue<Exception>();
        var result = new ConcurrentDictionary<Expression, T>();

        Parallel.ForEach(expressionList, DefaultParallelOptions, expression =>
        {
            try
            {
                var value = evaluator(expression, variables);
                result.TryAdd(expression, value);
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        ThrowIfAny(errors);
        return new Dictionary<Expression, T>(result);
    }

    /// <summary>
    /// Simplifies multiple expressions in parallel.
    /// </summary>
    public static Dictionary<Expression, Expression> SimplifyInParallel(IEnumerable<Expression> expressions)
    {
        var expressionList = expressions.ToList();
        var errors = new ConcurrentQueue<Exception>();
        var result = new ConcurrentDictionary<Expression, Expression>();

        Parallel.ForEach(expressionList, DefaultParallelOptions, expression =>
        {
            try
            {
                var simplified = expression.Simplify();
                result.TryAdd(expression, simplified);
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        ThrowIfAny(errors);
        return new Dictionary<Expression, Expression>(result);
    }

    /// <summary>
    /// Processes a batch of expression transformations in parallel.
    /// </summary>
    public static List<TResult> ProcessBatch<TResult>(
        IEnumerable<Expression> expressions,
        Func<Expression, TResult> processor,
        int? maxDegreeOfParallelism = null)
    {
        var expressionList = expressions.ToList();
        var results = new TResult[expressionList.Count];
        var errors = new ConcurrentQueue<Exception>();

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism ?? Environment.ProcessorCount
        };

        Parallel.For(0, expressionList.Count, options, i =>
        {
            try
            {
                results[i] = processor(expressionList[i]);
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        ThrowIfAny(errors);
        return results.ToList();
    }

    /// <summary>
    /// Estimates the computational complexity of an expression for determining parallel processing benefit.
    /// </summary>
    public static int EstimateComplexity(Expression expression)
    {
        return expression switch
        {
            ConstantExpression => 1,
            VariableExpression => 1,
            NegateExpression neg => 1 + EstimateComplexity(neg.Operand),
            PowerExpression pow => 5 + EstimateComplexity(pow.Base) + EstimateComplexity(pow.Exponent),
            BinaryExpression bin => 1 + EstimateComplexity(bin.Left) + EstimateComplexity(bin.Right),
            FunctionExpression func => 10 + EstimateComplexity(func.Argument),
            _ => 1
        };
    }

    /// <summary>
    /// Determines if an expression is complex enough to benefit from parallel processing.
    /// </summary>
    public static bool ShouldUseParallelProcessing(Expression expression)
    {
        return EstimateComplexity(expression) >= MinComplexityForParallel;
    }

    /// <summary>
    /// Partitions a collection of expressions into batches for optimal parallel processing.
    /// </summary>
    public static IEnumerable<IEnumerable<T>> PartitionForParallel<T>(IEnumerable<T> items, int? batchSize = null)
    {
        var itemList = items.ToList();
        var effectiveBatchSize = batchSize ?? Math.Max(1, itemList.Count / Environment.ProcessorCount);

        for (int i = 0; i < itemList.Count; i += effectiveBatchSize)
        {
            yield return itemList.Skip(i).Take(effectiveBatchSize);
        }
    }

    /// <summary>
    /// Performs parallel evaluation of an expression across multiple variable contexts.
    /// Useful for generating function plots or parameter sweeps.
    /// </summary>
    public static Dictionary<IReadOnlyDictionary<string, object>, T> EvaluateAcrossContexts<T>(
        Expression expression,
        IEnumerable<IReadOnlyDictionary<string, object>> contexts,
        Func<Expression, IReadOnlyDictionary<string, object>, T> evaluator)
    {
        var contextList = contexts.ToList();
        var errors = new ConcurrentQueue<Exception>();
        var result = new ConcurrentDictionary<IReadOnlyDictionary<string, object>, T>();

        Parallel.ForEach(contextList, DefaultParallelOptions, context =>
        {
            try
            {
                var value = evaluator(expression, context);
                result.TryAdd(context, value);
            }
            catch (Exception ex)
            {
                errors.Enqueue(ex);
            }
        });

        ThrowIfAny(errors);
        return new Dictionary<IReadOnlyDictionary<string, object>, T>(result);
    }

    // All items are processed first; failures are then reported together instead of being printed and dropped.
    private static void ThrowIfAny(ConcurrentQueue<Exception> errors)
    {
        if (!errors.IsEmpty)
        {
            throw new AggregateException("Some items failed.", errors);
        }
    }
}
