using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Images;

// Up to 256 images as grey pixels and as bits. Every input is one vector, whose bit n belongs to image n.
internal sealed record ImageBatch(Vector256<byte>[] Pixels, Vector256<ulong>[] Inputs, byte[] Labels)
{
    internal const int Size = 256;

    // A vector holds one byte for each image of a group.
    internal const int GroupSize = 32;
    internal const int GroupCount = Size / GroupSize;

    // Keeps the order of the images.
    internal static ImageBatch[] CreateAll(LabelledImages images)
    {
        var labels = images.Labels.Chunk(Size).ToArray();
        var batches = new ImageBatch[labels.Length];
        using var encoders = new ThreadLocal<ImageEncoder>(() => new ImageEncoder());
        Parallel.For(0, batches.Length, index =>
        {
            var pixels = new Vector256<byte>[PixelLoader.VectorCount];
            var inputs = new Vector256<ulong>[ImageEncoder.InputCount];
            PixelLoader.Load(images, index * Size, pixels);
            encoders.Value!.Encode(pixels, inputs);
            batches[index] = new ImageBatch(pixels, inputs, labels[index]);
        });
        return batches;
    }

    // Returns the same pixel of all images in a group.
    internal ReadOnlySpan<byte> GetPixels(int pixel, int group)
    {
        return MemoryMarshal.AsBytes(Pixels.AsSpan((group * LabelledImages.PixelCount) + pixel, 1));
    }

    // Returns 0 or 1 for every input of one image.
    internal byte[] GetInputs(int image)
    {
        var (element, bit) = Math.DivRem(image, 64);
        return Array.ConvertAll(Inputs, input => (byte)((input[element] >> bit) & 1));
    }
}
