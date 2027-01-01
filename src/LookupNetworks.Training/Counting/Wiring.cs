using System.Numerics;
using System.Numerics.Tensors;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// Decides which inputs form the address of every lookup. The rules are fixed, so nothing depends on chance.
internal static class Wiring
{
    internal const int InputsPerLookup = 6;

    // This many lookups on pixels share a table. They read the same places of patches that lie one pixel apart, so what the table learns
    // about a stroke also counts when the stroke has moved a little.
    internal const int LookupsPerTable = 4;

    // Square windows that overlap by half cover the image. Every corner of a window has one patch for each lookup of a table.
    internal const int WindowCount = WindowsPerSide * WindowsPerSide;
    internal const int PatchesPerWindow = CornersPerSide * CornersPerSide * LookupsPerTable;

    private const int WindowsPerSide = 3;
    private const int WindowDistance = 7;
    private const int CornersPerSide = 2;
    private const int CornerDistance = 5;
    private const int PatchSide = 8;
    private const int SampleBatchCount = 20;

    // More candidates take longer and hardly change the accuracy.
    private const int CandidateCount = 16;

    // Every table looks at one kind of bits of six pixels. The blocks take turns on the windows, and the tables of a block on the corners
    // and the kinds of bits. All sets of six pixels form one list, over which the candidates of all tables are spread evenly.
    internal static int[][] ChoosePixels(ImageBatch[] batches, int lookupCount)
    {
        const int patchPixelCount = PatchSide * PatchSide;
        var sample = batches[..Math.Min(SampleBatchCount, batches.Length)];
        var tableCount = lookupCount / LookupsPerTable;
        var distance = CountSets(patchPixelCount, InputsPerLookup) / (CandidateCount * tableCount);
        var tables = new int[tableCount][][];
        Parallel.For(0, tableCount, table =>
        {
            var patches = GetPatches(table);
            tables[table] = Enumerable.Range(0, CandidateCount)
                .Select(candidate => GetSet(((candidate * tableCount) + table) * distance, patchPixelCount, InputsPerLookup))
                .Select(pixels => Array.ConvertAll(patches, patch => Array.ConvertAll(
                    pixels, pixel => patch + (pixel / PatchSide * LabelledImages.Side) + (pixel % PatchSide))))
                .MaxBy(lookups => lookups.Sum(inputs => CountRightAnswers(inputs, sample)))!;
        });
        return tables.SelectMany(lookups => lookups).ToArray();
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

    // Every patch is given by its first pixel, as an input of the right kind.
    private static int[] GetPatches(int table)
    {
        var (block, number) = Math.DivRem(table, NetworkShape.LookupsPerBlock / LookupsPerTable);
        var (windowRow, windowColumn) = Math.DivRem(block % WindowCount, WindowsPerSide);
        var (corner, plane) = Math.DivRem(number, ImageEncoder.PlaneCount);
        var (cornerRow, cornerColumn) = Math.DivRem(corner, CornersPerSide);
        var row = (windowRow * WindowDistance) + (cornerRow * CornerDistance);
        var column = (windowColumn * WindowDistance) + (cornerColumn * CornerDistance);
        var patch = (plane * LabelledImages.PixelCount) + (row * LabelledImages.Side) + column;
        return [patch, patch + 1, patch + LabelledImages.Side, patch + LabelledImages.Side + 1];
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
