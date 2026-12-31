using System.Numerics;
using LookupNetworks.Compiler.Formulas;

namespace LookupNetworks.Compiler.Tests.Formulas;

[TestClass]
internal sealed class FunctionIndexTests
{
    private const int RepetitionCount = 30;

    [TestMethod, CombinatorialData]
    internal void Load_TakesConstantVariablesOutOfAllTables([CombinatorialValues(0, 1, 3, 6)] int constantVariableCount)
    {
        ForEachIndex(functionCount: 100, constantVariableCount, (index, tables, zone, random) =>
        {
            var table = RandomFunctions.CreateTable(random);

            Assert.AreEqual(Compact(zone, zone), index.Zone);
            Assert.AreEqual(Compact(table, zone), index.Compact(table) & index.Zone);
            var sides = index.Sides.ToArray().Select(side => side & index.Zone);
            Assert.AreSequenceEqual(tables.SelectMany(GetSides).Select(side => Compact(side, zone)), sides);
        });
    }

    [TestMethod]
    internal void Load_IgnoresVariablesThatNeverChangeTheWantedOutputs()
    {
        var (first, second, third) = (TruthTable.Variables[0], TruthTable.Variables[1], TruthTable.Variables[2]);
        var index = new FunctionIndex();

        index.Load([0, first, second, third, first & third, first ^ second, second | third], RandomFunctions.Parity ^ first, ulong.MaxValue);

        Assert.AreSequenceEqual([4, 6, 12, 5, 7, 13], GetSides(index.All), "Both sides of functions 2, 3 and 6");
        Assert.AreEqual(32, BitOperations.PopCount(index.Zone));
    }

    [TestMethod, CombinatorialData]
    internal void GetCovers_ReturnsTheSidesThatAreOnAtAllAddresses(
        [CombinatorialValues(7, 100, 256)] int functionCount, [CombinatorialValues(0, 2, 4)] int constantVariableCount)
    {
        ForEachIndex(functionCount, constantVariableCount, (index, _, _, random) =>
        {
            var addresses = CreateFewAddresses(index.Zone, random);

            Assert.AreSequenceEqual(FindSides(index, side => (addresses & ~side) == 0), GetSides(index.GetCovers(addresses)));
        });
    }

    [TestMethod, CombinatorialData]
    internal void GetEqual_ReturnsTheSidesWithTheSameOutputs(
        [CombinatorialValues(7, 100, 256)] int functionCount, [CombinatorialValues(0, 2, 4)] int constantVariableCount)
    {
        ForEachIndex(functionCount, constantVariableCount, (index, _, _, random) =>
        {
            var addresses = CreateFewAddresses(index.Zone, random);
            var target = index.Sides[random.Next(index.Sides.Length)];

            var expectedSides = FindSides(index, side => ((side ^ target) & addresses) == 0);
            Assert.AreSequenceEqual(expectedSides, GetSides(index.GetEqual(target, addresses)));
        });
    }

    [TestMethod, CombinatorialData]
    internal void GetSmall_ReturnsTheSidesThatAreOnAtFewAddresses(
        [CombinatorialValues(7, 100, 256)] int functionCount, [CombinatorialValues(0, 2, 4)] int constantVariableCount)
    {
        ForEachIndex(functionCount, constantVariableCount, (index, _, _, random) =>
        {
            var addresses = index.Zone & RandomFunctions.CreateTable(random);
            for (var limit = 0; limit <= BitOperations.PopCount(addresses); limit++)
            {
                var expectedSides = FindSides(index, side => BitOperations.PopCount(side & addresses) <= limit);
                Assert.AreSequenceEqual(expectedSides, GetSides(index.GetSmall(addresses, limit)));
            }
        });
    }

    private static void ForEachIndex(int functionCount, int constantVariableCount, Action<FunctionIndex, ulong[], ulong, Random> check)
    {
        var random = new Random(functionCount + constantVariableCount);
        var index = new FunctionIndex();
        for (var repetition = 0; repetition < RepetitionCount; repetition++)
        {
            var tables = RandomFunctions.CreateTables(functionCount, random);
            var zone = RandomFunctions.CreateZone(constantVariableCount, random);
            index.Load(tables, RandomFunctions.Parity, zone);
            check(index, tables, zone, random);
        }
    }

    // Lists the plain functions first, and never the constant.
    private static IEnumerable<int> FindSides(FunctionIndex index, Predicate<ulong> isExpected)
    {
        var sides = index.Sides.ToArray();
        return Enumerable.Range(2, sides.Length - 2).Where(side => isExpected(sides[side])).OrderBy(side => side % 2);
    }

    private static List<int> GetSides(SideSet set)
    {
        var sides = new List<int>();
        foreach (var side in set)
        {
            sides.Add(side);
        }

        return sides;
    }

    private static ulong[] GetSides(ulong table)
    {
        return [table, ~table];
    }

    // Few enough that random functions can match all of them.
    private static ulong CreateFewAddresses(ulong zone, Random random)
    {
        return Enumerable.Range(0, 4).Aggregate(zone, (addresses, _) => addresses & RandomFunctions.CreateTable(random));
    }

    private static ulong Compact(ulong table, ulong zone)
    {
        var variables = TruthTable.Variables.Where(variable => (zone & variable) != 0 && (zone & ~variable) != 0).ToArray();
        var compactTable = 0UL;
        for (var address = 0; address < TruthTable.AddressCount; address++)
        {
            if ((table & zone & (1UL << address)) != 0)
            {
                compactTable |= 1UL << variables.Index().Sum(entry => (int)((entry.Item >> address) & 1) << entry.Index);
            }
        }

        return compactTable;
    }
}
