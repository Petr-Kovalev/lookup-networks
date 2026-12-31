namespace LookupNetworks.Compiler.Code;

// AndNot is "first and not second".
internal enum InstructionKind : byte
{
    Load,
    Store,
    And,
    AndNot,
    Or,
    Xor
}
