using LookupNetworks.Training.Datasets;

namespace LookupNetworks.Training.Tests.Datasets;

[TestClass]
internal sealed class DigitSumsTests
{
    private const int DigitCount = 100;
    private const int DigitSide = LabelledImages.Side / 2;

    [TestMethod]
    internal void Create_ShowsTwoDigitsAndTheLastDigitOfTheirSum()
    {
        var sums = DigitSums.Create(CreatePlainDigits());

        for (var image = 0; image < sums.Count; image++)
        {
            var digits = GetDigits(sums, image);
            Assert.AreEqual((digits[0] + digits[1]) % LabelledImages.ClassCount, sums.Labels[image]);
            foreach (var digit in digits)
            {
                Assert.AreEqual(DigitSide * DigitSide, sums.GetPixels(image).Count(digit));
            }
        }
    }

    // Images with a common digit would not be independent of each other when some of them are held back.
    [TestMethod]
    internal void Create_UsesEveryDigitOnce()
    {
        var digits = CreatePlainDigits();

        var sums = DigitSums.Create(digits);

        var usedDigits = Enumerable.Range(0, sums.Count).SelectMany(image => GetDigits(sums, image));
        Assert.AreSequenceEqual(digits.Pixels.Distinct(), usedDigits, SequenceOrder.InAnyOrder);
    }

    // Neighbours in QMNIST depend on each other, so one digit would tell something about the other one.
    [TestMethod]
    internal void Create_CombinesDigitsThatAreFarApart()
    {
        var sums = DigitSums.Create(CreatePlainDigits());

        for (var image = 0; image < sums.Count; image++)
        {
            var digits = GetDigits(sums, image);
            Assert.AreEqual(DigitCount / 2, digits[1] - digits[0]);
        }
    }

    // Every digit has its own brightness, whose last decimal place is its class.
    private static LabelledImages CreatePlainDigits()
    {
        var brightnesses = Enumerable.Range(1, DigitCount).Select(brightness => (byte)brightness).ToArray();
        var pixels = brightnesses.SelectMany(brightness => Enumerable.Repeat(brightness, LabelledImages.PixelCount));
        return new LabelledImages(pixels.ToArray(), Array.ConvertAll(brightnesses, brightness => (byte)(brightness % LabelledImages.ClassCount)));
    }

    private static byte[] GetDigits(LabelledImages sums, int image)
    {
        var middle = sums.GetPixels(image).Slice(LabelledImages.PixelCount / 2, LabelledImages.Side);
        return [middle[0], middle[^1]];
    }
}
