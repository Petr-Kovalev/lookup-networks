using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Code;

// Every part runs for all batches before the next one starts, so its instructions are fetched only once.
// Registers and scratch memory lose their values between parts.
internal sealed record LogicProgram(Instruction[][] Parts, int SlotCount, int ScratchCount, ProgramOutput[] Outputs)
{
    internal static LogicProgram Create(LogicCircuit circuit, LogicSignal[] outputs, int registerCount, int operationsPerPart)
    {
        var plan = new ProgramPlan(circuit, outputs, operationsPerPart);
        var parts = new Instruction[plan.PartCount][];
        var scratchCounts = new int[plan.PartCount];
        Parallel.For(0, plan.PartCount, part => (parts[part], scratchCounts[part]) = RegisterAllocator.Allocate(plan, part, registerCount));
        return new LogicProgram(parts, plan.SlotCount, scratchCounts.DefaultIfEmpty().Max(), plan.Outputs);
    }
}
