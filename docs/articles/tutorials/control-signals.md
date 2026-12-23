# Tutorial: control and signals

A feedback loop in continuous time and a filter in discrete time. Add the namespaces
`AxiomSharp.Core.Expressions`, `AxiomSharp.Core.NumberSystems`, `AxiomSharp.Control` and
`AxiomSharp.SignalProcessing`.

## A feedback loop

A transfer function is built from an expression in $s$. `Feedback()` closes the loop with unit negative feedback,

$$
T(s) = \frac{G(s)}{1 + G(s)} ,
$$

and the result tells you whether it is stable, where its poles are and how it answers a unit step.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#Loop)]

## Sequences and filters

A `Sequence` is a finite signal, and `*` is convolution. A `DigitalFilter` is given by the coefficients of the input and
of the output side. All numbers stay exact, also in the discrete Fourier transform.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#Signals)]

## Where next

See the modules [Control](../../modules/control.md) (Routh, state space, frequency response) and
[Signal Processing](../../modules/signal-processing.md) (filter design, FFT, wavelets).
