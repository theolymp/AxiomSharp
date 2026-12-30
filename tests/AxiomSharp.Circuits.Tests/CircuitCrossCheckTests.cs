using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Circuits.Tests;

// second routes for two-ports, state space and time responses: the s-domain solution and the circuit equations
public partial class CircuitTests
{
    // a two-port driven by 1 A into port 1 (port 2 open) gives the first column of Z, into port 2 the second
    private static Matrix DrivenZ(Circuit c)
    {
        var z = new Expression[2, 2];
        for (int k = 0; k < 2; k++)
        {
            var driven = c + new CurrentSource("I", "0", k == 0 ? "a" : "b", 1);
            var solution = driven.SolveLaplace();
            z[0, k] = solution.Voltage("a");
            z[1, k] = solution.Voltage("b");
        }

        return new Matrix(z);
    }

    private static Circuit[] ControlledTwoPorts() =>
    [
        // voltage-controlled current source with letters
        [
            new Resistor("Ri", "a", "0", R1), new VoltageControlledCurrentSource("G", "b", "0", "a", "0", Expression.Variable("g")),
            new Resistor("Ro", "b", "0", R2), new Capacitor("C", "a", "b", C),
        ],
        // current-controlled current source, controlled through a resistor, with a coupling resistor
        [
            new Resistor("Rb", "a", "e", R1), new Resistor("Re", "e", "0", 2),
            new CurrentControlledCurrentSource("F", "b", "e", "Rb", Expression.Variable("h")), new Resistor("Rc", "b", "0", R2),
            new Resistor("Rf", "a", "b", 7),
        ],
        // current-controlled voltage source and voltage-controlled voltage source
        [
            new Resistor("R1", "a", "m", R1), new Resistor("R2", "m", "0", 3), new VoltageControlledVoltageSource("E", "x", "0", "m", "0", 5),
            new Resistor("R3", "x", "b", R2), new CurrentControlledVoltageSource("H", "a", "y", "R3", Expression.Variable("r")),
            new Resistor("R4", "y", "0", 11), new Inductor("L", "b", "0", L),
        ],
    ];

    [Fact]
    public void TwoPortsWithControlledSourcesMatchTheDirectSolution()
    {
        foreach (var circuit in ControlledTwoPorts())
        {
            var two = circuit.TwoPort(("a", "0"), ("b", "0"));
            var z = DrivenZ(circuit);
            Same(z, two.Z());
            // the other sets are inverses and block conversions of Z
            Expression det = (z[0, 0] * z[1, 1]) - (z[0, 1] * z[1, 0]);
            Same(M(z[1, 1] / det, -z[0, 1] / det, -z[1, 0] / det, z[0, 0] / det), two.Y());
            Same(M(det / z[1, 1], z[0, 1] / z[1, 1], -z[1, 0] / z[1, 1], 1 / z[1, 1]), two.H());
            Same(M(z[0, 0] / z[1, 0], det / z[1, 0], 1 / z[1, 0], z[1, 1] / z[1, 0]), two.Abcd());
            Assert.False(two.IsReciprocal);
        }
    }

    [Fact]
    public void StateSpaceWithControlledSourcesMatchesTheTransferFunction()
    {
        Circuit[] circuits =
        [
            [
                Source(1), new Resistor("R", "in", "a", 2), new Capacitor("C1", "a", "0", 3),
                new VoltageControlledCurrentSource("G", "b", "0", "a", "0", 5), new Capacitor("C2", "b", "0", 7), new Resistor("Ro", "b", "0", 11),
                new Resistor("Rf", "a", "b", 13),
            ],
            [
                Source(1), new Resistor("R", "in", "a", 2), new Inductor("L", "a", "m", 3), new Resistor("Rm", "m", "0", 1),
                new CurrentControlledCurrentSource("F", "0", "b", "L", 4), new Capacitor("C", "b", "0", 5), new Resistor("Ro", "b", "0", 6),
            ],
            [
                Source(1), new Resistor("R", "in", "a", 2), new Capacitor("C", "a", "0", 3), new VoltageControlledVoltageSource("E", "x", "0", "a", "0", 4),
                new Resistor("R3", "x", "b", 5), new Inductor("L", "b", "y", 6), new CurrentControlledVoltageSource("H", "y", "0", "R", 7),
            ],
            // a capacitor loop together with a controlled source
            [
                Source(1), new Resistor("R", "in", "a", 1), new Capacitor("C1", "a", "0", 1), new Capacitor("C2", "a", "b", 2),
                new Capacitor("C3", "b", "0", 3), new VoltageControlledCurrentSource("G", "b", "0", "a", "0", 2), new Resistor("Rb", "b", "0", 4),
            ],
        ];
        foreach (var circuit in circuits)
        {
            var nodes = circuit.Elements.SelectMany(e => new[] { e.First, e.Second }).Where(n => !n.IsGround && n.Name != "in").Distinct().ToArray();
            var model = circuit.ToStateSpace(nodes).Model;
            foreach (var s0 in new Rational[] { new(1, 3), 2, 9 })
            {
                var solution = (circuit with { }).SolveLaplace();
                var a = model.A;
                var system = new Expression[a.Rows, a.Rows];
                for (int i = 0; i < a.Rows; i++)
                {
                    for (int j = 0; j < a.Rows; j++)
                    {
                        system[i, j] = Expression.Constant(i == j ? s0 : Rational.Zero) - a[i, j];
                    }
                }

                var x = new Matrix(system).Inverse.Multiply(model.B);
                for (int output = 0; output < nodes.Length; output++)
                {
                    Expression g = model.D[output, 0];
                    for (int i = 0; i < a.Rows; i++)
                    {
                        g += model.C[output, i] * x[i, 0];
                    }

                    // SolveLaplace reads the value 1 of the source as its transform, so the node voltage is H(s)
                    Same(solution.Voltage(nodes[output]).Substitute("s", Expression.Constant(s0)), g);
                }
            }
        }
    }

    private static Expression[] Waves() =>
    [
        3 * t, Expression.Exp(-2 * t), (t * t) - (4 * t) + 1, t * Expression.Exp(-t), 2 + (5 * t),
    ];

    // the response satisfies the node balance and both element laws for t > 0
    [Fact]
    public void TransientsForRampExponentialAndPolynomialSourcesSatisfyTheEquations()
    {
        foreach (var wave in Waves())
        {
            Circuit c =
            [
                Source(wave), new Resistor("R", "in", "a", 2), new Capacitor("C", "a", "0", 3) { InitialVoltage = 4 },
                new Inductor("L", "a", "b", 5) { InitialCurrent = 1 }, new Resistor("R2", "b", "0", 6),
                new VoltageControlledCurrentSource("G", "a", "0", "b", "0", new Rational(1, 7)),
            ];
            var response = c.SolveTransient(t);
            Expression va = response.Voltage("a"), vb = response.Voltage("b"), il = response.Current("L");
            Vanishes(((wave - va) / 2) - (3 * va.Differentiate(t)) - il - (vb / 7));
            Vanishes(va - vb - (5 * il.Differentiate(t)));
            Vanishes(il - (vb / 6));
            Same(4, response.InitialVoltage("a"));
            Same(1, response.InitialCurrent("L"));
        }
    }

    [Fact]
    public void TransientsWithLettersSatisfyTheEquations()
    {
        var r = Expression.Variable("r");
        foreach (var wave in Waves())
        {
            Circuit c = [Source(wave), new Resistor("R", "in", "a", R), new Capacitor("C", "a", "0", C) { InitialVoltage = r }];
            var response = c.SolveTransient(t);
            var cases = response.VoltageCases("a");
            foreach (var (rv, cv) in new[] { (new Rational(3), new Rational(5)), (new Rational(2, 7), new Rational(1, 3)) })
            {
                var v = cases.For(("R", rv), ("C", cv));
                var source = wave - v;
                Vanishes(((source / Expression.Constant(rv)) - (Expression.Constant(cv) * v.Differentiate(t))).Substitute("r", Expression.Constant(new Rational(9))));
                Same(9, v.Substitute("t", Q(0)).Substitute("r", Q(9)).Simplify());
            }

            Same(r, response.InitialVoltage("a"));
        }
    }

    // the source steps to its value at t = 0 across two capacitors in series (a loop) and into two inductors in series (a cut set)
    [Fact]
    public void TransientsWithLoopsAndCutSetsSatisfyTheEquations()
    {
        foreach (var wave in Waves())
        {
            Circuit loop =
            [
                Source(wave), new Capacitor("C1", "in", "a", 2), new Capacitor("C2", "a", "0", 3) { InitialVoltage = 1 },
                new Resistor("R", "a", "0", 4),
            ];
            var va = loop.SolveTransient(t).Voltage("a");
            Vanishes((2 * (wave - va).Differentiate(t)) - (3 * va.Differentiate(t)) - (va / 4));
            // charge at node a is kept at t = 0: 5 va(0+) = 2 u(0+) + 3
            Same(((2 * wave.Substitute("t", Q(0)).Simplify()) + 3) / 5, loop.SolveTransient(t).InitialVoltage("a"));

            Circuit cut =
            [
                new CurrentSource("I", "0", "a", wave), new Inductor("L1", "a", "b", 2), new Resistor("R", "a", "0", 4),
                new Inductor("L2", "b", "0", 3) { InitialCurrent = 1 }, new Resistor("R2", "b", "0", 5),
            ];
            var response = cut.SolveTransient(t);
            Expression v = response.Voltage("a"), w = response.Voltage("b"), i1 = response.Current("L1"), i2 = response.Current("L2");
            Vanishes(wave - (v / 4) - i1);
            Vanishes(v - w - (2 * i1.Differentiate(t)));
            Vanishes(w - (3 * i2.Differentiate(t)));
            Vanishes(i1 - i2 - (w / 5));
        }
    }
}
