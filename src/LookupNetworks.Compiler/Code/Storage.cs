namespace LookupNetworks.Compiler.Code;

// A slot keeps its value until a later part reads it. Scratch memory only lasts for one part, so all batches use the same.
internal enum Storage : byte
{
    Register,
    Input,
    Slot,
    Scratch
}
