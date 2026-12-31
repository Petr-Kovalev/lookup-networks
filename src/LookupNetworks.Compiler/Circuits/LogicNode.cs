namespace LookupNetworks.Compiler.Circuits;

// First and Second are node indices, except for an input, where First is the input number.
internal readonly record struct LogicNode(LogicOperation Operation, int First, int Second);
