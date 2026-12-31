using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Formulas;

namespace LookupNetworks.Compiler.Tests.Formulas;

[TestClass]
internal sealed class SideSetTests
{
    [TestMethod]
    internal void GetEnumerator_ReturnsTheSidesInTheSet()
    {
        int[] functions = [0, 1, 63, 64, 130, 255];
        int[] invertedFunctions = [2, 64, 191];

        var sides = new List<int>();
        foreach (var side in new SideSet(CreateSet(functions), CreateSet(invertedFunctions)))
        {
            sides.Add(side);
        }

        var expectedSides = functions.Select(function => 2 * function).Concat(invertedFunctions.Select(function => (2 * function) + 1));
        Assert.AreSequenceEqual(expectedSides, sides);
    }

    [TestMethod, CombinatorialData]
    internal void GetFirst_LeavesOutTheConstant([CombinatorialValues(1, 2, 64, 65, 200, 256)] int functionCount)
    {
        var functions = CreateSet(Enumerable.Range(1, functionCount - 1));

        Assert.AreEqual(new SideSet(functions, functions), SideSet.GetFirst(functionCount));
    }

    private static Vector256<ulong> CreateSet(IEnumerable<int> functions)
    {
        var words = new ulong[Vector256<ulong>.Count];
        foreach (var function in functions)
        {
            words[function / 64] |= 1UL << (function % 64);
        }

        return Vector256.Create(words);
    }
}
