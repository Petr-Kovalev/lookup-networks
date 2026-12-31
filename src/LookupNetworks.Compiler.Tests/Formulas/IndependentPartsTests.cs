using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Formulas;

namespace LookupNetworks.Compiler.Tests.Formulas;

[TestClass]
internal sealed class IndependentPartsTests
{
    private const int AllVariables = 0b111111;

    [TestMethod, CombinatorialData]
    internal void Find_TakesCombinedFunctionsApart(
        bool isEveryAddressPossible,
        [CombinatorialValues(LogicOperation.And, LogicOperation.Xor)] LogicOperation operation,
        bool isInverted)
    {
        var random = new Random(1);
        for (var repetition = 0; repetition < 100; repetition++)
        {
            var zone = isEveryAddressPossible ? ulong.MaxValue : RandomFunctions.CreateLargeZone(random) | 0xFFFF;
            var variables = random.Next(1, AllVariables);
            var (first, second) = (CreateFunction(variables, random), CreateFunction(~variables, random));
            var combined = Combine(operation, first, second);
            var wanted = combined ^ (isInverted ? ulong.MaxValue : 0);

            var result = IndependentParts.Find(wanted, zone, AllVariables);

            if (result is { } parts)
            {
                var combination = Combine(parts.Operation, parts.First, parts.Second) ^ (parts.IsInverted ? ulong.MaxValue : 0);
                Assert.AreEqual(wanted & zone, combination & zone);
                Assert.AreEqual(0, parts.FirstVariables & parts.SecondVariables);
                Assert.AreEqual(0, GetVariables(parts.First) & ~parts.FirstVariables);
                Assert.AreEqual(0, GetVariables(parts.Second) & ~parts.SecondVariables);
            }
            else
            {
                // Impossible addresses can hide an XOR, but never an AND.
                var hasParts = new[] { first, second, combined }.All(table => (table & zone) != 0 && (table & zone) != zone);
                Assert.IsFalse(hasParts && (isEveryAddressPossible || operation == LogicOperation.And));
            }
        }
    }

    // The parts are the first variable, and the other two together. One address with the first variable off never occurs.
    [TestMethod]
    internal void Find_TakesAnXorApartAlthoughAnAddressIsMissing()
    {
        var wanted = TruthTable.Variables[0] ^ (TruthTable.Variables[1] & TruthTable.Variables[2]);

        Assert.IsNotNull(IndependentParts.Find(wanted, zone: 0b1111_1011, variables: 0b111));
    }

    [TestMethod]
    [DataRow(0xE8E8E8E8E8E8E8E8UL, DisplayName = "Majority of three variables")]
    [DataRow(0xFEE8E880E8808000UL, DisplayName = "At least four of six variables")]
    internal void Find_ReturnsNothingForFunctionsThatNeedAllVariablesTogether(ulong table)
    {
        Assert.IsNull(IndependentParts.Find(table, ulong.MaxValue, AllVariables));
    }

    private static ulong Combine(LogicOperation operation, ulong first, ulong second)
    {
        return operation == LogicOperation.And ? first & second : first ^ second;
    }

    private static ulong CreateFunction(int variables, Random random)
    {
        var outputs = RandomFunctions.CreateTable(random);
        return Enumerable.Range(0, TruthTable.AddressCount)
            .Aggregate(0UL, (table, address) => table | (((outputs >> (address & variables)) & 1) << address));
    }

    // The variables that change the output at any address.
    private static int GetVariables(ulong table)
    {
        return Enumerable.Range(0, TruthTable.VariableCount)
            .Where(variable => TruthTable.GetChanges(table, variable) != 0)
            .Sum(variable => 1 << variable);
    }
}
