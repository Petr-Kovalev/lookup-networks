namespace LookupNetworks.Compiler.Circuits;

// AndNot is "first and not second".
internal enum LogicOperation : byte
{
    Input,
    And,
    AndNot,
    Or,
    Xor
}
