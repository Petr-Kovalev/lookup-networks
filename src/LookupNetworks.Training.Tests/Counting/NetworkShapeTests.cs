using LookupNetworks.Training.Counting;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed class NetworkShapeTests
{
    [TestMethod, CombinatorialData]
    internal void GetVotesPerOutput_IsTheAverageOfAllOutputsOfTheLayer([CombinatorialRange(from: 0, count: 4)] int layer)
    {
        var shape = new NetworkShape(HiddenLayerCount: 5, Wiring.WindowCount);
        var readOutputs = Enumerable.Range(1, shape.HiddenLayerCount - 1)
            .SelectMany(layersBelow => Wiring.DealOutputs(layersBelow * shape.OutputsPerLayer, shape.LookupsPerLayer))
            .SelectMany(inputs => inputs);

        var readsPerOutput = readOutputs.Count(output => output / shape.OutputsPerLayer == layer) / (double)shape.OutputsPerLayer;

        Assert.AreEqual(CountingBlock.UnitCount * readsPerOutput, shape.GetVotesPerOutput(layer), delta: 1);
    }
}
