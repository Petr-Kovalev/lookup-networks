namespace LookupNetworks.Compiler.Circuits;

// The votes that a unit gets: the ones that it always gets plus a number that is given by its binary digits.
internal readonly record struct VoteCount(int Minimum, int Maximum, LogicSignal[] Digits);
