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

## Sex linkage, pedigrees and counts

`XLinkedCross` crosses a gene on the X chromosome. `PedigreeAnalysis` gives exact probabilities of genotypes and traits in a
`Pedigree` given what is observed, by enumeration, for autosomal and X-linked genes. `Cross.ChiSquare` tests counted
offspring against a cross and `Cross.PunnettSvg` draws the square.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#Pedigrees)]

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

## Membranes and nerve cells

`MembranePotential.Nernst` gives the reversal potential of one `Ion`, `MembranePotential.Goldman` the voltage across a
membrane that lets several monovalent ions through (Goldman-Hodgkin-Katz):

$$E = \frac{RT}{F}\ln\frac{\sum P_+c_{out} + \sum P_-c_{in}}{\sum P_+c_{in} + \sum P_-c_{out}}$$

`LeakyNeuron` is the leaky integrate-and-fire cell $C\,\dot V = -(V - V_{rest})/R + I$. Under a constant current the
rheobase, the first spike, the interval and the rate are closed forms with logarithms, also with letters, which then come
with conditions. A current that does not reach the threshold is the answer `FiringStatus.Silent`. `Spikes` follows a
piecewise constant current.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Membrane)]

`FitzHughNagumo` is a `DynamicalSystem` for every current, and `Hopf()` gives the two currents at which the trace of the
Jacobian vanishes with a pair of imaginary eigenvalues. `HodgkinHuxley` is built from `GateRate` objects; the rate
$x/(1-e^{-x})$ takes its limit at $x = 0$, exactly and in the compiled right-hand side. `SquidAxonSample` holds values
measured on the squid giant axon (Hodgkin and Huxley 1952, shifted to a resting voltage of -65 mV): they are measurements,
not constants, and every one can be replaced with `with`. `NerveCable` gives length constant, time constant, input
resistance and the steady attenuation of infinite and finite cables with a sealed or clamped end.

For 10 µA/cm² over 100 ms the spike times of the adaptive integrator agree with a fixed-step Runge-Kutta run with a step
of 5 µs to better than 2 µs, and so do the runs with 10 µs and 5 µs.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/BiologyExamples.cs#Axon)]

## Limitations and known issues

- Pedigree analysis: one gene, Hardy-Weinberg founders, full penetrance; exact enumeration up to 2,000,000 genotype
  combinations. X-linked crosses cover one gene. Punnett squares up to 16 gametes per parent.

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
  exists for SIR and SEIR without births and deaths; the time of the peak has no closed form.

* Sequences: standard genetic code only, no ambiguity letters, no start codon search. Alignment is pairwise; time and memory
  grow with the product of the lengths.
* Heredity: autosomal genes; at most two linked genes per cross, not mixed with further independent ones; unknown parents
  are unrelated founders; the exact test enumerates at most a million tables.
* Populations: two alleles, constant size, no mutation or migration. `Chain()` has at most 200 copies. The exact Wright-Fisher
  fractions grow with about $M^2$ digits and the time much faster: with fitness $11/10$, 50 copies take about a second, 70 several
  seconds and 100 minutes, so populations above 70 need
  `digits`. Wright-Fisher has no letters except in the neutral fixation probability.

- Goldman-Hodgkin-Katz is offered for monovalent ions only.
- `LeakyNeuron.Spikes` takes numbers, not letters, and stops at 100000 spikes.
- `FitzHughNagumo.Hopf` does not decide whether a Hopf point is subcritical or supercritical.
- `HodgkinHuxley.Simulate` is numerical; there is no temperature factor, and rates below $|x| = 10^{-4}$ use a series.
- `NerveCable` is a passive uniform cylinder in the steady state: no branches, no synapses, no time course.

## See also

* [Statistics](statistics.md)
* [Feature index](../articles/feature-index.md#biology)
