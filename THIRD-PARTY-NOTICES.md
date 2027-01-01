# Third-party notices

AxiomSharp is licensed under the [Business Source License 1.1](LICENSE). It contains no source code of other projects. It uses the packages below; they are downloaded from
NuGet or npm and keep their own licences.

## Needed by the published packages

| Package | Used by | Licence | Copyright |
|---|---|---|---|
| System.Numerics.Tensors | numerical modules | MIT | Microsoft Corporation |
| SkiaSharp (contains Skia, BSD-3-Clause, Google) | AxiomSharp.Visualization | MIT | Microsoft Corporation |
| System.Drawing.Common | AxiomSharp.Visualization | MIT | Microsoft Corporation |

## Only for the build, the tests, the samples and the documentation

| Package | Licence | Copyright |
|---|---|---|
| Microsoft.CodeAnalysis.*, Microsoft.SourceLink.GitHub, Microsoft.NET.Test.Sdk, System.CommandLine | MIT | Microsoft Corporation |
| SkiaSharp.NativeAssets.Linux.NoDependencies | MIT | Microsoft Corporation |
| xunit, xunit.runner.visualstudio | Apache-2.0 | .NET Foundation |
| FluentAssertions 7 | Apache-2.0 | Dennis Doomen |
| FsCheck, FsCheck.Xunit | BSD-3-Clause | Kurt Schelfthout |
| coverlet.collector | MIT | coverlet contributors |
| BenchmarkDotNet | MIT | .NET Foundation and contributors |
| Spectre.Console | MIT | Patrik Svensson, Phil Scott, Nils Andresen |
| docfx | MIT | .NET Foundation and contributors |
| KaTeX | MIT | Khan Academy and other contributors |

The documentation site built with docfx includes scripts of its template, among them MathJax (Apache-2.0) and Bootstrap (MIT), with their licence notes.

## Published methods

Algorithms are implemented from their published descriptions. The documentation names the authors at the algorithm. Numerical constants of published approximations are used for
the gamma function (Lanczos 1964, coefficients by Godfrey 2001) and the Shapiro-Wilk test (Royston 1992, 1995).

## Data in the published packages

AxiomSharp.Earth holds one parameter set of the EPSG Geodetic Parameter Dataset (transformation 1776, owner IOGP); the
[notice of the package](src/AxiomSharp.Earth/THIRD-PARTY-NOTICES.md) says on what terms.
