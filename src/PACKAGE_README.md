# AxiomSharp

Exact symbolic mathematics for .NET 10 and .NET 11: rational and arbitrary-precision arithmetic,
immutable expression trees, and engineering mathematics
(logic and sets to transforms and statistics).

This package is one module of the AxiomSharp framework. Modules depend only on the modules they
build on (almost all on `AxiomSharp.Core`), so you can install just what you need, or the
`AxiomSharp` meta-package to get every module at once.

```bash
dotnet add package AxiomSharp.Core --prerelease
dotnet add package AxiomSharp --prerelease       # all modules
```

* Documentation and API reference: https://theolymp.github.io/AxiomSharp/
* Try it in the browser: https://theolymp.github.io/AxiomSharp/playground/
* Package list and installation: https://theolymp.github.io/AxiomSharp/articles/installation.html
* Changelog: https://github.com/theolymp/AxiomSharp/blob/main/CHANGELOG.md
* Source: https://github.com/theolymp/AxiomSharp
* Status: alpha - the API may still change before 1.0.
* License: Business Source License 1.1 (each version becomes MIT four years after its publication). Free for
  development and testing, and in production for individuals, education, research, non-profits, open-source projects
  and organizations with an annual revenue below USD 1,000,000; other production use needs a commercial license
  (see `COMMERCIAL.md` in the repository, contact info@theolymp.net).
