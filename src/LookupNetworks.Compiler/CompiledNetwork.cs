using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using LookupNetworks.Compiler.Code;

namespace LookupNetworks.Compiler;

// The logic of a network as machine code in memory. Any number of threads can use it at the same time.
public sealed class CompiledNetwork : IDisposable
{
    public const int BatchSize = 256;

    // More batches spread the cost of fetching the instructions, until their data outgrows the caches.
    internal const int MaximumBatchCount = 16;

    private const int LaneSize = 64;

    private readonly int _slotCount;
    private readonly int _scratchCount;
    private readonly ProgramOutput[] _classDigits;
    private readonly ExecutableMemory _code;

    internal CompiledNetwork(MachineCode machineCode)
    {
        if (!IsSupported)
        {
            throw new PlatformNotSupportedException("The machine code needs 64-bit Windows and a processor with AVX2.");
        }

        InputCount = machineCode.InputCount;
        _slotCount = machineCode.SlotCount;
        _scratchCount = machineCode.ScratchCount;
        _classDigits = machineCode.ClassDigits;
        _code = new ExecutableMemory(machineCode.Instructions);
    }

    public static bool IsSupported => OperatingSystem.IsWindows() && Avx2.X64.IsSupported;

    public int InputCount { get; }

    // The file can do everything that a program can, so it has to come from a source that you trust.
    public static CompiledNetwork Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return new CompiledNetwork(MachineCode.Load(stream));
    }

    // Every batch of 256 samples takes one vector per input, and bit n of these vectors belongs to sample n of the batch.
    public void Classify(ReadOnlySpan<Vector256<ulong>> inputs, Span<int> classes)
    {
        const int maximumSampleCount = MaximumBatchCount * BatchSize;
        var totalBatchCount = GetBatchCount(classes.Length);
        ArgumentOutOfRangeException.ThrowIfNotEqual(inputs.Length, (long)totalBatchCount * InputCount);
        var vectorCount = _scratchCount + (Math.Min(MaximumBatchCount, totalBatchCount) * _slotCount);
        var memory = ArrayPool<Vector256<ulong>>.Shared.Rent(vectorCount + 1);

        // Vectors that cross the border of a cache line take longer, and an array can start anywhere.
        // If the garbage collector moves it afterwards, only the speed is lost.
        var bytesToSkip = (int)(-Marshal.UnsafeAddrOfPinnedArrayElement(memory, 0) & (Vector256<byte>.Count - 1));
        var workspace = MemoryMarshal.Cast<byte, Vector256<ulong>>(MemoryMarshal.AsBytes(memory.AsSpan())[bytesToSkip..]);
        while (!classes.IsEmpty)
        {
            var sampleCount = Math.Min(maximumSampleCount, classes.Length);
            var inputVectorCount = GetBatchCount(sampleCount) * InputCount;
            ClassifyBatches(inputs[..inputVectorCount], classes[..sampleCount], workspace);
            classes = classes[sampleCount..];
            inputs = inputs[inputVectorCount..];
        }

        ArrayPool<Vector256<ulong>>.Shared.Return(memory);
    }

    public void Dispose()
    {
        ((IDisposable)_code).Dispose();
    }

    private void ClassifyBatches(ReadOnlySpan<Vector256<ulong>> inputs, Span<int> classes, Span<Vector256<ulong>> workspace)
    {
        var batchCount = GetBatchCount(classes.Length);
        var slots = workspace[_scratchCount..];
        _code.Run(inputs, slots, scratch: workspace, batchCount);
        classes.Clear();
        for (var batch = 0; batch < batchCount; batch++)
        {
            var batchClasses = classes[(batch * BatchSize)..Math.Min((batch + 1) * BatchSize, classes.Length)];
            foreach (var (digit, output) in _classDigits.Index())
            {
                var values = output.Location switch
                {
                    { Storage: Storage.Input, Index: var input } => inputs[(batch * InputCount) + input],
                    { Index: var slot } => slots[(batch * _slotCount) + slot],
                    null => Vector256<ulong>.Zero
                };
                AddDigit(output.IsInverted ? ~values : values, digit, batchClasses);
            }
        }
    }

    private static void AddDigit(Vector256<ulong> values, int digit, Span<int> classes)
    {
        for (var firstSample = 0; firstSample < classes.Length; firstSample += LaneSize)
        {
            var lane = values[firstSample / LaneSize];
            foreach (ref var sampleClass in classes[firstSample..Math.Min(firstSample + LaneSize, classes.Length)])
            {
                sampleClass |= (int)(lane & 1) << digit;
                lane >>= 1;
            }
        }
    }

    private static int GetBatchCount(int sampleCount)
    {
        return (int)((sampleCount + (BatchSize - 1L)) / BatchSize);
    }
}
