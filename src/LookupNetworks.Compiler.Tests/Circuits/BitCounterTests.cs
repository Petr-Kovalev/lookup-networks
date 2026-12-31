using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Tests.Circuits;

[TestClass]
internal sealed class BitCounterTests
{
    [TestMethod, CombinatorialData]
    internal void Complete_GivesTheNumberOfSignalsThatAreOn([CombinatorialRange(from: 0, count: 21)] int signalCount)
    {
        AssertSums(Enumerable.Repeat(0, signalCount).ToArray());
    }

    [TestMethod]
    internal void Complete_WeighsSignalsByTheirExponent()
    {
        AssertSums([0, 3, 1, 1, 0, 2, 2, 2, 0, 5]);
    }

    [TestMethod]
    internal void Complete_SpendsFewerOperationsThanFullAdders()
    {
        const int signalCount = 1_000;
        var circuit = new LogicCircuit();
        var counter = new BitCounter(circuit);
        for (var input = 0; input < signalCount; input++)
        {
            counter.Add(circuit.GetInput(input));
        }

        var operationCount = circuit.FindNeededNodes(counter.Complete()).Length - signalCount;

        Assert.IsLessThan(4.55 * signalCount, operationCount);
    }

    private static void AssertSums(int[] exponents)
    {
        var random = new Random(1);
        var circuit = new LogicCircuit();
        var counter = new BitCounter(circuit);
        var inputs = exponents.Select(_ => (ulong)random.NextInt64(long.MinValue, long.MaxValue)).ToArray();
        foreach (var (input, exponent) in exponents.Index())
        {
            counter.Add(circuit.GetInput(input), exponent);
        }

        var digits = CircuitSimulator.Compute(circuit, counter.Complete(), inputs);
        for (var sample = 0; sample < 64; sample++)
        {
            var sum = digits.Index().Sum(digit => (int)((digit.Item >> sample) & 1) << digit.Index);
            Assert.AreEqual(inputs.Zip(exponents, (input, exponent) => (int)((input >> sample) & 1) << exponent).Sum(), sum);
        }
    }
}
