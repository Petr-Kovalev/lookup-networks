using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests;

[TestClass]
internal sealed class TrainerTests
{
    private const int ImagesPerBatch = 10;

    private static readonly ImageBatch[] Batches =
        Enumerable.Range(0, 3).Select(label => new ImageBatch([], [], Enumerable.Repeat((byte)label, ImagesPerBatch).ToArray())).ToArray();

    [TestMethod]
    internal void Train_ShowsTheBatchesInTheSameOrderAgainAndAgain()
    {
        var classifier = new RecordingClassifier();

        Trainer.Train(classifier, Batches, imageCount: 75);

        Assert.AreSequenceEqual([75, 65, 55, 45, 35, 25, 15, 5], classifier.RemainingImageCounts);
        Assert.AreSequenceEqual([.. Batches, .. Batches, .. Batches[..2]], classifier.Batches);
    }

    [TestMethod]
    internal void Test_CountsTheWrongAnswers()
    {
        Assert.AreEqual(new TestResult(ErrorCount: 20, ImageCount: 30), Trainer.Test(new RecordingClassifier(), Batches));
    }

    [TestMethod]
    [DataRow(1_000, 16)]
    [DataRow(500, 16)]
    [DataRow(250, 8)]
    [DataRow(1, 1)]
    internal void GetStrength_FallsInTheSecondHalfOfTheTraining(int remainingImageCount, int expectedStrength)
    {
        var progress = new TrainingProgress(remainingImageCount, TotalImageCount: 1_000);

        Assert.AreEqual(expectedStrength, progress.GetStrength(maximum: 16));
    }

    // Always answers 1.
    private sealed class RecordingClassifier : IClassifier
    {
        internal List<ImageBatch> Batches { get; } = [];

        internal List<int> RemainingImageCounts { get; } = [];

        void IClassifier.Learn(ImageBatch batch, TrainingProgress progress)
        {
            Batches.Add(batch);
            RemainingImageCounts.Add(progress.RemainingImageCount);
        }

        void IClassifier.Classify(ImageBatch batch, Span<int> classes)
        {
            classes.Fill(1);
        }
    }
}
