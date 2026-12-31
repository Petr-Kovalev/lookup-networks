using System.Numerics;
using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed class WiringTests
{
    private const int InputsPerLookup = Wiring.InputsPerLookup;
    private const int LookupsPerBlock = NetworkShape.LookupsPerBlock;
    private const int CandidateCount = 16;
    private const int PatchSide = 8;

    [TestMethod]
    internal void ChoosePixels_EveryBlockReadsAllPatchesOfItsWindowInAllKindsOfBits()
    {
        var batches = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1)));

        var lookups = Wiring.ChoosePixels(batches, 10 * LookupsPerBlock);

        for (var lookup = 0; lookup < lookups.Length; lookup++)
        {
            var (block, number) = Math.DivRem(lookup, LookupsPerBlock);
            var (windowRow, windowColumn) = Math.DivRem(block % 9, 3);
            var (patchRow, patchColumn) = Math.DivRem(number / ImageEncoder.PlaneCount, 4);
            foreach (var input in lookups[lookup])
            {
                var (plane, pixel) = Math.DivRem(input, LabelledImages.PixelCount);
                var (row, column) = Math.DivRem(pixel, LabelledImages.Side);
                Assert.AreEqual(number % ImageEncoder.PlaneCount, plane);
                Assert.IsInRange(0, PatchSide - 1, row - (7 * windowRow) - (2 * patchRow));
                Assert.IsInRange(0, PatchSide - 1, column - (7 * windowColumn) - (2 * patchColumn));
            }
        }
    }

    // The candidates of a lookup stand at equal distances in the list of all sets of six pixels.
    [TestMethod]
    internal void ChoosePixels_TakesTheCandidateThatWouldClassifyTheMostImagesAlone()
    {
        const int lookupCount = LookupsPerBlock;
        var batch = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1))).Single();
        var images = batch.Labels.Select((label, image) => (Label: label, Inputs: batch.GetInputs(image))).ToArray();
        var distance = CountSets(PatchSide * PatchSide, InputsPerLookup) / (CandidateCount * lookupCount);

        var lookups = Wiring.ChoosePixels([batch], lookupCount);

        for (var lookup = 0; lookup < lookupCount; lookup++)
        {
            var (patch, plane) = Math.DivRem(lookup, ImageEncoder.PlaneCount);
            var candidates = Enumerable.Range(0, CandidateCount)
                .Select(candidate => FindSet(((candidate * lookupCount) + lookup) * distance, PatchSide * PatchSide, InputsPerLookup))
                .Select(pixels => Array.ConvertAll(pixels, pixel => GetInput(plane, patch, pixel)));
            Assert.AreSequenceEqual(candidates.MaxBy(CountRightAnswers), lookups[lookup]);
        }

        static int GetInput(int plane, int patch, int pixel)
        {
            var row = (patch / 4 * 2) + (pixel / PatchSide);
            var column = (patch % 4 * 2) + (pixel % PatchSide);
            return (((plane * LabelledImages.Side) + row) * LabelledImages.Side) + column;
        }

        int CountRightAnswers(int[] inputs)
        {
            return images.GroupBy(image => string.Concat(inputs.Select(input => image.Inputs[input])), image => image.Label)
                .Sum(labels => labels.CountBy(label => label).Max(count => count.Value));
        }
    }

    [TestMethod, CombinatorialData]
    internal void DealOutputs_TakesEveryOutputOnceInEveryRound(
        [CombinatorialValues(1, 2, 3, 5, 7)] int layerCount, [CombinatorialValues(9, 18, 36, 72)] int blockCount)
    {
        const int outputsPerUnit = CountingLayer.OutputsPerBlock / CountingBlock.UnitCount;
        var outputCount = layerCount * blockCount * CountingLayer.OutputsPerBlock;

        var lookups = Wiring.DealOutputs(outputCount, blockCount * LookupsPerBlock);

        foreach (var round in lookups.SelectMany(inputs => inputs).Chunk(outputCount).Where(round => round.Length == outputCount))
        {
            Assert.AreSequenceEqual(Enumerable.Range(0, outputCount), round.Order());
        }

        Assert.AreAllDistinct(lookups.Select(inputs => string.Join(' ', inputs.Order())));
        Assert.IsTrue(lookups.All(inputs => inputs.Select(input => input / outputsPerUnit).Distinct().Count() == InputsPerLookup));
    }

    // First come all sets without the last member, and then all sets with it.
    private static int[] FindSet(long place, int memberCount, int size)
    {
        var countWithoutLast = size == 0 ? 0 : CountSets(memberCount - 1, size);
        return size == 0 ? []
            : place < countWithoutLast ? FindSet(place, memberCount - 1, size)
            : [.. FindSet(place - countWithoutLast, memberCount - 1, size - 1), memberCount - 1];
    }

    private static long CountSets(int memberCount, int size)
    {
        return size > memberCount ? 0 : (long)(GetFactorial(memberCount) / (GetFactorial(size) * GetFactorial(memberCount - size)));
    }

    private static BigInteger GetFactorial(int number)
    {
        return Enumerable.Range(1, number).Aggregate(BigInteger.One, (product, factor) => product * factor);
    }
}
