using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Images;

// Turns the grey pixels of a batch into bits. Every pixel has eight bits, one of each kind: two for its brightness, two for the contrast
// to its surroundings, and four for edges. Input number: kind * 784 + pixel.
internal sealed class ImageEncoder
{
    internal const int PlaneCount = 8;
    internal const int InputCount = PlaneCount * PixelCount;

    private const int PixelCount = LabelledImages.PixelCount;
    private const int GroupCount = ImageBatch.GroupCount;

    private const byte Bright = 160;
    private const byte Visible = 32;
    private const byte Contrast = 6;
    private const byte Edge = 32;

    // The surroundings of a pixel are four others at this distance, so the image needs a margin. Its zeros stand for everything outside.
    private const int Distance = 2;
    private const int PaddedSide = LabelledImages.Side + (2 * Distance);

    private readonly Vector256<byte>[] _pixels = new Vector256<byte>[PaddedSide * PaddedSide];

    // Writes one vector per input, in which bit n belongs to image n.
    internal void Encode(ReadOnlySpan<Vector256<byte>> pixels, Span<Vector256<ulong>> inputs)
    {
        var masks = MemoryMarshal.Cast<Vector256<ulong>, uint>(inputs);
        for (var group = 0; group < GroupCount; group++)
        {
            var groupPixels = pixels.Slice(group * PixelCount, PixelCount);
            for (var row = 0; row < LabelledImages.Side; row++)
            {
                groupPixels.Slice(row * LabelledImages.Side, LabelledImages.Side).CopyTo(_pixels.AsSpan(GetPlace(row, column: 0)));
            }

            for (var pixel = 0; pixel < PixelCount; pixel++)
            {
                var (row, column) = Math.DivRem(pixel, LabelledImages.Side);
                Encode(GetPlace(row, column), masks[((pixel * GroupCount) + group)..]);
            }
        }
    }

    private static int GetPlace(int row, int column)
    {
        return ((row + Distance) * PaddedSide) + column + Distance;
    }

    // Every bit tells whether one value is at least this much higher than another one.
    private void Encode(int place, Span<uint> masks)
    {
        const int planeSize = PixelCount * GroupCount;
        var pixel = _pixels[place];
        var surroundings = Average(
            Average(_pixels[place - Distance], _pixels[place + Distance]),
            Average(_pixels[place - (Distance * PaddedSide)], _pixels[place + (Distance * PaddedSide)]));
        var (left, right, above, below) = (_pixels[place - 1], _pixels[place + 1], _pixels[place - PaddedSide], _pixels[place + PaddedSide]);
        masks[0] = IsHigher(pixel, Vector256<byte>.Zero, Bright);
        masks[planeSize] = IsHigher(pixel, Vector256<byte>.Zero, Visible);
        masks[2 * planeSize] = IsHigher(pixel, surroundings, Contrast);
        masks[3 * planeSize] = IsHigher(surroundings, pixel, Contrast);
        masks[4 * planeSize] = IsHigher(right, left, Edge);
        masks[5 * planeSize] = IsHigher(below, above, Edge);
        masks[6 * planeSize] = IsHigher(left, right, Edge);
        masks[7 * planeSize] = IsHigher(above, below, Edge);
    }

    private static uint IsHigher(Vector256<byte> first, Vector256<byte> second, byte difference)
    {
        var lead = Vector256.SubtractSaturate(first, second);
        return Vector256.GreaterThanOrEqual(lead, Vector256.Create(difference)).ExtractMostSignificantBits();
    }

    // Rounds up.
    private static Vector256<byte> Average(Vector256<byte> first, Vector256<byte> second)
    {
        return Avx2.IsSupported ? Avx2.Average(first, second) : (first | second) - Vector256.ShiftRightLogical(first ^ second, 1);
    }
}
