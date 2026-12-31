using LookupNetworks.Training.Images;

namespace LookupNetworks.Training;

internal static class Trainer
{
    // Shows the batches in the same order again and again.
    internal static void Train(IClassifier classifier, ImageBatch[] batches, int imageCount)
    {
        var remainingImageCount = imageCount;
        for (var number = 0; remainingImageCount > 0; number++)
        {
            var batch = batches[number % batches.Length];
            classifier.Learn(batch, new TrainingProgress(remainingImageCount, imageCount));
            remainingImageCount -= batch.Labels.Length;
        }
    }

    internal static TestResult Test(IClassifier classifier, ImageBatch[] batches)
    {
        var (errorCount, imageCount) = (0, 0);
        Span<int> classes = stackalloc int[ImageBatch.Size];
        foreach (var batch in batches)
        {
            classifier.Classify(batch, classes[..batch.Labels.Length]);
            imageCount += batch.Labels.Length;
            for (var image = 0; image < batch.Labels.Length; image++)
            {
                errorCount += classes[image] == batch.Labels[image] ? 0 : 1;
            }
        }

        return new TestResult(errorCount, imageCount);
    }
}
