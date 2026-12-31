using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Code;

// Puts the operations of a circuit in order, cuts them into parts, and gives a slot to every value that a later part or an output reads.
internal sealed class ProgramPlan
{
    internal const int Never = int.MaxValue;

    private const int NoSlot = -1;

    // Parts can be smaller or larger than wanted by one quarter.
    private const int PartSizeTolerance = 4;

    private readonly PlannedOperation[] _operations;
    private readonly int[] _slots;
    private readonly List<int> _partEnds;

    internal ProgramPlan(LogicCircuit circuit, LogicSignal[] outputs, int operationsPerPart)
    {
        var nodes = circuit.FindNeededNodes(outputs).ToLookup(node => circuit.Nodes[node].Operation == LogicOperation.Input);
        var values = new int[circuit.Nodes.Count];
        foreach (var input in nodes[true])
        {
            values[input] = ~circuit.Nodes[input].First;
        }

        foreach (var (position, node) in nodes[false].Index())
        {
            values[node] = position;
        }

        _operations = GetOperations(circuit, outputs, nodes[false].ToArray(), values);
        _partEnds = FindPartEnds(operationsPerPart);
        _slots = new int[_operations.Length];
        SlotCount = AssignSlots();
        Outputs = Array.ConvertAll(outputs, output =>
            new ProgramOutput(output.IsConstant ? null : FindSharedMemory(values[output.Node]), output.IsInverted));
    }

    internal ReadOnlySpan<PlannedOperation> Operations => _operations;

    internal int PartCount => _partEnds.Count;

    internal int SlotCount { get; }

    internal ProgramOutput[] Outputs { get; }

    internal (int Start, int End) GetPart(int part)
    {
        return (part == 0 ? 0 : _partEnds[part - 1], _partEnds[part]);
    }

    // Returns where every part finds the value, or null if it never leaves its own part.
    internal Location? FindSharedMemory(int value)
    {
        return value < 0 ? new Location(Storage.Input, ~value)
            : _slots[value] != NoSlot ? new Location(Storage.Slot, _slots[value])
            : null;
    }

    private static PlannedOperation[] GetOperations(LogicCircuit circuit, LogicSignal[] outputs, int[] nodes, int[] values)
    {
        var operations = new PlannedOperation[nodes.Length];
        var nextUses = Enumerable.Repeat(Never, circuit.Nodes.Count).ToArray();
        var lastUses = new int[circuit.Nodes.Count];
        foreach (var output in outputs.Where(output => !output.IsConstant))
        {
            lastUses[output.Node] = nodes.Length;
        }

        for (var position = nodes.Length - 1; position >= 0; position--)
        {
            var node = nodes[position];
            var (operation, first, second) = circuit.Nodes[node];
            operations[position] = new PlannedOperation(
                GetKind(operation), values[first], values[second], nextUses[first], nextUses[second], nextUses[node], lastUses[node]);
            nextUses[first] = nextUses[second] = position;
            lastUses[first] = Math.Max(lastUses[first], position);
            lastUses[second] = Math.Max(lastUses[second], position);
        }

        return operations;
    }

    // Cuts where the fewest values wait for later parts.
    private List<int> FindPartEnds(int operationsPerPart)
    {
        var waitingCounts = CountWaitingValues();
        var tolerance = operationsPerPart / PartSizeTolerance;
        var partEnds = new List<int>();
        for (var start = 0; start < _operations.Length; start = partEnds[^1])
        {
            var ends = Enumerable.Range(start + operationsPerPart - tolerance, (2 * tolerance) + 1);
            partEnds.Add(start + operationsPerPart + tolerance < _operations.Length ? ends.MinBy(end => waitingCounts[end]) : _operations.Length);
        }

        return partEnds;
    }

    // Returns for every position how many of the values from before it are read there or later.
    private int[] CountWaitingValues()
    {
        var counts = new int[_operations.Length + 2];
        foreach (var (position, operation) in _operations.Index())
        {
            counts[position + 1]++;
            counts[operation.LastUse + 1]--;
        }

        for (var position = 1; position < counts.Length; position++)
        {
            counts[position] += counts[position - 1];
        }

        return counts;
    }

    // The slot of a value is free again after the part that reads it last. Low numbers are taken first, which keeps the memory small.
    private int AssignSlots()
    {
        var slotCount = 0;
        var freeSlots = new PriorityQueue<int, int>();
        for (var part = 0; part < PartCount; part++)
        {
            var (start, end) = GetPart(part);
            for (var position = start; position < end; position++)
            {
                _slots[position] = _operations[position].LastUse < end ? NoSlot
                    : freeSlots.TryDequeue(out var slot, out _) ? slot
                    : slotCount++;
            }

            for (var position = start; position < end; position++)
            {
                var operation = _operations[position];
                foreach (var operand in (ReadOnlySpan<int>)[operation.First, operation.Second])
                {
                    if (operand >= 0 && operand < start && _operations[operand].LastUse == position)
                    {
                        freeSlots.Enqueue(_slots[operand], _slots[operand]);
                    }
                }
            }
        }

        return slotCount;
    }

    private static InstructionKind GetKind(LogicOperation operation)
    {
        return operation switch
        {
            LogicOperation.And => InstructionKind.And,
            LogicOperation.AndNot => InstructionKind.AndNot,
            LogicOperation.Or => InstructionKind.Or,
            LogicOperation.Xor => InstructionKind.Xor,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }
}
