namespace LookupNetworks.Compiler.Code;

// Fits the values of one part into the registers. The others wait in scratch memory, which is reused as soon as possible.
internal sealed class RegisterAllocator
{
    private const int NoValue = int.MaxValue;
    private const int NoScratch = -1;

    // The operands of the current operation have to stay where they are.
    private const int InUse = -1;

    // Dropping a value costs less if it is in memory already, so its next use counts as further away.
    private const int StoredValueWeight = 2;

    private readonly ProgramPlan _plan;
    private readonly int _start;
    private readonly int _end;
    private readonly int[] _values;
    private readonly int[] _nextUses;
    private readonly int[] _scratch;
    private readonly PriorityQueue<int, int> _freeScratch = new();
    private readonly List<Instruction> _instructions = [];
    private int _scratchCount;

    private RegisterAllocator(ProgramPlan plan, int part, int registerCount)
    {
        _plan = plan;
        (_start, _end) = plan.GetPart(part);
        _values = new int[registerCount];
        _nextUses = new int[registerCount];
        _scratch = new int[_end - _start];
        Array.Fill(_values, NoValue);
        Array.Fill(_nextUses, ProgramPlan.Never);
        Array.Fill(_scratch, NoScratch);
    }

    internal static (Instruction[] Instructions, int ScratchCount) Allocate(ProgramPlan plan, int part, int registerCount)
    {
        var allocator = new RegisterAllocator(plan, part, registerCount);
        for (var position = allocator._start; position < allocator._end; position++)
        {
            allocator.Write(position);
        }

        return (allocator._instructions.ToArray(), allocator._scratchCount);
    }

    private void Write(int position)
    {
        var operation = _plan.Operations[position];
        var nextUseOfFirst = GetNextUse(operation.NextUseOfFirst);
        var nextUseOfSecond = GetNextUse(operation.NextUseOfSecond);
        Hold(operation.First);
        Hold(operation.Second);
        var first = GetOperand(operation.First, nextUseOfFirst, position, canStayInMemory: true);
        var second = GetOperand(operation.Second, nextUseOfSecond, position,
            canStayInMemory: first.Storage == Storage.Register && operation.Kind != InstructionKind.AndNot);
        Release(first, nextUseOfFirst);
        Release(second, nextUseOfSecond);

        // Taking a register can fill scratch memory, so that of the operands is only free once they have been read.
        var register = TakeRegister(position);
        _instructions.Add(new Instruction(operation.Kind, register, first, second));
        ReleaseScratch(operation.First, nextUseOfFirst);
        ReleaseScratch(operation.Second, nextUseOfSecond);
        _values[register] = position;
        _nextUses[register] = GetNextUse(operation.NextUse);
        if (_plan.FindSharedMemory(position) is { } slot)
        {
            _instructions.Add(new Instruction(InstructionKind.Store, register, slot));
        }
    }

    private int GetNextUse(int position)
    {
        return position < _end ? position : ProgramPlan.Never;
    }

    private void Hold(int value)
    {
        var register = _values.IndexOf(value);
        if (register >= 0)
        {
            _nextUses[register] = InUse;
        }
    }

    private void Release(Location operand, int nextUse)
    {
        if (operand.Storage == Storage.Register)
        {
            _nextUses[operand.Index] = nextUse;
        }
    }

    private void ReleaseScratch(int value, int nextUse)
    {
        if (nextUse == ProgramPlan.Never && value >= _start && _scratch[value - _start] != NoScratch)
        {
            _freeScratch.Enqueue(_scratch[value - _start], _scratch[value - _start]);
        }
    }

    private Location GetOperand(int value, int nextUse, int position, bool canStayInMemory)
    {
        var register = _values.IndexOf(value);
        if (register < 0)
        {
            var memory = FindMemory(value)!.Value;
            if (canStayInMemory && nextUse >= _nextUses.Max())
            {
                return memory;
            }

            register = TakeRegister(position);
            _instructions.Add(new Instruction(InstructionKind.Load, register, memory));
            _values[register] = value;
            _nextUses[register] = InUse;
        }

        return new Location(Storage.Register, register);
    }

    private Location? FindMemory(int value)
    {
        return _plan.FindSharedMemory(value) is { } memory ? memory
            : _scratch[value - _start] is var scratch and not NoScratch ? new Location(Storage.Scratch, scratch)
            : null;
    }

    // Drops the value whose next use is furthest away, unless a register is free.
    private int TakeRegister(int position)
    {
        var furthest = _nextUses.IndexOf(ProgramPlan.Never);
        if (furthest >= 0)
        {
            return furthest;
        }

        var longestDistance = 0L;
        for (var register = 0; register < _values.Length; register++)
        {
            var distance = (long)(_nextUses[register] - position) * (FindMemory(_values[register]) is null ? 1 : StoredValueWeight);
            if (distance > longestDistance)
            {
                (furthest, longestDistance) = (register, distance);
            }
        }

        var value = _values[furthest];
        if (FindMemory(value) is null)
        {
            _scratch[value - _start] = _freeScratch.TryDequeue(out var number, out _) ? number : _scratchCount++;
            _instructions.Add(new Instruction(InstructionKind.Store, furthest, FindMemory(value)!.Value));
        }

        return furthest;
    }
}
