using System.Runtime.Intrinsics;
using LookupNetworks.Training.Counting;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed class CountingLayerTests
{
    private const int UnitCount = CountingBlock.UnitCount;
    private const int LookupCount = 128;
    private const int InputCount = 50;
    private const int Spread = 5;
    private const int VotesPerOutput = 16;
    private const int PullDivisor = 4;

    private static readonly int[] Levels = [Spread, 0, -Spread];

    // Images that are clearly right need no corrections.
    private static readonly int[] CorrectedImages = RandomBlocks.AllImages.Where(image => image % 3 != 0).ToArray();

    [TestMethod]
    internal void Outputs_TellWhichLevelsTheScoresReach()
    {
        var random = new Random(1);
        var inputs = RandomBits.CreateVectors(InputCount, random);
        var block = RandomBlocks.Create(LookupCount, InputCount, random);
        RandomBlocks.Train(block, inputs, random);
        var outputs = new HiddenOutputs(blockCount: 1);

        new CountingLayer([block], outputs, firstBlock: 0, VotesPerOutput).CountVotes(inputs);

        foreach (var image in RandomBlocks.AllImages)
        {
            var scores = block.Scores.Slice(image * UnitCount, UnitCount).ToArray();
            var expectedOutputs = from score in scores from level in Levels select score >= level ? 1 : 0;
            Assert.AreSequenceEqual(expectedOutputs, outputs.Bits.Select(output => RandomBits.GetBit(output, image)));
        }
    }

    // The scores of so many lookups do not fit into the signed bytes that the levels are compared with.
    [TestMethod, CombinatorialData]
    internal void Outputs_AreRightForLargeScores([CombinatorialValues(-1, 1)] int direction)
    {
        var random = new Random(1);
        var inputs = RandomBits.CreateVectors(InputCount, random);
        var block = RandomBlocks.Create(lookupCount: 512, InputCount, random);
        block.Corrections.Fill((short)direction);
        block.CountVotes(inputs);
        block.Learn(RandomBlocks.AllImages, balance: 0, below: null);
        var outputs = new HiddenOutputs(blockCount: 1);

        new CountingLayer([block], outputs, firstBlock: 0, VotesPerOutput).CountVotes(inputs);

        var expectedOutput = direction > 0 ? Vector256<ulong>.AllBitsSet : Vector256<ulong>.Zero;
        Assert.AreSequenceEqual(Enumerable.Repeat(expectedOutput, CountingLayer.OutputsPerBlock), outputs.Bits);
    }

    // Tries out what every single output would change, instead of reading it from the tables. The next block also reads another layer.
    [TestMethod, CombinatorialData]
    internal void Learn_CorrectsUnitsByWhatTheirOutputsWouldChange(
        [CombinatorialValues(1, 30, CountingBlock.MaximumCorrection)] int maximumCorrection)
    {
        var random = new Random(maximumCorrection);
        var inputs = RandomBits.CreateVectors(InputCount, random);
        var block = RandomBlocks.Create(LookupCount, InputCount, random);
        RandomBlocks.Train(block, inputs, random);
        var outputs = new HiddenOutputs(blockCount: 2);
        RandomBits.CreateVectors(CountingLayer.OutputsPerBlock, random).CopyTo(outputs.GetBits(0));
        var layer = new CountingLayer([block], outputs, firstBlock: 1, VotesPerOutput);
        layer.CountVotes(inputs);
        var nextBlock = RandomBlocks.Create(lookupCount: 80, outputs.Bits.Length, random);
        RandomBlocks.Train(nextBlock, outputs.Bits, random);

        // Nothing of the first round may be left in the second one.
        for (var round = 0; round < 2; round++)
        {
            layer.CountVotes(inputs);
            RandomBlocks.SetCorrections(nextBlock, maximumCorrection, random);
            var expectedCorrections = GetExpectedCorrections(block, outputs, nextBlock);

            nextBlock.CountVotes(outputs.Bits);
            nextBlock.Learn(CorrectedImages, balance: 0, below: outputs);
            layer.Learn(CorrectedImages, strength: 0, below: null);

            var corrections = CorrectedImages.SelectMany(image => block.Corrections.Slice(image * UnitCount, UnitCount).ToArray());
            Assert.AreSequenceEqual(expectedCorrections, corrections.Select(correction => (int)correction));
        }
    }

    private static int[] GetExpectedCorrections(CountingBlock block, HiddenOutputs outputs, CountingBlock nextBlock)
    {
        var pulls = Enumerable.Range(0, CountingLayer.OutputsPerBlock)
            .Select(output => TryOut(nextBlock, outputs.Bits, CountingLayer.OutputsPerBlock + output)).ToArray();
        var corrections = new int[CorrectedImages.Length * UnitCount];
        for (var position = 0; position < corrections.Length; position++)
        {
            var (image, unit) = (CorrectedImages[position / UnitCount], position % UnitCount);
            var score = block.Scores[(image * UnitCount) + unit];
            var nearLevels = Levels.Index().Where(level => Math.Abs(score - level.Item) <= Spread);
            var pull = nearLevels.Sum(level => pulls[(unit * Levels.Length) + level.Index][image]);
            var correction = pull / PullDivisor;
            corrections[position] = Math.Clamp(correction, -CountingBlock.MaximumCorrection, CountingBlock.MaximumCorrection);
        }

        return corrections;
    }

    // Tells for every image how much the weighted scores are higher with this output than without it.
    private static int[] TryOut(CountingBlock block, Vector256<ulong>[] outputs, int output)
    {
        var scoresWithOutput = GetWeightedScores(Vector256<ulong>.AllBitsSet);
        var scoresWithoutOutput = GetWeightedScores(Vector256<ulong>.Zero);
        return scoresWithOutput.Zip(scoresWithoutOutput, (with, without) => with - without).ToArray();

        int[] GetWeightedScores(Vector256<ulong> values)
        {
            Vector256<ulong>[] changedOutputs = [.. outputs];
            changedOutputs[output] = values;
            block.CountVotes(changedOutputs);
            return Array.ConvertAll(RandomBlocks.AllImages, image => Enumerable.Range(image * UnitCount, UnitCount)
                .Sum(position => block.Scores[position] * block.Corrections[position]));
        }
    }
}
