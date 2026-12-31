using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Formulas;

// How to compute a function from known ones, which are given as sides.
internal closed record Formula
{
    internal sealed record Known(int Side) : Formula;

    internal sealed record Pair(LogicOperation Operation, int First, int Second, bool IsInverted) : Formula;

    // Base XOR (Selector AND Difference). Where the selector is off, only the base has to be right.
    internal sealed record Joined(Formula Base, int Selector, Formula Difference) : Formula;
}
