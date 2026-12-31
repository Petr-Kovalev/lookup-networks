using System.Numerics;
using LookupNetworks.Compiler.Formulas;

namespace LookupNetworks.Compiler.Circuits;

// What is left of a lookup without its constant and repeated inputs. Addresses outside the care set never occur.
internal sealed record ReducedLookup(LogicSignal[] Variables, ulong CareSet, ulong[] Tables)
{
    internal static ReducedLookup Create(NetworkValue[] inputs, ulong[] tables)
    {
        var variables = inputs
            .Select(input => input.Signal with { IsInverted = false })
            .Where(signal => !signal.IsConstant)
            .Distinct()
            .ToArray();
        var inputTables = Array.ConvertAll(inputs, input => GetTable(input.Signal, variables));
        var careSet = ulong.MaxValue >> (TruthTable.AddressCount - (1 << variables.Length));
        foreach (var (first, input) in inputs.Index())
        {
            foreach (var (second, _) in inputs.Index().Where(other => input.Implies(other.Item)))
            {
                careSet &= ~inputTables[first] | inputTables[second];
            }
        }

        var reducedTables = new ulong[tables.Length];
        for (var addresses = careSet; addresses != 0; addresses &= addresses - 1)
        {
            var address = BitOperations.TrailingZeroCount(addresses);
            var originalAddress = 0;
            foreach (var (digit, inputTable) in inputTables.Index())
            {
                originalAddress |= (int)((inputTable >> address) & 1) << digit;
            }

            foreach (var (unit, table) in tables.Index())
            {
                reducedTables[unit] |= ((table >> originalAddress) & 1) << address;
            }
        }

        return new ReducedLookup(variables, careSet, reducedTables);
    }

    // The most that the first unit can gain on the second one.
    internal int GetLargestLead(int first, int second)
    {
        return (Tables[first] & ~Tables[second]) != 0 ? 1 : (Tables[first] ^ Tables[second]) != CareSet ? 0 : -1;
    }

    internal VoteFormulas FindFormulas(FormulaSearch search)
    {
        var attempts = new LogicCircuit();
        var formulaFinder = new FormulaFinder(CareSet, attempts, search);
        var votes = new LogicSignal[Tables.Length];

        // Balanced functions come first: they are the most useful parts of others, and the rest is easier to build from them.
        var addressCount = BitOperations.PopCount(CareSet);
        foreach (var (unit, table) in Tables.Index().OrderBy(table => Math.Abs((2 * BitOperations.PopCount(table.Item)) - addressCount)))
        {
            votes[unit] = formulaFinder.Build(table);
        }

        // Copying drops the attempts that led nowhere.
        var circuit = new LogicCircuit();
        var variables = Enumerable.Range(0, TruthTable.VariableCount).Select(circuit.GetInput).ToArray();
        return new VoteFormulas(circuit, circuit.Import(attempts, votes, variables));
    }

    private static ulong GetTable(LogicSignal signal, LogicSignal[] variables)
    {
        var table = signal.IsConstant ? 0 : TruthTable.Variables[variables.IndexOf(signal with { IsInverted = false })];
        return signal.IsInverted ? ~table : table;
    }
}
