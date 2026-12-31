using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Images;

// Arranges the images of a batch for vectors: one vector holds the same pixel of 32 images. Vector number: group of images * 784 + pixel.
internal static class PixelLoader
{
    internal const int VectorCount = ImageBatch.GroupCount * PixelCount;

    private const int GroupSize = ImageBatch.GroupSize;
    private const int PixelCount = LabelledImages.PixelCount;
    private const int PartsPerImage = PixelCount / ByteSquares.Side;

    // The last image fills up an incomplete batch.
    internal static void Load(LabelledImages images, int firstImage, Span<Vector256<byte>> pixels)
    {
        // The processor waits for memory much longer if it reads many images in turns, so every image is copied first.
        Span<Vector128<byte>> parts = stackalloc Vector128<byte>[GroupSize * PartsPerImage];
        for (var group = 0; group < ImageBatch.GroupCount; group++)
        {
            for (var i = 0; i < GroupSize; i++)
            {
                var image = Math.Min(firstImage + (group * GroupSize) + i, images.Count - 1);
                images.GetPixels(image).CopyTo(MemoryMarshal.AsBytes(parts.Slice(i * PartsPerImage, PartsPerImage)));
            }

            Transpose(parts, pixels.Slice(group * PixelCount, PixelCount));
        }
    }

    private static void Transpose(ReadOnlySpan<Vector128<byte>> parts, Span<Vector256<byte>> pixels)
    {
        for (var part = 0; part < PartsPerImage; part++)
        {
            var squares = pixels.Slice(part * ByteSquares.Side, ByteSquares.Side);
            for (var i = 0; i < squares.Length; i++)
            {
                squares[i] = Vector256.Create(parts[(i * PartsPerImage) + part], parts[((ByteSquares.Side + i) * PartsPerImage) + part]);
            }

            ByteSquares.Transpose(squares);
        }
    }
}
