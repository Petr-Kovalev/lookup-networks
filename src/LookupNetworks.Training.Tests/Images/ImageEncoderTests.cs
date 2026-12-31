using System.Runtime.Intrinsics;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Images;

[TestClass]
internal sealed class ImageEncoderTests
{
    private const int Side = LabelledImages.Side;

    private static readonly LabelledImages Images = CreateImagesOfAllContrasts();
    private static readonly Vector256<ulong>[] Inputs = Encode();

    [TestMethod]
    internal void Encode_ComparesPixelsWithThresholdsAndNeighbours()
    {
        foreach (var image in Enumerable.Range(0, Images.Count))
        {
            var expectedBits = EncodePlainly(Images.GetPixels(image).ToArray());
            Assert.AreSequenceEqual(expectedBits, Inputs.Select(input => RandomBits.GetBit(input, image)));
        }
    }

    private static Vector256<ulong>[] Encode()
    {
        var pixels = new Vector256<byte>[PixelLoader.VectorCount];
        var inputs = new Vector256<ulong>[ImageEncoder.InputCount];
        PixelLoader.Load(Images, firstImage: 0, pixels);
        new ImageEncoder().Encode(pixels, inputs);
        return inputs;
    }

    // From images without any contrast up to plain noise.
    private static LabelledImages CreateImagesOfAllContrasts()
    {
        var images = RandomBits.CreateImages(ImageBatch.Size, new Random(1));
        for (var image = 0; image < images.Count; image++)
        {
            foreach (ref var pixel in images.GetPixels(image))
            {
                pixel = (byte)(image + ((pixel - image) * (image % 16) / 15));
            }
        }

        return images;
    }

    private static IEnumerable<int> EncodePlainly(byte[] pixels)
    {
        (Func<int, int, int> GetValue, int Threshold)[] planes =
        [
            (GetPixel, 160),
            (GetPixel, 32),
            ((row, column) => GetPixel(row, column) - AverageSurroundings(row, column), 6),
            ((row, column) => AverageSurroundings(row, column) - GetPixel(row, column), 6),
            ((row, column) => GetPixel(row, column + 1) - GetPixel(row, column - 1), 32),
            ((row, column) => GetPixel(row + 1, column) - GetPixel(row - 1, column), 32),
            ((row, column) => GetPixel(row, column - 1) - GetPixel(row, column + 1), 32),
            ((row, column) => GetPixel(row - 1, column) - GetPixel(row + 1, column), 32)
        ];
        return from plane in planes
               from row in Enumerable.Range(0, Side)
               from column in Enumerable.Range(0, Side)
               select plane.GetValue(row, column) >= plane.Threshold ? 1 : 0;

        int GetPixel(int row, int column)
        {
            var isInside = row is >= 0 and < Side && column is >= 0 and < Side;
            return isInside ? pixels[(row * Side) + column] : 0;
        }

        int AverageSurroundings(int row, int column)
        {
            return Average(
                Average(GetPixel(row, column - 2), GetPixel(row, column + 2)), Average(GetPixel(row - 2, column), GetPixel(row + 2, column)));
        }

        static int Average(int first, int second)
        {
            return (first + second + 1) / 2;
        }
    }
}
