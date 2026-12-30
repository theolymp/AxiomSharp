namespace AxiomSharp.Geometry;

/// <summary>
/// Spherical trigonometry on the unit sphere. A spherical triangle has sides $a, b, c$ (arc lengths, i.e. central angles)
/// and angles $A, B, C$ (opposite to the sides), all in radians. On a sphere of radius $R$ the arc length of a side is $R\,a$.
/// Results are expressions (with <c>acos</c>/<c>asin</c>) that evaluate exactly when the value is rational and otherwise to the
/// accuracy of the evaluation context.
/// </summary>
public static class SphericalTrigonometry
{
    private static Expression Cos(Expression e) => Expression.Cos(e);
    private static Expression Sin(Expression e) => Expression.Sin(e);
    private static Expression Acos(Expression e) => new FunctionExpression(KnownFunctions.Acos, e);
    private static Expression Asin(Expression e) => new FunctionExpression(KnownFunctions.Asin, e);

    /// <summary>Law of cosines for sides: $\cos a = \cos b\cos c + \sin b\sin c\cos A$; returns side $a$ from $b, c$ and the enclosed angle $A$.</summary>
    public static Expression SideFromTwoSidesAndAngle(Expression b, Expression c, Expression angleA)
        => Acos(Cos(b) * Cos(c) + Sin(b) * Sin(c) * Cos(angleA));

    /// <summary>Angle $A$ from the three sides: $\cos A = \dfrac{\cos a - \cos b\cos c}{\sin b\sin c}$.</summary>
    public static Expression AngleFromSides(Expression a, Expression b, Expression c)
        => Acos((Cos(a) - Cos(b) * Cos(c)) / (Sin(b) * Sin(c)));

    /// <summary>Law of cosines for angles: $\cos A = -\cos B\cos C + \sin B\sin C\cos a$; returns angle $A$ from $B, C$ and the enclosed side $a$.</summary>
    public static Expression AngleFromTwoAnglesAndSide(Expression angleB, Expression angleC, Expression a)
        => Acos(-(Cos(angleB) * Cos(angleC)) + Sin(angleB) * Sin(angleC) * Cos(a));

    /// <summary>Side $a$ from the three angles: $\cos a = \dfrac{\cos A + \cos B\cos C}{\sin B\sin C}$.</summary>
    public static Expression SideFromAngles(Expression angleA, Expression angleB, Expression angleC)
        => Acos((Cos(angleA) + Cos(angleB) * Cos(angleC)) / (Sin(angleB) * Sin(angleC)));

    /// <summary>
    /// Law of sines: $\sin B = \sin A \sin b / \sin a$, principal value $B = \arcsin(\cdot) \le \pi/2$. Use
    /// <see cref="AnglesFromLawOfSines"/> for all solutions of the ambiguous case.
    /// </summary>
    public static Expression AngleFromLawOfSines(Expression angleA, Expression a, Expression b)
        => Asin(Sin(angleA) * Sin(b) / Sin(a));

    /// <summary>
    /// All angles $B$ of spherical triangles with the given angle $A$ and sides $a$, $b$ (the ambiguous case of the law of sines).
    /// The candidates are $B_1 = \arcsin(\sin A\sin b/\sin a)$ and $B_2 = \pi - B_1$; a candidate belongs to a triangle iff
    /// $B - A$ has the sign of $b - a$ and $A + B - \pi$ the sign of $a + b - \pi$. These are the conditions under which Napier's
    /// analogies $\tan\frac c2 = \tan\frac{a-b}2\,\frac{\sin\frac{A+B}2}{\sin\frac{A-B}2} = \tan\frac{a+b}2\,\frac{\cos\frac{A+B}2}{\cos\frac{A-B}2}$
    /// give a side $c \in (0, \pi)$ (and similarly an angle $C \in (0, \pi)$). The signs are decided numerically to
    /// <c>context.Digits</c> decimals; equal candidates ($B_1 = \pi/2$) are returned once.
    /// </summary>
    /// <returns>Zero, one or two angles $B$ (expressions), smaller first.</returns>
    public static IReadOnlyList<Expression> AnglesFromLawOfSines(Expression angleA, Expression a, Expression b, EvaluationContext? context = null)
    {
        var ctx = context ?? EvaluationContext.Empty;
        int digits = ctx.Digits;
        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, Math.Max(5, digits - 5)));
        int Sign(Rational x) => Rational.Abs(x) <= eps ? 0 : x.IsNegative ? -1 : 1;
        var vA = angleA.Evaluate(ctx);
        var va = a.Evaluate(ctx);
        var vb = b.Evaluate(ctx);
        var sine = Sin(angleA) * Sin(b) / Sin(a);
        var vs = sine.Evaluate(ctx);
        if (vs > 1 + eps)
        {
            return [];
        }

        var pi = RationalMath.Pi(digits + 5);
        var b1 = vs >= 1 ? pi / 2 : RationalMath.Asin(vs, digits + 5);
        var candidates = new List<(Expression Angle, Rational Value)> { (Asin(sine), b1) };
        if (Sign(pi / 2 - b1) != 0)
        {
            candidates.Add((Expression.Pi - Asin(sine), pi - b1));
        }

        var result = new List<Expression>();
        foreach (var (angle, value) in candidates)
        {
            bool ok = Sign(value - vA) == Sign(vb - va) && Sign(vA + value - pi) == Sign(va + vb - pi);
            Steps.Add($"Candidate B = {value.ToDouble():G10}: {(ok ? "forms a triangle" : "rejected (sign conditions)")}", rule: "law of sines");
            if (ok)
            {
                result.Add(angle);
            }
        }
        return result;
    }

    /// <summary>Spherical excess $E = A + B + C - \pi$.</summary>
    public static Expression SphericalExcess(Expression angleA, Expression angleB, Expression angleC)
        => angleA + angleB + angleC - Expression.Pi;

    /// <summary>Area of a spherical triangle on a sphere of radius $R$: $R^2 E$.</summary>
    public static Expression Area(Expression radius, Expression angleA, Expression angleB, Expression angleC)
        => radius * radius * SphericalExcess(angleA, angleB, angleC);

    /// <summary>Napier's analogy for right spherical triangles (angle $C = \pi/2$): $\cos c = \cos a\cos b$.</summary>
    public static Expression RightHypotenuse(Expression a, Expression b) => Acos(Cos(a) * Cos(b));

    /// <summary>
    /// Great-circle distance between two points on a sphere of radius $R$ given by latitude/longitude (radians):
    /// $R\arccos(\sin\varphi_1\sin\varphi_2 + \cos\varphi_1\cos\varphi_2\cos(\lambda_1-\lambda_2))$ (the law of cosines for sides).
    /// </summary>
    public static Expression GreatCircleDistance(Expression radius, Expression lat1, Expression lon1, Expression lat2, Expression lon2)
        => radius * Acos(Sin(lat1) * Sin(lat2) + Cos(lat1) * Cos(lat2) * Cos(lon1 - lon2));
}
