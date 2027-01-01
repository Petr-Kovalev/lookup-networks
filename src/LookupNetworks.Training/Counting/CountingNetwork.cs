using System.Numerics.Tensors;
using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Networks;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// A lookup network that still has its counters, so that it can learn. Backpropagation works with whole numbers only: votes are counted
// on the way up, and corrections of different strength are passed down.
internal sealed class CountingNetwork : IClassifier
{
    private const int ClassCount = LabelledImages.ClassCount;
    private const int ClassMargin = 3;
    private const int MaximumStrength = 16;

    private readonly HiddenOutputs _hiddenOutputs;
    private readonly CountingLayer[] _hiddenLayers;
    private readonly CountingBlock _classBlock;

    // The images only decide which pixels belong together.
    internal CountingNetwork(NetworkShape shape, ImageBatch[] batches)
    {
        var pixels = Wiring.ChoosePixels(batches, shape.LookupsPerLayer);
        _hiddenOutputs = new HiddenOutputs(shape.HiddenLayerCount * shape.BlocksPerLayer);
        _hiddenLayers = new CountingLayer[shape.HiddenLayerCount];
        for (var layer = 0; layer < _hiddenLayers.Length; layer++)
        {
            var (inputs, lookupsPerTable) = layer == 0
                ? (pixels, Wiring.LookupsPerTable)
                : (Wiring.DealOutputs(layer * shape.OutputsPerLayer, shape.LookupsPerLayer), 1);
            var blocks = inputs.Chunk(NetworkShape.LookupsPerBlock)
                .Select(blockInputs => CountingBlock.CreateHidden(blockInputs, lookupsPerTable)).ToArray();
            _hiddenLayers[layer] = new CountingLayer(blocks, _hiddenOutputs, layer * shape.BlocksPerLayer, shape.GetVotesPerOutput(layer));
        }

        // Every output of the last layer votes on its own. Lookups that combine several of them are no better, and worse in deep networks.
        var lastOutputs = Enumerable.Range(0, _hiddenOutputs.Bits.Length).TakeLast(shape.OutputsPerLayer);
        _classBlock = shape.HiddenLayerCount == 0
            ? new CountingBlock(pixels, Wiring.LookupsPerTable)
            : new CountingBlock(lastOutputs.Select(output => new[] { output }).ToArray());
    }

    void IClassifier.Learn(ImageBatch batch, TrainingProgress progress)
    {
        CountVotes(batch);
        var strength = progress.GetStrength(MaximumStrength);
        var images = CorrectClasses(batch.Labels, strength);

        // From the top down. Every layer tells those below what would have helped before it changes itself.
        _classBlock.Learn(images, balance: 0, GetOutputsBelow(_hiddenLayers.Length));
        for (var layer = _hiddenLayers.Length - 1; layer >= 0; layer--)
        {
            _hiddenLayers[layer].Learn(images, strength, GetOutputsBelow(layer));
        }
    }

    void IClassifier.Classify(ImageBatch batch, Span<int> classes)
    {
        CountVotes(batch);
        for (var image = 0; image < classes.Length; image++)
        {
            classes[image] = TensorPrimitives.IndexOfMax(_classBlock.Scores.Slice(image * CountingBlock.UnitCount, ClassCount));
        }
    }

    internal LookupNetwork ToLookupNetwork()
    {
        var hiddenLayers = _hiddenLayers.Select((hiddenLayer, layer) => hiddenLayer.ToHiddenLayer(GetFirstInput(layer))).ToArray();
        var classBlock = _classBlock.ToLookupBlock(ClassCount, GetFirstInput(_hiddenLayers.Length));
        return new LookupNetwork(ImageEncoder.InputCount, InputScales: [], hiddenLayers, classBlock);
    }

    // The whole network numbers the hidden outputs after the bits of the pixels.
    private static int GetFirstInput(int layer)
    {
        return layer == 0 ? 0 : ImageEncoder.InputCount;
    }

    private void CountVotes(ImageBatch batch)
    {
        for (var layer = 0; layer < _hiddenLayers.Length; layer++)
        {
            _hiddenLayers[layer].CountVotes(GetInputs(layer, batch));
        }

        _classBlock.CountVotes(GetInputs(_hiddenLayers.Length, batch));
    }

    private Vector256<ulong>[] GetInputs(int layer, ImageBatch batch)
    {
        return layer == 0 ? batch.Inputs : _hiddenOutputs.Bits;
    }

    private HiddenOutputs? GetOutputsBelow(int layer)
    {
        return layer == 0 ? null : _hiddenOutputs;
    }

    // Every class whose score is not clearly on the right side needs a correction. Returns the images for which that is so.
    private int[] CorrectClasses(ReadOnlySpan<byte> labels, int strength)
    {
        var images = new List<int>(labels.Length);
        for (var image = 0; image < labels.Length; image++)
        {
            var scores = _classBlock.Scores.Slice(image * CountingBlock.UnitCount, ClassCount);
            var corrections = _classBlock.Corrections.Slice(image * CountingBlock.UnitCount, ClassCount);
            for (var unit = 0; unit < ClassCount; unit++)
            {
                var direction = unit == labels[image] ? 1 : -1;
                corrections[unit] = (short)(scores[unit] * direction <= ClassMargin * _classBlock.Spread ? direction * strength : 0);
            }

            if (corrections.ContainsAnyExcept((short)0))
            {
                images.Add(image);
            }
        }

        return images.ToArray();
    }
}
