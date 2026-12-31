using System.Numerics.Tensors;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Dense;

// Ordinary backpropagation for comparison: floating-point numbers, grey pixels, fully connected layers, ReLU, softmax and gradient descent.
internal sealed class DenseNetwork : IClassifier
{
    private const int UnitsPerHiddenLayer = 1024;
    private const int GroupSize = LayerInputs.ImageCount;
    private const float InitialLearningRate = 0.01f;
    private const int Seed = 1;

    // Positive parts carry half of the variance, so weights to hidden units start with twice as much.
    private const double HiddenVariance = 2;

    private readonly LayerInputs _pixels = new(LabelledImages.PixelCount);
    private readonly DenseLayer[] _layers;

    internal DenseNetwork(int hiddenLayerCount)
    {
        var random = new Random(Seed);
        var layers = new List<DenseLayer>();
        var inputs = _pixels;
        for (var layer = 0; layer < hiddenLayerCount; layer++)
        {
            layers.Add(new DenseLayer(inputs, UnitsPerHiddenLayer, HiddenVariance / inputs.Count, random));
            inputs = layers[^1].NextInputs;
        }

        layers.Add(new DenseLayer(inputs, LabelledImages.ClassCount, 1.0 / inputs.Count, random));
        _layers = layers.ToArray();
    }

    void IClassifier.Learn(ImageBatch batch, TrainingProgress progress)
    {
        var learningRate = InitialLearningRate * progress.RemainingImageCount / progress.TotalImageCount;
        foreach (var (group, labels) in batch.Labels.Chunk(GroupSize).Index())
        {
            ComputeOutputs(batch, group);
            _layers[^1].Errors.Clear();
            foreach (var (image, label) in labels.Index())
            {
                var errors = _layers[^1].Errors.Slice(image * DenseLayer.UnitsPerBlock, LabelledImages.ClassCount);
                TensorPrimitives.SoftMax(GetClassOutputs(image), errors);
                errors[label] -= 1;
            }

            for (var layer = _layers.Length - 1; layer > 0; layer--)
            {
                _layers[layer].PassErrorsDown(_layers[layer - 1]);
            }

            Parallel.ForEach(_layers, layer => layer.Learn(learningRate));
        }
    }

    void IClassifier.Classify(ImageBatch batch, Span<int> classes)
    {
        for (var image = 0; image < classes.Length; image++)
        {
            if (image % GroupSize == 0)
            {
                ComputeOutputs(batch, image / GroupSize);
            }

            classes[image] = TensorPrimitives.IndexOfMax(GetClassOutputs(image % GroupSize));
        }
    }

    private ReadOnlySpan<float> GetClassOutputs(int image)
    {
        return _layers[^1].Outputs.Slice(image * DenseLayer.UnitsPerBlock, LabelledImages.ClassCount);
    }

    private void ComputeOutputs(ImageBatch batch, int group)
    {
        Span<float> values = stackalloc float[GroupSize];
        for (var pixel = 0; pixel < LabelledImages.PixelCount; pixel++)
        {
            var pixels = batch.GetPixels(pixel, group);
            for (var image = 0; image < GroupSize; image++)
            {
                values[image] = (float)pixels[image] / byte.MaxValue;
            }

            _pixels.Set(pixel, values);
        }

        foreach (var layer in _layers)
        {
            layer.ComputeOutputs();
        }
    }
}
