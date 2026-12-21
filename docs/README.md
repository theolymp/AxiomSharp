# AxiomSharp Documentation

Comprehensive documentation for the AxiomSharp Mathematical Framework - a powerful, high-performance library for symbolic mathematics, numerical computation, and mathematical visualization.

## 📚 Documentation Structure

### Getting Started
- **[Quick Start Guide](quick-start.md)** - Get up and running in 5 minutes
- **[Installation](installation.md)** - Installation instructions for all platforms
- **[Basic Concepts](basic-concepts.md)** - Core concepts and architecture overview
- **[First Examples](first-examples.md)** - Simple examples to get you started

### Core Features
- **[Expression System](core/expressions.md)** - Symbolic mathematical expressions
- **[Number Systems](core/number-systems.md)** - Rational, complex, and fixed-point arithmetic
- **[Set Theory](core/set-theory.md)** - Finite and infinite set operations
- **[Boolean Logic](core/boolean-logic.md)** - Propositional and predicate logic
- **[Simplification Engine](core/simplification.md)** - Algebraic simplification rules

### Advanced Mathematics
- **[Calculus](advanced/calculus.md)** - Differentiation, integration, and analysis
- **[Special Functions](advanced/special-functions.md)** - Gamma, Bessel, hypergeometric functions
- **[Linear Algebra](advanced/linear-algebra.md)** - Vectors, matrices, and transformations
- **[Number Theory](advanced/number-theory.md)** - Primes, modular arithmetic, cryptography
- **[Statistics](advanced/statistics.md)** - Descriptive statistics and distributions
- **[Graph Theory](advanced/graph-theory.md)** - Graph algorithms and analysis

### Visualization
- **[Plotting Engine](visualization/plotting.md)** - 2D and 3D mathematical plotting
- **[Expression Rendering](visualization/rendering.md)** - LaTeX, MathML, and SVG output
- **[Interactive Tools](visualization/interactive.md)** - Web-based interactive visualizations
- **[Export Formats](visualization/export.md)** - PNG, SVG, PDF, and HTML export

### Performance & Optimization
- **[Caching System](performance/caching.md)** - Expression and result caching
- **[Parallel Processing](performance/parallel.md)** - Multi-threaded computation
- **[Benchmarking](performance/benchmarking.md)** - Performance measurement and optimization
- **[Memory Management](performance/memory.md)** - Efficient memory usage patterns

### API Reference
- **[Core API](api/core/index.md)** - Core expression and number system APIs
- **[Calculus API](api/calculus/index.md)** - Differentiation and integration APIs
- **[Visualization API](api/visualization/index.md)** - Plotting and rendering APIs
- **[Statistics API](api/statistics/index.md)** - Statistical computation APIs
- **[Extension APIs](api/extensions/index.md)** - Extending AxiomSharp functionality

### Tutorials
- **[Building a Graphing Calculator](tutorials/graphing-calculator.md)** - Complete application tutorial
- **[Scientific Computing Workflow](tutorials/scientific-computing.md)** - Data analysis pipeline
- **[Mathematical Modeling](tutorials/mathematical-modeling.md)** - Real-world problem solving
- **[Custom Function Development](tutorials/custom-functions.md)** - Extending the framework

### Advanced Topics
- **[Architecture Overview](advanced-topics/architecture.md)** - Internal design and patterns
- **[Plugin Development](advanced-topics/plugins.md)** - Creating AxiomSharp extensions
- **[Performance Tuning](advanced-topics/performance-tuning.md)** - Optimization strategies
- **[Integration Patterns](advanced-topics/integration.md)** - Using AxiomSharp in applications

### Samples & Examples
- **[Console Applications](../samples/console/README.md)** - Command-line demonstrations
- **[Advanced Mathematics](../samples/advanced-math/README.md)** - Theoretical applications  
- **[Data Science](../samples/data-science/README.md)** - Applied mathematics and statistics
- **[Interactive Demos](../samples/interactive/README.md)** - Web-based demonstrations

## 🎯 Quick Navigation

### I want to...

**Get started quickly**: Read the [Quick Start Guide](quick-start.md)  
**Plot a function**: See [Plotting Engine](visualization/plotting.md)  
**Solve equations**: Check [Expression System](core/expressions.md)  
**Do calculus**: Explore [Calculus](advanced/calculus.md)  
**Work with statistics**: Visit [Statistics](advanced/statistics.md)  
**Optimize performance**: Read [Performance Guide](performance/caching.md)  
**Build an application**: Follow [Application Tutorial](tutorials/graphing-calculator.md)  
**Extend the framework**: See [Plugin Development](advanced-topics/plugins.md)  

### By Use Case

**Education & Learning**
- Interactive mathematical visualization
- Step-by-step problem solving
- Educational game development
- Mathematical concept demonstration

**Scientific Computing**
- Data analysis and modeling
- Numerical simulation
- Statistical computation
- Scientific visualization

**Engineering Applications**
- Control system analysis
- Signal processing
- Optimization problems
- Mathematical modeling

**Financial Mathematics**
- Quantitative analysis
- Risk modeling
- Portfolio optimization
- Option pricing

**Research & Development**
- Algorithm prototyping
- Mathematical experimentation
- Computational mathematics
- Academic research tools

## 📖 Documentation Standards

### Code Examples
All code examples in this documentation are:
- **Tested**: Verified to work with the current version
- **Complete**: Include necessary imports and setup
- **Explained**: Accompanied by clear explanations
- **Practical**: Based on real-world use cases

### Version Information
- **Current Version**: v1.0.0
- **Minimum .NET**: 8.0
- **Last Updated**: 2024
- **Compatibility**: Detailed in each section

### Contributing to Documentation
- **Format**: Markdown with code syntax highlighting
- **Structure**: Clear headings and logical organization  
- **Examples**: Working code with expected output
- **Cross-references**: Links between related topics

## 🔧 Documentation Tools

### Building Documentation
```bash
# Install DocFX
dotnet tool install -g docfx

# Generate API documentation
docfx docs/docfx.json --serve

# Build static site
docfx docs/docfx.json
```

### Local Development
```bash
# Serve documentation locally
cd docs
python -m http.server 8080

# Or using Node.js
npx serve .
```

## 📞 Getting Help

### Community Resources
- **GitHub Issues**: Bug reports and feature requests
- **Discussions**: General questions and community help
- **Stack Overflow**: Tag your questions with `axiom-sharp`
- **Documentation Issues**: Report problems in the docs

### Professional Support
- **Consulting**: Available for enterprise implementations
- **Training**: Workshops and customized training programs
- **Custom Development**: Specialized feature development

## 📄 License

This documentation is provided under the same license as the AxiomSharp framework (Business Source License 1.1, see `LICENSE` and `COMMERCIAL.md` in the repository).

---

**Happy Computing with AxiomSharp!** 🚀

*The power of mathematics at your fingertips*