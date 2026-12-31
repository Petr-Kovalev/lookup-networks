using System.Buffers.Binary;
using System.IO.Compression;
using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Tests.Datasets;

[TestClass]
internal sealed class LabelledImagesTests
{
    private const byte ByteType = 0x08;
    private const byte IntegerType = 0x0C;
    private const string Part = "test";
    private const string ImagesFile = $"{Part}-images.gz";
    private const string LabelsFile = $"{Part}-labels.gz";

    [TestMethod]
    internal void Load_ReadsImagesAndClasses()
    {
        using var directory = new TemporaryDirectory();
        var images = RandomBits.CreateImages(3, new Random(1));
        WriteImages(directory, images);
        WriteFile(directory, LabelsFile, ByteType, [3], images.Labels);

        var loadedImages = LabelledImages.Load(directory.FullName, Part);

        Assert.AreSequenceEqual(images.Pixels, loadedImages.Pixels);
        Assert.AreSequenceEqual(images.Labels, loadedImages.Labels);
    }

    [TestMethod]
    internal void Load_FindsTheClassAmongOtherFacts()
    {
        using var directory = new TemporaryDirectory();
        WriteImages(directory, RandomBits.CreateImages(2, new Random(1)));
        int[] facts = [7, 1, 100_000, 3, 9, 0, 0, 0];
        var numbers = new byte[2 * facts.Length * sizeof(int)];
        foreach (var (index, fact) in facts.Index())
        {
            BinaryPrimitives.WriteInt32BigEndian(numbers.AsSpan(index * sizeof(int)), fact);
        }

        WriteFile(directory, LabelsFile, IntegerType, [2, facts.Length], numbers);

        Assert.AreSequenceEqual(new byte[] { 7, 0 }, LabelledImages.Load(directory.FullName, Part).Labels);
    }

    [TestMethod]
    internal void Load_RejectsLabelsOfOtherImages()
    {
        using var directory = new TemporaryDirectory();
        WriteImages(directory, RandomBits.CreateImages(3, new Random(1)));
        WriteFile(directory, LabelsFile, ByteType, [2], [1, 2]);

        Assert.ThrowsExactly<InvalidDataException>(() => LabelledImages.Load(directory.FullName, Part));
    }

    [TestMethod]
    internal void Load_RejectsImagesOfAnotherSize()
    {
        using var directory = new TemporaryDirectory();
        WriteFile(directory, ImagesFile, ByteType, [2, 32, 32], new byte[2 * 32 * 32]);
        WriteFile(directory, LabelsFile, ByteType, [2], [1, 2]);

        Assert.ThrowsExactly<InvalidDataException>(() => LabelledImages.Load(directory.FullName, Part));
    }

    [TestMethod, CombinatorialData]
    internal void Load_RejectsDamagedFiles(bool isCutOff)
    {
        using var directory = new TemporaryDirectory();
        WriteImages(directory, RandomBits.CreateImages(3, new Random(1)));
        var path = Path.Combine(directory.FullName, ImagesFile);
        var bytes = File.ReadAllBytes(path);
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(path, isCutOff ? [.. bytes[..(bytes.Length / 2)], 0xFF] : bytes);

        var exception = Assert.ThrowsExactly<InvalidDataException>(() => LabelledImages.Load(directory.FullName, Part));
        Assert.Contains(path, exception.Message);
    }

    private static void WriteImages(TemporaryDirectory directory, LabelledImages images)
    {
        WriteFile(directory, ImagesFile, ByteType, [images.Count, LabelledImages.Side, LabelledImages.Side], images.Pixels);
    }

    private static void WriteFile(TemporaryDirectory directory, string name, byte type, int[] lengths, byte[] values)
    {
        using var file = new GZipStream(File.Create(Path.Combine(directory.FullName, name)), CompressionLevel.Fastest);
        file.Write([0, 0, type, (byte)lengths.Length]);
        foreach (var length in lengths)
        {
            var bytes = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32BigEndian(bytes, length);
            file.Write(bytes);
        }

        file.Write(values);
    }
}
