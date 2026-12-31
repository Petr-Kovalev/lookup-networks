using LookupNetworks.Compiler.Formulas;

namespace LookupNetworks.Compiler.Tests.Formulas;

[TestClass]
internal sealed class XorFilterTests
{
    [TestMethod, CombinatorialData]
    internal void FindNext_NeverMissesAPair([CombinatorialValues(0, 1, 4)] int constantVariableCount)
    {
        var random = new Random(constantVariableCount);
        var index = new FunctionIndex();
        var filter = new XorFilter(index);
        var tables = RandomFunctions.CreateTables(count: 40, random);
        index.Load(tables, RandomFunctions.Parity, RandomFunctions.CreateZone(constantVariableCount, random));
        filter.Load(index.Zone);

        for (var first = 2; first < index.Sides.Length; first += 2)
        {
            for (var second = 2; second < index.Sides.Length; second++)
            {
                Assert.Contains(first, FindAll(filter, (index.Sides[first] ^ index.Sides[second]) & index.Zone));
            }
        }
    }

    [TestMethod]
    internal void FindNext_LeavesOutMostOtherFunctions()
    {
        var random = new Random(1);
        var index = new FunctionIndex();
        var filter = new XorFilter(index);
        index.Load(RandomFunctions.CreateTables(count: 40, random), RandomFunctions.Parity, ulong.MaxValue);
        filter.Load(index.Zone);

        var foundCount = Enumerable.Range(0, 100).Sum(_ => FindAll(filter, RandomFunctions.CreateTable(random)).Count);

        Assert.IsLessThan(100, foundCount);
    }

    private static List<int> FindAll(XorFilter filter, ulong target)
    {
        var sides = new List<int>();
        var position = 0;
        for (var side = filter.FindNext(target, ref position); side >= 0; side = filter.FindNext(target, ref position))
        {
            sides.Add(side);
        }

        return sides;
    }
}
