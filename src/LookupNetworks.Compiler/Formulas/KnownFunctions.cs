using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Formulas;

// The functions built so far for one lookup. Function 0 is the constant, then come the variables that are not constant.
// Outputs outside the care set never matter.
internal sealed class KnownFunctions
{
    private readonly ulong _careSet;
    private readonly ulong[] _tables = new ulong[SideSet.FunctionCapacity];
    private readonly LogicSignal[] _signals = new LogicSignal[SideSet.FunctionCapacity];

    internal KnownFunctions(ulong careSet, LogicCircuit circuit)
    {
        _careSet = careSet;
        Add(0, LogicSignal.False);
        foreach (var (variable, table) in TruthTable.Variables.Index().Where(variable => Find(variable.Item) is null))
        {
            Add(table, circuit.GetInput(variable));
        }

        VariableCount = Count - 1;
    }

    internal int VariableCount { get; }

    internal int Count { get; private set; }

    internal ReadOnlySpan<ulong> Tables => _tables.AsSpan(0, Count);

    // The side with these outputs, if there is one.
    internal int? Find(ulong table)
    {
        for (var function = 0; function < Count; function++)
        {
            var difference = (_tables[function] ^ table) & _careSet;
            if (difference == 0 || difference == _careSet)
            {
                return (2 * function) + (difference == 0 ? 0 : 1);
            }
        }

        return null;
    }

    internal int Add(ulong table, LogicSignal signal)
    {
        _tables[Count] = table;
        _signals[Count] = signal;
        return 2 * Count++;
    }

    // Forgets the oldest functions apart from the variables if there is no room for this many new ones.
    internal void MakeRoom(int count)
    {
        var excessCount = Count + count - _tables.Length;
        if (excessCount > 0)
        {
            var firstKept = 1 + VariableCount + excessCount;
            _tables.AsSpan(firstKept..Count).CopyTo(_tables.AsSpan(1 + VariableCount));
            _signals.AsSpan(firstKept..Count).CopyTo(_signals.AsSpan(1 + VariableCount));
            Count -= excessCount;
        }
    }

    // Takes back what was added after the first functions, and returns it so that it can be added again.
    internal (ulong Table, LogicSignal Signal)[] ForgetFrom(int function)
    {
        var forgotten = _tables[function..Count].Zip(_signals[function..Count]).ToArray();
        Count = function;
        return forgotten;
    }

    internal ulong GetTable(int side)
    {
        return (side & 1) == 0 ? _tables[side / 2] : ~_tables[side / 2];
    }

    internal LogicSignal GetSignal(int side)
    {
        return (side & 1) == 0 ? _signals[side / 2] : !_signals[side / 2];
    }
}
