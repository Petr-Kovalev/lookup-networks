namespace LookupNetworks.Compiler.Code;

// Without a location, the output is always off, or always on if it is inverted.
internal readonly record struct ProgramOutput(Location? Location, bool IsInverted);
