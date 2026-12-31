namespace LookupNetworks.Compiler.Circuits;

// Adds up single-bit signals into a binary number. Adding two pairs at once costs 8 operations instead of the 10 of two full adders,
// because every pair travels as its first signal and the XOR of both.
internal sealed class BitCounter(LogicCircuit circuit)
{
    private readonly List<Column> _columns = [];

    internal void Add(LogicSignal signal, int exponent = 0)
    {
        if (signal == LogicSignal.False)
        {
            return;
        }

        var column = GetColumn(exponent);
        if (column.Single is not { } single)
        {
            column.Single = signal;
            return;
        }

        column.Single = null;
        AddPair(new Pair(single, circuit.Xor(single, signal)), exponent);
    }

    // Least significant digit first.
    internal LogicSignal[] Complete()
    {
        for (var exponent = 0; exponent < _columns.Count; exponent++)
        {
            var column = _columns[exponent];
            if (column.Waiting is { } pair)
            {
                var carry = circuit.Select(pair.Difference, column.Sum, pair.First);
                column.Sum = circuit.Xor(column.Sum, pair.Difference);
                Add(carry, exponent + 1);
            }

            if (column.Single is { } single)
            {
                Add(circuit.And(column.Sum, single), exponent + 1);
                column.Sum = circuit.Xor(column.Sum, single);
            }
        }

        return _columns.Select(column => column.Sum).ToArray();
    }

    private Column GetColumn(int exponent)
    {
        while (_columns.Count <= exponent)
        {
            _columns.Add(new Column());
        }

        return _columns[exponent];
    }

    private void AddPair(Pair pair, int exponent)
    {
        var column = GetColumn(exponent);
        if (column.Waiting is not { } waiting)
        {
            column.Waiting = pair;
            return;
        }

        // The pair of carries leaves in the same form in which pairs arrive.
        var middleSum = circuit.Xor(column.Sum, waiting.Difference);
        var firstChange = circuit.Or(waiting.Difference, circuit.Xor(waiting.First, column.Sum));
        var secondChange = circuit.And(circuit.Xor(middleSum, pair.First), !pair.Difference);
        column.Waiting = null;
        column.Sum = circuit.Xor(middleSum, pair.Difference);
        AddPair(new Pair(circuit.Xor(middleSum, firstChange), circuit.Xor(firstChange, secondChange)), exponent + 1);
    }

    private readonly record struct Pair(LogicSignal First, LogicSignal Difference);

    private sealed class Column
    {
        internal LogicSignal Sum { get; set; } = LogicSignal.False;

        internal LogicSignal? Single { get; set; }

        internal Pair? Waiting { get; set; }
    }
}
