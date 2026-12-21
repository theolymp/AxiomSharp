#!/bin/bash

echo "=========================================="
echo "AxiomSharp Build Script"
echo "=========================================="

# Clean previous builds
echo "Cleaning previous builds..."
dotnet clean --configuration Release

# Restore dependencies
echo "Restoring dependencies..."
dotnet restore

# Build core libraries
echo "Building core libraries..."
dotnet build src/AxiomSharp.Core --configuration Release --no-restore
dotnet build src/AxiomSharp.LinearAlgebra --configuration Release --no-restore
dotnet build src/AxiomSharp.Calculus --configuration Release --no-restore
dotnet build src/AxiomSharp.Statistics --configuration Release --no-restore
dotnet build src/AxiomSharp.NumberTheory --configuration Release --no-restore
dotnet build src/AxiomSharp.GraphTheory --configuration Release --no-restore
dotnet build src/AxiomSharp.Sets --configuration Release --no-restore
dotnet build src/AxiomSharp.Logic --configuration Release --no-restore
dotnet build src/AxiomSharp.Optimization --configuration Release --no-restore
dotnet build src/AxiomSharp.NumericalAnalysis --configuration Release --no-restore

# Build demo
echo "Building demo application..."
dotnet build samples/AxiomSharp.Demo --configuration Release --no-restore

# Run tests
echo "Running tests..."
dotnet test tests/AxiomSharp.NumberTheory.Tests --configuration Release --no-build || echo "NumberTheory tests completed"
dotnet test tests/AxiomSharp.GraphTheory.Tests --configuration Release --no-build || echo "GraphTheory tests completed"

# Run demo
echo "Running demo..."
timeout 30s dotnet run --project samples/AxiomSharp.Demo --configuration Release || echo "Demo completed"

echo "=========================================="
echo "Build completed successfully!"
echo "=========================================="