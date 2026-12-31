using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// A lookup reads a few input bits, which form an address of up to eight digits. The first input is the lowest digit.
internal static class AddressReader
{
    private const int GroupCount = ImageBatch.GroupCount;

    // Takes the bits of 256 images, and writes one address per image.
    internal static void Read(ReadOnlySpan<Vector256<ulong>> bits, ReadOnlySpan<int> inputs, Span<byte> addresses)
    {
        var masks = MemoryMarshal.Cast<Vector256<ulong>, uint>(bits);
        for (var group = 0; group < GroupCount; group++)
        {
            var groupAddresses = Vector256<byte>.Zero;
            for (var digit = 0; digit < inputs.Length; digit++)
            {
                groupAddresses |= ToLanes(masks[(inputs[digit] * GroupCount) + group]) & Vector256.Create((byte)(1 << digit));
            }

            groupAddresses.CopyTo(addresses[(group * ImageBatch.GroupSize)..]);
        }
    }

    // All bits of lane n are set if bit n is set. Both halves of the vector read their own copy of the bits, which is faster to shuffle.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<byte> ToLanes(uint bits)
    {
        var byteOfLane = Vector256.Create(0x0000000000000000UL, 0x0101010101010101, 0x1212121212121212, 0x1313131313131313).AsByte();
        var bitOfLane = Vector256.Create(0x8040201008040201).AsByte();
        return Vector256.Equals(Vector256.Shuffle(Vector256.Create(bits).AsByte(), byteOfLane) & bitOfLane, bitOfLane);
    }
}
