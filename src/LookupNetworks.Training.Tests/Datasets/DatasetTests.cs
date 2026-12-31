using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Tests.Datasets;

[TestClass]
internal sealed class DatasetTests
{
    [TestMethod]
    internal void LoadAll_FindsAllImages()
    {
        var datasets = Dataset.LoadAll().ToArray();

        Assert.AreSequenceEqual([60_000, 60_000, 27_222, 30_000], datasets.Select(dataset => dataset.TrainingImages.Count));
        Assert.AreSequenceEqual([60_000, 10_000, 3_000, 30_000], datasets.Select(dataset => dataset.TestImages.Count));
        foreach (var images in datasets.SelectMany(dataset => new[] { dataset.TrainingImages, dataset.TestImages }))
        {
            var classes = images.Labels.Distinct().Order().Select(label => (int)label);
            Assert.AreSequenceEqual(Enumerable.Range(0, LabelledImages.ClassCount), classes);
        }
    }
}
