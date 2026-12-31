using System.Numerics;
using System.Numerics.Tensors;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// Decides which inputs form the address of every lookup. The rules are fixed, so nothing depends on chance.
internal static class Wiring
{
    internal const int InputsPerLookup = 6;

    // Square windows that overlap by half cover the image, and the patches inside a window lie two pixels apart.
    internal const int WindowCount = WindowsPerSide * WindowsPerSide;
    internal const int PatchesPerWindow = PatchesPerSide * PatchesPerSide;

    private const int WindowsPerSide = 3;
    private const int WindowDistance = 7;
    private const int PatchesPerSide = 4;
    private const int PatchDistance = 2;
    private const int PatchSide = 8;
    private const int SampleBatchCount = 20;

    // More candidates take longer and hardly change the accuracy.
    private const int CandidateCount = 16;

    // Every lookup reads one kind of bits from six pixels of a patch. The blocks take turns on the windows, and the lookups of a block
    // on the patches and the kinds of bits. All sets of six pixels form one list, over which the candidates of all lookups are spread evenly.
    internal static int[][] ChoosePixels(ImageBatch[] batches, int lookupCount)
    {
        const int patchPixelCount = PatchSide * PatchSide;
        var sample = batches[..Math.Min(SampleBatchCount, batches.Length)];
        var distance = CountSets(patchPixelCount, InputsPerLookup) / (CandidateCount * lookupCount);
        var lookups = new int[lookupCount][];
        Parallel.For(0, lookupCount, lookup =>
        {
            var firstInput = GetFirstInput(lookup);
            lookups[lookup] = Enumerable.Range(0, CandidateCount)
                .Select(candidate => GetSet(((candidate * lookupCount) + lookup) * distance, patchPixelCount, InputsPerLookup))
                .Select(pixels => Array.ConvertAll(
                    pixels, pixel => firstInput + (pixel / PatchSide * LabelledImages.Side) + (pixel % PatchSide)))
                .MaxBy(inputs => CountRightAnswers(inputs, sample))!;
        });
        return lookups;
    }

    // The lookups take the outputs in equal steps, from one block to the next, and every round has another step.
    // A step that has no divisor in common with the number of outputs takes each of them once.
    internal static int[][] DealOutputs(int outputCount, int lookupCount)
    {
        return Enumerable.InfiniteSequence(CountingLayer.OutputsPerBlock + 1, InputsPerLookup)
            .Where(step => BigInteger.GreatestCommonDivisor(step, outputCount).IsOne)
            .SelectMany(step => Enumerable.Range(0, outputCount).Select(number => number * step % outputCount))
            .Chunk(InputsPerLookup)
            .Take(lookupCount)
            .ToArray();
    }

    // The corner of the patch, as an input of the right kind.
    private static int GetFirstInput(int lookup)
    {
        var (block, number) = Math.DivRem(lookup, NetworkShape.LookupsPerBlock);
        var (windowRow, windowColumn) = Math.DivRem(block % WindowCount, WindowsPerSide);
        var (patch, plane) = Math.DivRem(number, ImageEncoder.PlaneCount);
        var (patchRow, patchColumn) = Math.DivRem(patch, PatchesPerSide);
        var row = (windowRow * WindowDistance) + (patchRow * PatchDistance);
        var column = (windowColumn * WindowDistance) + (patchColumn * PatchDistance);
        return (plane * LabelledImages.PixelCount) + (row * LabelledImages.Side) + column;
    }

    // Returns the set at this place of the list. The sets without the last member come first.
    private static int[] GetSet(long place, int memberCount, int size)
    {
        var set = new int[size];
        for (var member = memberCount - 1; size > 0; member--)
        {
            var countWithoutMember = CountSets(member, size);
            if (place >= countWithoutMember)
            {
                place -= countWithoutMember;
                set[--size] = member;
            }
        }

        return set;
    }

    private static long CountSets(int memberCount, int size)
    {
        var count = 1L;
        for (var i = 0; i < size; i++)
        {
            count = count * (memberCount - i) / (i + 1);
        }

        return count;
    }

    // As if the lookup had to classify the images alone, with the most frequent class at every address.
    private static int CountRightAnswers(int[] inputs, ImageBatch[] sample)
    {
        const int classCount = LabelledImages.ClassCount;
        Span<byte> addresses = stackalloc byte[ImageBatch.Size];
        Span<int> imageCounts = stackalloc int[classCount << InputsPerLookup];
        imageCounts.Clear();
        foreach (var batch in sample)
        {
            AddressReader.Read(batch.Inputs, inputs, addresses);
            for (var image = 0; image < batch.Labels.Length; image++)
            {
                imageCounts[(addresses[image] * classCount) + batch.Labels[image]]++;
            }
        }

        var rightAnswerCount = 0;
        for (var firstCount = 0; firstCount < imageCounts.Length; firstCount += classCount)
        {
            rightAnswerCount += TensorPrimitives.Max(imageCounts.Slice(firstCount, classCount));
        }

        return rightAnswerCount;
    }
}
