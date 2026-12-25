using System.Collections.Immutable;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures.CategoryTheory;

/// <summary>
/// Represents an object in a category.
/// </summary>
public interface IObject
{
    /// <summary>
    /// Unique identifier for the object.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Human-readable name or description.
    /// </summary>
    string Name { get; }
}

/// <summary>
/// Represents a morphism (arrow) in a category.
/// </summary>
public interface IArrow<out TSource, out TTarget>
    where TSource : IObject
    where TTarget : IObject
{
    /// <summary>
    /// Source object (domain).
    /// </summary>
    TSource Source { get; }

    /// <summary>
    /// Target object (codomain).
    /// </summary>
    TTarget Target { get; }

    /// <summary>
    /// Unique identifier for the morphism.
    /// </summary>
    string Id { get; }
}

/// <summary>
/// A category consists of objects and morphisms with composition and identity.
/// </summary>
public interface ICategory<TObject, TArrow>
    where TObject : IObject
    where TArrow : IArrow<TObject, TObject>
{
    /// <summary>
    /// Collection of objects in the category.
    /// </summary>
    IEnumerable<TObject> Objects { get; }

    /// <summary>
    /// Collection of morphisms in the category.
    /// </summary>
    IEnumerable<TArrow> Morphisms { get; }

    /// <summary>
    /// Identity morphism for an object.
    /// </summary>
    TArrow Identity(TObject obj);

    /// <summary>
    /// Composition of morphisms: (g ∘ f)(x) = g(f(x))
    /// </summary>
    TArrow Compose(TArrow g, TArrow f);

    /// <summary>
    /// Checks if composition is defined for two morphisms.
    /// </summary>
    bool CanCompose(TArrow g, TArrow f);

    /// <summary>
    /// Gets all morphisms from source to target.
    /// </summary>
    IEnumerable<TArrow> Hom(TObject source, TObject target);
}

/// <summary>
/// Concrete implementation of a category.
/// </summary>
public class Category<TObject, TArrow> : ICategory<TObject, TArrow>
    where TObject : IObject
    where TArrow : IArrow<TObject, TObject>
{
    private readonly Dictionary<string, TObject> _objects;
    private readonly Dictionary<string, TArrow> _morphisms;
    private readonly Dictionary<string, TArrow> _identities;
    private readonly Func<TArrow, TArrow, TArrow> _composition;

    /// <inheritdoc/>
    public IEnumerable<TObject> Objects => _objects.Values;
    /// <inheritdoc/>
    public IEnumerable<TArrow> Morphisms => _morphisms.Values;

    /// <summary>
    /// Creates an empty category with the given composition rule $(g,f) \mapsto g \circ f$.
    /// </summary>
    public Category(Func<TArrow, TArrow, TArrow> composition)
    {
        _objects = new Dictionary<string, TObject>();
        _morphisms = new Dictionary<string, TArrow>();
        _identities = new Dictionary<string, TArrow>();
        _composition = composition;
    }

    /// <summary>
    /// Registers an object (keyed by <see cref="IObject.Id"/>; an existing object with the same id is replaced).
    /// </summary>
    public void AddObject(TObject obj)
    {
        _objects[obj.Id] = obj;
    }

    /// <summary>
    /// Registers a morphism (keyed by <see cref="IArrow{TSource,TTarget}.Id"/>; an existing morphism with the same id is replaced).
    /// </summary>
    public void AddMorphism(TArrow morphism)
    {
        _morphisms[morphism.Id] = morphism;
    }

    /// <summary>
    /// Declares <c>identity</c> as the identity morphism $\mathrm{id}_X$ of <c>obj</c> and registers it as a morphism.
    /// </summary>
    public void SetIdentity(TObject obj, TArrow identity)
    {
        _identities[obj.Id] = identity;
        AddMorphism(identity);
    }

    /// <inheritdoc/>
    public TArrow Identity(TObject obj)
    {
        if (!_identities.TryGetValue(obj.Id, out var id))
        {
            throw new ArgumentException($"No identity morphism for object {obj.Name}");
        }

        return id;
    }

    /// <inheritdoc/>
    public TArrow Compose(TArrow g, TArrow f)
    {
        if (!CanCompose(g, f))
        {
            throw new ArgumentException($"Cannot compose {g.Id} with {f.Id}: incompatible types");
        }

        return _composition(g, f);
    }

    /// <inheritdoc/>
    public bool CanCompose(TArrow g, TArrow f)
    {
        return f.Target.Id == g.Source.Id;
    }

    /// <inheritdoc/>
    public IEnumerable<TArrow> Hom(TObject source, TObject target)
    {
        return _morphisms.Values.Where(m => m.Source.Id == source.Id && m.Target.Id == target.Id);
    }

    /// <summary>
    /// Verifies the category axioms on the listed morphisms: every object has an identity, $\mathrm{id}_Y \circ f = f = f \circ
    /// \mathrm{id}_X$ for every $f: X \to Y$, and $h \circ (g \circ f) = (h \circ g) \circ f$ for every composable triple. Arrows
    /// are compared with <paramref name="arrowEquality"/> (default: equal identifiers).
    /// </summary>
    public bool VerifyAxioms(Func<TArrow, TArrow, bool>? arrowEquality = null)
    {
        var equal = arrowEquality ?? ((a, b) => a.Id == b.Id);
        if (_objects.Keys.Any(id => !_identities.ContainsKey(id)))
        {
            return false;
        }

        var arrows = _morphisms.Values.ToList();
        foreach (var f in arrows)
        {
            if (!equal(Compose(_identities[f.Target.Id], f), f) || !equal(Compose(f, _identities[f.Source.Id]), f))
            {
                return false;
            }
        }
        int triples = 0;
        foreach (var f in arrows)
        {
            foreach (var g in arrows.Where(g => CanCompose(g, f)))
            {
                var gf = Compose(g, f);
                foreach (var h in arrows.Where(h => CanCompose(h, g)))
                {
                    triples++;
                    if (!equal(Compose(h, gf), Compose(Compose(h, g), f)))
                    {
                        return false;
                    }
                }
            }
        }

        Steps.Add($"Identity laws for {arrows.Count} morphisms and associativity for {triples} composable triples hold",
            rule: "category axioms");
        return true;
    }
}

/// <summary>
/// The category Set of sets and functions.
/// </summary>
public class SetCategory : ICategory<SetObject, SetMorphism>
{
    private readonly Category<SetObject, SetMorphism> _category;

    /// <inheritdoc/>
    public IEnumerable<SetObject> Objects => _category.Objects;
    /// <inheritdoc/>
    public IEnumerable<SetMorphism> Morphisms => _category.Morphisms;

    /// <summary>
    /// Creates the empty category <b>Set</b>; composition is function composition.
    /// </summary>
    public SetCategory()
    {
        _category = new Category<SetObject, SetMorphism>((g, f) =>
        {
            var composed = new Func<object, object>(x => g.Apply(f.Apply(x)));
            return new SetMorphism($"{g.Id}∘{f.Id}", f.Source, g.Target, composed);
        });
    }

    /// <summary>
    /// Adds a set as an object together with its identity function $\mathrm{id}_A$.
    /// </summary>
    public void AddSet(SetObject set)
    {
        _category.AddObject(set);
        var identity = new SetMorphism($"id_{set.Id}", set, set, x => x);
        _category.SetIdentity(set, identity);
    }

    /// <summary>
    /// Adds a function between sets already added with <see cref="AddSet(SetObject)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The source or target set has not been added.</exception>
    public void AddFunction(SetMorphism morphism)
    {
        if (!_category.Objects.Any(o => o.Id == morphism.Source.Id) || !_category.Objects.Any(o => o.Id == morphism.Target.Id))
        {
            throw new ArgumentException($"Add the sets of {morphism.Id} with AddSet first.", nameof(morphism));
        }

        _category.AddMorphism(morphism);
    }

    /// <summary>
    /// The identity $\mathrm{id}_X$; for a set that was not added (e.g. an image $T(X)$ of a functor) it is created on the fly, since
    /// every set has an identity function.
    /// </summary>
    public SetMorphism Identity(SetObject obj) =>
        _category.Objects.Any(o => o.Id == obj.Id) ? _category.Identity(obj) : new SetMorphism($"id_{obj.Id}", obj, obj, x => x);
    /// <inheritdoc/>
    public SetMorphism Compose(SetMorphism g, SetMorphism f) => _category.Compose(g, f);
    /// <inheritdoc/>
    public bool CanCompose(SetMorphism g, SetMorphism f) => _category.CanCompose(g, f);
    /// <inheritdoc/>
    public IEnumerable<SetMorphism> Hom(SetObject source, SetObject target) => _category.Hom(source, target);
}

/// <summary>
/// Object in the category Set: a set described by the CLR type of its elements and, optionally, a membership test and
/// (for finite sets) the list of its elements.
/// </summary>
public class SetObject : IObject
{
    private readonly Func<object, bool>? _membership;
    private HashSet<object>? _lookup;

    /// <inheritdoc/>
    public string Id { get; }
    /// <inheritdoc/>
    public string Name { get; }
    /// <summary>
    /// The CLR type of the elements of the set.
    /// </summary>
    public Type ElementType { get; }

    /// <summary>The elements of a finite set, or <c>null</c> if the set is not enumerated.</summary>
    public IReadOnlyList<object>? Elements { get; }

    /// <summary>
    /// Creates a set object with the given id, name and element type (every value of that type is a member).
    /// </summary>
    public SetObject(string id, string name, Type elementType)
    {
        Id = id;
        Name = name;
        ElementType = elementType;
    }

    /// <summary>
    /// Creates a set object whose members are the values of <paramref name="elementType"/> that pass
    /// <paramref name="membership"/>, or exactly the listed <paramref name="elements"/> of a finite set.
    /// Listed elements are looked up by hash, so their <c>Equals</c> and <c>GetHashCode</c> must agree and must not change
    /// while the set is in use.
    /// </summary>
    public SetObject(string id, string name, Type elementType, Func<object, bool>? membership, IEnumerable<object>? elements = null)
        : this(id, name, elementType)
    {
        Elements = elements?.ToList();
        _membership = membership ?? (Elements is null ? null : IsListed);
    }

    // hashed on first use: the constructions below test membership once per element
    private bool IsListed(object element) => (_lookup ??= new HashSet<object>(Elements!)).Contains(element);

    /// <summary>The finite set $\{x_1, \dots, x_k\}$ of values of type <typeparamref name="T"/>.</summary>
    public static SetObject Finite<T>(string id, string name, IEnumerable<T> elements) where T : notnull
        => new(id, name, typeof(T), null, elements.Cast<object>());

    /// <summary>True if <paramref name="element"/> has the element type and passes the membership test.</summary>
    public bool Contains(object? element)
        => element is not null && ElementType.IsInstanceOfType(element) && (_membership?.Invoke(element) ?? true);
}

/// <summary>
/// Morphism in the category Set (a function). <see cref="Apply"/> checks that the argument lies in <see cref="Source"/>
/// and the value in <see cref="Target"/>; the raw <see cref="Function"/> does not.
/// </summary>
public class SetMorphism : IArrow<SetObject, SetObject>
{
    /// <inheritdoc/>
    public SetObject Source { get; }
    /// <inheritdoc/>
    public SetObject Target { get; }
    /// <inheritdoc/>
    public string Id { get; }
    /// <summary>
    /// The underlying function $f: A \to B$ on boxed elements (unchecked).
    /// </summary>
    public Func<object, object> Function { get; }

    /// <summary>
    /// Creates a function $f: A \to B$ between two sets.
    /// </summary>
    public SetMorphism(string id, SetObject source, SetObject target, Func<object, object> function)
    {
        Id = id;
        Source = source;
        Target = target;
        Function = function;
    }

    /// <summary>$f(x)$ with type and membership checks of argument and value.</summary>
    /// <exception cref="ArgumentException"><paramref name="element"/> is not in the source.</exception>
    /// <exception cref="InvalidOperationException">The value is not in the target (the function does not map $A$ into $B$).</exception>
    public object Apply(object element)
    {
        if (!Source.Contains(element))
        {
            throw new ArgumentException($"{element} is not in {Source.Name}.", nameof(element));
        }

        var value = Function(element);
        if (!Target.Contains(value))
        {
            throw new InvalidOperationException($"{Id} maps {element} to {value}, which is not in {Target.Name}.");
        }

        return value;
    }

    /// <summary>
    /// Extensional equality $f = g$: same source and target and $f(x) = g(x)$ for every element of a finite source
    /// (for a source without element list only the identifiers are compared).
    /// </summary>
    public static bool ExtensionallyEqual(SetMorphism f, SetMorphism g)
    {
        if (f.Source.Id != g.Source.Id || f.Target.Id != g.Target.Id)
        {
            return false;
        }

        if (f.Source.Elements is not { } elements)
        {
            return f.Id == g.Id;
        }

        return elements.All(x => Equals(f.Apply(x), g.Apply(x)));
    }
}

/// <summary>
/// A typed arrow $f: A \to B$ between sets of values of the CLR types <typeparamref name="TSource"/> and
/// <typeparamref name="TTarget"/>. Composition is checked by the compiler (<see cref="Then{TNext}"/> only accepts an arrow whose
/// source type is this arrow's target type) and at run time (the source object of the second arrow must be the target object of
/// the first, and values must lie in the declared sets).
/// </summary>
public sealed class Arrow<TSource, TTarget> : IArrow<SetObject, SetObject>
    where TSource : notnull
    where TTarget : notnull
{
    private readonly Func<TSource, TTarget> _function;

    /// <summary>Creates $f: A \to B$; without objects, $A$ and $B$ are all values of the two types.</summary>
    public Arrow(string id, Func<TSource, TTarget> function, SetObject? source = null, SetObject? target = null)
    {
        Id = id;
        _function = function;
        Source = source ?? new SetObject(typeof(TSource).Name, typeof(TSource).Name, typeof(TSource));
        Target = target ?? new SetObject(typeof(TTarget).Name, typeof(TTarget).Name, typeof(TTarget));
        if (!typeof(TSource).IsAssignableTo(Source.ElementType) && !Source.ElementType.IsAssignableTo(typeof(TSource)))
        {
            throw new ArgumentException($"The source set {Source.Name} does not hold values of type {typeof(TSource).Name}.", nameof(source));
        }

        if (!typeof(TTarget).IsAssignableTo(Target.ElementType) && !Target.ElementType.IsAssignableTo(typeof(TTarget)))
        {
            throw new ArgumentException($"The target set {Target.Name} does not hold values of type {typeof(TTarget).Name}.", nameof(target));
        }
    }

    /// <inheritdoc/>
    public SetObject Source { get; }
    /// <inheritdoc/>
    public SetObject Target { get; }
    /// <inheritdoc/>
    public string Id { get; }

    /// <summary>$f(x)$, checking that $x \in A$ and $f(x) \in B$.</summary>
    public TTarget Apply(TSource element)
    {
        if (!Source.Contains(element))
        {
            throw new ArgumentException($"{element} is not in {Source.Name}.", nameof(element));
        }

        var value = _function(element);
        if (!Target.Contains(value))
        {
            throw new InvalidOperationException($"{Id} maps {element} to {value}, which is not in {Target.Name}.");
        }

        return value;
    }

    /// <summary>The composite $g \circ f: A \to C$ of this arrow $f: A \to B$ with $g: B \to C$ (first $f$, then $g$).</summary>
    /// <exception cref="ArgumentException">The source object of $g$ is not the target object of $f$.</exception>
    public Arrow<TSource, TNext> Then<TNext>(Arrow<TTarget, TNext> next) where TNext : notnull
    {
        if (next.Source.Id != Target.Id)
        {
            throw new ArgumentException($"Cannot compose {next.Id} after {Id}: {next.Source.Name} is not {Target.Name}.", nameof(next));
        }

        return new Arrow<TSource, TNext>($"{next.Id}∘{Id}", x => next.Apply(Apply(x)), Source, next.Target);
    }

    /// <summary>The same function as an untyped <see cref="SetMorphism"/> (for use in a <see cref="SetCategory"/>).</summary>
    public SetMorphism ToSetMorphism() => new(Id, Source, Target, x => Apply((TSource)x));
}

/// <summary>Factories for typed arrows.</summary>
public static class Arrow
{
    /// <summary>The identity $\mathrm{id}_A: A \to A$.</summary>
    public static Arrow<T, T> Identity<T>(SetObject? set = null) where T : notnull
        => new($"id_{set?.Id ?? typeof(T).Name}", x => x, set, set);

    /// <summary>The composite $g \circ f$ (first $f$, then $g$); the types must match at compile time.</summary>
    public static Arrow<A, C> Compose<A, B, C>(Arrow<B, C> g, Arrow<A, B> f) where A : notnull where B : notnull where C : notnull
        => f.Then(g);
}

/// <summary>
/// A functor F: C → D between categories.
/// </summary>
public interface IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr>
    where TSourceObj : IObject
    where TSourceArr : IArrow<TSourceObj, TSourceObj>
    where TTargetObj : IObject
    where TTargetArr : IArrow<TTargetObj, TTargetObj>
{
    /// <summary>
    /// Maps objects from source to target category.
    /// </summary>
    TTargetObj MapObject(TSourceObj obj);

    /// <summary>
    /// Maps morphisms from source to target category.
    /// </summary>
    TTargetArr MapMorphism(TSourceArr morphism);

    /// <summary>
    /// Source category.
    /// </summary>
    ICategory<TSourceObj, TSourceArr> SourceCategory { get; }

    /// <summary>
    /// Target category.
    /// </summary>
    ICategory<TTargetObj, TTargetArr> TargetCategory { get; }

    /// <summary>
    /// Verifies functor laws: F(id) = id and F(g∘f) = F(g)∘F(f)
    /// </summary>
    bool VerifyFunctorLaws();
}

/// <summary>
/// Concrete implementation of a functor.
/// </summary>
public class Functor<TSourceObj, TSourceArr, TTargetObj, TTargetArr>
    : IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr>
    where TSourceObj : IObject
    where TSourceArr : IArrow<TSourceObj, TSourceObj>
    where TTargetObj : IObject
    where TTargetArr : IArrow<TTargetObj, TTargetObj>
{
    private readonly Func<TSourceObj, TTargetObj> _objectMap;
    private readonly Func<TSourceArr, TTargetArr> _morphismMap;

    /// <inheritdoc/>
    public ICategory<TSourceObj, TSourceArr> SourceCategory { get; }
    /// <inheritdoc/>
    public ICategory<TTargetObj, TTargetArr> TargetCategory { get; }

    /// <summary>
    /// Creates a functor from its action on objects and on morphisms.
    /// </summary>
    public Functor(
        ICategory<TSourceObj, TSourceArr> source,
        ICategory<TTargetObj, TTargetArr> target,
        Func<TSourceObj, TTargetObj> objectMap,
        Func<TSourceArr, TTargetArr> morphismMap)
    {
        SourceCategory = source;
        TargetCategory = target;
        _objectMap = objectMap;
        _morphismMap = morphismMap;
    }

    /// <inheritdoc/>
    public TTargetObj MapObject(TSourceObj obj) => _objectMap(obj);
    /// <inheritdoc/>
    public TTargetArr MapMorphism(TSourceArr morphism) => _morphismMap(morphism);

    /// <inheritdoc/>
    public bool VerifyFunctorLaws() => VerifyFunctorLaws(null);

    /// <summary>
    /// Verifies $F(\mathrm{id}_X) = \mathrm{id}_{F(X)}$ for all objects and $F(g \circ f) = F(g) \circ F(f)$ for all composable
    /// pairs of listed morphisms. Arrows are compared with <paramref name="arrowEquality"/> (default: equal identifiers).
    /// </summary>
    public bool VerifyFunctorLaws(Func<TTargetArr, TTargetArr, bool>? arrowEquality)
    {
        var equal = arrowEquality ?? ((a, b) => a.Id == b.Id);
        foreach (var obj in SourceCategory.Objects)
        {
            if (!equal(MapMorphism(SourceCategory.Identity(obj)), TargetCategory.Identity(MapObject(obj))))
            {
                return false;
            }
        }

        var morphisms = SourceCategory.Morphisms.ToList();
        foreach (var f in morphisms)
        {
            foreach (var g in morphisms)
            {
                if (!SourceCategory.CanCompose(g, f))
                {
                    continue;
                }

                var left = MapMorphism(SourceCategory.Compose(g, f));
                var right = TargetCategory.Compose(MapMorphism(g), MapMorphism(f));
                if (!equal(left, right))
                {
                    return false;
                }
            }
        }

        return true;
    }
}

/// <summary>
/// A natural transformation $\eta: F \Rightarrow G$ given by its components $\eta_X: F(X) \to G(X)$.
/// </summary>
public class NaturalTransformation<TSourceObj, TSourceArr, TTargetObj, TTargetArr>
    : INaturalTransformation<TSourceObj, TSourceArr, TTargetObj, TTargetArr>
    where TSourceObj : IObject
    where TSourceArr : IArrow<TSourceObj, TSourceObj>
    where TTargetObj : IObject
    where TTargetArr : IArrow<TTargetObj, TTargetObj>
{
    private readonly Func<TSourceObj, TTargetArr> _component;

    /// <summary>Creates $\eta: F \Rightarrow G$ from the component map $X \mapsto \eta_X$.</summary>
    public NaturalTransformation(
        IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr> source,
        IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr> target,
        Func<TSourceObj, TTargetArr> component)
    {
        SourceFunctor = source;
        TargetFunctor = target;
        _component = component;
    }

    /// <inheritdoc/>
    public IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr> SourceFunctor { get; }
    /// <inheritdoc/>
    public IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr> TargetFunctor { get; }
    /// <inheritdoc/>
    public TTargetArr Component(TSourceObj obj) => _component(obj);

    /// <inheritdoc/>
    public bool VerifyNaturality() => VerifyNaturality(null);

    /// <summary>
    /// Verifies the naturality squares $G(f) \circ \eta_X = \eta_Y \circ F(f)$ for every listed morphism $f: X \to Y$ of the source
    /// category; arrows are compared with <paramref name="arrowEquality"/> (default: equal identifiers).
    /// </summary>
    public bool VerifyNaturality(Func<TTargetArr, TTargetArr, bool>? arrowEquality)
    {
        var equal = arrowEquality ?? ((a, b) => a.Id == b.Id);
        var target = SourceFunctor.TargetCategory;
        foreach (var f in SourceFunctor.SourceCategory.Morphisms)
        {
            var left = target.Compose(TargetFunctor.MapMorphism(f), Component(f.Source));
            var right = target.Compose(Component(f.Target), SourceFunctor.MapMorphism(f));
            if (!equal(left, right))
            {
                return false;
            }
        }
        return true;
    }
}

/// <summary>
/// Natural transformation between functors η: F ⇒ G.
/// </summary>
public interface INaturalTransformation<TSourceObj, TSourceArr, TTargetObj, TTargetArr>
    where TSourceObj : IObject
    where TSourceArr : IArrow<TSourceObj, TSourceObj>
    where TTargetObj : IObject
    where TTargetArr : IArrow<TTargetObj, TTargetObj>
{
    /// <summary>
    /// Source functor F.
    /// </summary>
    IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr> SourceFunctor { get; }

    /// <summary>
    /// Target functor G.
    /// </summary>
    IFunctor<TSourceObj, TSourceArr, TTargetObj, TTargetArr> TargetFunctor { get; }

    /// <summary>
    /// Component at object X: η_X: F(X) → G(X)
    /// </summary>
    TTargetArr Component(TSourceObj obj);

    /// <summary>
    /// Verifies naturality: G(f) ∘ η_X = η_Y ∘ F(f) for all f: X → Y
    /// </summary>
    bool VerifyNaturality();
}

/// <summary>
/// Represents a limit in a category (universal property).
/// </summary>
public interface ILimit<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    /// <summary>
    /// The limit object.
    /// </summary>
    TObj LimitObject { get; }

    /// <summary>
    /// Projection morphisms from the limit to the diagram objects.
    /// </summary>
    IEnumerable<TArr> Projections { get; }

    /// <summary>
    /// Universal property: for any cone, there exists a unique morphism to the limit.
    /// </summary>
    TArr UniversalMorphism(TObj coneVertex, IEnumerable<TArr> coneMorphisms);
}

/// <summary>
/// Product in a category (a type of limit).
/// </summary>
public class Product<TObj, TArr> : ILimit<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    private readonly Func<TObj, TArr, TArr, TArr>? _pairing;

    /// <inheritdoc/>
    public TObj LimitObject { get; }
    /// <summary>
    /// The first factor $A$ of the product $A \times B$.
    /// </summary>
    public TObj LeftObject { get; }
    /// <summary>
    /// The second factor $B$ of the product $A \times B$.
    /// </summary>
    public TObj RightObject { get; }
    /// <summary>
    /// The projection $\pi_1: A \times B \to A$.
    /// </summary>
    public TArr LeftProjection { get; }
    /// <summary>
    /// The projection $\pi_2: A \times B \to B$.
    /// </summary>
    public TArr RightProjection { get; }

    /// <inheritdoc/>
    public IEnumerable<TArr> Projections => new[] { LeftProjection, RightProjection };

    /// <summary>
    /// Creates a product from the product object, its two factors and the two projections.
    /// </summary>
    public Product(TObj product, TObj left, TObj right, TArr leftProj, TArr rightProj)
        : this(product, left, right, leftProj, rightProj, null) { }

    /// <summary>
    /// Creates a product with the category-specific pairing $(X, f_1, f_2) \mapsto \langle f_1, f_2 \rangle: X \to A \times B$
    /// used by <see cref="UniversalMorphism"/> (see <see cref="SetConstructions.Product"/> for the category of sets).
    /// </summary>
    public Product(TObj product, TObj left, TObj right, TArr leftProj, TArr rightProj, Func<TObj, TArr, TArr, TArr>? pairing)
    {
        _pairing = pairing;
        LimitObject = product;
        LeftObject = left;
        RightObject = right;
        LeftProjection = leftProj;
        RightProjection = rightProj;
    }

    /// <summary>
    /// The unique morphism $u = \langle f_1, f_2 \rangle: X \to A \times B$ with $\pi_1 \circ u = f_1$ and $\pi_2 \circ u = f_2$, built
    /// by the pairing given to the constructor.
    /// </summary>
    /// <exception cref="ArgumentException">Not exactly two cone morphisms $f_1: X \to A$, $f_2: X \to B$.</exception>
    /// <exception cref="NotSupportedException">No pairing was supplied (there is no category-independent construction).</exception>
    public TArr UniversalMorphism(TObj coneVertex, IEnumerable<TArr> coneMorphisms)
    {
        var morphismList = coneMorphisms.ToList();
        if (morphismList.Count != 2)
        {
            throw new ArgumentException("Product requires exactly two cone morphisms");
        }

        var (f1, f2) = (morphismList[0], morphismList[1]);
        if (f1.Source.Id != coneVertex.Id || f2.Source.Id != coneVertex.Id
            || f1.Target.Id != LeftObject.Id || f2.Target.Id != RightObject.Id)
        {
            throw new ArgumentException("The cone morphisms must be f1: X -> A and f2: X -> B.");
        }

        if (_pairing is null)
        {
            throw new NotSupportedException("This product has no pairing; construct it with a pairing function (e.g. SetConstructions.Product).");
        }

        return _pairing(coneVertex, f1, f2);
    }
}

/// <summary>
/// Pullback (fibre product) of $f: A \to C$ and $g: B \to C$ in a category (a type of limit): the object $P$ with
/// projections $p_1: P \to A$, $p_2: P \to B$ and $f \circ p_1 = g \circ p_2$, universal among such cones.
/// </summary>
public class Pullback<TObj, TArr> : ILimit<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    private readonly Func<TObj, TArr, TArr, TArr>? _pairing;

    /// <inheritdoc/>
    public TObj LimitObject { get; }
    /// <summary>The object $A$ of the first leg $f: A \to C$.</summary>
    public TObj LeftObject { get; }
    /// <summary>The object $B$ of the second leg $g: B \to C$.</summary>
    public TObj RightObject { get; }
    /// <summary>The projection $p_1: P \to A$.</summary>
    public TArr LeftProjection { get; }
    /// <summary>The projection $p_2: P \to B$.</summary>
    public TArr RightProjection { get; }

    /// <inheritdoc/>
    public IEnumerable<TArr> Projections => [LeftProjection, RightProjection];

    /// <summary>
    /// Creates a pullback from the pullback object, the two objects of the legs and the two projections.
    /// </summary>
    public Pullback(TObj pullback, TObj left, TObj right, TArr leftProj, TArr rightProj)
        : this(pullback, left, right, leftProj, rightProj, null) { }

    /// <summary>
    /// Creates a pullback with the category-specific pairing $(X, h_1, h_2) \mapsto \langle h_1, h_2 \rangle: X \to P$ used by
    /// <see cref="UniversalMorphism"/>. The pairing is responsible for the cone condition $f \circ h_1 = g \circ h_2$.
    /// </summary>
    public Pullback(TObj pullback, TObj left, TObj right, TArr leftProj, TArr rightProj, Func<TObj, TArr, TArr, TArr>? pairing)
    {
        _pairing = pairing;
        LimitObject = pullback;
        LeftObject = left;
        RightObject = right;
        LeftProjection = leftProj;
        RightProjection = rightProj;
    }

    /// <summary>
    /// The unique morphism $u = \langle h_1, h_2 \rangle: X \to P$ with $p_1 \circ u = h_1$ and $p_2 \circ u = h_2$.
    /// </summary>
    /// <exception cref="ArgumentException">Not exactly two cone morphisms $h_1: X \to A$, $h_2: X \to B$.</exception>
    /// <exception cref="NotSupportedException">No pairing was supplied.</exception>
    public TArr UniversalMorphism(TObj coneVertex, IEnumerable<TArr> coneMorphisms)
    {
        ArgumentNullException.ThrowIfNull(coneVertex);
        ArgumentNullException.ThrowIfNull(coneMorphisms);
        var morphismList = coneMorphisms.ToList();
        if (morphismList.Count != 2)
        {
            throw new ArgumentException("Pullback requires exactly two cone morphisms");
        }

        var (h1, h2) = (morphismList[0], morphismList[1]);
        if (h1.Source.Id != coneVertex.Id || h2.Source.Id != coneVertex.Id
            || h1.Target.Id != LeftObject.Id || h2.Target.Id != RightObject.Id)
        {
            throw new ArgumentException("The cone morphisms must be h1: X -> A and h2: X -> B.");
        }

        if (_pairing is null)
        {
            throw new NotSupportedException("This pullback has no pairing; construct it with a pairing function.");
        }

        return _pairing(coneVertex, h1, h2);
    }
}

/// <summary>
/// Equalizer of two parallel morphisms $f, g: A \to B$ in a category (a type of limit): the object $E$ with an
/// inclusion $e: E \to A$ satisfying $f \circ e = g \circ e$, universal among such morphisms.
/// </summary>
public class Equalizer<TObj, TArr> : ILimit<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    private readonly Func<TObj, TArr, TArr>? _factor;

    /// <inheritdoc/>
    public TObj LimitObject { get; }
    /// <summary>The domain $A$ of the parallel morphisms.</summary>
    public TObj SourceObject { get; }
    /// <summary>The inclusion $e: E \to A$.</summary>
    public TArr Inclusion { get; }

    /// <inheritdoc/>
    public IEnumerable<TArr> Projections => [Inclusion];

    /// <summary>
    /// Creates an equalizer from the equalizer object, the object $A$ and the inclusion $e$.
    /// </summary>
    public Equalizer(TObj equalizer, TObj source, TArr inclusion)
        : this(equalizer, source, inclusion, null) { }

    /// <summary>
    /// Creates an equalizer with the category-specific factorization $(X, u) \mapsto u': X \to E$ with $e \circ u' = u$ used by
    /// <see cref="UniversalMorphism"/>.
    /// </summary>
    public Equalizer(TObj equalizer, TObj source, TArr inclusion, Func<TObj, TArr, TArr>? factor)
    {
        _factor = factor;
        LimitObject = equalizer;
        SourceObject = source;
        Inclusion = inclusion;
    }

    /// <summary>
    /// The unique morphism $u': X \to E$ with $e \circ u' = u$ for a morphism $u: X \to A$ that equalizes $f$ and $g$.
    /// </summary>
    /// <exception cref="ArgumentException">Not exactly one cone morphism, or it does not start at $X$ and end at $A$.</exception>
    /// <exception cref="NotSupportedException">No factorization was supplied.</exception>
    public TArr UniversalMorphism(TObj coneVertex, IEnumerable<TArr> coneMorphisms)
    {
        ArgumentNullException.ThrowIfNull(coneVertex);
        ArgumentNullException.ThrowIfNull(coneMorphisms);
        var morphismList = coneMorphisms.ToList();
        if (morphismList.Count != 1)
        {
            throw new ArgumentException("Equalizer requires exactly one cone morphism");
        }

        var u = morphismList[0];
        if (u.Source.Id != coneVertex.Id || u.Target.Id != SourceObject.Id)
        {
            throw new ArgumentException("The cone morphism must be u: X -> A.");
        }

        if (_factor is null)
        {
            throw new NotSupportedException("This equalizer has no factorization; construct it with a factor function.");
        }

        return _factor(coneVertex, u);
    }
}

/// <summary>
/// Coproduct (sum) in a category (a type of colimit).
/// </summary>
public class Coproduct<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    private readonly Func<TObj, TArr, TArr, TArr>? _copairing;

    /// <summary>
    /// The unique morphism $[g_1, g_2]: A + B \to Y$ with $[g_1, g_2] \circ \iota_1 = g_1$ and $[g_1, g_2] \circ \iota_2 = g_2$.
    /// </summary>
    /// <exception cref="NotSupportedException">No copairing was supplied.</exception>
    public TArr UniversalMorphism(TObj coconeVertex, TArr g1, TArr g2)
        => _copairing is null
            ? throw new NotSupportedException("This coproduct has no copairing; construct it with one (e.g. SetConstructions.Coproduct).")
            : _copairing(coconeVertex, g1, g2);

    /// <summary>
    /// The coproduct object $A + B$.
    /// </summary>
    public TObj CoproductObject { get; }
    /// <summary>
    /// The first factor $A$ of the product $A \times B$.
    /// </summary>
    public TObj LeftObject { get; }
    /// <summary>
    /// The second factor $B$ of the product $A \times B$.
    /// </summary>
    public TObj RightObject { get; }
    /// <summary>
    /// The injection $\iota_1: A \to A + B$.
    /// </summary>
    public TArr LeftInjection { get; }
    /// <summary>
    /// The injection $\iota_2: B \to A + B$.
    /// </summary>
    public TArr RightInjection { get; }

    /// <summary>
    /// Creates a coproduct from the coproduct object, its two summands and the two injections.
    /// </summary>
    public Coproduct(TObj coproduct, TObj left, TObj right, TArr leftInj, TArr rightInj)
        : this(coproduct, left, right, leftInj, rightInj, null) { }

    /// <summary>Creates a coproduct with the copairing $(Y, g_1, g_2) \mapsto [g_1, g_2]: A + B \to Y$.</summary>
    public Coproduct(TObj coproduct, TObj left, TObj right, TArr leftInj, TArr rightInj, Func<TObj, TArr, TArr, TArr>? copairing)
    {
        _copairing = copairing;
        CoproductObject = coproduct;
        LeftObject = left;
        RightObject = right;
        LeftInjection = leftInj;
        RightInjection = rightInj;
    }
}

/// <summary>
/// Pushout of $f: C \to A$ and $g: C \to B$ in a category (a type of colimit): the object $Q$ with injections $i_1: A \to Q$,
/// $i_2: B \to Q$ and $i_1 \circ f = i_2 \circ g$, universal among such cocones.
/// </summary>
public class Pushout<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    private readonly Func<TObj, TArr, TArr, TArr>? _copairing;

    /// <summary>The pushout object $Q$.</summary>
    public TObj PushoutObject { get; }
    /// <summary>The injection $i_1: A \to Q$.</summary>
    public TArr LeftInjection { get; }
    /// <summary>The injection $i_2: B \to Q$.</summary>
    public TArr RightInjection { get; }

    /// <summary>
    /// Creates a pushout from the object, the two injections and the category-specific copairing
    /// $(Y, h_1, h_2) \mapsto [h_1, h_2]: Q \to Y$ (see <see cref="SetConstructions.Pushout"/> for finite sets).
    /// </summary>
    public Pushout(TObj pushout, TArr leftInj, TArr rightInj, Func<TObj, TArr, TArr, TArr>? copairing = null)
    {
        PushoutObject = pushout;
        LeftInjection = leftInj;
        RightInjection = rightInj;
        _copairing = copairing;
    }

    /// <summary>The unique morphism $u: Q \to Y$ with $u \circ i_1 = h_1$ and $u \circ i_2 = h_2$.</summary>
    /// <exception cref="ArgumentException">$h_1$, $h_2$ are not a cocone with vertex $Y$.</exception>
    /// <exception cref="NotSupportedException">No copairing was supplied.</exception>
    public TArr UniversalMorphism(TObj coconeVertex, TArr h1, TArr h2)
    {
        ArgumentNullException.ThrowIfNull(coconeVertex);
        ArgumentNullException.ThrowIfNull(h1);
        ArgumentNullException.ThrowIfNull(h2);
        if (h1.Target.Id != coconeVertex.Id || h2.Target.Id != coconeVertex.Id
            || h1.Source.Id != LeftInjection.Source.Id || h2.Source.Id != RightInjection.Source.Id)
        {
            throw new ArgumentException("The cocone morphisms must be h1: A -> Y and h2: B -> Y.");
        }
        if (_copairing is null)
        {
            throw new NotSupportedException("This pushout has no copairing; construct it with one (e.g. SetConstructions.Pushout).");
        }
        return _copairing(coconeVertex, h1, h2);
    }
}

/// <summary>
/// Limit of a finite diagram: an object $L$ with one projection $p_i: L \to D_i$ per object of the diagram, compatible with all
/// its morphisms, and universal among such cones. Terminal object, product, equalizer and pullback are special cases.
/// </summary>
public class Limit<TObj, TArr> : ILimit<TObj, TArr>
    where TObj : IObject
    where TArr : IArrow<TObj, TObj>
{
    private readonly TArr[] _projections;
    private readonly Func<TObj, IReadOnlyList<TArr>, TArr>? _factor;

    /// <inheritdoc/>
    public TObj LimitObject { get; }
    /// <inheritdoc/>
    public IEnumerable<TArr> Projections => _projections;

    /// <summary>
    /// Creates a limit from the object, the projections (one per object of the diagram, in its order) and the category-specific
    /// factorization of a cone through $L$ (see <see cref="SetConstructions.Limit"/> for finite sets).
    /// </summary>
    public Limit(TObj limit, IEnumerable<TArr> projections, Func<TObj, IReadOnlyList<TArr>, TArr>? factor = null)
    {
        LimitObject = limit;
        _projections = [.. projections];
        _factor = factor;
    }

    /// <summary>The unique morphism $u: X \to L$ with $p_i \circ u = h_i$ for the cone $(h_i: X \to D_i)$.</summary>
    /// <exception cref="ArgumentException">The morphisms do not go from $X$ to the objects of the diagram, in order.</exception>
    /// <exception cref="NotSupportedException">No factorization was supplied.</exception>
    public TArr UniversalMorphism(TObj coneVertex, IEnumerable<TArr> coneMorphisms)
    {
        ArgumentNullException.ThrowIfNull(coneVertex);
        ArgumentNullException.ThrowIfNull(coneMorphisms);
        var cone = coneMorphisms.ToList();
        if (cone.Count != _projections.Length
            || cone.Where((h, i) => h.Source.Id != coneVertex.Id || h.Target.Id != _projections[i].Target.Id).Any())
        {
            throw new ArgumentException("The cone needs one morphism from X to every object of the diagram, in order.");
        }
        if (_factor is null)
        {
            throw new NotSupportedException("This limit has no factorization; construct it with a factor function.");
        }
        return _factor(coneVertex, cone);
    }
}

/// <summary>An element of a limit of finite sets: one component per object of the diagram, compared component by component.</summary>
public sealed class CompatibleFamily : IEquatable<CompatibleFamily>
{
    private readonly object[] _components;

    /// <summary>Creates the family $(x_1, \dots, x_n)$.</summary>
    public CompatibleFamily(params object[] components)
    {
        ArgumentNullException.ThrowIfNull(components);
        _components = [.. components];
    }

    /// <summary>The component in the $i$-th object of the diagram (zero-based).</summary>
    public object this[int i] => _components[i];

    /// <summary>The number of components.</summary>
    public int Count => _components.Length;

    /// <inheritdoc/>
    public bool Equals(CompatibleFamily? other) => other is not null && _components.SequenceEqual(other._components);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CompatibleFamily);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var x in _components)
        {
            hash.Add(x);
        }
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() => $"({string.Join(", ", _components)})";
}

/// <summary>
/// Examples and common categories, populated with concrete objects and all (or a generating set of) morphisms.
/// </summary>
public static class CategoryExamples
{
    /// <summary>The default orders of <see cref="GroupCategory()"/>: $\mathbb{Z}_1, \mathbb{Z}_2, \mathbb{Z}_3, \mathbb{Z}_4, \mathbb{Z}_6$.</summary>
    public static readonly IReadOnlyList<int> DefaultGroupOrders = [1, 2, 3, 4, 6];

    /// <summary>
    /// The full subcategory of <b>Grp</b> on the cyclic groups $\mathbb{Z}_1, \mathbb{Z}_2, \mathbb{Z}_3, \mathbb{Z}_4, \mathbb{Z}_6$
    /// (see <see cref="GroupCategory(int[])"/>).
    /// </summary>
    public static Category<GroupObject, GroupMorphism> GroupCategory() => GroupCategory([.. DefaultGroupOrders]);

    /// <summary>
    /// The full subcategory of <b>Grp</b> on the cyclic groups $\mathbb{Z}_n$ of the given orders, with <i>all</i> group
    /// homomorphisms between them. A homomorphism $\mathbb{Z}_m \to \mathbb{Z}_n$ is determined by the image $k$ of the generator
    /// $1$: $x \mapsto kx \bmod n$, which is well defined iff $n \mid km$. There are $\gcd(m, n)$ of them. Composition multiplies
    /// the multipliers ($x \mapsto k_2 k_1 x$) and returns the listed morphism, so identifier equality is arrow equality.
    /// </summary>
    public static Category<GroupObject, GroupMorphism> GroupCategory(params int[] orders)
    {
        var groups = orders.Distinct().Order().ToDictionary(n => n, n => GroupObject.Of($"Z{n}", new CyclicGroup(n), $"Z_{n}"));
        var arrows = new Dictionary<(int, int, int), GroupMorphism>();
        Category<GroupObject, GroupMorphism>? category = null;
        category = new Category<GroupObject, GroupMorphism>((g, f) =>
        {
            var (m, _, k1) = Key(f);
            var (_, n, k2) = Key(g);
            return arrows[(m, n, k1 * k2 % n)];
        });
        foreach (var (m, source) in groups)
        {
            category.AddObject(source);
            foreach (var (n, target) in groups)
            {
                for (int k = 0; k < n; k++)
                {
                    if (k * m % n != 0)
                    {
                        continue;
                    }

                    int multiplier = k;
                    var id = m == n && k == 1 % n ? $"id_Z{m}" : $"Z{m}→Z{n}:x↦{k}x";
                    var arrow = GroupMorphism.Create<int, int>(id, source, target, x => x * multiplier % n);
                    arrows[(m, n, k)] = arrow;
                    if (m == n && k == 1 % n)
                    {
                        category.SetIdentity(source, arrow);
                    }
                    else
                    {
                        category.AddMorphism(arrow);
                    }
                }
            }
        }
        Steps.Add($"Grp on {string.Join(", ", groups.Keys.Select(n => $"Z_{n}"))}: {arrows.Count} homomorphisms x ↦ kx with n | km",
            rule: "homomorphisms of cyclic groups");
        return category;

        (int M, int N, int K) Key(GroupMorphism h)
        {
            int m = (int)h.Source.Order!, n = (int)h.Target.Order!;
            return (m, n, (int)h.Apply(1 % m) % n);
        }
    }

    /// <summary>
    /// A subcategory of <b>Vect</b>$_\mathbb{Q}$ on the coordinate spaces $\mathbb{Q}^0, \mathbb{Q}^1, \mathbb{Q}^2, \mathbb{Q}^3$
    /// (see <see cref="VectorSpaceCategory(int[])"/>).
    /// </summary>
    public static Category<VectorSpaceObject, LinearMapMorphism> VectorSpaceCategory() => VectorSpaceCategory(0, 1, 2, 3);

    /// <summary>
    /// A subcategory of <b>Vect</b>$_\mathbb{Q}$ on the spaces $\mathbb{Q}^n$ of the given dimensions. Linear maps
    /// $\mathbb{Q}^m \to \mathbb{Q}^n$ are $n \times m$ rational matrices and composition is the matrix product
    /// $(g \circ f) \leftrightarrow B A$. Listed are the identities $I_n$, the zero maps, the inclusions
    /// $\iota(x_1, \dots, x_m) = (x_1, \dots, x_m, 0, \dots, 0)$ and projections $\pi(x_1, \dots, x_n) = (x_1, \dots, x_m)$
    /// for $m \lt n$, and the coordinate swap of $\mathbb{Q}^2$; further maps can be added with
    /// <see cref="LinearMapMorphism.FromMatrix"/>. A composite equal to a listed map is returned as that map.
    /// </summary>
    public static Category<VectorSpaceObject, LinearMapMorphism> VectorSpaceCategory(params int[] dimensions)
    {
        var spaces = dimensions.Distinct().Order().ToDictionary(n => n, n => new VectorSpaceObject($"Q{n}", $"Q^{n}", n));
        Category<VectorSpaceObject, LinearMapMorphism>? category = null;
        category = new Category<VectorSpaceObject, LinearMapMorphism>((g, f) =>
        {
            var product = g.Matrix!.Multiply(f.Matrix!);
            return category!.Hom(f.Source, g.Target).FirstOrDefault(h => h.Matrix!.Equals(product))
                   ?? LinearMapMorphism.FromMatrix($"{g.Id}∘{f.Id}", f.Source, g.Target, product);
        });
        static Matrix<Rational> Build(int rows, int columns, Func<int, int, bool> one)
        {
            return Matrix<Rational>.FromFunction(rows, columns, (i, j) => one(i, j) ? Rational.One : Rational.Zero);
        }
        foreach (var (m, source) in spaces)
        {
            category.AddObject(source);
            category.SetIdentity(source, LinearMapMorphism.FromMatrix($"id_Q{m}", source, source, Build(m, m, (i, j) => i == j)));
            foreach (var (n, target) in spaces)
            {
                if (m > 0 && n > 0)
                {
                    category.AddMorphism(LinearMapMorphism.FromMatrix($"0:Q{m}→Q{n}", source, target, Build(n, m, (_, _) => false)));
                }

                if (m < n)
                {
                    category.AddMorphism(LinearMapMorphism.FromMatrix($"ι:Q{m}→Q{n}", source, target, Build(n, m, (i, j) => i == j)));
                    category.AddMorphism(LinearMapMorphism.FromMatrix($"π:Q{n}→Q{m}", target, source, Build(m, n, (i, j) => i == j)));
                }
            }
        }
        if (spaces.TryGetValue(2, out var plane))
        {
            category.AddMorphism(LinearMapMorphism.FromMatrix("swap:Q2", plane, plane, Build(2, 2, (i, j) => i != j)));
        }

        return category;
    }

    /// <summary>
    /// The forgetful functor $U: \mathbf{Grp} \to \mathbf{Set}$ on <see cref="GroupCategory()"/>: a group goes to its underlying
    /// (finite) set and a homomorphism to the same function. The target category contains the underlying sets with their
    /// identities, so the functor laws can be checked with <see cref="SetMorphism.ExtensionallyEqual"/>.
    /// </summary>
    public static IFunctor<GroupObject, GroupMorphism, SetObject, SetMorphism> ForgetfulFunctor()
    {
        var groups = GroupCategory();
        var sets = new SetCategory();
        var underlying = new Dictionary<string, SetObject>();
        foreach (var group in groups.Objects)
        {
            var set = new SetObject(group.Id, $"Underlying set of {group.Name}", group.ElementType, group.Contains, group.Elements);
            underlying[group.Id] = set;
            sets.AddSet(set);
        }
        return new Functor<GroupObject, GroupMorphism, SetObject, SetMorphism>(
            groups,
            sets,
            group => underlying[group.Id],
            morphism => new SetMorphism(morphism.Id, underlying[morphism.Source.Id], underlying[morphism.Target.Id], morphism.Homomorphism));
    }
}

/// <summary>
/// Group as an object in the category Grp. Objects created with <see cref="Of{T}"/> carry the group structure (operation,
/// identity, membership and, for finite groups, the elements), which <see cref="GroupMorphism.Create{TSource, TTarget}"/> uses
/// to verify the homomorphism property.
/// </summary>
public class GroupObject : IObject
{
    /// <inheritdoc/>
    public string Id { get; }
    /// <inheritdoc/>
    public string Name { get; }
    /// <summary>
    /// The CLR type of the elements of the set.
    /// </summary>
    public Type ElementType { get; }

    /// <summary>The group operation on boxed elements, or <c>null</c> for a name-only object.</summary>
    public Func<object, object, object>? Operation { get; private init; }

    /// <summary>The identity element, or <c>null</c> for a name-only object.</summary>
    public object? IdentityElement { get; private init; }

    /// <summary>The elements of a finite group, or <c>null</c>.</summary>
    public IReadOnlyList<object>? Elements { get; private init; }

    /// <summary>The order $|G|$ of a finite group, or <c>null</c>.</summary>
    public int? Order => Elements?.Count;

    private Func<object, bool>? _membership;

    /// <summary>
    /// Creates a group object with the given id, name and element type (no structure: only identifiers are compared).
    /// </summary>
    public GroupObject(string id, string name, Type elementType)
    {
        Id = id;
        Name = name;
        ElementType = elementType;
    }

    /// <summary>The object of the concrete group <paramref name="group"/> (elements are listed if it is finite).</summary>
    public static GroupObject Of<T>(string id, IGroup<T> group, string? name = null) where T : IEquatable<T>
        => new(id, name ?? group.ToString() ?? id, typeof(T))
        {
            Operation = (a, b) => group.Operation((T)a, (T)b),
            IdentityElement = group.Identity,
            Elements = group.Order is { } n && n <= 100_000 ? [.. group.Elements.Select(x => (object)x)] : null,
            _membership = x => x is T t && group.Contains(t),
        };

    /// <summary>True if <paramref name="element"/> belongs to the group (for name-only objects: has the element type).</summary>
    public bool Contains(object? element)
        => element is not null && ElementType.IsInstanceOfType(element) && (_membership?.Invoke(element) ?? true);
}

/// <summary>
/// Group homomorphism as a morphism in the category Grp.
/// </summary>
public class GroupMorphism : IArrow<GroupObject, GroupObject>
{
    /// <inheritdoc/>
    public GroupObject Source { get; }
    /// <inheritdoc/>
    public GroupObject Target { get; }
    /// <inheritdoc/>
    public string Id { get; }
    /// <summary>
    /// The underlying group homomorphism on boxed elements (unchecked).
    /// </summary>
    public Func<object, object> Homomorphism { get; }

    /// <summary>
    /// Creates a group homomorphism arrow between two group objects (no verification; see <see cref="Create{TSource, TTarget}"/>).
    /// </summary>
    public GroupMorphism(string id, GroupObject source, GroupObject target, Func<object, object> homomorphism)
    {
        Id = id;
        Source = source;
        Target = target;
        Homomorphism = homomorphism;
    }

    /// <summary>
    /// A typed homomorphism $\varphi: G \to H$, verified when both objects carry their structure (<see cref="GroupObject.Of{T}"/>):
    /// the element types must match, $\varphi(e_G) = e_H$, $\varphi(G) \subseteq H$ and, for $|G| \le 300$,
    /// $\varphi(ab) = \varphi(a)\varphi(b)$ for all pairs.
    /// </summary>
    /// <exception cref="ArgumentException">A type does not match or a check fails.</exception>
    public static GroupMorphism Create<TSource, TTarget>(string id, GroupObject source, GroupObject target, Func<TSource, TTarget> map)
        where TSource : notnull where TTarget : notnull
    {
        if (!typeof(TSource).IsAssignableTo(source.ElementType) || !typeof(TTarget).IsAssignableTo(target.ElementType))
        {
            throw new ArgumentException($"{id}: the function types do not match the element types of {source.Name} and {target.Name}.");
        }

        var morphism = new GroupMorphism(id, source, target, x => map((TSource)x));
        if (source.IdentityElement is { } e && target.IdentityElement is { } f && !Equals(morphism.Homomorphism(e), f))
        {
            throw new ArgumentException($"{id} does not map the identity to the identity.");
        }

        if (source.Elements is { } elements)
        {
            foreach (var a in elements)
            {
                if (!target.Contains(morphism.Homomorphism(a)))
                {
                    throw new ArgumentException($"{id} maps {a} outside {target.Name}.");
                }
            }

            if (elements.Count <= 300 && source.Operation is { } op && target.Operation is { } opH)
            {
                foreach (var a in elements)
                {
                    foreach (var b in elements)
                    {
                        if (!Equals(morphism.Homomorphism(op(a, b)), opH(morphism.Homomorphism(a), morphism.Homomorphism(b))))
                        {
                            throw new ArgumentException($"{id} is not a homomorphism: φ({a}·{b}) ≠ φ({a})·φ({b}).");
                        }
                    }
                }
            }
        }
        return morphism;
    }

    /// <summary>$\varphi(x)$, checking that $x \in G$ and $\varphi(x) \in H$.</summary>
    public object Apply(object element)
    {
        if (!Source.Contains(element))
        {
            throw new ArgumentException($"{element} is not in {Source.Name}.", nameof(element));
        }

        var value = Homomorphism(element);
        if (!Target.Contains(value))
        {
            throw new InvalidOperationException($"{Id} maps {element} outside {Target.Name}.");
        }

        return value;
    }
}

/// <summary>
/// Vector space as an object in the category Vect.
/// </summary>
public class VectorSpaceObject : IObject
{
    /// <inheritdoc/>
    public string Id { get; }
    /// <inheritdoc/>
    public string Name { get; }
    /// <summary>
    /// The dimension of the vector space.
    /// </summary>
    public int Dimension { get; }

    /// <summary>
    /// Creates a vector space object with the given id, name and dimension.
    /// </summary>
    public VectorSpaceObject(string id, string name, int dimension)
    {
        Id = id;
        Name = name;
        Dimension = dimension;
    }
}

/// <summary>
/// Linear map as a morphism in the category Vect. Maps created with <see cref="FromMatrix"/> between coordinate spaces
/// $\mathbb{Q}^m \to \mathbb{Q}^n$ carry their $n \times m$ matrix and act on <c>Rational[]</c> vectors.
/// </summary>
public class LinearMapMorphism : IArrow<VectorSpaceObject, VectorSpaceObject>
{
    /// <inheritdoc/>
    public VectorSpaceObject Source { get; }
    /// <inheritdoc/>
    public VectorSpaceObject Target { get; }
    /// <inheritdoc/>
    public string Id { get; }
    /// <summary>
    /// The underlying linear map on boxed vectors.
    /// </summary>
    public Func<object, object> LinearMap { get; }

    /// <summary>The matrix of the map ($\dim$ target rows, $\dim$ source columns), or <c>null</c> for a function-only arrow.</summary>
    public Matrix<Rational>? Matrix { get; private init; }

    /// <summary>
    /// Creates a linear map arrow between two vector space objects.
    /// </summary>
    public LinearMapMorphism(string id, VectorSpaceObject source, VectorSpaceObject target, Func<object, object> linearMap)
    {
        Id = id;
        Source = source;
        Target = target;
        LinearMap = linearMap;
    }

    /// <summary>The map $x \mapsto Ax$ given by its matrix $A$.</summary>
    /// <exception cref="ArgumentException">$A$ is not $\dim(\text{target}) \times \dim(\text{source})$.</exception>
    public static LinearMapMorphism FromMatrix(string id, VectorSpaceObject source, VectorSpaceObject target, Matrix<Rational> matrix)
    {
        if (matrix.Rows != target.Dimension || matrix.Columns != source.Dimension)
        {
            throw new ArgumentException($"{id}: a map {source.Name} → {target.Name} needs a {target.Dimension}×{source.Dimension} matrix.", nameof(matrix));
        }

        return new LinearMapMorphism(id, source, target, x => Multiply(matrix, (Rational[])x)) { Matrix = matrix };
    }

    /// <summary>$Ax$ for a coordinate vector $x$ of the source.</summary>
    public Rational[] Apply(params Rational[] vector)
    {
        if (vector.Length != Source.Dimension)
        {
            throw new ArgumentException($"Expected {Source.Dimension} coordinates.", nameof(vector));
        }

        return (Rational[])LinearMap(vector);
    }

    private static Rational[] Multiply(Matrix<Rational> a, Rational[] x)
    {
        var y = new Rational[a.Rows];
        for (int i = 0; i < a.Rows; i++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < a.Columns; j++)
            {
                sum += a[i, j] * x[j];
            }

            y[i] = sum;
        }
        return y;
    }

    /// <summary>Equality of the matrices (both arrows must have one), else of the identifiers.</summary>
    public static bool SameMap(LinearMapMorphism f, LinearMapMorphism g)
        => f.Source.Id == g.Source.Id && f.Target.Id == g.Target.Id
           && (f.Matrix is { } a && g.Matrix is { } b ? a.Equals(b) : f.Id == g.Id);
}

/// <summary>
/// Products and coproducts in the category <b>Set</b> (functions on boxed values): $A \times B$ consists of the pairs
/// <c>(a, b)</c> (as a value tuple <c>(object, object)</c>), $A + B$ of the tagged values <c>(0, a)</c> and <c>(1, b)</c>.
/// </summary>
public static class SetConstructions
{
    /// <summary>The product $A \times B$ with projections $\pi_1(a,b) = a$, $\pi_2(a,b) = b$ and pairing $\langle f_1,f_2\rangle(x) = (f_1(x), f_2(x))$.</summary>
    public static Product<SetObject, SetMorphism> Product(SetObject a, SetObject b)
    {
        var p = new SetObject($"{a.Id}×{b.Id}", $"{a.Name} × {b.Name}", typeof((object, object)));
        var pi1 = new SetMorphism("π1", p, a, x => (((object, object))x).Item1);
        var pi2 = new SetMorphism("π2", p, b, x => (((object, object))x).Item2);
        return new Product<SetObject, SetMorphism>(p, a, b, pi1, pi2,
            (x, f1, f2) => new SetMorphism($"⟨{f1.Id},{f2.Id}⟩", x, p, v => (f1.Function(v), f2.Function(v))));
    }

    /// <summary>The coproduct (disjoint union) $A + B$ with injections $\iota_1(a) = (0,a)$, $\iota_2(b) = (1,b)$ and copairing by cases.</summary>
    public static Coproduct<SetObject, SetMorphism> Coproduct(SetObject a, SetObject b)
    {
        var c = new SetObject($"{a.Id}+{b.Id}", $"{a.Name} + {b.Name}", typeof((int, object)));
        var i1 = new SetMorphism("ι1", a, c, x => (0, x));
        var i2 = new SetMorphism("ι2", b, c, x => (1, x));
        return new Coproduct<SetObject, SetMorphism>(c, a, b, i1, i2,
            (y, g1, g2) => new SetMorphism($"[{g1.Id},{g2.Id}]", c, y, v =>
            {
                var (tag, value) = ((int, object))v;
                return tag == 0 ? g1.Function(value) : g2.Function(value);
            }));
    }

    /// <summary>
    /// The pushout of $f: C \to A$ and $g: C \to B$ between finite sets: the disjoint union $A + B$ with $f(c)$ and $g(c)$ identified
    /// for every $c$. An element of $Q$ is a representative $(0, a)$ or $(1, b)$ of its class.
    /// </summary>
    /// <exception cref="ArgumentException">$f$ and $g$ have different sources, or one of the sets is not enumerated.</exception>
    public static Pushout<SetObject, SetMorphism> Pushout(SetMorphism f, SetMorphism g)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        if (f.Source.Id != g.Source.Id)
        {
            throw new ArgumentException("f and g must have the same source.", nameof(g));
        }
        SetObject a = f.Target, b = g.Target;
        var shared = ElementsOf(f.Source);

        var parent = new Dictionary<(int, object), (int, object)>();
        foreach (var x in ElementsOf(a))
        {
            parent[(0, x)] = (0, x);
        }
        foreach (var x in ElementsOf(b))
        {
            parent[(1, x)] = (1, x);
        }
        // iterative: a chain of identifications can be as long as the sets are large
        (int, object) Root((int, object) x)
        {
            var root = x;
            while (!parent[root].Equals(root))
            {
                root = parent[root];
            }
            while (!x.Equals(root))
            {
                var next = parent[x];
                parent[x] = root;
                x = next;
            }
            return root;
        }
        foreach (var c in shared)
        {
            parent[Root((1, g.Apply(c)))] = Root((0, f.Apply(c)));
        }

        var classes = parent.Keys.ToList().Select(Root).Distinct().ToList();
        var q = SetObject.Finite($"{a.Id}⊔{b.Id}", $"{a.Name} ⊔ {b.Name}", classes);
        var i1 = new SetMorphism("i1", a, q, x => Root((0, x)));
        var i2 = new SetMorphism("i2", b, q, x => Root((1, x)));
        return new Pushout<SetObject, SetMorphism>(q, i1, i2, (y, h1, h2) =>
        {
            if (shared.Any(c => !Equals(h1.Apply(f.Apply(c)), h2.Apply(g.Apply(c)))))
            {
                throw new ArgumentException("h1 ∘ f and h2 ∘ g differ, so there is no induced map.");
            }
            return new SetMorphism($"[{h1.Id},{h2.Id}]", q, y, v =>
            {
                var (tag, value) = ((int, object))v;
                return tag == 0 ? h1.Function(value) : h2.Function(value);
            });
        });
    }

    /// <summary>
    /// The limit of a finite diagram of finite sets: all families $(x_i) \in \prod_i D_i$ with $f(x_i) = x_j$ for every morphism
    /// $f: D_i \to D_j$ of the diagram, found by backtracking. Without morphisms this is the product; without objects, a one-element set.
    /// </summary>
    /// <param name="objects">The sets $D_i$, with distinct ids.</param>
    /// <param name="morphisms">Functions between these sets.</param>
    /// <exception cref="ArgumentException">A set is not enumerated, or a morphism does not join two of the objects.</exception>
    public static Limit<SetObject, SetMorphism> Limit(IReadOnlyList<SetObject> objects, params IReadOnlyList<SetMorphism> morphisms)
    {
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(morphisms);
        int IndexOf(SetObject o)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i].Id == o.Id)
                {
                    return i;
                }
            }
            throw new ArgumentException($"{o.Name} is not an object of the diagram.", nameof(morphisms));
        }

        var elements = objects.Select(ElementsOf).ToArray();
        var arrows = morphisms.Select(m => (Map: m, From: IndexOf(m.Source), To: IndexOf(m.Target))).ToList();
        var families = new List<CompatibleFamily>();
        var current = new object[objects.Count];
        void Extend(int k)
        {
            if (k == current.Length)
            {
                families.Add(new CompatibleFamily(current));
                return;
            }
            foreach (var x in elements[k])
            {
                current[k] = x;
                // every morphism is checked as soon as both of its ends are chosen
                if (arrows.All(a => Math.Max(a.From, a.To) != k || Equals(a.Map.Apply(current[a.From]), current[a.To])))
                {
                    Extend(k + 1);
                }
            }
        }
        Extend(0);

        var limit = SetObject.Finite("lim", "limit", families);
        var projections = objects.Select((o, i) => new SetMorphism($"p{i + 1}", limit, o, v => ((CompatibleFamily)v)[i]));
        return new Limit<SetObject, SetMorphism>(limit, projections, (x, cone) =>
        {
            if (ElementsOf(x).Any(v => arrows.Any(a => !Equals(a.Map.Apply(cone[a.From].Apply(v)), cone[a.To].Apply(v)))))
            {
                throw new ArgumentException("The morphisms do not commute with the diagram, so they are no cone and there is no induced map.");
            }
            return new SetMorphism("u", x, limit, v => new CompatibleFamily([.. cone.Select(h => h.Function(v))]));
        });
    }

    private static IReadOnlyList<object> ElementsOf(SetObject set)
        => set.Elements ?? throw new ArgumentException($"{set.Name} is not a finite set with listed elements.", nameof(set));
}
