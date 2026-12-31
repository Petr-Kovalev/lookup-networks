using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Networks;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// A hidden layer. Every unit tells the layers above which of three levels its score reaches, so more than its sign is passed on.
internal sealed class CountingLayer
{
    internal const int OutputsPerBlock = CountingBlock.UnitCount * LevelCount;

    private const int LevelCount = 3;

    private readonly CountingBlock[] _blocks;
    private readonly HiddenOutputs _outputs;
    private readonly int _firstBlock;
    private readonly int _spread;
    private readonly int[] _levels;
    private readonly int _pullDivisor;

    // The pulls of many votes add up like random steps. Divided by the root of their number, they stay about equally strong at any depth.
    internal CountingLayer(CountingBlock[] blocks, HiddenOutputs outputs, int firstBlock, int votesPerOutput)
    {
        _blocks = blocks;
        _outputs = outputs;
        _firstBlock = firstBlock;
        _spread = blocks[0].Spread;
        _levels = [_spread, 0, -_spread];
        _pullDivisor = CountingBlock.GetRoot(votesPerOutput);
    }

    internal void CountVotes(Vector256<ulong>[] inputs)
    {
        Parallel.For(0, _blocks.Length, block =>
        {
            _blocks[block].CountVotes(inputs);
            WriteOutputs(_blocks[block].Scores, _outputs.GetBits(_firstBlock + block));
        });
    }

    // Uses up the pulls of the layers above, which have learned from the same images.
    internal void Learn(int[] images, int strength, HiddenOutputs? below)
    {
        Parallel.For(0, _blocks.Length, block =>
        {
            var pulls = _outputs.GetPulls(_firstBlock + block, images.Length);
            CorrectUnits(_blocks[block], images, pulls);
            pulls.Clear();
            _blocks[block].Learn(images, strength, below);
        });
    }

    internal HiddenLayer ToHiddenLayer(int firstInput)
    {
        return new HiddenLayer(Array.ConvertAll(_blocks, block => block.ToLookupBlock(CountingBlock.UnitCount, firstInput)), _levels);
    }

    private void WriteOutputs(ReadOnlySpan<short> scores, Span<Vector256<ulong>> outputs)
    {
        const int groupCount = ImageBatch.GroupCount;
        var scoresOfImages = MemoryMarshal.Cast<short, Vector256<short>>(scores);
        var masks = MemoryMarshal.Cast<Vector256<ulong>, uint>(outputs);
        Span<Vector256<byte>> squares = stackalloc Vector256<byte>[ByteSquares.Side];
        for (var group = 0; group < groupCount; group++)
        {
            for (var i = 0; i < squares.Length; i++)
            {
                var image = (group * ImageBatch.GroupSize) + i;
                squares[i] = Vector256.NarrowWithSaturation(scoresOfImages[image], scoresOfImages[image + ByteSquares.Side]).AsByte();
            }

            ByteSquares.Transpose(squares);
            for (var output = 0; output < OutputsPerBlock; output++)
            {
                var (unit, level) = Math.DivRem(output, LevelCount);
                var isReached = Vector256.GreaterThanOrEqual(squares[unit].AsSByte(), Vector256.Create((sbyte)_levels[level]));
                masks[(output * groupCount) + group] = isReached.ExtractMostSignificantBits();
            }
        }
    }

    // Only levels that a slightly different score would cross count.
    private void CorrectUnits(CountingBlock block, int[] images, ReadOnlySpan<int> pulls)
    {
        var scores = block.Scores;
        var corrections = block.Corrections;
        for (var unit = 0; unit < CountingBlock.UnitCount; unit++)
        {
            for (var i = 0; i < images.Length; i++)
            {
                var position = (images[i] * CountingBlock.UnitCount) + unit;
                var pull = 0L;
                for (var level = 0; level < LevelCount; level++)
                {
                    var isNear = Math.Abs(scores[position] - _levels[level]) <= _spread;
                    pull += isNear ? pulls[(((unit * LevelCount) + level) * images.Length) + i] : 0;
                }

                corrections[position] = (short)Math.Clamp(
                    pull / _pullDivisor, -CountingBlock.MaximumCorrection, CountingBlock.MaximumCorrection);
            }
        }
    }
}
