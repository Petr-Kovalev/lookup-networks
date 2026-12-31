using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Formulas;
using LookupNetworks.Compiler.Tests.Circuits;

namespace LookupNetworks.Compiler.Tests.Formulas;

[TestClass]
internal sealed class FormulaFinderTests
{
    [TestMethod, CombinatorialData]
    internal void Build_FormulasAreRightAtAllAddressesOfTheCareSet(
        bool isEveryAddressPossible, [CombinatorialValues(1, 10, 16)] int tableCount)
    {
        var random = new Random(tableCount);
        for (var repetition = 0; repetition < 5; repetition++)
        {
            var careSet = isEveryAddressPossible ? ulong.MaxValue : RandomFunctions.CreateLargeZone(random);
            var tables = Enumerable.Range(0, tableCount).Select(_ => RandomFunctions.CreateTable(random)).ToArray();
            var circuit = new LogicCircuit();

            var outputs = Array.ConvertAll(tables, new FormulaFinder(careSet, circuit, new FormulaSearch()).Build);

            var results = CircuitSimulator.Compute(circuit, outputs, TruthTable.Variables);
            Assert.AreSequenceEqual(tables.Select(table => table & careSet), results.Select(result => result & careSet));
        }
    }

    [TestMethod]
    internal void Build_HasRoomForAnyNumberOfFunctions()
    {
        var random = new Random(1);
        var tables = Enumerable.Range(0, 40).Select(_ => RandomFunctions.CreateTable(random)).ToArray();
        var circuit = new LogicCircuit();

        var outputs = Array.ConvertAll(tables, new FormulaFinder(ulong.MaxValue, circuit, new FormulaSearch()).Build);

        Assert.IsGreaterThan(SideSet.FunctionCapacity, circuit.Nodes.Count);
        Assert.AreSequenceEqual(tables, CircuitSimulator.Compute(circuit, outputs, TruthTable.Variables));
    }

    [TestMethod]
    [DataRow(0x0000000000000000UL, 0, DisplayName = "Never on")]
    [DataRow(0x5555555555555555UL, 0, DisplayName = "Not the first variable")]
    [DataRow(0x8888888888888888UL, 1, DisplayName = "Two variables")]
    [DataRow(0xCACACACACACACACAUL, 3, DisplayName = "Choice between two variables")]
    [DataRow(0xE8E8E8E8E8E8E8E8UL, 4, DisplayName = "Majority of three variables")]
    [DataRow(0x6996966996696996UL, 5, DisplayName = "XOR of all six variables")]
    [DataRow(0x8000000000000000UL, 5, DisplayName = "AND of all six variables")]
    [DataRow(0xFFFFF888F888F888UL, 5, DisplayName = "Any of three pairs")]
    [DataRow(0x6996000069960000UL, 4, DisplayName = "XOR of four variables if the fifth is on")]
    [DataRow(0x8040201008040201UL, 5, DisplayName = "Three bits equal three others")]
    internal void Build_FindsTheShortestFormulaOfSimpleFunctions(ulong table, int expectedOperationCount)
    {
        var circuit = new LogicCircuit();

        var output = new FormulaFinder(ulong.MaxValue, circuit, new FormulaSearch()).Build(table);

        var operationCount = circuit.FindNeededNodes([output]).Count(node => circuit.Nodes[node].Operation != LogicOperation.Input);
        Assert.AreEqual(expectedOperationCount, operationCount);
    }

    [TestMethod, CombinatorialData]
    internal void Build_ReusesEarlierFunctions([CombinatorialValues(0xE8E8E8E8E8E8E8E8UL, 0x4D2C01B7F9A6358EUL)] ulong table)
    {
        var circuit = new LogicCircuit();
        var formulaFinder = new FormulaFinder(ulong.MaxValue, circuit, new FormulaSearch());
        var output = formulaFinder.Build(table);
        var nodeCount = circuit.Nodes.Count;

        Assert.AreEqual(output, formulaFinder.Build(table));
        Assert.AreEqual(!output, formulaFinder.Build(~table));
        Assert.HasCount(nodeCount, circuit.Nodes);
    }
}
