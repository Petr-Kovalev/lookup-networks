using LookupNetworks.Compiler.Networks;
using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed class CountingNetworkTests
{
    private static readonly ImageBatch[] RandomBatches =
        ImageBatch.CreateAll(RandomBits.CreateImages(5 * ImageBatch.Size, new Random(1)));

    [TestMethod, CombinatorialData]
    internal void ToLookupNetwork_GivesTheSameAnswers([CombinatorialRange(from: 0, count: 4)] int hiddenLayerCount)
    {
        var network = Train(new NetworkShape(hiddenLayerCount, BlocksPerLayer: 2), RandomBatches, imageCount: 5_000);

        var lookupNetwork = network.ToLookupNetwork();

        foreach (var batch in RandomBatches)
        {
            var classes = new int[batch.Labels.Length];
            ((IClassifier)network).Classify(batch, classes);
            Assert.AreSequenceEqual(classes, classes.Select((_, image) => lookupNetwork.Predict(batch.GetInputs(image))));
        }
    }

    [TestMethod]
    internal void Learn_LeadsToTheSameNetworkEveryTime()
    {
        var shape = new NetworkShape(HiddenLayerCount: 2, BlocksPerLayer: 4);

        var networks = Enumerable.Range(0, 3).Select(_ => Save(Train(shape, RandomBatches, imageCount: 5_000).ToLookupNetwork())).ToArray();

        foreach (var network in networks)
        {
            Assert.AreSequenceEqual(networks[0], network);
        }
    }

    [TestMethod]
    [DataRow(0, 0.3, 0.7)]
    [DataRow(2, 0.95, 1.0)]
    [DataRow(8, 0.95, 1.0)]
    internal void Learn_NeedsHiddenLayersToCombineDistantClues(int hiddenLayerCount, double lowestAccuracy, double highestAccuracy)
    {
        var trainingBatches = ImageBatch.CreateAll(DistantClues.Create(count: 10_000, new Random(1)));
        var testBatches = ImageBatch.CreateAll(DistantClues.Create(count: 1_000, new Random(2)));

        var network = Train(new NetworkShape(hiddenLayerCount, Wiring.WindowCount), trainingBatches, imageCount: 60_000);

        Assert.IsInRange(lowestAccuracy, highestAccuracy, Trainer.Test(network, testBatches).Accuracy);
    }

    // Learning is exact, so every change of its rules changes this number. Fewer errors are better.
    // This takes as many images as in the program, because rules that learn more slowly at first can be better in the end.
    [TestMethod]
    internal void Learn_MakesThisManyErrorsWithDigitSums()
    {
        var batches = ImageBatch.CreateAll(Dataset.LoadAll().Last().TrainingImages);
        var (trainingBatches, unseenBatches) = (batches[..100], batches[100..]);

        var network = Train(new NetworkShape(HiddenLayerCount: 2, Wiring.WindowCount), trainingBatches, imageCount: 300_000);

        Assert.AreEqual(new TestResult(ErrorCount: 340, ImageCount: 4_400), Trainer.Test(network, unseenBatches));
    }

    private static CountingNetwork Train(NetworkShape shape, ImageBatch[] batches, int imageCount)
    {
        var network = new CountingNetwork(shape, batches);
        Trainer.Train(network, batches, imageCount);
        return network;
    }

    private static byte[] Save(LookupNetwork network)
    {
        var stream = new MemoryStream();
        network.Save(stream);
        return stream.ToArray();
    }
}
