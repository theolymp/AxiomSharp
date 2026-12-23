namespace AxiomSharp.AlgebraicStructures.CategoryTheory;

/// <summary>Constructions on functors: identity functor and composition.</summary>
public static class Functors
{
    /// <summary>The identity functor $\mathrm{Id}_C$.</summary>
    public static Functor<TObj, TArr, TObj, TArr> Identity<TObj, TArr>(ICategory<TObj, TArr> category)
        where TObj : IObject where TArr : IArrow<TObj, TObj>
        => new(category, category, x => x, f => f);

    /// <summary>The composite $G \circ F$: $X \mapsto G(F(X))$, $f \mapsto G(F(f))$.</summary>
    public static Functor<TA, TAArr, TC, TCArr> Compose<TA, TAArr, TB, TBArr, TC, TCArr>(
        IFunctor<TB, TBArr, TC, TCArr> g, IFunctor<TA, TAArr, TB, TBArr> f)
        where TA : IObject where TAArr : IArrow<TA, TA>
        where TB : IObject where TBArr : IArrow<TB, TB>
        where TC : IObject where TCArr : IArrow<TC, TC>
        => new(f.SourceCategory, g.TargetCategory, x => g.MapObject(f.MapObject(x)), a => g.MapMorphism(f.MapMorphism(a)));
}

/// <summary>
/// A monad $(T, \eta, \mu)$ on a category $C$: an endofunctor $T$ with natural transformations $\eta: \mathrm{Id} \Rightarrow T$ (unit)
/// and $\mu: T^2 \Rightarrow T$ (multiplication) such that $\mu \circ T\mu = \mu \circ \mu T$ and $\mu \circ \eta T = \mathrm{id} = \mu \circ T\eta$.
/// </summary>
/// <remarks>
/// The laws are checked componentwise on finite data: for every listed object $X$ of $C$ the associativity square
/// $\mu_X \circ T(\mu_X) = \mu_X \circ \mu_{TX}$ and the unit triangles $\mu_X \circ \eta_{TX} = \mathrm{id}_{TX} = \mu_X \circ T(\eta_X)$,
/// and for every listed arrow $f: X \to Y$ the naturality squares $T(f) \circ \eta_X = \eta_Y \circ f$ and
/// $T(f) \circ \mu_X = \mu_Y \circ T(T(f))$, together with the functor laws of $T$. The Kleisli composite of $f: X \to TY$ and
/// $g: Y \to TZ$ is $g \mathbin{\diamond} f = \mu_Z \circ T(g) \circ f$.
/// </remarks>
public sealed class Monad<TObj, TArr>
    where TObj : IObject where TArr : IArrow<TObj, TObj>
{
    private readonly Func<TObj, TArr> _unit;
    private readonly Func<TObj, TArr> _multiplication;

    /// <summary>Creates $(T, \eta, \mu)$ from the endofunctor and the components $\eta_X: X \to TX$, $\mu_X: TTX \to TX$.</summary>
    public Monad(ICategory<TObj, TArr> category, IFunctor<TObj, TArr, TObj, TArr> functor, Func<TObj, TArr> unit, Func<TObj, TArr> multiplication)
    {
        Category = category;
        Functor = functor;
        _unit = unit;
        _multiplication = multiplication;
    }

    /// <summary>The category $C$.</summary>
    public ICategory<TObj, TArr> Category { get; }

    /// <summary>The endofunctor $T$.</summary>
    public IFunctor<TObj, TArr, TObj, TArr> Functor { get; }

    /// <summary>$\eta_X: X \to TX$.</summary>
    public TArr Unit(TObj x) => _unit(x);

    /// <summary>$\mu_X: TTX \to TX$.</summary>
    public TArr Multiplication(TObj x) => _multiplication(x);

    /// <summary>The Kleisli composite $g \mathbin{\diamond} f = \mu_Z \circ T(g) \circ f$ of $f: X \to TY$ and $g: Y \to TZ$.</summary>
    public TArr KleisliCompose(TArr g, TArr f, TObj z) => Category.Compose(Multiplication(z), Category.Compose(Functor.MapMorphism(g), f));

    /// <summary>Checks the functor laws, naturality of $\eta, \mu$, associativity and the unit laws on the listed objects and arrows.</summary>
    public bool VerifyLaws(Func<TArr, TArr, bool>? arrowEquality = null)
    {
        var equal = arrowEquality ?? ((a, b) => a.Id == b.Id);
        var c = Category;
        var t = Functor;
        if (t is Functor<TObj, TArr, TObj, TArr> concrete ? !concrete.VerifyFunctorLaws(equal) : !t.VerifyFunctorLaws())
        {
            return false;
        }

        foreach (var x in c.Objects)
        {
            var tx = t.MapObject(x);
            var mu = Multiplication(x);
            if (!equal(c.Compose(mu, t.MapMorphism(mu)), c.Compose(mu, Multiplication(tx))))
            {
                return false;     // associativity
            }

            if (!equal(c.Compose(mu, Unit(tx)), c.Identity(tx)))
            {
                return false;                                   // left unit
            }

            if (!equal(c.Compose(mu, t.MapMorphism(Unit(x))), c.Identity(tx)))
            {
                return false;                     // right unit
            }
        }
        foreach (var f in c.Morphisms)
        {
            if (!equal(c.Compose(t.MapMorphism(f), Unit(f.Source)), c.Compose(Unit(f.Target), f)))
            {
                return false;
            }

            if (!equal(c.Compose(t.MapMorphism(f), Multiplication(f.Source)),
                    c.Compose(Multiplication(f.Target), t.MapMorphism(t.MapMorphism(f)))))
            {
                return false;
            }
        }
        Steps.Add("Monad laws μ∘Tμ = μ∘μT and μ∘ηT = id = μ∘Tη and naturality of η, μ hold on the listed data", rule: "monad laws");
        return true;
    }
}

/// <summary>
/// An adjunction $F \dashv G$ between categories $C$ and $D$ ($F: C \to D$, $G: D \to C$), given by the unit $\eta_X: X \to GFX$ and the
/// counit $\varepsilon_Y: FGY \to Y$.
/// </summary>
/// <remarks>
/// <para>The triangle identities $\varepsilon_{FX} \circ F(\eta_X) = \mathrm{id}_{FX}$ and $G(\varepsilon_Y) \circ \eta_{GY} = \mathrm{id}_{GY}$
/// (with naturality of $\eta$ and $\varepsilon$) are equivalent to the natural bijection $\operatorname{Hom}_D(FX, Y) \cong
/// \operatorname{Hom}_C(X, GY)$, $g \mapsto G(g) \circ \eta_X$, with inverse $f \mapsto \varepsilon_Y \circ F(f)$.</para>
/// <para>Every adjunction gives the monad $(GF, \eta, G\varepsilon F)$ on $C$ (<see cref="ToMonad"/>).</para>
/// </remarks>
public sealed class Adjunction<TC, TCArr, TD, TDArr>
    where TC : IObject where TCArr : IArrow<TC, TC>
    where TD : IObject where TDArr : IArrow<TD, TD>
{
    private readonly Func<TC, TCArr> _unit;
    private readonly Func<TD, TDArr> _counit;

    /// <summary>Creates $F \dashv G$ from the functors and the components of unit and counit.</summary>
    public Adjunction(IFunctor<TC, TCArr, TD, TDArr> left, IFunctor<TD, TDArr, TC, TCArr> right, Func<TC, TCArr> unit, Func<TD, TDArr> counit)
    {
        Left = left;
        Right = right;
        _unit = unit;
        _counit = counit;
    }

    /// <summary>The left adjoint $F: C \to D$.</summary>
    public IFunctor<TC, TCArr, TD, TDArr> Left { get; }

    /// <summary>The right adjoint $G: D \to C$.</summary>
    public IFunctor<TD, TDArr, TC, TCArr> Right { get; }

    /// <summary>$\eta_X: X \to GFX$.</summary>
    public TCArr Unit(TC x) => _unit(x);

    /// <summary>$\varepsilon_Y: FGY \to Y$.</summary>
    public TDArr Counit(TD y) => _counit(y);

    /// <summary>The transpose $\varphi(g) = G(g) \circ \eta_X: X \to GY$ of $g: FX \to Y$.</summary>
    public TCArr LeftTranspose(TDArr g, TC x) => Left.SourceCategory.Compose(Right.MapMorphism(g), Unit(x));

    /// <summary>The transpose $\varphi^{-1}(f) = \varepsilon_Y \circ F(f): FX \to Y$ of $f: X \to GY$.</summary>
    public TDArr RightTranspose(TCArr f, TD y) => Left.TargetCategory.Compose(Counit(y), Left.MapMorphism(f));

    /// <summary>Checks both triangle identities and the naturality of $\eta$ and $\varepsilon$ on the listed objects and arrows.</summary>
    public bool VerifyTriangleIdentities(Func<TCArr, TCArr, bool>? equalC = null, Func<TDArr, TDArr, bool>? equalD = null)
    {
        var eqC = equalC ?? ((a, b) => a.Id == b.Id);
        var eqD = equalD ?? ((a, b) => a.Id == b.Id);
        var c = Left.SourceCategory;
        var d = Left.TargetCategory;
        foreach (var x in c.Objects)
        {
            var fx = Left.MapObject(x);
            if (!eqD(d.Compose(Counit(fx), Left.MapMorphism(Unit(x))), d.Identity(fx)))
            {
                return false;
            }
        }
        foreach (var y in d.Objects)
        {
            var gy = Right.MapObject(y);
            if (!eqC(c.Compose(Right.MapMorphism(Counit(y)), Unit(gy)), c.Identity(gy)))
            {
                return false;
            }
        }
        foreach (var f in c.Morphisms)
        {
            var gf = Right.MapMorphism(Left.MapMorphism(f));
            if (!eqC(c.Compose(gf, Unit(f.Source)), c.Compose(Unit(f.Target), f)))
            {
                return false;
            }
        }
        foreach (var g in d.Morphisms)
        {
            var fg = Left.MapMorphism(Right.MapMorphism(g));
            if (!eqD(d.Compose(g, Counit(g.Source)), d.Compose(Counit(g.Target), fg)))
            {
                return false;
            }
        }
        Steps.Add("Triangle identities εF∘Fη = id and Gε∘ηG = id and naturality of η, ε hold on the listed data", rule: "adjunction");
        return true;
    }

    /// <summary>The monad $(GF, \eta, G\varepsilon F)$ on $C$ with $\mu_X = G(\varepsilon_{FX})$.</summary>
    public Monad<TC, TCArr> ToMonad()
        => new(Left.SourceCategory, Functors.Compose(Right, Left), Unit, x => Right.MapMorphism(Counit(Left.MapObject(x))));
}
