namespace AxiomSharp.Statistics;

/// <summary>Steady-state key figures of a Markovian queue. All values are exact.</summary>
/// <param name="Utilization">Mean fraction of busy servers, $\lambda_{\mathrm{eff}}/(c\mu)$.</param>
/// <param name="EmptyProbability">$P_0$, probability of an empty system.</param>
/// <param name="WaitingProbability">Probability that an accepted arrival has to wait (Erlang C for M/M/c).</param>
/// <param name="BlockingProbability">Probability that an arrival is turned away ($0$ without a capacity limit).</param>
/// <param name="EffectiveArrivalRate">$\lambda_{\mathrm{eff}}$, rate of accepted arrivals.</param>
/// <param name="MeanInSystem">$L$, mean number of customers in the system.</param>
/// <param name="MeanInQueue">$L_q$, mean number of waiting customers.</param>
/// <param name="MeanTimeInSystem">$W=L/\lambda_{\mathrm{eff}}$.</param>
/// <param name="MeanWaitingTime">$W_q=L_q/\lambda_{\mathrm{eff}}$.</param>
public sealed record QueueFigures(
    Rational Utilization,
    Rational EmptyProbability,
    Rational WaitingProbability,
    Rational BlockingProbability,
    Rational EffectiveArrivalRate,
    Rational MeanInSystem,
    Rational MeanInQueue,
    Rational MeanTimeInSystem,
    Rational MeanWaitingTime);

/// <summary>
/// Markovian queues: Poisson arrivals with rate $\lambda$, exponential service times with rate $\mu$ per server,
/// first come first served.
/// </summary>
public static class Queues
{
    private static void CheckRates(Rational arrivalRate, Rational serviceRate)
    {
        if (arrivalRate <= Rational.Zero || serviceRate <= Rational.Zero)
        {
            throw new ArgumentException("Arrival and service rate must be positive");
        }
    }

    /// <summary>M/M/1: one server, unlimited waiting room.</summary>
    /// <exception cref="InvalidOperationException">$\lambda\ge\mu$: the queue grows without bound.</exception>
    public static QueueFigures MM1(Rational arrivalRate, Rational serviceRate) => MMc(arrivalRate, serviceRate, 1);

    /// <summary>M/M/c: $c$ servers, unlimited waiting room.</summary>
    /// <exception cref="InvalidOperationException">$\lambda\ge c\mu$: the queue grows without bound.</exception>
    public static QueueFigures MMc(Rational arrivalRate, Rational serviceRate, int servers)
    {
        CheckRates(arrivalRate, serviceRate);
        if (servers < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(servers), "At least one server is needed.");
        }

        var offered = arrivalRate / serviceRate;
        var rho = offered / servers;
        if (rho >= Rational.One)
        {
            throw new InvalidOperationException($"The queue is unstable: λ/(cμ) = {rho} ≥ 1, there is no steady state.");
        }

        var term = Rational.One;             // a^k / k!
        var sum = Rational.Zero;
        for (int k = 0; k < servers; k++)
        {
            sum += term;
            term *= offered / (k + 1);
        }

        var tail = term / (Rational.One - rho);
        var p0 = Rational.One / (sum + tail);
        var waiting = tail * p0;
        var lq = waiting * rho / (Rational.One - rho);
        var l = lq + offered;
        return new QueueFigures(rho, p0, waiting, Rational.Zero, arrivalRate, l, lq, l / arrivalRate, lq / arrivalRate);
    }

    /// <summary>Stationary probability of $n$ customers in an M/M/c system.</summary>
    public static Rational MMcProbability(Rational arrivalRate, Rational serviceRate, int servers, int customers)
    {
        var p = MMc(arrivalRate, serviceRate, servers).EmptyProbability;
        if (customers < 0)
        {
            return Rational.Zero;
        }

        var offered = arrivalRate / serviceRate;
        for (int k = 1; k <= customers; k++)
        {
            p *= offered / Math.Min(k, servers);
        }

        return p;
    }

    /// <summary>
    /// M/M/1/K: one server and room for $K\ge1$ customers including the one in service; arrivals that find the system
    /// full are lost. A steady state exists for every load.
    /// </summary>
    public static QueueFigures MM1K(Rational arrivalRate, Rational serviceRate, int capacity)
    {
        CheckRates(arrivalRate, serviceRate);
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "The capacity must be at least 1.");
        }

        var rho = arrivalRate / serviceRate;
        var power = Rational.One;
        var sum = Rational.Zero;
        var weighted = Rational.Zero;
        for (int k = 0; k <= capacity; k++)
        {
            sum += power;
            weighted += k * power;
            if (k < capacity)
            {
                power *= rho;
            }
        }

        var p0 = Rational.One / sum;
        var blocked = power * p0;
        var effective = arrivalRate * (Rational.One - blocked);
        var l = weighted * p0;
        var lq = l - (Rational.One - p0);
        // an accepted arrival sees n < K customers with probability p_n / (1 - p_K) and waits if n > 0
        var waiting = (Rational.One - p0 - blocked) / (Rational.One - blocked);
        return new QueueFigures(Rational.One - p0, p0, waiting, blocked, effective, l, lq, l / effective, lq / effective);
    }
}
