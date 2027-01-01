using System.Runtime.Intrinsics;
using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Counting;

internal static class RandomBlocks
{
    internal static readonly int[] AllImages = Enumerable.Range(0, ImageBatch.Size).ToArray();

    // No lookup reads an input twice.
    internal static CountingBlock Create(int lookupCount, int inputCount, Random random, int lookupsPerTable = 1)
    {
        var inputs = Enumerable.Range(0, inputCount).ToArray();
        return new CountingBlock(Enumerable.Range(0, lookupCount).Select(_ =>
        {
            random.Shuffle(inputs);
            return inputs[..Wiring.InputsPerLookup];
        }).ToArray(), lookupsPerTable);
    }

    internal static void SetCorrections(CountingBlock block, int maximum, Random random)
    {
        foreach (ref var correction in block.Corrections)
        {
            correction = (short)random.Next(-maximum, maximum + 1);
        }
    }

    // Moves the counters away from zero, some of them up and some down.
    internal static void Train(CountingBlock block, Vector256<ulong>[] inputs, Random random)
    {
        block.CountVotes(inputs);
        for (var round = 0; round < 10; round++)
        {
            SetCorrections(block, maximum: 20, random);
            block.Learn(AllImages, balance: 0, below: null);
        }
    }
}
