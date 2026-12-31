namespace LookupNetworks.Compiler.Formulas;

// A function of up to six variables as 64 output bits. The output for an input combination is the bit at that address.
internal static class TruthTable
{
    internal const int VariableCount = 6;
    internal const int AddressCount = 1 << VariableCount;

    // Entry k is the function that is just variable k.
    internal static readonly ulong[] Variables =
    [
        0xAAAAAAAAAAAAAAAA, 0xCCCCCCCCCCCCCCCC, 0xF0F0F0F0F0F0F0F0, 0xFF00FF00FF00FF00, 0xFFFF0000FFFF0000, 0xFFFFFFFF00000000
    ];

    // The addresses with this variable off where turning it on changes the output.
    internal static ulong GetChanges(ulong table, int variable)
    {
        return (table ^ (table >> (1 << variable))) & ~Variables[variable];
    }
}
