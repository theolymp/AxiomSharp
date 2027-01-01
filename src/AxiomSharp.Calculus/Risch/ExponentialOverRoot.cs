using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus.Risch;

/// <summary>
/// Integrals $\int e^{rx}\,(A(x) + B(x)\sqrt{q(x)})\,dx$ with $q$ linear, $A, B \in \mathbb{Q}(x)$ and $r \ne 0$ rational.
/// </summary>
/// <remarks>
/// Let $K = \mathbb{Q}(x)(s)$, $s = \sqrt q$, $E = e^{rx}$. The field $K$ has constant field $\mathbb{Q}$ and $E$ is transcendental over it,
/// so by Liouville's theorem an elementary antiderivative of $EG$, $G \in K$, has the form $E\,z$ with $z \in K$ solving $z' + rz = G$.
/// Writing $z = a + bs$ with $a, b \in \mathbb{Q}(x)$ and $(bs)' = \bigl(b' + \frac{q'}{2q}b\bigr)s$ splits this into two first order
/// equations over $\mathbb{Q}(x)$: $a' + ra = A$ and $b' + \bigl(r + \frac{q'}{2q}\bigr)b = B$. Each is decided by the rational
/// Risch differential equation solver. No solution of either proves that the integral is not elementary, for example
/// $\int\sqrt x\,e^x\,dx$ and $\int\frac{e^x}{\sqrt{x + 1}}\,dx$ (both are erf-type); for
/// $B = 1 + \frac{1}{2(x + 1)}$ the solution $b = 1$ gives $\int B\sqrt{x + 1}\,e^x\,dx = \sqrt{x + 1}\,e^x$.
/// </remarks>
internal static class ExponentialOverRoot
{
    private sealed class Mixed
    {
        // sum of c · e^{r x} · s^j with j in {0, 1}; the coefficients are rational functions of x
        public Dictionary<(Rational Rate, int J), TowerElement> Terms { get; } = [];

        public void Add(Rational rate, int j, TowerElement coefficient)
        {
            if (coefficient.IsZero)
            {
                return;
            }

            Terms[(rate, j)] = Terms.TryGetValue((rate, j), out var old) ? old.Add(coefficient) : coefficient;
            if (Terms[(rate, j)].IsZero)
            {
                Terms.Remove((rate, j));
            }
        }
    }

    private sealed class Parser(RischBuilder builder, string x)
    {
        public TowerElement? Q;            // the radicand q (linear), in the tower of rational functions in x
        public Expression? QExpression;
        public Rational Alpha;             // q' (constant)

        public RischTower Tower => builder.Tower;

        public bool IsSpecial(Expression e)
        {
            if (e is FunctionExpression { FunctionName: KnownFunctions.Exp or KnownFunctions.Sqrt })
            {
                return true;
            }

            if (e is PowerExpression { Exponent: ConstantExpression { Value: var k } } && !k.IsInteger)
            {
                return true;
            }

            return e.GetChildren().Any(IsSpecial);
        }

        public TowerElement SqrtQ => Q ?? throw new RischUndecidedException("No square root in the integrand.");

        public Mixed Parse(Expression e)
        {
            if (!IsSpecial(e))
            {
                return Pure(builder.Convert(e));
            }

            switch (e)
            {
                case AddExpression a: return Combine(Parse(a.Left), Parse(a.Right), 1);
                case SubtractExpression s: return Combine(Parse(s.Left), Parse(s.Right), -1);
                case MultiplyExpression m: return Product(Parse(m.Left), Parse(m.Right));
                case DivideExpression d: return Product(Parse(d.Left), Inverse(Parse(d.Right)));
                case NegateExpression n: return Combine(new Mixed(), Parse(n.Operand), -1);
                case FunctionExpression { FunctionName: KnownFunctions.Sqrt } r: return Root(r.Argument, 1, 2);
                case FunctionExpression { FunctionName: KnownFunctions.Exp } ex: return Exponential(ex.Argument);
                case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger:
                    {
                        if (BigInteger.Abs(k.Numerator) > 40)
                        {
                            throw new RischUndecidedException("Exponent too large.");
                        }

                        var b = Parse(p.Base);
                        return Power(b, (int)k.Numerator);
                    }
                case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.Denominator == 2:
                    return Root(p.Base, k.Numerator, 2);
                default: throw new RischUndecidedException($"{e} is outside the exponential over root class.");
            }
        }

        private static Mixed Combine(Mixed a, Mixed b, int sign)
        {
            var r = new Mixed();
            foreach (var t in a.Terms)
            {
                r.Add(t.Key.Rate, t.Key.J, t.Value);
            }

            foreach (var t in b.Terms)
            {
                r.Add(t.Key.Rate, t.Key.J, sign > 0 ? t.Value : t.Value.Neg());
            }

            return r;
        }

        private Mixed Pure(TowerElement c)
        {
            var r = new Mixed();
            r.Add(Rational.Zero, 0, c);
            return r;
        }

        private Mixed Product(Mixed a, Mixed b)
        {
            var r = new Mixed();
            foreach (var (ka, ca) in a.Terms)
            {
                foreach (var (kb, cb) in b.Terms)
                {
                    var c = ca.Mul(cb);
                    if (ka.J + kb.J == 2)
                    {
                        c = c.Mul(SqrtQ);
                        r.Add(ka.Rate + kb.Rate, 0, c);
                    }
                    else
                    {
                        r.Add(ka.Rate + kb.Rate, ka.J + kb.J, c);
                    }
                }
            }

            return r;
        }

        private Mixed Inverse(Mixed a)
        {
            if (a.Terms.Count == 1)
            {
                var (key, c) = a.Terms.Single();
                if (c.IsZero)
                {
                    throw new RischUndecidedException("Division by zero.");
                }

                var r = new Mixed();
                // (c e^{rx} s^j)^{-1} = c^{-1} e^{-rx} s^{-j}, with s^{-1} = s / q
                if (key.J == 0)
                {
                    r.Add(-key.Rate, 0, c.Inverse());
                }
                else
                {
                    r.Add(-key.Rate, 1, c.Mul(SqrtQ).Inverse());
                }

                return r;
            }
            if (a.Terms.Keys.Any(k => k.Rate != Rational.Zero))
            {
                throw new RischUndecidedException("A sum of different exponentials in a denominator is not covered.");
            }
            // (A + Bs)^{-1} = (A - Bs) / (A² - B²q)
            var A = a.Terms.TryGetValue((Rational.Zero, 0), out var aa) ? aa : Tower.Zero(1);
            var B = a.Terms.TryGetValue((Rational.Zero, 1), out var bb) ? bb : Tower.Zero(1);
            var norm = A.Mul(A).Sub(B.Mul(B).Mul(SqrtQ));
            if (norm.IsZero)
            {
                throw new RischUndecidedException("Zero norm.");
            }

            var inv = norm.Inverse();
            var res = new Mixed();
            res.Add(Rational.Zero, 0, A.Mul(inv));
            res.Add(Rational.Zero, 1, B.Mul(inv).Neg());
            return res;
        }

        private Mixed Power(Mixed b, int k)
        {
            if (k < 0)
            {
                return Power(Inverse(b), -k);
            }

            var r = Pure(Tower.One(1));
            for (int i = 0; i < k; i++)
            {
                r = Product(r, b);
            }

            return r;
        }

        private Mixed Exponential(Expression theta)
        {
            var k = theta.Differentiate(x).Tidy();
            if (k is not ConstantExpression { Value: var rate } || rate.IsZero)
            {
                throw new RischUndecidedException("exp of a non-linear argument.");
            }

            if ((theta - Expression.Constant(rate) * Expression.Variable(x)).Tidy() is not ConstantExpression { Value: var c } || !c.IsZero)
            {
                throw new RischUndecidedException("exp(a x + b) with b != 0 is not covered.");
            }

            var r = new Mixed();
            r.Add(rate, 0, Tower.One(1));
            return r;
        }

        private Mixed Root(Expression radicand, BigInteger numerator, BigInteger denominator)
        {
            if (denominator != 2 || numerator.IsEven)
            {
                throw new RischUndecidedException("Only square roots are covered.");
            }

            if (radicand.Tidy() is var q0 && IsSpecial(q0))
            {
                throw new RischUndecidedException("The radicand contains exponentials.");
            }

            Linear(q0);
            // radicand^{n + 1/2} = q^n · s, with n = (numerator - 1) / 2 (integer division for negative numerators)
            int n = (int)((numerator - 1) / 2);
            var r = new Mixed();
            r.Add(Rational.Zero, 1, Power(Pure(SqrtQ), n).Terms.TryGetValue((Rational.Zero, 0), out var p) ? p : throw new RischUndecidedException("Power failed."));
            return r;
        }

        // the radicand must be q = alpha x + beta with alpha != 0; the first root fixes q, others must have the same radicand
        private void Linear(Expression q0)
        {
            var key = ExpressionText.Key(q0);
            if (QExpression is not null)
            {
                if (ExpressionText.Key(QExpression) != key)
                {
                    throw new RischUndecidedException("Several different radicals.");
                }

                return;
            }
            if (q0.Differentiate(x).Tidy() is not ConstantExpression { Value: var alpha } || alpha.IsZero)
            {
                throw new RischUndecidedException("The radicand is not linear.");
            }

            if ((q0 - Expression.Constant(alpha) * Expression.Variable(x)).Tidy() is not ConstantExpression { Value: var beta })
            {
                throw new RischUndecidedException("The radicand is not linear.");
            }

            Alpha = alpha;
            QExpression = q0;
            Q = Tower.T(1).Scale(alpha).Add(Tower.T(1).FromRational(beta));
        }
    }

    /// <summary>Decides $\int e^{rx}(A + B\sqrt{q})\,dx$ for the variable <paramref name="x"/>; <c>null</c> when the integrand is outside the class.</summary>
    public static RischResult? Decide(Expression f, string x)
    {
        var expr = f.Tidy();
        var variables = expr.GetVariables();
        if (variables.Any(v => v != x))
        {
            return null;
        }

        try
        {
            var builder = new RischBuilder(x, new Dictionary<Expression, int>(), []);
            var parser = new Parser(builder, x);
            if (!parser.IsSpecial(expr))
            {
                return null;
            }

            var mixed = parser.Parse(expr);
            if (mixed.Terms.Count == 0)
            {
                return null;
            }

            var rates = mixed.Terms.Keys.Select(k => k.Rate).Distinct().ToList();
            if (rates.Count != 1 || rates[0].IsZero)
            {
                return null;
            }

            var rate = rates[0];
            var tower = builder.Tower;
            var A = mixed.Terms.TryGetValue((rate, 0), out var a0) ? a0 : tower.Zero(1);
            var B = mixed.Terms.TryGetValue((rate, 1), out var b0) ? b0 : tower.Zero(1);
            var solver = new RischAlgorithm(tower);
            var fa = TowerElement.Constant(tower, rate).ToLevel(1);
            var a = A.IsZero ? tower.Zero(1) : solver.Rde(fa, A, 1);
            if (a is null)
            {
                return NotElementary(expr, rate, "a' + r a = A has no rational solution");
            }

            TowerElement? b = tower.Zero(1);
            if (!B.IsZero)
            {
                var q = parser.SqrtQ;
                var slope = q.Inverse().Scale(new Rational(1, 2) * parser.Alpha);
                b = solver.Rde(fa.Add(slope), B, 1);
                if (b is null)
                {
                    return NotElementary(expr, rate, "b' + (r + q'/2q) b = B has no rational solution");
                }
            }
            Expression E = Expression.Exp(Expression.Constant(rate) * Expression.Variable(x));
            Expression inner = a.ToExpression();
            if (!b.IsZero)
            {
                inner += b.ToExpression() * Expression.Sqrt(parser.QExpression ?? throw new RischUndecidedException("no radicand"));
            }

            var F = (E * inner).Tidy();
            if (!Antiderivatives.Verify(F, expr, x))
            {
                return new RischResult(RischOutcome.Undecided, null, "The candidate failed the check F' = f.");
            }

            Steps.AddFormula("Elementary antiderivative (exponential over a square root)", $"\\int {expr.ToLatex()}\\,d{x} = {F.ToLatex()} + C");
            return new RischResult(RischOutcome.Elementary, F, "Elementary.");
        }
        catch (Exception e) when (e is RischUndecidedException or RischRescaleException or NotSupportedException or ArithmeticException or InvalidOperationException)
        {
            return null;
        }
    }

    private static RischResult NotElementary(Expression f, Rational rate, string why)
    {
        var message = $"Liouville: with exp({rate}x) the Risch equation has no solution in Q(x)(sqrt q) ({why}).";
        Steps.Add("The integral is not elementary (exponential over a square root)");
        return new RischResult(RischOutcome.NotElementary, null, message);
    }
}
