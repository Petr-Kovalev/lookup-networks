using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Tests;

// The left half shows a bar that stands or lies, and so does the right half. The class tells whether the two bars point in different
// directions, so neither half says anything about the class on its own.
internal static class DistantClues
{
    private const int HalfSide = LabelledImages.Side / 2;
    private const int BarLength = 9;
    private const int NoiseLimit = 60;

    internal static LabelledImages Create(int count, Random random)
    {
        var images = new LabelledImages(new byte[count * LabelledImages.PixelCount], new byte[count]);
        for (var image = 0; image < count; image++)
        {
            var pixels = images.Pixels.AsSpan(image * LabelledImages.PixelCount, LabelledImages.PixelCount);
            foreach (ref var pixel in pixels)
            {
                pixel = (byte)random.Next(NoiseLimit);
            }

            images.Labels[image] = (byte)(DrawBar(pixels, firstColumn: 0, random) ^ DrawBar(pixels, HalfSide, random));
        }

        return images;
    }

    // Returns 1 if the bar stands.
    private static int DrawBar(Span<byte> pixels, int firstColumn, Random random)
    {
        var isStanding = random.Next(2);
        var row = (HalfSide / 2) + random.Next(HalfSide);
        var column = firstColumn + 2 + random.Next(2);
        for (var step = 0; step < BarLength; step++)
        {
            var (barRow, barColumn) = isStanding == 1 ? (row + step - (BarLength / 2), column + (BarLength / 2)) : (row, column + step);
            pixels[(barRow * LabelledImages.Side) + barColumn] = byte.MaxValue;
        }

        return isStanding;
    }
}
