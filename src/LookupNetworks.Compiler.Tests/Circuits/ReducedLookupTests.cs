using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Formulas;
using LookupNetworks.Compiler.Tests.Formulas;

namespace LookupNetworks.Compiler.Tests.Circuits;

[TestClass]
internal sealed class ReducedLookupTests
{
    private const ulong And = 0b1000;

    private static readonly LogicSignal First = new(Node: 5, IsInverted: false);
    private static readonly LogicSignal Second = new(Node: 7, IsInverted: false);

    [TestMethod]
    internal void Create_RemovesConstantAndRepeatedInputs()
    {
        NetworkValue[] inputs = [CreateValue(First), CreateValue(LogicSignal.True), CreateValue(!First), CreateValue(Second)];

        var lookup = ReducedLookup.Create(inputs, [0b0100_0000_0000_0100]);

        // The table is on at two addresses: 2 (second input alone) and 14 (all but the first one).
        Assert.AreSequenceEqual([First, Second], lookup.Variables);
        Assert.AreEqual(0b1111UL, lookup.CareSet);
        Assert.AreSequenceEqual([0b0100UL], lookup.Tables);
    }

    [TestMethod]
    internal void Create_ExcludesAddressesThatAScaleMakesImpossible()
    {
        var isBright = new NetworkValue(First, Scale: 1, Rank: 0);
        var isVisible = new NetworkValue(Second, Scale: 1, Rank: 1);

        var lookup = ReducedLookup.Create([isBright, isVisible], [And]);

        Assert.AreEqual(0b1101UL, lookup.CareSet, "A bright pixel is always visible.");
    }

    [TestMethod]
    [DataRow(0b0110UL, 0b0010UL, 1)]
    [DataRow(0b0010UL, 0b0110UL, 0)]
    [DataRow(0b0000UL, 0b1111UL, -1)]
    internal void GetLargestLead_ComparesTheVotesAtEveryPossibleAddress(ulong first, ulong second, int expectedLead)
    {
        var lookup = new ReducedLookup([First, Second], CareSet: 0b1111, [first, second]);

        Assert.AreEqual(expectedLead, lookup.GetLargestLead(0, 1));
    }

    [TestMethod]
    internal void FindFormulas_KeepsTheOrderOfTheTables()
    {
        var random = new Random(1);
        var tables = Enumerable.Range(0, 16).Select(count => RandomFunctions.CreateTable(random) & (ulong.MaxValue >> (4 * count))).ToArray();
        var careSet = RandomFunctions.CreateTable(random) | RandomFunctions.CreateTable(random);

        var results = ComputeVotes(careSet, tables);

        Assert.AreSequenceEqual(tables.Select(table => table & careSet), results.Select(result => result & careSet));
    }

    // Fails when a change makes the formulas longer.
    [TestMethod]
    internal void FindFormulas_FindsShortFormulas()
    {
        var random = new Random(1);
        var operationCount = 0;
        for (var repetition = 0; repetition < 5; repetition++)
        {
            var (circuit, votes) = CreateRandomLookup(random).FindFormulas(new FormulaSearch());
            operationCount += circuit.FindNeededNodes(votes).Count(node => circuit.Nodes[node].Operation != LogicOperation.Input);
        }

        Assert.IsLessThanOrEqualTo(817, operationCount);
    }

    [TestMethod]
    internal void FindFormulas_DoesNotDependOnEarlierSearches()
    {
        var random = new Random(1);
        var search = new FormulaSearch();
        for (var repetition = 0; repetition < 5; repetition++)
        {
            var lookup = CreateRandomLookup(random);

            var (circuit, votes) = lookup.FindFormulas(search);

            var (expectedCircuit, expectedVotes) = lookup.FindFormulas(new FormulaSearch());
            Assert.AreSequenceEqual(expectedCircuit.Nodes, circuit.Nodes);
            Assert.AreSequenceEqual(expectedVotes, votes);
        }
    }

    // An unlimited search takes minutes for these functions, which are on at nearly all or nearly no addresses.
    [TestMethod, Timeout(30_000)]
    internal void FindFormulas_LimitsTheSearch()
    {
        ulong[] tables =
        [
            0x0550020711001112, 0xEAAFFEFAFEEFEEA8, 0x0040121214010402, 0xFBBEEAEFEEFFFBAE,
            0xEAFEE8EAEEFFEEEC, 0xEAEFFFE8EEEEEAA8, 0xEBFEECEFEFEFBBAA, 0xFEBEEEECEFEFFEFA,
            0x0010041611015016, 0xEEFEEEFEFFFFEEFC, 0xFEEFE8E9FAFFFBEA, 0xFAAEFAFBFEFFAEE9,
            0xEAAEFEEAEEFFEAA8, 0xFFEFE8EDFFEEBBEA, 0xFBFEFCFFFEFFFFFE, 0xEEBEFCEAEFEFEAEA
        ];

        Assert.AreSequenceEqual(tables, ComputeVotes(careSet: ulong.MaxValue, tables));
    }

    private static ulong[] ComputeVotes(ulong careSet, ulong[] tables)
    {
        var (circuit, votes) = CreateLookup(careSet, tables).FindFormulas(new FormulaSearch());
        return CircuitSimulator.Compute(circuit, votes, TruthTable.Variables);
    }

    // Every second function is on at only a quarter of the addresses.
    private static ReducedLookup CreateRandomLookup(Random random)
    {
        var tables = Enumerable.Range(0, 16)
            .Select(unit => RandomFunctions.CreateTable(random) & (unit % 2 == 0 ? ulong.MaxValue : RandomFunctions.CreateTable(random)));
        return CreateLookup(careSet: ulong.MaxValue, tables.ToArray());
    }

    private static ReducedLookup CreateLookup(ulong careSet, ulong[] tables)
    {
        var variables = Enumerable.Range(0, TruthTable.VariableCount).Select(new LogicCircuit().GetInput).ToArray();
        return new ReducedLookup(variables, careSet, tables);
    }

    private static NetworkValue CreateValue(LogicSignal signal)
    {
        return new NetworkValue(signal, Scale: 0, Rank: 0);
    }
}
