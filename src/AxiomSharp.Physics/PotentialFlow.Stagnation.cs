namespace AxiomSharp.Physics;

public sealed partial class PotentialFlow
{
    // a complex number with exact parts
    private readonly record struct Gauss(PiNumber Re, PiNumber Im)
    {
        public static Gauss Zero => new(PiNumber.Zero, PiNumber.Zero);

        public static Gauss One => new(PiNumber.Of(1), PiNumber.Zero);

        public bool IsZero => Re.IsZero && Im.IsZero;

        public Gauss Conjugate => new(Re, -Im);

        public PiNumber Norm => (Re * Re) + (Im * Im);

        public static Gauss operator +(Gauss a, Gauss b) => new(a.Re + b.Re, a.Im + b.Im);

        public static Gauss operator -(Gauss a) => new(-a.Re, -a.Im);

        public static Gauss operator -(Gauss a, Gauss b) => a + (-b);

        public static Gauss operator *(Gauss a, Gauss b) => new((a.Re * b.Re) - (a.Im * b.Im), (a.Re * b.Im) + (a.Im * b.Re));
    }

    private static List<Gauss> Times(List<Gauss> a, List<Gauss> b)
    {
        var product = Enumerable.Repeat(Gauss.Zero, a.Count + b.Count - 1).ToList();
        for (var i = 0; i < a.Count; i++)
        {
            for (var j = 0; j < b.Count; j++)
            {
                product[i + j] += a[i] * b[j];
            }
        }

        return product;
    }

    private static void AddTo(List<Gauss> sum, List<Gauss> term)
    {
        while (sum.Count < term.Count)
        {
            sum.Add(Gauss.Zero);
        }

        for (var i = 0; i < term.Count; i++)
        {
            sum[i] += term[i];
        }
    }

    /// <summary>
    /// The stagnation points, exact: the roots of $F'(z) = 0$ when the numerator of $F'$ has degree at most two. Points inside
    /// the body of a cylinder are marked. A stream in a direction such as $1/4$ is solved in its own frame when there is no
    /// other stream and all other elements share one centre.
    /// </summary>
    public StagnationPoints Stagnation()
    {
        var none = new StagnationPoints(StagnationStatus.NotSolvedExactly, []);

        // F'(z) = p(z) + sum over poles of first[k]/(z - z_k) + second[k]/(z - z_k)^2
        var polynomial = new List<Gauss> { Gauss.Zero };
        var poles = new Dictionary<(Rational X, Rational Y), (Gauss First, Gauss Second)>();
        var root = Rational.Zero;
        foreach (var t in _terms)
        {
            if (PiNumber.TryRead(t.Strength) is not { } s)
            {
                return none;
            }

            var angle = t.Angle.Simplify();
            Expression cos = Expression.Cos(angle).Simplify(), sin = Expression.Sin(angle).Simplify();
            if (PiNumber.TryRead(cos) is not { } c || PiNumber.TryRead(sin) is not { } n)
            {
                return Turned() ?? none;
            }

            var pole = (t.X, t.Y);
            var (first, second) = poles.GetValueOrDefault(pole, (Gauss.Zero, Gauss.Zero));
            var half = PiNumber.Of(new Rational(1, 2), -1) * s;
            switch (t.Kind)
            {
                case FlowElement.Uniform:
                    AddTo(polynomial, [new(s * c, -(s * n))]);
                    continue;
                case FlowElement.Source:
                    first += new Gauss(half, PiNumber.Zero);
                    break;
                case FlowElement.Vortex:
                    first += new Gauss(PiNumber.Zero, -half);
                    break;
                case FlowElement.Doublet:
                    second += new Gauss(-(half * c), -(half * n));
                    break;
                default:
                    if (!t.Power.Denominator.IsOne)
                    {
                        // alone, A z^n rests at the origin for n above 1
                        if (_terms.Length != 1)
                        {
                            return none;
                        }

                        root = t.Power;
                        continue;
                    }

                    var degree = (int)t.Power.Numerator - 1;
                    AddTo(polynomial, [.. Enumerable.Repeat(Gauss.Zero, degree), new(s * PiNumber.Of(t.Power), PiNumber.Zero)]);
                    continue;
            }

            poles[pole] = (first, second);
        }

        if (!root.IsZero)
        {
            var origin = _terms[0].Strength is ConstantExpression { Value.IsZero: true };
            return origin ? new(StagnationStatus.EverywhereAtRest, [])
                : new(StagnationStatus.Solved, root > 1 ? [new(new(0), new(0))] : []);
        }

        var live = poles.Where(p => !p.Value.First.IsZero || !p.Value.Second.IsZero)
            .Select(p => (At: new Gauss(PiNumber.Of(p.Key.X), PiNumber.Of(p.Key.Y)), p.Value.First, p.Value.Second,
                Order: p.Value.Second.IsZero ? 1 : 2))
            .ToList();
        List<Gauss> Factor(int k, int order)
        {
            var result = new List<Gauss> { Gauss.One };
            for (var i = 0; i < order; i++)
            {
                result = Times(result, [-live[k].At, Gauss.One]);
            }

            return result;
        }

        List<Gauss> Rest(int skip, int keep)
        {
            var result = new List<Gauss> { Gauss.One };
            for (var k = 0; k < live.Count; k++)
            {
                result = Times(result, Factor(k, k == skip ? keep : live[k].Order));
            }

            return result;
        }

        var numerator = Times(polynomial, Rest(-1, 0));
        for (var k = 0; k < live.Count; k++)
        {
            AddTo(numerator, Times([live[k].First], Rest(k, live[k].Order - 1)));
            if (live[k].Order == 2)
            {
                AddTo(numerator, Times([live[k].Second], Rest(k, 0)));
            }
        }

        while (numerator.Count > 0 && numerator[^1].IsZero)
        {
            numerator.RemoveAt(numerator.Count - 1);
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Velocity as a quotient", $"F'(z) = u - iv,\\quad \\deg \\text{{numerator}} = {numerator.Count - 1}");
        }

        if (numerator.Count == 0)
        {
            return new(StagnationStatus.EverywhereAtRest, []);
        }

        // powers of z split off give the origin, whatever the degree
        var points = new List<(Expression X, Expression Y)>();
        var zeros = 0;
        while (numerator[zeros].IsZero)
        {
            zeros++;
        }

        if (zeros > 0)
        {
            points.Add((Zero, Zero));
            numerator.RemoveRange(0, zeros);
        }

        if (numerator.Count > 3)
        {
            return none;
        }

        if (numerator.Count == 2)
        {
            points.Add(Quotient(-numerator[0], numerator[1]));
        }
        else if (numerator.Count == 3)
        {
            AddRoots(points, numerator[0], numerator[1], numerator[2]);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Roots of the quadratic", string.Join(",\\; ", points.Select(p => $"z = {p.X.ToLatex()} + i\\,{p.Y.ToLatex()}")));
            }
        }

        return new(StagnationStatus.Solved, [.. Marked(points)]);
    }

    // A stream whose direction has a cosine or sine that is not a rational multiple of a power of pi. With w = e^(i theta) of the
    // stream and z = z0 + w t about the only pole, F'(z) = 0 reads S + R/t + D/t^2 = 0 with exact S, R and D, so that no sign
    // of an expression in theta has to be decided. Null where this form is not reached.
    private StagnationPoints? Turned()
    {
        var streams = _terms.Where(t => t.Kind == FlowElement.Uniform).Select(t => t.Angle.Simplify()).Distinct().ToList();
        if (_body is not null || streams.Count != 1
            || _terms.Any(t => t.Kind == FlowElement.Corner || PiNumber.TryRead(t.Strength) is null))
        {
            return null;
        }

        var theta = streams[0];
        var speed = PiNumber.Zero;
        var poles = new Dictionary<(Rational X, Rational Y), (Gauss First, Gauss Second)>();
        foreach (var t in _terms)
        {
            var strength = PiNumber.TryRead(t.Strength)!;
            if (t.Kind == FlowElement.Uniform)
            {
                speed += strength;
                continue;
            }

            var (first, second) = poles.GetValueOrDefault((t.X, t.Y), (Gauss.Zero, Gauss.Zero));
            var half = PiNumber.Of(new Rational(1, 2), -1) * strength;
            if (t.Kind == FlowElement.Source)
            {
                first += new Gauss(half, PiNumber.Zero);
            }
            else if (t.Kind == FlowElement.Vortex)
            {
                first += new Gauss(PiNumber.Zero, -half);
            }
            else
            {
                // the axis of the doublet seen from the stream
                var between = (t.Angle - theta).Simplify();
                if (PiNumber.TryRead(Expression.Cos(between).Simplify()) is not { } c
                    || PiNumber.TryRead(Expression.Sin(between).Simplify()) is not { } n)
                {
                    return null;
                }

                second += new Gauss(-(half * c), -(half * n));
            }

            poles[(t.X, t.Y)] = (first, second);
        }

        var live = poles.Where(p => !p.Value.First.IsZero || !p.Value.Second.IsZero).ToList();
        if (speed.IsZero || live.Count > 1)
        {
            return null;
        }

        var points = new List<(Expression X, Expression Y)>();
        if (live.Count == 1)
        {
            var ((x0, y0), (first, second)) = live[0];
            var stream = new Gauss(speed, PiNumber.Zero);
            var turned = new List<(Expression X, Expression Y)>();
            if (second.IsZero)
            {
                turned.Add(Quotient(-first, stream));
            }
            else
            {
                AddRoots(turned, second, first, stream);
            }

            Expression cos = Expression.Cos(theta).Simplify(), sin = Expression.Sin(theta).Simplify();
            foreach (var (x, y) in turned)
            {
                points.Add(((Expression.Constant(x0) + (cos * x) - (sin * y)).Simplify(),
                    (Expression.Constant(y0) + (sin * x) + (cos * y)).Simplify()));
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula("Roots in the frame of the stream",
                    string.Join(",\\; ", points.Select(p => $"z = {p.X.ToLatex()} + i\\,{p.Y.ToLatex()}")));
            }
        }

        return new(StagnationStatus.Solved, [.. points.Select(p => new FlowPoint(new(p.X), new(p.Y)))]);
    }

    // a / b
    private static (Expression X, Expression Y) Quotient(Gauss a, Gauss b)
    {
        var top = a * b.Conjugate;
        var bottom = b.Norm.ToExpression();
        return ((top.Re.ToExpression() / bottom).Simplify(), (top.Im.ToExpression() / bottom).Simplify());
    }

    private static void AddRoots(List<(Expression X, Expression Y)> points, Gauss c, Gauss b, Gauss a)
    {
        var d = (b * b) - (new Gauss(PiNumber.Of(4), PiNumber.Zero) * a * c);
        Expression re, im;
        if (d.Im.IsZero)
        {
            var negative = d.Re.Sign < 0;
            var size = Expression.Sqrt((negative ? -d.Re : d.Re).ToExpression()).Simplify();
            (re, im) = negative ? (Zero, size) : (size, Zero);
        }
        else
        {
            var norm = Expression.Sqrt(d.Norm.ToExpression());
            var half = Expression.Constant(new Rational(1, 2));
            re = Expression.Sqrt((norm + d.Re.ToExpression()) * half).Simplify();
            im = Expression.Sqrt((norm - d.Re.ToExpression()) * half).Simplify();
            if (d.Im.Sign < 0)
            {
                im = (-im).Simplify();
            }
        }

        // (-b +- s) conj(a) / (2 |a|^2)
        var bottom = (PiNumber.Of(2) * a.Norm).ToExpression();
        var conjugate = a.Conjugate;
        var (ar, ai) = (conjugate.Re.ToExpression(), conjugate.Im.ToExpression());
        foreach (var sign in d.IsZero ? new[] { 1 } : [1, -1])
        {
            var k = Expression.Constant(new Rational(sign));
            var x = (-b.Re).ToExpression() + (k * re);
            var y = (-b.Im).ToExpression() + (k * im);
            points.Add(((((x * ar) - (y * ai)) / bottom).Simplify(), (((x * ai) + (y * ar)) / bottom).Simplify()));
        }
    }

    private IEnumerable<FlowPoint> Marked(List<(Expression X, Expression Y)> points)
    {
        var inside = -1;
        if (_body is { } body && points.Count == 2 && PiNumber.TryRead(NetCirculation.Value) is { } gamma
            && PiNumber.TryRead(FarVelocity().U) is { } u)
        {
            // both roots lie on the circle unless Gamma^2 exceeds (4 pi U a)^2; then their moduli are a^2 / r and r
            var limit = PiNumber.Of(4 * body.Radius, 1) * u;
            if (((gamma * gamma) - (limit * limit)).Sign > 0)
            {
                Rational Modulus((Expression X, Expression Y) p) => ((p.X * p.X) + (p.Y * p.Y)).Evaluate(30);
                inside = Modulus(points[0]) < Modulus(points[1]) ? 0 : 1;
            }
        }

        return points.Select((p, i) => new FlowPoint(new(p.X), new(p.Y)) { InsideBody = i == inside });
    }
}
