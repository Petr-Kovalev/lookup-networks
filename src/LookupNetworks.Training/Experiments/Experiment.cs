using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Dense;
using LookupNetworks.Training.Images;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Experiments;

// Goes all the way from the images of a dataset to fast code that classifies them.
internal sealed class Experiment(Report report, ShapeSearch shapeSearch, CodeExperiment codeExperiment, int trainingImageCount)
{
    internal ExperimentResult Run(Dataset dataset)
    {
        report.WriteLine();
        report.WriteLine($"{dataset.Name}: {dataset.Description}");
        var trainingBatches = ImageBatch.CreateAll(dataset.TrainingImages);
        var testBatches = ImageBatch.CreateAll(dataset.TestImages);

        var shape = shapeSearch.Find(trainingBatches, trainingImageCount);
        var countingNetwork = new CountingNetwork(shape, trainingBatches);
        var countingResult = Train("Training the chosen network with all images", countingNetwork, trainingBatches, testBatches);
        var denseNetwork = new DenseNetwork(Math.Max(1, shape.HiddenLayerCount));
        var denseResult = Train("Training a dense floating-point network for comparison", denseNetwork, trainingBatches, testBatches);
        var codeResult = codeExperiment.Run(dataset.Identifier, countingNetwork.ToLookupNetwork(), dataset.TestImages, testBatches);
        return new ExperimentResult(dataset.Name, shape, countingResult, denseResult, codeResult);
    }

    private TestResult Train(string step, IClassifier classifier, ImageBatch[] trainingBatches, ImageBatch[] testBatches)
    {
        return report.RunStep(step, () =>
        {
            Trainer.Train(classifier, trainingBatches, trainingImageCount);
            return Trainer.Test(classifier, testBatches);
        }, result => $"{result.Accuracy:P2} of the test images right");
    }
}
