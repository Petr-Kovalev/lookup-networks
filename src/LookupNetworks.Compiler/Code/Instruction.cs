namespace LookupNetworks.Compiler.Code;

// Load copies the first location into the register, and Store copies the register into the first location.
// The others combine both locations. One of them can be in memory, which has to be the first one for AndNot.
internal readonly record struct Instruction(InstructionKind Kind, int Register, Location First, Location Second = default);
