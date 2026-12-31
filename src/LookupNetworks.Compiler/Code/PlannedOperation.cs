namespace LookupNetworks.Compiler.Code;

// Operands and uses are positions of operations, and the operand ~n is input n.
internal readonly record struct PlannedOperation(
    InstructionKind Kind, int First, int Second, int NextUseOfFirst, int NextUseOfSecond, int NextUse, int LastUse);
