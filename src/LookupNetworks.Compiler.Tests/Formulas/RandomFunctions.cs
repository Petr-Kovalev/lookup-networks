using LookupNetworks.Compiler.Formulas;

namespace LookupNetworks.Compiler.Tests.Formulas;

internal static class RandomFunctions
{
    // Every variable changes it at every address.
    internal const ulong Parity = 0x6996966996696996;

    internal static ulong CreateTable(Random random)
    {
        return (ulong)random.NextInt64(long.MinValue, long.MaxValue) ^ (ulong)random.Next(2);
    }

    // About three quarters of all addresses.
    internal static ulong CreateLargeZone(Random random)
    {
        return CreateTable(random) | CreateTable(random);
    }

    // The constant function and all variables, followed by random functions.
    internal static ulong[] CreateTables(int count, Random random)
    {
        var randomTables = Enumerable.Range(0, count - 1 - TruthTable.VariableCount).Select(_ => CreateTable(random));
        return [0, .. TruthTable.Variables, .. randomTables];
    }

    // Some of the variables are constant in the zone.
    internal static ulong CreateZone(int constantVariableCount, Random random)
    {
        var zone = random.Next(2) == 0 ? ulong.MaxValue : CreateLargeZone(random);
        foreach (var variable in TruthTable.Variables.OrderBy(_ => random.Next()).Take(constantVariableCount))
        {
            var half = random.Next(2) == 0 ? variable : ~variable;
            zone &= (zone & half) != 0 ? half : ~half;
        }

        return zone;
    }
}
