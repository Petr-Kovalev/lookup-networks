namespace LookupNetworks.Compiler.Circuits;

// Inversion is a flag on the wire, so NOT never costs an operation inside the circuit.
internal readonly record struct LogicSignal(int Node, bool IsInverted)
{
    private const int ConstantNode = -1;

    internal static readonly LogicSignal False = new(ConstantNode, IsInverted: false);
    internal static readonly LogicSignal True = !False;

    internal bool IsConstant => Node == ConstantNode;

    public static LogicSignal operator !(LogicSignal signal)
    {
        return signal with { IsInverted = !signal.IsInverted };
    }
}
