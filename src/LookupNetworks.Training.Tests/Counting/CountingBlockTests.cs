using System.Numerics;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Counting;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed class CountingBlockTests
{
    private const int UnitCount = CountingBlock.UnitCount;
    private const int InputCount = 50;

    [TestMethod]
    [DataRow(5, 1)]
    [DataRow(300, 1)]
    [DataRow(300, 4)]
    internal void CountVotes_AddsTheVotesOfAllLookupsToTheOffset(int lookupCount, int lookupsPerTable)
    {
        var random = new Random(lookupCount);
        var bits = RandomBits.CreateVectors(InputCount, random);
        var block = RandomBlocks.Create(lookupCount, InputCount, random, lookupsPerTable);
        RandomBlocks.Train(block, bits, random);

        block.CountVotes(bits);

        var (inputs, tables, offsets) = block.ToLookupBlock(UnitCount, firstInput: 0);
        var expectedScores = from image in RandomBlocks.AllImages
                             from unit in Enumerable.Range(0, UnitCount)
                             select offsets[unit] + inputs.Zip(tables).Sum(lookup => GetVote(lookup.First, lookup.Second[unit], image));
        Assert.AreSequenceEqual(expectedScores, block.Scores.ToArray().Select(score => (int)score));

        int GetVote(int[] lookupInputs, ulong table, int image)
        {
            var address = lookupInputs.Index().Sum(input => RandomBits.GetBit(bits[input.Item], image) << input.Index);
            return (int)((table >> address) & 1);
        }
    }

    [TestMethod, CombinatorialData]
    internal void CreateHidden_AnyTwoUnitsVoteAlikeInHalfOfAllCases([CombinatorialValues(1, 4)] int lookupsPerTable)
    {
        const int lookupCount = NetworkShape.LookupsPerBlock;
        const int halfOfAllCases = lookupCount * 64 / 2;
        int[] inputs = [0, 1, 2, 3, 4, 5];

        var block = CountingBlock.CreateHidden(Enumerable.Repeat(inputs, lookupCount).ToArray(), lookupsPerTable);

        var tables = block.ToLookupBlock(UnitCount, firstInput: 0).Tables;
        for (var unit = 0; unit < UnitCount; unit++)
        {
            Assert.AreEqual(halfOfAllCases, tables.Sum(lookup => BitOperations.PopCount(lookup[unit])));
            for (var otherUnit = 0; otherUnit < unit; otherUnit++)
            {
                Assert.AreEqual(halfOfAllCases, tables.Sum(lookup => BitOperations.PopCount(lookup[unit] ^ lookup[otherUnit])));
            }
        }
    }

    // One step beyond the limits of 16 bits, a counter would change its sign.
    [TestMethod, CombinatorialData]
    internal void Learn_CountersStopAtTheirLimits([CombinatorialValues(-1, 1)] int direction)
    {
        var bits = RandomBits.CreateVectors(InputCount, new Random(1));
        var block = RandomBlocks.Create(lookupCount: 1, InputCount, new Random(1));
        block.Corrections.Fill((short)(direction * CountingBlock.MaximumCorrection));
        int[] firstImage = [0];
        block.CountVotes(bits);

        for (var round = 0; round < 2 * ushort.MaxValue / CountingBlock.MaximumCorrection; round++)
        {
            block.Learn(firstImage, balance: 0, below: null);
            block.CountVotes(bits);

            Assert.AreEqual(direction > 0 ? 1 : -1, block.Scores[0]);
        }
    }

    // Otherwise all lookups that see only the black border of the images would change their votes at the same moment.
    [TestMethod]
    internal void Learn_TeachesNothingToALookupWhosePixelsAreTheSameInAllImages()
    {
        var bits = RandomBits.CreateVectors(InputCount, new Random(1));
        bits.AsSpan(0, 2).Clear();
        var block = new CountingBlock([[0, 1], [2, 3]]);
        block.CountVotes(bits);
        block.Corrections.Fill(-1);

        block.Learn(RandomBlocks.AllImages, balance: 0, below: null);

        Assert.AreSequenceEqual([0b1111UL, 0b0000UL], block.ToLookupBlock(unitCount: 1, firstInput: 0).Tables.Select(tables => tables[0]));
    }

    // The first image reaches both addresses of the first table, but only one of the second.
    [TestMethod]
    internal void Learn_TeachesAllLookupsWithTheSameTable()
    {
        var onlyFirstImage = Vector256.Create(1UL, 0, 0, 0);
        var block = new CountingBlock([[0], [1], [0], [0]], lookupsPerTable: 2);
        block.CountVotes([onlyFirstImage, ~onlyFirstImage]);
        block.Corrections.Fill(-1);
        int[] firstImage = [0];

        block.Learn(firstImage, balance: 0, below: null);

        Assert.AreSequenceEqual(
            [0b00UL, 0b00UL, 0b01UL, 0b01UL], block.ToLookupBlock(unitCount: 1, firstInput: 0).Tables.Select(tables => tables[0]));
    }

    // An offset counts in steps of 1/1024 of a vote.
    [TestMethod]
    internal void Learn_MovesOffsetsByCorrectionsAndAgainstScores()
    {
        const int vote = 1024;
        var random = new Random(1);
        var bits = RandomBits.CreateVectors(InputCount, random);
        var block = RandomBlocks.Create(lookupCount: 128, InputCount, random);
        RandomBlocks.Train(block, bits, random);
        block.CountVotes(bits);
        block.Corrections.Fill(vote);
        int[] images = [0, 1, 2];
        var expectedOffsets = GetOffsets(block)
            .Select((offset, unit) => offset + images.Sum(image => 1 - (2 * Math.Sign(block.Scores[(image * UnitCount) + unit])))).ToArray();

        block.Learn(images, balance: 2 * vote, below: null);

        Assert.AreSequenceEqual(expectedOffsets, GetOffsets(block));
    }

    [TestMethod]
    internal void Constructor_RejectsMoreVotesThanAScoreCanHold()
    {
        int[] firstInput = [0];
        var inputs = Enumerable.Repeat(firstInput, short.MaxValue + 1).ToArray();

        _ = new CountingBlock(inputs[1..]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CountingBlock(inputs));
    }

    [TestMethod]
    internal void ToLookupBlock_ShiftsTheInputs()
    {
        var block = new CountingBlock([[0, 3], [2, 1]]);

        Assert.AreEquivalent(new int[][] { [100, 103], [102, 101] }, block.ToLookupBlock(unitCount: 1, firstInput: 100).Inputs);
    }

    private static int[] GetOffsets(CountingBlock block)
    {
        return block.ToLookupBlock(UnitCount, firstInput: 0).Offsets;
    }
}
