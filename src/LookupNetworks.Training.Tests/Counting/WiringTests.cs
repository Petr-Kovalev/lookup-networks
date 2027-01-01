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
    private const int LookupsPerTable = 4;
    private const int CandidateCount = 16;
    private const int PatchSide = 8;

    // From an input of the first lookup of a table to the same place of all four.
    private static readonly int[] Steps = [0, 1, LabelledImages.Side, LabelledImages.Side + 1];

    [TestMethod]
    internal void ChoosePixels_EveryBlockReadsAllCornersOfItsWindowInAllKindsOfBits()
    {
        var batches = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1)));

        var lookups = Wiring.ChoosePixels(batches, 10 * LookupsPerBlock);

        foreach (var (table, firstLookup) in lookups.Chunk(LookupsPerTable).Select(tableLookups => tableLookups[0]).Index())
        {
            var (block, number) = Math.DivRem(table, LookupsPerBlock / LookupsPerTable);
            var (windowRow, windowColumn) = Math.DivRem(block % 9, 3);
            var (cornerRow, cornerColumn) = Math.DivRem(number / ImageEncoder.PlaneCount, 2);
            foreach (var input in firstLookup)
            {
                var (plane, pixel) = Math.DivRem(input, LabelledImages.PixelCount);
                var (row, column) = Math.DivRem(pixel, LabelledImages.Side);
                Assert.AreEqual(number % ImageEncoder.PlaneCount, plane);
                Assert.IsInRange(0, PatchSide - 1, row - (7 * windowRow) - (5 * cornerRow));
                Assert.IsInRange(0, PatchSide - 1, column - (7 * windowColumn) - (5 * cornerColumn));
            }
        }
    }

    [TestMethod]
    internal void ChoosePixels_LookupsOfATableReadTheSamePlacesOnePixelApart()
    {
        var batches = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1)));

        var lookups = Wiring.ChoosePixels(batches, LookupsPerBlock);

        foreach (var tableLookups in lookups.Chunk(LookupsPerTable))
        {
            Assert.AreSequenceEqual(
                Steps.SelectMany(step => tableLookups[0].Select(input => input + step)), tableLookups.SelectMany(inputs => inputs));
        }
    }

    // The candidates of a table stand at equal distances in the list of all sets of six pixels.
    [TestMethod]
    internal void ChoosePixels_TakesTheCandidateWhoseLookupsWouldClassifyTheMostImagesAlone()
    {
        const int tableCount = LookupsPerBlock / LookupsPerTable;
        var batch = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1))).Single();
        var images = batch.Labels.Select((label, image) => (Label: label, Inputs: batch.GetInputs(image))).ToArray();
        var distance = CountSets(PatchSide * PatchSide, InputsPerLookup) / (CandidateCount * tableCount);

        var lookups = Wiring.ChoosePixels([batch], LookupsPerBlock);

        foreach (var (table, tableLookups) in lookups.Chunk(LookupsPerTable).Index())
        {
            var (corner, plane) = Math.DivRem(table, ImageEncoder.PlaneCount);
            var candidates = Enumerable.Range(0, CandidateCount)
                .Select(candidate => FindSet(((candidate * tableCount) + table) * distance, PatchSide * PatchSide, InputsPerLookup))
                .Select(pixels => Array.ConvertAll(pixels, pixel => GetInput(plane, corner, pixel)));
            Assert.AreSequenceEqual(candidates.MaxBy(CountRightAnswers), tableLookups[0]);
        }

        static int GetInput(int plane, int corner, int pixel)
        {
            var row = (corner / 2 * 5) + (pixel / PatchSide);
            var column = (corner % 2 * 5) + (pixel % PatchSide);
            return (((plane * LabelledImages.Side) + row) * LabelledImages.Side) + column;
        }

        int CountRightAnswers(int[] firstInputs)
        {
            return Steps.Sum(step => images
                .GroupBy(image => string.Concat(firstInputs.Select(input => image.Inputs[input + step])), image => image.Label)
                .Sum(labels => labels.CountBy(label => label).Max(count => count.Value)));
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
