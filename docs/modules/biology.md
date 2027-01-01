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
## Limitations and known issues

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
