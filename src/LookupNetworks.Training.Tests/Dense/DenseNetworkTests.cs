using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Dense;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Dense;

[TestClass]
internal sealed class DenseNetworkTests
{
    // Only 44 % would be right with half the learning rate, smaller weights at the start, or a first layer that does not learn.
    [TestMethod]
    internal void Learn_TeachesAllLayersOfTheYardstickWell()
    {
        var batches = ImageBatch.CreateAll(Dataset.LoadAll().Last().TrainingImages);
        var network = new DenseNetwork(hiddenLayerCount: 2);

        Trainer.Train(network, batches[..80], imageCount: 20_000);

        Assert.IsGreaterThan(0.48, Trainer.Test(network, batches[80..]).Accuracy);
    }

    [TestMethod]
    internal void Learn_ChangesNothingAtTheEndOfTheTraining()
    {
        var batches = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1)));
        var network = new DenseNetwork(hiddenLayerCount: 1);
        var classes = GetClasses(network, batches[0]);

        for (var round = 0; round < 10; round++)
        {
            Learn(network, batches[0], new TrainingProgress(RemainingImageCount: 0, TotalImageCount: 1));
        }

        Assert.AreSequenceEqual(classes, GetClasses(network, batches[0]));
    }

    // An incomplete batch must not learn again from the errors of the batch before.
    [TestMethod]
    internal void Learn_DoesNotDependOnTheBatchBefore()
    {
        var batches = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size + 1, new Random(1)));
        var (network, freshNetwork) = (new DenseNetwork(hiddenLayerCount: 1), new DenseNetwork(hiddenLayerCount: 1));
        Learn(network, batches[0], new TrainingProgress(RemainingImageCount: 0, TotalImageCount: 1));

        Learn(network, batches[1], new TrainingProgress(RemainingImageCount: 1, TotalImageCount: 1));
        Learn(freshNetwork, batches[1], new TrainingProgress(RemainingImageCount: 1, TotalImageCount: 1));

        Assert.AreSequenceEqual(GetClasses(freshNetwork, batches[0]), GetClasses(network, batches[0]));
    }

    private static void Learn(IClassifier network, ImageBatch batch, TrainingProgress progress)
    {
        network.Learn(batch, progress);
    }

    private static int[] GetClasses(IClassifier network, ImageBatch batch)
    {
        var classes = new int[batch.Labels.Length];
        network.Classify(batch, classes);
        return classes;
    }
}
