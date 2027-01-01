# Biology

`AxiomSharp.Biology` treats sequences, heredity and small populations as exact mathematics. It ships the standard genetic code
and no measured data: no substitution matrices such as BLOSUM or PAM.

## Installation / namespaces

```bash
dotnet add package AxiomSharp.Biology
```

Namespace `AxiomSharp.Biology`.

## Sequences and alignment

`Dna`, `Rna` and `Protein` are sequences over typed alphabets; `Parse` reads the letter notation and names the position of an
invalid letter.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Sequences)]

`Alignment.Align` computes global, local and semi-global alignments with a three-state recurrence: a gap of length $k$ scores
$\text{open}+(k-1)\,\text{extend}$. The result holds the score, the number of optimal alignments, all of them (lazily) and the
table. Scores come from `Scoring.Simple`, `Scoring.Affine` or a `ScoreMatrix` of your own; gap scores must not be positive. A
local alignment, and the overlap of a semi-global one, begins and ends with a pair of letters and has no beginning or end of
score $\le0$. `EditDistance` works on any letters.

## Heredity

`Gene`, `Allele`, `GenePair` and `Parent` describe a cross; `Cross.Of` gives every genotype and phenotype with its exact
probability. Genes are matched by identity, so parents and queries may name them in any order. `gene.With(a, b, dominance)`
gives one pair of alleles its own dominance and returns a new gene; take the alleles from that one. `Parent.Linked` takes the recombination fraction of two genes on one chromosome pair, also as a letter: two
double heterozygotes in coupling give the double recessive with probability $(1-r)^2/4$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Heredity)]

`HardyWeinberg` goes from allele to genotype frequencies and back (counts, recessive share, heterozygote share) and has the
exact two-sided test for two or more alleles. `Pedigree` computes kinship and inbreeding coefficients and refuses cycles.

## Small populations

`Moran` and `WrightFisher` follow the number of copies of one of two alleles, with relative fitness $r$. Moran has sums for the
fixation probability $\sum_{k<i}r^{-k}/\sum_{k<N}r^{-k}$ and the expected time, valid at $r=1$ and for a letter $r$.
Wright-Fisher is $i/M$ when neutral ($M=2N$ copies in a diploid population) and solves the chain otherwise: exactly up to 70
copies, or with `digits` (absolute error below $10^{-d}$) up to 500.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Populations)]
## Epidemics and populations

A model is a set of `Compartment`s and `Flow`s between them: infections, transfers, births and deaths, each with a total rate
in the sizes of the compartments. Its equations are a `DynamicalSystem`, so fixed points, stability and compiled flows come
from [Dynamics](dynamics.md). `Reproduction()` gives $R_0$ as the spectral radius of the next-generation matrix $FV^{-1}$, exact
and with letters, and the threshold $1 - 1/R_0$ for herd immunity. The disease-free state is solved from the equations where
they fix it; a closed population needs the sizes, `Reproduction((s, n))`.

`Epidemic.Sir`, `Seir` and `Sis` are ready models in shares of the population, optionally with births and deaths at a common
rate $\mu$. Rates are frequencies: plain numbers mean 1/s, `Rates.Once(4.Days())` is one over a mean duration and
`Rates.Per(3, 4.Days())` three per that duration. The end of an epidemic solves
$s_\infty = s_0 e^{-R_0(s_0+i_0-s_\infty)}$, so

$$s_\infty = -\frac{W_0\left(-R_0 s_0 e^{-R_0(s_0+i_0)}\right)}{R_0},$$

and the largest share infectious at once is $i_0 + s_0 - (1+\ln(R_0 s_0))/R_0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Epidemics)]

`LogisticGrowth` solves for the size, the time, the rate, the capacity and the start. `PredatorPrey` is the Lotka-Volterra
system with its invariant $\delta x - \gamma\ln x + \beta y - \alpha\ln y$, checked by differentiating it along the flow.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Growth)]

## Enzyme kinetics

An `EnzymeMechanism` is a graph of `EnzymeState`s whose arrows are bindings of a `Ligand` (second order) or first-order
steps; a reversible step is two arrows. `SteadyState` applies the method of King and Altman: the share of state $i$ is
$D_i/\sum_j D_j$, where $D_i$ sums, over all spanning trees directed towards $i$, the product of the first-order rates. The
result is exact and keeps letters. A step marked with `Releasing` forms a product; its velocity is the flux through those
steps less the flux binding the product.

`MichaelisMentenLaw` is the rate law with competitive, uncompetitive or mixed inhibition,
$v = V s / (K_m (1 + i/K_{ic}) + s (1 + i/K_{iu}))$, solvable for every quantity. With a constant inhibitor the substrate
falls as

$$s(t) = \frac{a}{\alpha'} W_0\left(\frac{\alpha' s_0}{a} e^{(\alpha' s_0 - V t)/a}\right),\qquad
a = K_m \left(1 + \frac{i}{K_{ic}}\right),\quad \alpha' = 1 + \frac{i}{K_{iu}}.$$

Concentrations are quantities or numbers in mol/m³, times in s, velocities in mol/(m³·s), first-order constants in 1/s and
binding constants in m³/(mol·s) (`Rates.PerMolarSecond` converts from 1/(M·s)).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Enzymes)]

## Trees of descent

A `DistanceMatrix` holds exact distances between `Taxon` objects. `IsAdditive` is the four-point condition (some tree with
non-negative lengths gives these distances), `IsUltrametric` that of a tree with all leaves equally deep; `NonAdditive` and
`NonUltrametric` name the taxa that break it. `Upgma` and `NeighbourJoining` return the `DescentTree` with rational lengths,
the joins in order (also recorded as steps), whether ties occurred and whether the tree reproduces the matrix.

On a given tree `Fitch` counts the smallest number of changes (`FitchBySite` for aligned sequences), and `Sankoff` the
smallest total cost for any cost of each change. Trees are read and written in the Newick notation: `DescentTree.Parse` with
the taxa resolves the labels to your objects.

A `SubstitutionModel`, Jukes-Cantor or Kimura, gives the exact transition matrix $P(t) = e^{Qt}$, with letters. The distance
in substitutions per site is $-\tfrac34\ln(1-\tfrac43 p)$ from the share $p$ of differing sites, or
$-\tfrac12\ln(1-2P-Q)-\tfrac14\ln(1-2Q)$ from the shares of transitions and transversions. Shares that no number of
substitutions explains give the status `Saturated`. `Approximate` turns a distance into a rational number for a matrix.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Descent)]

## Limitations and known issues

* Trees: distance methods and parsimony on a given tree only; there is no search for the most parsimonious tree and no
  likelihood. A matrix has at most 200 taxa; ties are broken by the order of the taxa and reported. Neighbour joining can
  give negative lengths for distances that fit no tree. Newick labels of inner nodes and comments are dropped, lengths that
  are no finite decimals are written as `p/q`, which other programs do not read (use `ToNewick(places)`). Substitution
  models have equal base frequencies and one rate for all sites.

* Enzymes: at most 12 states and 200,000 candidate trees; only the steady state, not the approach to it, and the constants
  are not checked for detailed balance. The rate law and its time course are for one
  substrate and one inhibitor, whose concentration stays constant and which the product does not replace; tight binding and
  cooperativity are not covered. With letters, signs that cannot be decided are taken as given.

* Epidemics: well mixed populations, no age classes, no noise, no fitting to data; no case data is shipped. $R_0$ has a closed
  form when the new infections have rank one or when at most two infected compartments feed each other; otherwise it is not
  computed. With letters, independent strains that cannot be compared have no single `Value` (see `Blocks`). The final size
  exists for SIR and SEIR without births and deaths; the time of the peak has no closed form. `Verify` on a predator and prey
  with letters shows a vanishing rate but reports `Undecided`.

* Sequences: standard genetic code only, no ambiguity letters, no start codon search. Alignment is pairwise; time and memory
  grow with the product of the lengths.
* Heredity: autosomal genes; at most two linked genes per cross, not mixed with further independent ones; unknown parents
  are unrelated founders; the exact test enumerates at most a million tables.
* Populations: two alleles, constant size, no mutation or migration. `Chain()` has at most 200 copies. The exact Wright-Fisher
  fractions grow with about $M^2$ digits and the time much faster: with fitness $11/10$, 50 copies take about a second, 70 several
  seconds and 100 minutes, so populations above 70 need
  `digits`. Wright-Fisher has no letters except in the neutral fixation probability.

## See also

* [Statistics](statistics.md)
* [Feature index](../articles/feature-index.md#biology)
