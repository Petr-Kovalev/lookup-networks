using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Tests.Circuits;

[TestClass]
internal sealed class LogicCircuitTests
{
    [TestMethod, CombinatorialData]
    internal void Combine_FoldsConstantsAndEqualSignals(
        [CombinatorialValues(LogicOperation.And, LogicOperation.AndNot, LogicOperation.Or, LogicOperation.Xor)] LogicOperation operation)
    {
        var circuit = new LogicCircuit();
        var (first, second) = (circuit.GetInput(0), circuit.GetInput(1));
        ulong[] inputs = [0b0011, 0b0101];
        LogicSignal[] signals = [LogicSignal.False, LogicSignal.True, first, !first, second, !second];
        foreach (var left in signals)
        {
            foreach (var right in signals)
            {
                var output = circuit.Combine(operation, left, right);

                var values = CircuitSimulator.Compute(circuit, [left, right, output], inputs);
                Assert.AreEqual(Combine(operation, values[0], values[1]), values[2]);
                Assert.AreEqual(!left.IsConstant && !right.IsConstant && left.Node != right.Node, output.Node > second.Node);
            }
        }
    }

    [TestMethod]
    internal void Combine_ReturnsTheSameSignalForTheSameOperation()
    {
        var circuit = new LogicCircuit();
        var (first, second) = (circuit.GetInput(0), circuit.GetInput(1));

        Assert.AreEqual(circuit.And(second, first), circuit.And(first, second));
        Assert.AreEqual(!circuit.And(first, second), circuit.Or(!first, !second));
        Assert.AreEqual(!circuit.Xor(first, second), circuit.Xor(!first, second));
    }

    [TestMethod]
    internal void FindNeededNodes_LeavesOutWhatNoOutputReads()
    {
        var circuit = new LogicCircuit();
        var (first, second, third) = (circuit.GetInput(0), circuit.GetInput(1), circuit.GetInput(2));
        _ = circuit.Or(second, third);
        var output = circuit.And(first, second);

        Assert.AreSequenceEqual([first.Node, second.Node, output.Node], circuit.FindNeededNodes([!output, LogicSignal.True]));
    }

    [TestMethod]
    internal void Import_ReplacesTheInputs()
    {
        var source = new LogicCircuit();
        var output = source.Xor(source.GetInput(0), source.GetInput(1));
        var circuit = new LogicCircuit();
        var (first, second) = (circuit.GetInput(0), circuit.GetInput(1));

        var importedOutputs = circuit.Import(source, [!output, LogicSignal.True], [!second, first]);

        Assert.AreSequenceEqual([circuit.Xor(first, second), LogicSignal.True], importedOutputs);
    }

    private static ulong Combine(LogicOperation operation, ulong first, ulong second)
    {
        return operation switch
        {
            LogicOperation.And => first & second,
            LogicOperation.AndNot => first & ~second,
            LogicOperation.Or => first | second,
            _ => first ^ second
        };
    }
}
