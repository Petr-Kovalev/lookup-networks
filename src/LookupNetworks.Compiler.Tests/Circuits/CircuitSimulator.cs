using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Tests.Circuits;

// Computes 64 input combinations at once.
internal static class CircuitSimulator
{
    internal static ulong[] Compute(LogicCircuit circuit, LogicSignal[] outputs, ReadOnlySpan<ulong> inputs)
    {
        var values = new ulong[circuit.Nodes.Count];
        foreach (var (index, (operation, first, second)) in circuit.Nodes.Index())
        {
            values[index] = operation switch
            {
                LogicOperation.Input => inputs[first],
                LogicOperation.And => values[first] & values[second],
                LogicOperation.AndNot => values[first] & ~values[second],
                LogicOperation.Or => values[first] | values[second],
                LogicOperation.Xor => values[first] ^ values[second],
                _ => throw new ArgumentOutOfRangeException(nameof(circuit))
            };
        }

        return Array.ConvertAll(outputs, output => (output.IsConstant ? 0 : values[output.Node]) ^ (output.IsInverted ? ulong.MaxValue : 0));
    }
}
