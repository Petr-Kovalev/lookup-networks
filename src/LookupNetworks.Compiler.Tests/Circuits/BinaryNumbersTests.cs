using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Tests.Circuits;

[TestClass]
internal sealed class BinaryNumbersTests
{
    private const int SampleCount = 64;
    private const int DigitCount = 5;
    private const int NumberCount = 1 << DigitCount;

    [TestMethod, CombinatorialData]
    internal void Add_AddsTheConstant([CombinatorialValues(0, 1, 6, 37)] int constant)
    {
        var (circuit, numbers) = CreateNumbers(numberCount: 1);
        var values = CreateValues(numberCount: 1);

        var sum = BinaryNumbers.Add(circuit, numbers[0], constant);

        Assert.AreSequenceEqual(values.Select(sample => sample[0] + constant), Read(circuit, sum, values));
    }

    [TestMethod, CombinatorialData]
    internal void IsAtLeast_ComparesWithTheThreshold([CombinatorialRange(from: 1, count: NumberCount + 1)] int threshold)
    {
        var (circuit, numbers) = CreateNumbers(numberCount: 1);
        var values = CreateValues(numberCount: 1);

        var isAtLeast = BinaryNumbers.IsAtLeast(circuit, numbers[0], threshold);

        Assert.AreSequenceEqual(values.Select(sample => sample[0] >= threshold ? 1 : 0), Read(circuit, [isAtLeast], values));
    }

    [TestMethod]
    internal void SelectLargest_GivesTheKeyOfTheFirstLargestNumber()
    {
        int[] keys = [0, 2, 3, 7, 9];
        var (circuit, numbers) = CreateNumbers(keys.Length);
        var values = CreateValues(keys.Length);

        var key = BinaryNumbers.SelectLargest(circuit, keys, numbers);

        Assert.AreSequenceEqual(values.Select(sample => keys[sample.IndexOf(sample.Max())]), Read(circuit, key, values));
    }

    private static (LogicCircuit Circuit, LogicSignal[][] Numbers) CreateNumbers(int numberCount)
    {
        var circuit = new LogicCircuit();
        return (circuit, Enumerable.Range(0, numberCount * DigitCount).Select(circuit.GetInput).Chunk(DigitCount).ToArray());
    }

    // One value per number for each of 64 samples. Few different values make many of them equal.
    private static int[][] CreateValues(int numberCount)
    {
        var random = new Random(1);
        return Enumerable.Range(0, SampleCount)
            .Select(sample => Enumerable.Range(0, numberCount)
                .Select(_ => numberCount == 1 ? sample % NumberCount : random.Next(4) * 7)
                .ToArray())
            .ToArray();
    }

    private static int[] Read(LogicCircuit circuit, LogicSignal[] digits, int[][] values)
    {
        var inputs = new ulong[values[0].Length * DigitCount];
        foreach (var (sample, numbers) in values.Index())
        {
            foreach (var (input, _) in inputs.Index())
            {
                inputs[input] |= (ulong)((numbers[input / DigitCount] >> (input % DigitCount)) & 1) << sample;
            }
        }

        var results = CircuitSimulator.Compute(circuit, digits, inputs);
        return Enumerable.Range(0, SampleCount)
            .Select(sample => results.Index().Sum(digit => (int)((digit.Item >> sample) & 1) << digit.Index))
            .ToArray();
    }
}
