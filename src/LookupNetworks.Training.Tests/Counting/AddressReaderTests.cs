using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Counting;

[TestClass]
internal sealed class AddressReaderTests
{
    [TestMethod, CombinatorialData]
    internal void Read_JoinsTheInputsOfEveryImage([CombinatorialRange(from: 1, count: 8)] int inputCount)
    {
        var random = new Random(inputCount);
        var bits = RandomBits.CreateVectors(20, random);
        var inputs = random.GetItems(Enumerable.Range(0, bits.Length).ToArray(), inputCount);
        var addresses = new byte[ImageBatch.Size];

        AddressReader.Read(bits, inputs, addresses);

        Assert.AreSequenceEqual(Enumerable.Range(0, ImageBatch.Size).Select(GetAddress), addresses);

        byte GetAddress(int image)
        {
            return (byte)inputs.Index().Sum(input => RandomBits.GetBit(bits[input.Item], image) << input.Index);
        }
    }
}
