namespace LookupNetworks.Compiler.Circuits;

// The votes of one lookup as logic. The inputs of the circuit are the variables of the lookup.
internal sealed record VoteFormulas(LogicCircuit Circuit, LogicSignal[] Votes);
