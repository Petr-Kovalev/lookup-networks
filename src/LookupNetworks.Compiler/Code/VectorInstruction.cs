namespace LookupNetworks.Compiler.Code;

// The last two digits are the opcode, and the first one stands for the prefix 0x66 (1) or 0xF3 (2).
internal enum VectorInstruction
{
    Load = 0x26F,
    Store = 0x27F,
    And = 0x1DB,
    NotAnd = 0x1DF,
    Or = 0x1EB,
    Xor = 0x1EF
}
