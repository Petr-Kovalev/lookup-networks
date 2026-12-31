using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Tests;

internal static class RandomBits
{
    // Every bit is on with a probability of one half.
    internal static Vector256<ulong>[] CreateVectors(int count, Random random)
    {
        var vectors = new Vector256<ulong>[count];
        random.NextBytes(MemoryMarshal.AsBytes(vectors.AsSpan()));
        return vectors;
    }

    internal static LabelledImages CreateImages(int count, Random random)
    {
        var images = new LabelledImages(new byte[count * LabelledImages.PixelCount], new byte[count]);
        random.NextBytes(images.Pixels);
        foreach (ref var label in images.Labels.AsSpan())
        {
            label = (byte)random.Next(LabelledImages.ClassCount);
        }

        return images;
    }

    internal static int GetBit(Vector256<ulong> bits, int position)
    {
        return (int)((bits[position / 64] >> (position % 64)) & 1);
    }
}
