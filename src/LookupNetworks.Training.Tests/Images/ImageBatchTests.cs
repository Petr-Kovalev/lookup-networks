using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Images;

[TestClass]
internal sealed class ImageBatchTests
{
    [TestMethod]
    internal void CreateAll_KeepsTheOrderOfTheImagesAndTheirLabels()
    {
        const int incompleteBatchSize = 10;
        var images = RandomBits.CreateImages((2 * ImageBatch.Size) + incompleteBatchSize, new Random(1));

        var batches = ImageBatch.CreateAll(images);

        Assert.AreSequenceEqual([ImageBatch.Size, ImageBatch.Size, incompleteBatchSize], batches.Select(batch => batch.Labels.Length));
        var expectedImages = images.Labels.Select((label, image) => Describe(label, images.GetPixels(image).ToArray()));
        var batchImages = batches.SelectMany(batch => batch.Labels.Select((label, image) => Describe(label, GetPixels(batch, image))));
        Assert.AreSequenceEqual(expectedImages, batchImages);
    }

    [TestMethod]
    internal void GetInputs_ReadsTheBitsOfOneImage()
    {
        var batch = ImageBatch.CreateAll(RandomBits.CreateImages(ImageBatch.Size, new Random(1))).Single();

        foreach (var image in new[] { 0, 63, 64, ImageBatch.Size - 1 })
        {
            Assert.AreSequenceEqual(batch.Inputs.Select(input => (byte)RandomBits.GetBit(input, image)), batch.GetInputs(image));
        }
    }

    private static byte[] GetPixels(ImageBatch batch, int image)
    {
        var (group, lane) = Math.DivRem(image, ImageBatch.GroupSize);
        return Enumerable.Range(0, LabelledImages.PixelCount).Select(pixel => batch.GetPixels(pixel, group)[lane]).ToArray();
    }

    private static string Describe(byte label, byte[] pixels)
    {
        return $"{label}: {Convert.ToHexString(pixels)}";
    }
}
