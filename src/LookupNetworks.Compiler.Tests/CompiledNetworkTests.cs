using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Code;
using LookupNetworks.Compiler.Tests.Circuits;

namespace LookupNetworks.Compiler.Tests;

[TestClass]
[MemberCondition(typeof(CompiledNetwork), nameof(CompiledNetwork.IsSupported))]
internal sealed class CompiledNetworkTests
{
    private const int RepetitionCount = 25;

    [TestMethod, CombinatorialData]
    internal void Classify_GivesTheAnswersOfTheNetwork(
        [CombinatorialValues(0, 1, 2, 3)] int hiddenLayerCount, [CombinatorialValues(1, 256, 5_000)] int sampleCount)
    {
        var random = new Random(hiddenLayerCount);
        for (var repetition = 0; repetition < RepetitionCount; repetition++)
        {
            var network = RandomNetworks.Create(hiddenLayerCount, random);
            var samples = RandomNetworks.CreateInputs(sampleCount, random);
            var classes = RandomNetworks.CreateOldAnswers(sampleCount);

            using var compiledNetwork = NetworkLogic.Create(network).Compile();
            compiledNetwork.Classify(RandomNetworks.Pack(samples), classes);

            Assert.AreSequenceEqual(samples.Select(sample => network.Predict(sample)), classes);
        }
    }

    [TestMethod, CombinatorialData]
    internal void Load_GivesTheAnswersOfTheNetwork([CombinatorialValues(0, 1, 2)] int hiddenLayerCount)
    {
        var random = new Random(hiddenLayerCount);
        for (var repetition = 0; repetition < RepetitionCount; repetition++)
        {
            var network = RandomNetworks.Create(hiddenLayerCount, random);
            var samples = RandomNetworks.CreateInputs(sampleCount: 300, random);
            var classes = new int[samples.Length];
            using var file = new MemoryStream();
            NetworkLogic.Create(network).WriteMachineCode(file);
            file.Position = 0;

            using var compiledNetwork = CompiledNetwork.Load(file);
            compiledNetwork.Classify(RandomNetworks.Pack(samples), classes);

            Assert.AreSequenceEqual(samples.Select(sample => network.Predict(sample)), classes);
        }
    }

    [TestMethod]
    internal void Load_RejectsNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => CompiledNetwork.Load(null!));
    }

    [TestMethod]
    [DataRow(256, 257)]
    [DataRow(257, 256)]
    [DataRow(256, 0)]
    internal void Classify_RejectsInputsForAnotherNumberOfSamples(int inputSampleCount, int sampleCount)
    {
        var inputs = RandomNetworks.Pack(RandomNetworks.CreateInputs(inputSampleCount, new Random(1)));
        using var compiledNetwork = Compile();

        Assert.Throws<ArgumentException>(() => compiledNetwork.Classify(inputs, new int[sampleCount]));
    }

    [TestMethod]
    internal void Classify_FailsAfterDispose()
    {
        var compiledNetwork = Compile();
        compiledNetwork.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(
            () => compiledNetwork.Classify(new Vector256<ulong>[RandomNetworks.InputCount], new int[1]));
    }

    [TestMethod]
    internal void Dispose_CanBeRepeated()
    {
        var compiledNetwork = Compile();
        compiledNetwork.Dispose();

        compiledNetwork.Dispose();
    }

    // The runtime keeps numbers in registers that a function has to give back unchanged. This circuit is large enough to use all of them.
    [TestMethod, MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void Classify_KeepsTheRegistersOfItsCaller()
    {
        const int inputCount = 100;
        var (circuit, outputs) = RandomCircuits.Create(inputCount, operationCount: 1_000, outputCount: 4, new Random(1));
        var program = LogicProgram.Create(circuit, outputs, MachineCodeWriter.RegisterCount, operationsPerPart: 1_000);
        using var compiledNetwork = new CompiledNetwork(MachineCodeWriter.Write(program, inputCount));
        var numbers = Enumerable.Range(1, 10).Select(number => (double)number).ToArray();
        var (first, second, third, fourth, fifth) = (numbers[0], numbers[1], numbers[2], numbers[3], numbers[4]);
        var (sixth, seventh, eighth, ninth, tenth) = (numbers[5], numbers[6], numbers[7], numbers[8], numbers[9]);

        compiledNetwork.Classify(new Vector256<ulong>[inputCount], new int[1]);

        Assert.AreSequenceEqual(numbers, [first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth]);
    }

    [TestMethod, CombinatorialData]
    internal void Classify_ComputesCircuitsThatNeedALotOfMemory([CombinatorialValues(50, 1_000)] int operationsPerPart)
    {
        const int inputCount = 300;
        const int batchCount = 3;
        var random = new Random(operationsPerPart);
        var (circuit, outputs) = RandomCircuits.Create(inputCount, operationCount: 20_000, outputCount: 31, random);
        var inputs = new Vector256<ulong>[batchCount * inputCount];
        random.NextBytes(MemoryMarshal.AsBytes(inputs.AsSpan()));
        var program = LogicProgram.Create(circuit, outputs, MachineCodeWriter.RegisterCount, operationsPerPart);
        var classes = new int[batchCount * CompiledNetwork.BatchSize];

        using var compiledNetwork = new CompiledNetwork(MachineCodeWriter.Write(program, inputCount));
        compiledNetwork.Classify(inputs, classes);

        Assert.IsGreaterThan(40, operationsPerPart == 50 ? program.SlotCount : program.ScratchCount);
        for (var word = 0; word < classes.Length / 64; word++)
        {
            var wordInputs = Enumerable.Range(0, inputCount).Select(input => inputs[(word / 4 * inputCount) + input][word % 4]).ToArray();
            var results = CircuitSimulator.Compute(circuit, outputs, wordInputs);
            for (var bit = 0; bit < 64; bit++)
            {
                var expectedClass = results.Index().Sum(result => (int)((result.Item >> bit) & 1) << result.Index);
                Assert.AreEqual(expectedClass, classes[(word * 64) + bit]);
            }
        }
    }

    private static CompiledNetwork Compile()
    {
        return NetworkLogic.Create(RandomNetworks.Create(hiddenLayerCount: 1, new Random(1))).Compile();
    }
}
