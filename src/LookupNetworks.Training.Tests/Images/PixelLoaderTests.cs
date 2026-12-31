using System.Runtime.Intrinsics;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Images;

[TestClass]
internal sealed class PixelLoaderTests
{
    [TestMethod]
    [DataRow(20)]
    [DataRow(290)]
    internal void Load_PutsTheSamePixelOf32ImagesIntoOneVector(int firstImage)
    {
        var images = RandomBits.CreateImages(300, new Random(1));
        var pixels = new Vector256<byte>[PixelLoader.VectorCount];

        PixelLoader.Load(images, firstImage, pixels);

        for (var position = 0; position < ImageBatch.Size; position++)
        {
            var (group, lane) = Math.DivRem(position, ImageBatch.GroupSize);
            var vectors = pixels.AsSpan(group * LabelledImages.PixelCount, LabelledImages.PixelCount).ToArray();
            var expectedImage = Math.Min(firstImage + position, images.Count - 1);
            Assert.AreSequenceEqual(images.GetPixels(expectedImage).ToArray(), vectors.Select(vector => vector[lane]));
        }
    }
}
