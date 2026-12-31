namespace LookupNetworks.Compiler.Code;

// Writes a program for 64-bit Windows and AVX2 as a function. It has no unwind data, so debuggers cannot see its caller.
// Its arguments are the addresses of the inputs, the slots and the scratch memory, and the number of batches.
internal sealed class MachineCodeWriter
{
    internal const int RegisterCount = 16;

    private const int FirstSavedRegister = 6;
    private const int VectorSize = 32;
    private const int CacheLineSize = 64;

    // The next part is requested bit by bit while this one runs, because the processor fetches code from memory only when it gets there.
    private const int CodeRequestCount = 10;

    private const int InputAddress = 1;
    private const int SlotAddress = 2;
    private const int CodeAddress = 3;

    // One-byte offsets reach eight vectors, so each of these addresses is in the middle of eight others.
    private const int VectorsPerScratchAddress = 8;
    private static readonly int[] ScratchAddresses = [0, 5, 6, 7];

    private readonly InstructionEncoder _encoder = new();
    private readonly LogicProgram _program;
    private readonly int _inputCount;

    private MachineCodeWriter(LogicProgram program, int inputCount)
    {
        _program = program;
        _inputCount = inputCount;
    }

    internal static MachineCode Write(LogicProgram program, int inputCount)
    {
        var parts = new byte[program.Parts.Length][];
        Parallel.For(0, parts.Length, part => parts[part] = new MachineCodeWriter(program, inputCount).WritePart(program.Parts[part]));
        parts = [new MachineCodeWriter(program, inputCount).WriteStart(), .. parts, new MachineCodeWriter(program, inputCount).WriteEnd()];

        // The caller expects some registers back unchanged, so they are kept behind the values of the program.
        var scratchCount = program.ScratchCount + RegisterCount - FirstSavedRegister;
        return new MachineCode(inputCount, program.SlotCount, scratchCount, program.Outputs, parts.SelectMany(part => part).ToArray());
    }

    private byte[] WriteStart()
    {
        // push rbx; push rbp; push rsi; push rdi; mov r10, rcx; mov r11, rdx
        _encoder.Write(0x53, 0x55, 0x56, 0x57, 0x49, 0x89, 0xCA, 0x49, 0x89, 0xD3);
        foreach (var (index, addressRegister) in ScratchAddresses.Index())
        {
            // lea addressRegister, [r8 + offset]
            _encoder.Write(0x49, 0x8D, (byte)(0x80 | (addressRegister << 3)));
            _encoder.WriteInt32(((index * VectorsPerScratchAddress) + (VectorsPerScratchAddress / 2)) * VectorSize);
        }

        MoveSavedRegisters(VectorInstruction.Store);
        return _encoder.Code.ToArray();
    }

    private byte[] WriteEnd()
    {
        MoveSavedRegisters(VectorInstruction.Load);

        // pop rdi; pop rsi; pop rbp; pop rbx; vzeroupper; ret
        _encoder.Write(0x5F, 0x5E, 0x5D, 0x5B, 0xC5, 0xF8, 0x77, 0xC3);
        return _encoder.Code.ToArray();
    }

    private byte[] WritePart(Instruction[] instructions)
    {
        RequestCode();
        var requestedLines = new HashSet<Location>();
        foreach (var instruction in instructions)
        {
            RequestNextBatch(instruction.First, requestedLines);
            RequestNextBatch(instruction.Second, requestedLines);
            WriteInstruction(instruction);
        }

        AdvanceAddress(InputAddress, GetOffset(_inputCount));
        AdvanceAddress(SlotAddress, GetOffset(_program.SlotCount));

        // dec r8d; jnz loopStart
        _encoder.Write(0x41, 0xFF, 0xC8, 0x0F, 0x85);
        _encoder.WriteInt32(-_encoder.Code.Length - sizeof(int));

        // mov rcx, r10; mov rdx, r11; mov r8d, r9d; lea rbx, [rip + loopLength]
        var start = new InstructionEncoder();
        start.Write(0x4C, 0x89, 0xD1, 0x4C, 0x89, 0xDA, 0x45, 0x89, 0xC8, 0x48, 0x8D, 0x1D);
        start.WriteInt32(_encoder.Code.Length);
        return [.. start.Code, .. _encoder.Code];
    }

    private void RequestCode()
    {
        for (var line = 0; line < CodeRequestCount; line++)
        {
            // prefetcht1 [rbx + offset]
            _encoder.Write(0x0F, 0x18, 0x93);
            _encoder.WriteInt32(line * CacheLineSize);
        }

        AdvanceAddress(CodeAddress, CodeRequestCount * CacheLineSize);
    }

    // Asks for the same cache line of the next batch, once per line.
    private void RequestNextBatch(Location location, HashSet<Location> requestedLines)
    {
        var line = location with { Index = location.Index / (CacheLineSize / VectorSize) };
        if (location.Storage is Storage.Input or Storage.Slot && requestedLines.Add(line))
        {
            // prefetcht0 [address + offset]
            var (address, vectorCount) = location.Storage == Storage.Input ? (InputAddress, _inputCount) : (SlotAddress, _program.SlotCount);
            _encoder.Write(0x0F, 0x18, (byte)(0x88 | address));
            _encoder.WriteInt32(GetOffset((long)location.Index + vectorCount));
        }
    }

    private void MoveSavedRegisters(VectorInstruction moveInstruction)
    {
        for (var register = FirstSavedRegister; register < RegisterCount; register++)
        {
            var scratch = new Location(Storage.Scratch, _program.ScratchCount + register - FirstSavedRegister);
            WriteVectorInstruction(moveInstruction, register, 0, scratch);
        }
    }

    private void WriteInstruction(Instruction instruction)
    {
        var (kind, register, first, second) = instruction;
        switch (kind)
        {
            case InstructionKind.Load:
                WriteVectorInstruction(VectorInstruction.Load, register, 0, first);
                break;
            case InstructionKind.Store:
                WriteVectorInstruction(VectorInstruction.Store, register, 0, first);
                break;
            case InstructionKind.AndNot:
                // The processor inverts the first operand instead of the second.
                WriteVectorInstruction(VectorInstruction.NotAnd, register, second.Index, first);
                break;
            default:
                // Only the second operand can come from memory, and it needs a longer instruction if it is a high register.
                var isSwapped = first.Storage != Storage.Register || (IsHighRegister(second) && !IsHighRegister(first));
                (first, second) = isSwapped ? (second, first) : (first, second);
                WriteVectorInstruction(GetVectorInstruction(kind), register, first.Index, second);
                break;
        }
    }

    private static bool IsHighRegister(Location location)
    {
        return location is { Storage: Storage.Register, Index: >= InstructionEncoder.LowRegisterCount };
    }

    private static VectorInstruction GetVectorInstruction(InstructionKind kind)
    {
        return kind switch
        {
            InstructionKind.And => VectorInstruction.And,
            InstructionKind.Or => VectorInstruction.Or,
            InstructionKind.Xor => VectorInstruction.Xor,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private void WriteVectorInstruction(VectorInstruction instruction, int register, int first, Location second)
    {
        if (second.Storage == Storage.Register)
        {
            _encoder.WriteVectorInstruction(instruction, register, first, second.Index);
            return;
        }

        var (addressRegister, vector) = second.Storage switch
        {
            Storage.Input => (InputAddress, second.Index),
            Storage.Slot => (SlotAddress, second.Index),
            _ => GetScratchAddress(second.Index)
        };
        _encoder.WriteVectorInstruction(instruction, register, first, addressRegister, GetOffset(vector));
    }

    private static (int AddressRegister, int Vector) GetScratchAddress(int index)
    {
        var address = Math.Min(index / VectorsPerScratchAddress, ScratchAddresses.Length - 1);
        return (ScratchAddresses[address], index - (address * VectorsPerScratchAddress) - (VectorsPerScratchAddress / 2));
    }

    private void AdvanceAddress(int addressRegister, int size)
    {
        // add addressRegister, size
        _encoder.Write(0x48, 0x81, (byte)(0xC0 | addressRegister));
        _encoder.WriteInt32(size);
    }

    // Instructions have no room for more than 32 bits.
    private static int GetOffset(long vectorCount)
    {
        return checked((int)(vectorCount * VectorSize));
    }
}
