using LookupNetworks.Compiler.Circuits;
using LookupNetworks.Compiler.Code;
using LookupNetworks.Compiler.Tests.Circuits;

namespace LookupNetworks.Compiler.Tests.Code;

[TestClass]
internal sealed class LogicProgramTests
{
    private const int InputCount = 12;

    [TestMethod, CombinatorialData]
    internal void Create_ProgramComputesTheOutputsOfTheCircuit(
        [CombinatorialValues(3, 5, 16)] int registerCount, [CombinatorialValues(1, 7, 1_000)] int operationsPerPart)
    {
        var random = new Random(registerCount);
        for (var repetition = 0; repetition < 20; repetition++)
        {
            var (circuit, outputs) = RandomCircuits.Create(InputCount, operationCount: 200, outputCount: 7, random);
            var inputs = Enumerable.Range(0, InputCount).Select(_ => (ulong)random.NextInt64(long.MinValue, long.MaxValue)).ToArray();

            var program = LogicProgram.Create(circuit, outputs, registerCount, operationsPerPart);

            Assert.AreSequenceEqual(CircuitSimulator.Compute(circuit, outputs, inputs), Run(program, registerCount, inputs));
        }
    }

    [TestMethod]
    internal void Create_ReusesScratchMemory()
    {
        var circuit = new LogicCircuit();
        var output = circuit.GetInput(0);
        for (var round = 0; round < 100; round++)
        {
            // Four values wait for each other, which are more than there are registers.
            var values = Enumerable.Range(1, 4).Select(input => circuit.And(output, circuit.GetInput(input))).ToArray();
            output = circuit.Xor(circuit.Or(values[0], values[2]), circuit.Or(values[1], values[3]));
        }

        var program = LogicProgram.Create(circuit, [output], registerCount: 3, operationsPerPart: 10_000);

        Assert.IsInRange(1, 2, program.ScratchCount);
    }

    [TestMethod]
    internal void Create_NeedsNoPartsWithoutOperations()
    {
        LogicSignal[] outputs = [LogicSignal.False, LogicSignal.True];

        var program = LogicProgram.Create(new LogicCircuit(), outputs, registerCount: 16, operationsPerPart: 1_000);

        Assert.IsEmpty(program.Parts);
        Assert.AreSequenceEqual([new ProgramOutput(null, false), new ProgramOutput(null, true)], program.Outputs);
    }

    // Registers and scratch memory lose their values between parts, which the poison makes visible.
    private static ulong[] Run(LogicProgram program, int registerCount, ulong[] inputs)
    {
        const ulong poison = 0x0123456789ABCDEF;
        var registers = new ulong[registerCount];
        var scratch = new ulong[program.ScratchCount];
        var slots = Enumerable.Repeat(poison, program.SlotCount).ToArray();
        foreach (var part in program.Parts)
        {
            Array.Fill(registers, poison);
            Array.Fill(scratch, poison);
            foreach (var (kind, register, first, second) in part)
            {
                switch (kind)
                {
                    case InstructionKind.Load:
                        registers[register] = Read(first);
                        break;
                    case InstructionKind.Store:
                        (first.Storage == Storage.Slot ? slots : scratch)[first.Index] = registers[register];
                        break;
                    default:
                        Assert.IsTrue(
                            second.Storage == Storage.Register || (first.Storage == Storage.Register && kind != InstructionKind.AndNot));
                        registers[register] = Compute(kind, Read(first), Read(second));
                        break;
                }
            }
        }

        return Array.ConvertAll(program.Outputs, output =>
            (output.Location is { } location ? Read(location) : 0) ^ (output.IsInverted ? ulong.MaxValue : 0));

        ulong Read(Location location)
        {
            return location.Storage switch
            {
                Storage.Register => registers[location.Index],
                Storage.Input => inputs[location.Index],
                Storage.Slot => slots[location.Index],
                _ => scratch[location.Index]
            };
        }
    }

    private static ulong Compute(InstructionKind kind, ulong first, ulong second)
    {
        return kind switch
        {
            InstructionKind.And => first & second,
            InstructionKind.AndNot => first & ~second,
            InstructionKind.Or => first | second,
            _ => first ^ second
        };
    }
}
