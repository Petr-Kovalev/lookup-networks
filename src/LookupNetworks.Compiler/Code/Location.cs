namespace LookupNetworks.Compiler.Code;

// Where a vector is: in a register, among the inputs, or in the working memory.
internal readonly record struct Location(Storage Storage, int Index);
