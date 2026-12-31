using LookupNetworks.Training.Dense;

namespace LookupNetworks.Training.Tests.Dense;

[TestClass]
internal sealed class SetBitsTests
{
    [TestMethod]
    [DataRow(0u)]
    [DataRow(1u)]
    [DataRow(0x8000_0410u)]
    [DataRow(uint.MaxValue)]
    internal void GetEnumerator_ReturnsThePositionsOfAllOnes(uint bits)
    {
        var positions = new List<int>();

        foreach (var position in new SetBits(bits))
        {
            positions.Add(position);
        }

        Assert.AreSequenceEqual(Enumerable.Range(0, 32).Where(position => ((bits >> position) & 1) == 1), positions);
    }
}
