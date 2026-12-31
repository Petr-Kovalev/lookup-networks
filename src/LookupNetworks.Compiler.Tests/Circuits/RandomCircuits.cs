using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Tests.Circuits;

internal static class RandomCircuits
{
    // The outputs include a constant and an input.
    internal static (LogicCircuit Circuit, LogicSignal[] Outputs) Create(int inputCount, int operationCount, int outputCount, Random random)
    {
        var circuit = new LogicCircuit();
        var signals = Enumerable.Range(0, inputCount).Select(circuit.GetInput).ToList();
        for (var operation = 0; operation < operationCount; operation++)
        {
            var (first, second) = (signals[random.Next(signals.Count)], signals[random.Next(signals.Count)]);
            signals.Add(circuit.Combine((LogicOperation)random.Next((int)LogicOperation.And, (int)LogicOperation.Xor + 1), first, !second));
        }

        var invertedSignals = random.GetItems(signals.ToArray(), outputCount - 2).Select(signal => !signal);
        return (circuit, [LogicSignal.True, circuit.GetInput(3), .. invertedSignals]);
    }
}
