using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Dense;
using LookupNetworks.Training.Experiments;
using LookupNetworks.Training.Images;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Tests.Experiments;

[TestClass]
internal sealed class ExperimentTests
{
    private const int TrainingImageCount = 10_000;

    // Everything has to come out as if there had been no test images before the networks were finished.
    [TestMethod]
    internal void Run_LearnsAndChoosesFromTheTrainingImagesAlone()
    {
        using var directory = new TemporaryDirectory();
        var (output, expectedOutput) = (new StringWriter(), new StringWriter());
        var report = new Report(output);
        var codeExperiment = new CodeExperiment(report, directory.FullName);
        var experiment = new Experiment(report, new ShapeSearch(report), codeExperiment, TrainingImageCount);
        var (trainingImages, testImages) = (CreateImages(6 * ImageBatch.Size, seed: 1), CreateImages(4 * ImageBatch.Size, seed: 2));

        var result = experiment.Run(new Dataset("Bars", "Bars", "the brighter one of two bars tells the class", trainingImages, testImages));

        var trainingBatches = ImageBatch.CreateAll(trainingImages);
        var testBatches = ImageBatch.CreateAll(testImages);
        var expectedShape = new ShapeSearch(new Report(expectedOutput)).Find(trainingBatches, TrainingImageCount);
        Assert.AreEqual(expectedShape, result.Shape);
        Assert.Contains(GetTable(expectedOutput), output.ToString());
        Assert.AreEqual(GetResult(new CountingNetwork(expectedShape, trainingBatches)), result.Counting);
        Assert.AreEqual(GetResult(new DenseNetwork(hiddenLayerCount: 1)), result.Dense);
        Assert.AreNotEqual(result.Counting, result.Dense);

        TestResult GetResult(IClassifier network)
        {
            Trainer.Train(network, trainingBatches, TrainingImageCount);
            return Trainer.Test(network, testBatches);
        }
    }

    // The first line tells how long the search took.
    private static string GetTable(StringWriter output)
    {
        var text = output.ToString();
        return text[text.IndexOf('\n')..];
    }

    // The row of the brighter one of two bars tells the class. Lookups do not see every difference in brightness, so they make
    // other mistakes than a dense network.
    private static LabelledImages CreateImages(int count, int seed)
    {
        var random = new Random(seed);
        var images = new LabelledImages(new byte[count * LabelledImages.PixelCount], new byte[count]);
        for (var image = 0; image < count; image++)
        {
            var brightness = random.Next(100, 256);
            images.Labels[image] = (byte)random.Next(LabelledImages.ClassCount);
            DrawBar(images.GetPixels(image), random.Next(LabelledImages.ClassCount), random.Next(brightness));
            DrawBar(images.GetPixels(image), images.Labels[image], brightness);
        }

        return images;
    }

    private static void DrawBar(Span<byte> pixels, int row, int brightness)
    {
        pixels.Slice((LabelledImages.ClassCount + row) * LabelledImages.Side, LabelledImages.Side / 2).Fill((byte)brightness);
    }
}
