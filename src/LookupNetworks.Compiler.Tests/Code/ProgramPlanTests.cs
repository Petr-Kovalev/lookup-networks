using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Code;
using LookupNetworks.Compiler.Tests.Circuits;

namespace LookupNetworks.Compiler.Tests.Code;

[TestClass]
internal sealed class ProgramPlanTests
{
    [TestMethod, CombinatorialData]
    internal void GetPart_PartsFollowEachOtherAndHaveTheWantedSize([CombinatorialValues(1, 2, 7, 100, 5_000)] int operationsPerPart)
    {
        var (circuit, outputs) = RandomCircuits.Create(inputCount: 30, operationCount: 2_000, outputCount: 200, new Random(1));

        var plan = new ProgramPlan(circuit, outputs, operationsPerPart);

        var parts = Enumerable.Range(0, plan.PartCount).Select(plan.GetPart).ToArray();
        var sizes = parts.Select(part => part.End - part.Start).ToArray();
        Assert.AreSequenceEqual(parts.Select(part => part.End).SkipLast(1).Prepend(0), parts.Select(part => part.Start));
        Assert.AreEqual(plan.Operations.Length, parts[^1].End);
        Assert.IsLessThanOrEqualTo(operationsPerPart + (operationsPerPart / 4), sizes[^1]);
        foreach (var size in sizes.SkipLast(1))
        {
            Assert.IsInRange(operationsPerPart - (operationsPerPart / 4), operationsPerPart + (operationsPerPart / 4), size);
        }
    }

    [TestMethod]
    internal void GetPart_CutsWhereTheFewestValuesWait()
    {
        const int inputCount = 45;
        const int operationsPerRound = 90;
        const int roundCount = 10;
        var circuit = new LogicCircuit();
        var sum = circuit.GetInput(0);
        for (var round = 0; round < roundCount; round++)
        {
            // Only the sum is left at the end of a round.
            var earlierSum = sum;
            var terms = Enumerable.Range(1, inputCount).Select(input => circuit.And(earlierSum, circuit.GetInput(input))).ToArray();
            sum = terms.Aggregate(sum, circuit.Xor);
        }

        var plan = new ProgramPlan(circuit, [sum], operationsPerPart: 100);

        var partEnds = Enumerable.Range(0, plan.PartCount).Select(part => plan.GetPart(part).End);
        Assert.AreSequenceEqual(Enumerable.Range(1, roundCount).Select(round => round * operationsPerRound), partEnds);
        Assert.AreEqual(2, plan.SlotCount, "A slot is free again after the part that reads it.");
    }

    [TestMethod]
    internal void FindSharedMemory_GivesSlotsOnlyToValuesThatLeaveTheirPart()
    {
        var circuit = new LogicCircuit();
        var first = circuit.And(circuit.GetInput(0), circuit.GetInput(1));
        var second = circuit.Or(first, circuit.GetInput(2));
        var output = circuit.Xor(second, circuit.GetInput(3));

        var plan = new ProgramPlan(circuit, [output, circuit.GetInput(2)], operationsPerPart: 2);

        Assert.IsNull(plan.FindSharedMemory(0));
        Assert.AreEqual(new Location(Storage.Slot, 0), plan.FindSharedMemory(1));
        ProgramOutput[] expectedOutputs = [new(new Location(Storage.Slot, 1), false), new(new Location(Storage.Input, 2), false)];
        Assert.AreSequenceEqual(expectedOutputs, plan.Outputs);
    }
}
