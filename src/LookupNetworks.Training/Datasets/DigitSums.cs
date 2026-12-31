namespace LookupNetworks.Training.Datasets;

// Makes a problem whose clues lie apart: every image shows two shrunken digits, and its label is the last digit of their sum.
// Neither of the two digits says anything about the label on its own, so a sum of local evidence cannot solve it.
internal static class DigitSums
{
    private const int Side = LabelledImages.Side;
    private const int DigitSide = Side / 2;
    private const int DigitTop = (Side - DigitSide) / 2;

    // Every digit is used only once, so images that are held back show digits that no other image has. The two digits of an image come
    // from different halves of the dataset, because neighbours can depend on each other.
    internal static LabelledImages Create(LabelledImages digits)
    {
        var count = digits.Count / 2;
        var sums = new LabelledImages(new byte[count * LabelledImages.PixelCount], new byte[count]);
        for (var image = 0; image < count; image++)
        {
            var (left, right) = (image, count + image);
            var target = sums.GetPixels(image);
            DrawHalfSize(digits.GetPixels(left), target, firstColumn: 0);
            DrawHalfSize(digits.GetPixels(right), target, firstColumn: DigitSide);
            sums.Labels[image] = (byte)((digits.Labels[left] + digits.Labels[right]) % LabelledImages.ClassCount);
        }

        return sums;
    }

    private static void DrawHalfSize(ReadOnlySpan<byte> digit, Span<byte> target, int firstColumn)
    {
        for (var row = 0; row < DigitSide; row++)
        {
            for (var column = 0; column < DigitSide; column++)
            {
                var source = 2 * ((row * Side) + column);
                var average = (digit[source] + digit[source + 1] + digit[source + Side] + digit[source + Side + 1]) / 4;
                target[((DigitTop + row) * Side) + firstColumn + column] = (byte)average;
            }
        }
    }
}
