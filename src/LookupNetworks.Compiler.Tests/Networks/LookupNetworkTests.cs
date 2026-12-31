using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LookupNetworks.Compiler.Networks;

namespace LookupNetworks.Compiler.Tests.Networks;

[TestClass]
internal sealed class LookupNetworkTests
{
    private const string ExampleFile = """
        {
          "inputCount": 2,
          "inputScales": [[0, 1]],
          "hiddenLayers": [{ "blocks": [{ "inputs": [[0, 1]], "tables": [[8]], "offsets": [0] }], "levels": [1, 0] }],
          "classBlock": { "inputs": [[2, 3]], "tables": [[6, 1]], "offsets": [0, 0] }
        }
        """;

    private const ulong And = 0b1000;
    private const ulong Or = 0b1110;
    private const ulong Identity = 0b10;
    private const ulong Not = 0b01;

    // The hidden unit counts how many of the statements "both", "any" and "all three" are true.
    // Its outputs say whether that is at least 3 and at least 1.
    private static readonly LookupNetwork Example = new(
        InputCount: 3,
        InputScales: [],
        [new HiddenLayer([new LookupBlock([[0, 1], [0, 1], [0, 1, 2]], [[And], [Or], [0b10000000]], [0])], Levels: [3, 1])],
        new LookupBlock([[3], [4]], [[Identity, Not, Not], [Identity, Identity, Not]], Offsets: [0, 0, 0]));

    [TestMethod]
    [DataRow(new byte[] { 0, 0, 0 }, 2, DisplayName = "No statement is true without any input")]
    [DataRow(new byte[] { 0, 0, 1 }, 2, DisplayName = "No statement is true with the third input alone")]
    [DataRow(new byte[] { 1, 0, 1 }, 1, DisplayName = "One statement is true")]
    [DataRow(new byte[] { 1, 1, 0 }, 1, DisplayName = "Two statements are true")]
    [DataRow(new byte[] { 1, 1, 1 }, 0, DisplayName = "All statements are true")]
    internal void Predict_CountsVotesLayerByLayer(byte[] inputs, int expectedClass)
    {
        Assert.AreEqual(expectedClass, Example.Predict(inputs));
    }

    [TestMethod, CombinatorialData]
    internal void Predict_RejectsAnotherNumberOfInputs([CombinatorialValues(2, 4)] int inputCount)
    {
        Assert.Throws<ArgumentException>(() => Example.Predict(new byte[inputCount]));
    }

    [TestMethod]
    internal void Predict_FirstOfEqualClassesWins()
    {
        var network = new LookupNetwork(1, [], [], new LookupBlock([[0]], [[0, Identity, Identity]], Offsets: [0, 1, 1]));

        Assert.AreEqual(1, network.Predict([1]));
    }

    [TestMethod, CombinatorialData]
    internal void Load_RestoresTheSavedNetwork([CombinatorialValues(0, 2)] int hiddenLayerCount)
    {
        var random = new Random(1);
        var network = RandomNetworks.Create(hiddenLayerCount, random);
        var file = Save(network);

        var loadedNetwork = LookupNetwork.Load(new MemoryStream(file));

        var samples = RandomNetworks.CreateInputs(sampleCount: 100, random);
        Assert.AreSequenceEqual(samples.Select(sample => network.Predict(sample)), samples.Select(sample => loadedNetwork.Predict(sample)));
        Assert.AreSequenceEqual(file, Save(loadedNetwork));
    }

    [TestMethod]
    [DataRow("inputCount", "-1", "inputCount")]
    [DataRow("inputScales[0]", "[2]", "inputScales[0]")]
    [DataRow("inputScales[0]", "[-1]", "inputScales[0]")]
    [DataRow("inputScales[0]", "null", "inputScales[0]")]
    [DataRow("hiddenLayers[0]", "null", "hiddenLayers[0]")]
    [DataRow("hiddenLayers[0].levels", "[]", "hiddenLayers[0]")]
    [DataRow("hiddenLayers[0].levels", "[1, 1]", "hiddenLayers[0]")]
    [DataRow("hiddenLayers[0].levels", "[0, 1]", "hiddenLayers[0]")]
    [DataRow("hiddenLayers[0].blocks[0]", "null", "hiddenLayers[0].blocks[0]")]
    [DataRow("hiddenLayers[0].blocks[0].inputs[0]", "[2]", "hiddenLayers[0].blocks[0].inputs[0]", DisplayName = "Output of the same layer")]
    [DataRow("classBlock.offsets", "[]", "classBlock")]
    [DataRow("classBlock.tables", "[]", "classBlock")]
    [DataRow("classBlock.inputs[0]", "[4]", "classBlock.inputs[0]")]
    [DataRow("classBlock.inputs[0]", "[-1]", "classBlock.inputs[0]")]
    [DataRow("classBlock.inputs[0]", "[0, 0, 0, 0, 0, 0, 0]", "classBlock.inputs[0]")]
    [DataRow("classBlock.inputs[0]", "null", "classBlock.inputs[0]")]
    [DataRow("classBlock.tables[0]", "[6]", "classBlock.tables[0]")]
    [DataRow("classBlock.tables[0]", "null", "classBlock.tables[0]")]
    internal void Load_SaysWhichPartIsWrong(string part, string wrongValue, string namedPart)
    {
        var file = JsonNode.Parse(ExampleFile)!;
        var names = part.Split('.', '[', ']').Where(name => name.Length > 0).ToArray();
        var parent = names[..^1].Aggregate(file, (node, name) => int.TryParse(name, out var index) ? node[index]! : node[name]!);
        if (parent is JsonArray array)
        {
            array[int.Parse(names[^1])] = JsonNode.Parse(wrongValue);
        }
        else
        {
            parent[names[^1]] = JsonNode.Parse(wrongValue);
        }

        var exception = Assert.ThrowsExactly<InvalidDataException>(() => Load(file.ToJsonString()));
        Assert.StartsWith($"{namedPart} ", exception.Message);
    }

    [TestMethod]
    internal void Load_RefusesMoreOutputsThanItCanCount()
    {
        const int length = 70_000;
        var block = new LookupBlock(Inputs: [], Tables: [], Offsets: new int[length]);
        var layer = new HiddenLayer([block], Levels: Enumerable.Range(0, length).Reverse().ToArray());
        var file = Save(Example with { HiddenLayers = [layer], ClassBlock = block });

        Assert.ThrowsExactly<OverflowException>(() => LookupNetwork.Load(new MemoryStream(file)));
    }

    [TestMethod]
    [DataRow("\"inputCount\": 2,", "", DisplayName = "Missing")]
    [DataRow("\"inputCount\": 2,", "\"inputCount\": null,", DisplayName = "Empty")]
    [DataRow("\"inputCount\": 2,", "\"inputCount\": 1, \"inputCount\": 2,", DisplayName = "Repeated")]
    [DataRow("\"inputCount\": 2,", "\"inputCount\": 2, \"weights\": [],", DisplayName = "Unknown")]
    internal void Load_AcceptsEveryMemberExactlyOnce(string text, string wrongText)
    {
        Assert.IsNotNull(Load(ExampleFile));
        Assert.Throws<JsonException>(() => Load(ExampleFile.Replace(text, wrongText)));
    }

    private static LookupNetwork Load(string file)
    {
        return LookupNetwork.Load(new MemoryStream(Encoding.UTF8.GetBytes(file)));
    }

    private static byte[] Save(LookupNetwork network)
    {
        var stream = new MemoryStream();
        network.Save(stream);
        return stream.ToArray();
    }
}
