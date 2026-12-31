using System.Buffers.Binary;
using System.IO.Compression;

namespace LookupNetworks.Training.Datasets;

// Grey images as consecutive rows of pixels, and their classes.
internal sealed record LabelledImages(byte[] Pixels, byte[] Labels)
{
    internal const int Side = 28;
    internal const int PixelCount = Side * Side;
    internal const int ClassCount = 10;

    private const byte IntegerType = 0x0C;

    internal int Count => Labels.Length;

    internal static LabelledImages Load(string directory, string part)
    {
        var (imageCount, _, pixels) = ReadNumbers(Path.Combine(directory, $"{part}-images.gz"));
        var (labelCount, numberSize, facts) = ReadNumbers(Path.Combine(directory, $"{part}-labels.gz"));
        if (imageCount != labelCount || pixels.Length != imageCount * PixelCount)
        {
            throw new InvalidDataException($"The images and labels in {directory} do not belong together.");
        }

        // QMNIST tells eight facts about every image, the class first. The lowest byte of a number comes last.
        var factsLength = facts.Length / labelCount;
        var labels = new byte[labelCount];
        for (var image = 0; image < labels.Length; image++)
        {
            labels[image] = facts[(image * factsLength) + numberSize - 1];
        }

        return new LabelledImages(pixels, labels);
    }

    internal Span<byte> GetPixels(int image)
    {
        return Pixels.AsSpan(image * PixelCount, PixelCount);
    }

    // The files start with two zeros, the type of their numbers, the number of dimensions, and the length of every dimension as four bytes.
    private static (int Count, int NumberSize, byte[] Values) ReadNumbers(string path)
    {
        var file = Decompress(path);
        var (type, dimensionCount) = (file[2], file[3]);
        var count = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(sizeof(int)));
        return (count, type == IntegerType ? sizeof(int) : sizeof(byte), file[((1 + dimensionCount) * sizeof(int))..]);
    }

    private static byte[] Decompress(string path)
    {
        // The last four bytes of a gzip file tell the original length, unless the file is damaged.
        var compressed = File.ReadAllBytes(path);
        var file = new byte[Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(compressed.AsSpan(^sizeof(int))))];
        return GZipDecoder.TryDecompress(compressed, file, out var length) && length == file.Length
            ? file
            : throw new InvalidDataException($"{path} is damaged.");
    }
}
