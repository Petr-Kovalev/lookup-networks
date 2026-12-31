using System.Numerics.Tensors;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// What the hidden layers tell all layers above them, and the pulls that come back. The blocks of the first layer come first.
internal sealed class HiddenOutputs
{
    private const int OutputsPerBlock = CountingLayer.OutputsPerBlock;

    // By output and corrected image.
    private readonly int[] _pulls;
    private readonly Lock[] _pullLocks;

    internal HiddenOutputs(int blockCount)
    {
        Bits = new Vector256<ulong>[blockCount * OutputsPerBlock];
        _pulls = new int[Bits.Length * ImageBatch.Size];
        _pullLocks = Enumerable.Range(0, blockCount).Select(_ => new Lock()).ToArray();
    }

    // By block, unit and level.
    internal Vector256<ulong>[] Bits { get; }

    internal Span<Vector256<ulong>> GetBits(int block)
    {
        return Bits.AsSpan(block * OutputsPerBlock, OutputsPerBlock);
    }

    // Tells for every corrected image how much a layer above would gain by this output. Several lookups can do so at the same time.
    internal void AddPulls(int output, ReadOnlySpan<int> pulls)
    {
        var sums = _pulls.AsSpan(output * pulls.Length, pulls.Length);
        lock (_pullLocks[output / OutputsPerBlock])
        {
            TensorPrimitives.Add(sums, pulls, sums);
        }
    }

    internal Span<int> GetPulls(int block, int imageCount)
    {
        var pullCount = OutputsPerBlock * imageCount;
        return _pulls.AsSpan(block * pullCount, pullCount);
    }
}
