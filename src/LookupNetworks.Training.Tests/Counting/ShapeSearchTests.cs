using System.Text.RegularExpressions;
using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Images;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed partial class ShapeSearchTests
{
    [GeneratedRegex(@"(\d+)\.\d\d %")]
    private static partial Regex AccuracyPattern { get; }

    // Random labels can only be learned by heart, so all networks have to guess those of images that they have not seen.
    [TestMethod]
    internal void Find_TestsTheNetworksWithImagesThatTheyHaveNotSeen()
    {
        var output = new StringWriter();
        var batches = ImageBatch.CreateAll(RandomBits.CreateImages(6 * ImageBatch.Size, new Random(1)));

        new ShapeSearch(new Report(output)).Find(batches, trainingImageCount: 10_000);

        var accuracies = AccuracyPattern.Matches(output.ToString()).Select(match => int.Parse(match.Groups[1].Value)).ToArray();
        Assert.HasCount(ShapeSearch.GetShapes().Count(), accuracies);
        Assert.IsLessThan(20, accuracies.Max());
    }

    // By chance, 100 errors could as well have been 110.
    [TestMethod]
    internal void Choose_TakesTheFastestOfTheNetworksThatAreAsGoodAsTheBest()
    {
        var expectedShape = new NetworkShape(HiddenLayerCount: 1, BlocksPerLayer: 9);

        var shape = ShapeSearch.Choose(
            [
                CreateCandidate(new NetworkShape(HiddenLayerCount: 0, BlocksPerLayer: 9), errorCount: 111),
                CreateCandidate(new NetworkShape(HiddenLayerCount: 1, BlocksPerLayer: 18), errorCount: 105),
                CreateCandidate(expectedShape, errorCount: 110),
                CreateCandidate(new NetworkShape(HiddenLayerCount: 3, BlocksPerLayer: 9), errorCount: 100)
            ]);

        Assert.AreEqual(expectedShape, shape);
    }

    [TestMethod]
    internal void GetShapes_TriesEveryDepth()
    {
        var shapes = ShapeSearch.GetShapes().ToArray();

        Assert.AreSequenceEqual([0, 0, 0, 0, 1, 1, 1, 2, 2, 3], shapes.Select(shape => shape.HiddenLayerCount));
        Assert.AreAllDistinct(shapes);
    }

    private static ShapeSearch.Candidate CreateCandidate(NetworkShape shape, int errorCount)
    {
        return new ShapeSearch.Candidate(shape, new TestResult(errorCount, ImageCount: 10_000));
    }
}
