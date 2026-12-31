using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// All hidden layers have the same number of blocks. Without hidden layers, the classes get the lookups of that many blocks.
internal readonly record struct NetworkShape(int HiddenLayerCount, int BlocksPerLayer)
{
    internal const int LookupsPerBlock = Wiring.PatchesPerWindow * ImageEncoder.PlaneCount;

    internal int LookupsPerLayer => BlocksPerLayer * LookupsPerBlock;

    internal int OutputsPerLayer => BlocksPerLayer * CountingLayer.OutputsPerBlock;

    // Every vote turns into about the same amount of logic, so this tells how fast the generated code will be.
    internal int VoteCount => HiddenLayerCount == 0
        ? LookupsPerLayer * LabelledImages.ClassCount
        : (HiddenLayerCount * LookupsPerLayer * CountingBlock.UnitCount) + (OutputsPerLayer * LabelledImages.ClassCount);

    // The classes read only the last hidden layer. A hidden layer spreads its inputs evenly over all hidden layers below it.
    internal int GetVotesPerOutput(int layer)
    {
        if (layer == HiddenLayerCount - 1)
        {
            return LabelledImages.ClassCount;
        }

        var votesPerOutput = LookupsPerLayer * Wiring.InputsPerLookup / OutputsPerLayer * CountingBlock.UnitCount;
        return Enumerable.Range(layer + 1, HiddenLayerCount - layer - 1).Sum(layersBelow => votesPerOutput / layersBelow);
    }
}
