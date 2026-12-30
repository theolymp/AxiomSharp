# Writing Documentation

The site is built with [DocFX](https://dotnet.github.io/docfx/) from two sources:

* **Articles** in `docs/` (Markdown, this page included) and one page per module in `docs/modules/`.
* **API reference** generated from the `///` XML documentation comments of all `src/` projects.

Five checks keep it correct; CI runs all of them:

| Check | Command | Fails on |
|---|---|---|
| LaTeX | `node tools/docs/check-latex.mjs` | any formula the KaTeX parser rejects (Markdown and `///` comments) |
| Samples | `dotnet test tests/AxiomSharp.Docs.Tests` | a sample that does not compile or whose asserted result is wrong, a LaTeX formula out of sync with its Typst source |
| Site | `dotnet docfx docfx.json --warningsAsErrors` | broken links, invalid `cref`s, malformed XML comments |
| Anchors | `node tools/docs/check-anchors.mjs` (after the site build) | a `page.md#heading` link whose heading does not exist |
| Abbreviations | `node tools/docs/check-abbreviations.mjs` | an abbreviation used three times or more without an entry in the list |

Build and preview locally:

```bash
dotnet tool restore
(cd tools/docs && npm ci)            # KaTeX for the LaTeX check
dotnet build -c Release
dotnet docfx docfx.json --serve      # http://localhost:8080
```

## Abbreviations

Hovering over an abbreviation, tapping it or reaching it with the keyboard shows what it stands for: ODE, FFT and SVD in the
text, and also type names such as `SvdResult`. All meanings are in `docs/template/public/abbreviations.json`. Write the
abbreviation as usual and add an entry when it is new. Where an abbreviation means something else than its entry says, write
`<abbr data-full="...">` around it.

## Mathematics

Formulas are written in LaTeX, or in Typst with generated LaTeX (see [Writing formulas in Typst](#writing-formulas-in-typst)). The site renders them with MathJax (built into the DocFX modern template);
the build validates them with [KaTeX](https://katex.org/docs/supported.html), which supports a strict subset
of MathJax – so only use commands KaTeX knows (no `\usepackage`, no `align` environment: use `aligned`).
Anything that passes the check renders on the site.

* Inline: `$e^{i\pi} + 1 = 0$` → $e^{i\pi} + 1 = 0$
* Display: `$$` on its own lines:

```markdown
$$
\int_a^b f(x)\,dx = F(b) - F(a)
$$
```

$$
\int_a^b f(x)\,dx = F(b) - F(a)
$$

Conventions:

* Use standard notation and explain every symbol the first time it appears. Do not cite or refer to
  external books; the documentation is self-contained.
* Functions upright: `\sin`, `\ln`, `\exp`, `\operatorname{Var}`; differentials with a thin space: `\,dx`.
* Sets: `\mathbb{N}, \mathbb{Z}, \mathbb{Q}, \mathbb{R}, \mathbb{C}`; vectors bold: `\mathbf{v}`.
* A literal dollar sign is written `\$`.

### LaTeX and Typst side by side

Typst math is shorter than LaTeX: no backslashes, parentheses instead of braces, symbol names and shorthands
instead of control words. The library writes and reads both (`ToLatex()`, `ToTypst()`, `LatexReader`, `TypstReader`),
and the table below lists the constructs used in these pages.

| Construct | LaTeX | Typst |
|---|---|---|
| Fraction | `\frac{a+1}{b}` | `(a+1)/b` or `frac(a+1, b)` |
| Power, index | `x^{2n}`, `a_{ij}` | `x^(2n)`, `a_(i j)` |
| Root | `\sqrt{x}`, `\sqrt[3]{x}` | `sqrt(x)`, `root(3, x)` |
| Binomial | `\binom{n}{k}` | `binom(n, k)` |
| Sum, product | `\sum_{k=1}^{n} k` | `sum_(k=1)^n k` |
| Integral | `\int_a^b f(x)\,dx` | `integral_a^b f(x) thin d x` |
| Limit | `\lim_{x \to 0}` | `lim_(x -> 0)` |
| Greek | `\alpha, \Omega` | `alpha, Omega` |
| Relations | `\le, \ge, \ne, \approx` | `<=, >=, !=, approx` |
| Arrows | `\to, \Rightarrow, \Leftrightarrow, \mapsto` | `->, =>, <=>, \|->` |
| Sets | `\in, \subseteq, \cup, \cap, \emptyset` | `in, subset.eq, union, sect, emptyset` |
| Number sets | `\mathbb{R}` | `RR` |
| Bold vector | `\mathbf{v}` | `bold(v)` |
| Accents | `\hat{x}, \bar{x}, \vec{v}` | `hat(x), macron(x), arrow(v)` |
| Operator name | `\operatorname{Var}(X)` | `op("Var")(X)` |
| Text | `\text{ if } x > 0` | `" if " x > 0` |
| Absolute value, norm | `\left\lvert x \right\rvert`, `\lVert v \rVert` | `abs(x)`, `norm(v)` |
| Matrix | `\begin{pmatrix} 1 & 2 \\ 3 & 4 \end{pmatrix}` | `mat(1, 2; 3, 4)` |
| Cases | `\begin{cases} x & x \ge 0 \\ -x & x < 0 \end{cases}` | `cases(x & x >= 0, -x & x < 0)` |
| Aligned lines | `\begin{aligned} a &= b \\ &= c \end{aligned}` | `a &= b \ &= c` |
| Spaces | `\, \; \quad` | `thin med quad` |

### Writing formulas in Typst

A formula may be written in Typst inside an HTML comment, followed by the LaTeX the page renders. Write only the
comment and run the docs tests with `AXIOM_UPDATE_DOCS=1`: the test `TypstFormulaSync` converts the Typst
(`TypstReader` → `ToLatex()`) and writes the LaTeX behind it. Without the variable the same test fails when a
LaTeX no longer matches its Typst source, so the two cannot drift apart. As in Typst, spaces inside the dollars
make a display formula:

```markdown
Inline: <!--typ $x^2 + y^2$-->$x^{2} + y^{2}$

<!--typ $ sum_(k=1)^n k = (n(n+1))/2 $-->
$$
\sum_{k = 1}^{n}k = \frac{n(n + 1)}{2}
$$
```

Example, rendered: <!--typ $x in RR, abs(x) <= 1$-->$x \in \mathbb{R}, |x| \le 1$.

The comment is invisible on GitHub and on the site, and the formula checks see only the generated LaTeX. A Typst
name the reader does not know fails the test with the name; use LaTeX directly for constructs outside the table above.

### Formulas in XML documentation comments

The same `$...$` / `$$...$$` syntax works inside `<summary>`, `<remarks>`, `<returns>` and `<param>`.
Because the comment is XML, escape `<`, `>` and `&`:

```csharp
/// <summary>
/// Sample variance $s^2 = \frac{1}{n-1}\sum_{i=1}^{n}(x_i - \bar{x})^2$.
/// </summary>
/// <remarks>
/// Defined for $n \ge 2$; prefer <c>\lt</c>/<c>\le</c> over a raw <c>&lt;</c>.
/// A matrix needs <c>&amp;amp;</c>: $\begin{pmatrix} a &amp; b \\ c &amp; d \end{pmatrix}$.
/// </remarks>
```

Display formulas in XML comments render inline-sized; put them in `<remarks>` and keep them short.

## Code samples

Never paste code into an article. Every sample lives in `tests/AxiomSharp.Docs.Tests/<Module>Examples.cs`
inside a `#region`, followed by assertions that prove the output shown in the text:

```csharp
[Fact]
public void ExactArithmetic()
{
    #region ExactArithmetic
    var sum = 1.Over(3) + 1.Over(6);   // 1/2
    #endregion

    Assert.Equal(new Rational(1, 2), sum);
}
```

The article includes the region:

```markdown
[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RationalExamples.cs#ExactArithmetic)]
```

### Show the short forms

Ease of use comes right after correctness. Whenever a sample spells something out (repeated declarations, fluent
chains, explicit constructors), show the short form next to it so readers learn that it exists. Examples: operators
instead of method chains (`!(p & q)` instead of `p.And(q).Not()`), `x.Is(2)` or `("x", 2)` instead of dictionaries,
implicit conversions (`x + 1` instead of `x + Expression.Constant(new Rational(1))`), and declaring several
variables at once. Both forms go into the region and both are asserted.

Rationals are written in their shortest exact form: plain `int`s where a `Rational` or `Expression` is expected
(`Rational r = 3;`, `Integrate(f, x, 0, 1)`), `1.Over(2)` for fractions and `(Rational)1 / 2` where a division reads
better. `new Rational(p, q)` appears only where the constructor itself is the topic (Core, "Writing rationals").
Never write `1 / 2` for a fraction: that is C# integer division (analyzer AXS0002).

## Module page structure

Each `docs/modules/<module>.md` follows the same outline:

1. **Title and one-paragraph overview**: what the module is for and which areas of mathematics it covers.
2. **Installation / namespaces**: the `using` lines needed.
3. **Concepts**: one section per main type or topic. Each states the mathematics (definitions, the formulas
   that are implemented, preconditions such as convergence or domain), then shows an included sample.
4. **Exact vs. approximate**: which results are exact `Rational`/symbolic and which go through `double`.
5. **Limitations and known issues**: honest list (unsupported cases, `NotSupportedException`s, open bugs
   with the skipped test that documents them).
6. **See also**: links to the API reference (`xref:` UIDs) and related modules.

## Feature index

Every feature must be findable. The [Feature Index](feature-index.md) lists each algorithm, method
family, solver, transform, distribution, test, decomposition and number type with a one-line description, a
link to the most specific heading of its module page and the main type or method. When a change adds or
renames a feature, it adds or updates its row in the same commit, next to the module page and
[Mathematical Scope](scope.md). Links to headings are checked by `node tools/docs/check-anchors.mjs`.
