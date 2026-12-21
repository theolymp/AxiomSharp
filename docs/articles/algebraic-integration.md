# Integrating algebraic functions

The Risch integrator decides $\int f\,dx$ for an integrand $f$ built from $x$, logarithms, exponentials and tangents (the
transcendental case) and, since algebraic functions also occur, for $f \in K(x, y)$ with $y$ algebraic over $K(x)$. The
answer is an elementary antiderivative, or a proof that none exists, or `Undecided` when the case lies outside what is
proved. $K$ is $\mathbb{Q}$, or $\mathbb{Q}$ with letters for the genus 0 case. This page describes the algebraic part;
the examples are in [Calculus](../modules/calculus.md#algebraic-integrands-of-genus-0).

## Representation

An element of the function field is $a(x) + b(x)\,y$ with $a, b \in K(x)$ for $y^2 = q(x)$, and $\sum_{i<n} a_i(x)\,y^i$
for $y^n = r(x)$. The derivative uses $y' = \frac{q'}{2y}$, and inverses go through the norm.

## Genus 0

The curves $y^2 = ax^2 + bx + c$ and $y^n = \frac{ax+b}{cx+d}$ are rational. A parametrisation $x = X(t)$, $y = Y(t)$ turns
$f\,dx$ into a rational differential, which the transcendental algorithm integrates; substituting $t = T(x, y)$ back gives
the answer. The integral is always elementary. The parametrisation of the conic needs a point over $K$: a square leading
coefficient, a square constant term or a rational root. Without a point, an exact Hermite-like reduction of
$\int\frac{G}{\sqrt q}$ with simple poles on rational linear factors still applies.

## Curves of genus 1 and above: $y^2 = P(x)$, $\deg P \in \{3,\dots,6\}$

The differential is decomposed as $f\,dx = dg + \sum_i c_i\,\frac{du_i}{u_i} + \omega$ with $g, u_i \in K(x, y)$:

1. **Hermite reduction on the curve** lowers the pole orders at finite places and at infinity until only simple poles
   remain; the exact part $g$ comes from a linear system and is verified by differentiation.
2. **Residues** at the simple poles are collected into a divisor $D = \sum c_i P_i$.
3. **Logarithmic part.** The remainder with residue divisor $D$ equals $\frac{c}{m}\frac{du}{u}$ exactly when a multiple
   $mD$ is principal, that is when the class of $D$ in the Jacobian is torsion. The order $m$ is bounded by the orders of
   the Jacobian over finite fields $\mathbb{F}_p$ of good reduction, and $u$ with $\operatorname{div} u = mD$ is
   constructed by linear algebra (Riemann-Roch).
4. If no torsion order exists, or a remainder without residues is left, the integral is **not elementary** (a
   differential of the first or second kind that is not exact, or a third kind with a non-torsion divisor).

For example $\int\frac{dx}{\sqrt{x^3+1}}$ and $\int\frac{x\,dx}{\sqrt{x^3+1}}$ are not elementary, and
$\int\frac{dx}{x\sqrt{x^5+1}}$ is elementary because the divisor has order 5. Elliptic integrals that are proved
non-elementary are then tried against the Legendre forms $F$, $E$ and $\Pi$.

## Checking results

Every result is differentiated and compared with the integrand at three or more rational points of the real domain
(relative tolerance $10^{-10}$). Proofs of non-elementarity are claimed only where the argument above is complete.

## Limitations

* Poles over irrational points or with irrational ordinate (residues in number fields, Galois-conjugate divisors,
  residues spanning more than one dimension over $\mathbb{Q}$) are `Undecided`.
* A sextic with a non-square leading coefficient and a residue at infinity is `Undecided`; so are torsion searches beyond
  the unknown cap (a Mumford representation with Cantor addition would search further).
* Several different radicals, $y^n = r(x)$ of higher genus, and algebraic functions mixed with towers of more than one
  logarithm or exponential need integral bases at every place and are not implemented.
* Conics without a rational point and with an irreducible pole, and coefficients with letters above genus 0, are
  `Undecided`.
* Antiderivatives that are special functions (elliptic integrals as results) are given only through the Legendre tables.

See also: [Calculus](../modules/calculus.md), [Solving problems](solving.md).
