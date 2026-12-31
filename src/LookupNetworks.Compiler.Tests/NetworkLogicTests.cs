using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Networks;
using LookupNetworks.Compiler.Tests.Circuits;

namespace LookupNetworks.Compiler.Tests;

[TestClass]
internal sealed class NetworkLogicTests
{
    private const ulong Never = 0;
    private const ulong Always = ulong.MaxValue;
    private const ulong And = 0x8888888888888888;
    private const ulong Xor = 0x6666666666666666;
    private const ulong Identity = 0xAAAAAAAAAAAAAAAA;

    [TestMethod]
    internal void Create_SpendsNothingOnAnAnswerThatNeverChanges()
    {
        var network = CreateNetwork([[0, 1], [1, 2]], [[Xor, Always, Never], [And, Always, Never]], offsets: [-1, 0, 1]);

        Assert.AreEqual(0, NetworkLogic.Create(network).OperationCount);
    }

    // The third class is ahead by its offset, but the first one always catches up with it.
    [TestMethod]
    internal void Create_LeavesOutClassesThatCanNeverWin()
    {
        int[][] inputs = [[0, 1], [1, 2], [2, 3]];
        var network = CreateNetwork(inputs, [[Always, And], [Always, Xor], [Xor, And]], offsets: [0, 0]);
        var networkWithHopelessClass = CreateNetwork(
            inputs, [[Always, And, Never], [Always, Xor, Never], [Xor, And, Identity]], offsets: [0, 0, 1]);

        Assert.AreEqual(NetworkLogic.Create(network).OperationCount, NetworkLogic.Create(networkWithHopelessClass).OperationCount);
    }

    [TestMethod]
    internal void Create_UsesThatTheInputsOfAScaleImplyEachOther()
    {
        var network = CreateNetwork([[0, 1]], [[Never, And]], offsets: [0, 0]);

        Assert.AreEqual(1, NetworkLogic.Create(network).OperationCount);
        Assert.AreEqual(0, NetworkLogic.Create(network with { InputScales = [[0, 1]] }).OperationCount);
    }

    [TestMethod]
    internal void Create_UsesThatTheLevelsOfAUnitImplyEachOther()
    {
        var hiddenLayer = new HiddenLayer([new LookupBlock([[0], [1]], [[Identity], [Identity]], [0])], Levels: [2, 1]);
        var readsBothLevels = new LookupNetwork(InputCount: 2, InputScales: [], [hiddenLayer], new LookupBlock([[2, 3]], [[Never, And]], [0, 0]));
        var readsTheHigherLevel = readsBothLevels with { ClassBlock = new LookupBlock([[2]], [[Never, Identity]], [0, 0]) };

        Assert.AreEqual(NetworkLogic.Create(readsTheHigherLevel).OperationCount, NetworkLogic.Create(readsBothLevels).OperationCount);
    }

    [TestMethod, CombinatorialData]
    internal void Create_CountsVotesThatOnlyTheEarlierLayersMakeConstant([CombinatorialValues(0b01101001UL, 0b10010110UL)] ulong parity)
    {
        var hiddenLayer = new HiddenLayer([new LookupBlock([[0, 1]], [[Xor]], [0])], Levels: [1]);
        var classBlock = new LookupBlock([[0, 1, 2]], [[parity, Never]], [0, 1]);
        var network = new LookupNetwork(InputCount: 2, InputScales: [], [hiddenLayer], classBlock);

        Assert.AreEqual(network.Predict([1, 0]), Classify(network, [1, 0]));
    }

    [TestMethod]
    internal void Create_RejectsNetworksThatCannotBeComputed()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => NetworkLogic.Create(CreateNetwork([[4]], [[Identity]], offsets: [0])));
    }

    [TestMethod]
    internal void Create_RejectsNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => NetworkLogic.Create(null!));
    }

    [TestMethod]
    internal void Write_RejectsNull()
    {
        var logic = NetworkLogic.Create(RandomNetworks.Create(hiddenLayerCount: 0, new Random(1)));

        Assert.ThrowsExactly<ArgumentNullException>(() => logic.WriteCSharp(null!, "Generated", "Network"));
        Assert.ThrowsExactly<ArgumentNullException>(() => logic.WriteMachineCode(null!));
    }

    [TestMethod]
    internal void WriteCSharp_IsTheSameEveryTime()
    {
        var code = WriteCSharp();
        var repeatedCode = WriteCSharp();

        Assert.AreEqual(code, repeatedCode);
    }

    [TestMethod]
    internal void WriteMachineCode_IsTheSameEveryTime()
    {
        var code = WriteMachineCode();
        var repeatedCode = WriteMachineCode();

        Assert.AreSequenceEqual(code, repeatedCode);
    }

    private static int Classify(LookupNetwork network, byte[] inputs)
    {
        var (circuit, classDigits) = CircuitBuilder.Build(network);
        var digits = CircuitSimulator.Compute(circuit, classDigits, Array.ConvertAll(inputs, input => (ulong)input));
        return digits.Index().Sum(digit => (int)(digit.Item & 1) << digit.Index);
    }

    private static string WriteCSharp()
    {
        using var writer = new StringWriter();
        NetworkLogic.Create(RandomNetworks.Create(hiddenLayerCount: 2, new Random(1))).WriteCSharp(writer, "Generated", "Network");
        return writer.ToString();
    }

    private static byte[] WriteMachineCode()
    {
        using var file = new MemoryStream();
        NetworkLogic.Create(RandomNetworks.Create(hiddenLayerCount: 2, new Random(1))).WriteMachineCode(file);
        return file.ToArray();
    }

    private static LookupNetwork CreateNetwork(int[][] inputs, ulong[][] tables, int[] offsets)
    {
        return new LookupNetwork(InputCount: 4, InputScales: [], HiddenLayers: [], new LookupBlock(inputs, tables, offsets));
    }
}
