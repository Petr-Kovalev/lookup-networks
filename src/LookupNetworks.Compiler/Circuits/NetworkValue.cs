namespace LookupNetworks.Compiler.Circuits;

// A network input or a hidden output. On one scale, a value that is on turns on all values of higher rank.
internal readonly record struct NetworkValue(LogicSignal Signal, int Scale, int Rank)
{
    internal bool Implies(NetworkValue other)
    {
        return Scale == other.Scale && Rank < other.Rank;
    }
}
