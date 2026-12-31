using System.Buffers;
using System.Buffers.Binary;

namespace LookupNetworks.Compiler.Code;

// Encodes single x64 instructions. Registers are given by their numbers, which are the same for addresses and vectors.
internal sealed class InstructionEncoder
{
    internal const int LowRegisterCount = 8;

    private const int RegisterWithoutShortForm = 5;

    private readonly ArrayBufferWriter<byte> _code = new();

    internal ReadOnlySpan<byte> Code => _code.WrittenSpan;

    internal void Write(params ReadOnlySpan<byte> bytes)
    {
        _code.Write(bytes);
    }

    internal void WriteInt32(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(_code.GetSpan(sizeof(int)), value);
        _code.Advance(sizeof(int));
    }

    internal void WriteVectorInstruction(VectorInstruction instruction, int register, int first, int second)
    {
        WriteVectorPrefix(instruction, register, first, second);
        Write((byte)(0xC0 | ((register % LowRegisterCount) << 3) | (second % LowRegisterCount)));
    }

    internal void WriteVectorInstruction(VectorInstruction instruction, int register, int first, int addressRegister, int offset)
    {
        WriteVectorPrefix(instruction, register, first, addressRegister);
        var operands = ((register % LowRegisterCount) << 3) | addressRegister;
        if (offset == 0 && addressRegister != RegisterWithoutShortForm)
        {
            Write((byte)operands);
        }
        else if (offset is >= sbyte.MinValue and <= sbyte.MaxValue)
        {
            Write((byte)(0x40 | operands), (byte)offset);
        }
        else
        {
            Write((byte)(0x80 | operands));
            WriteInt32(offset);
        }
    }

    // The short form of the VEX prefix has no room for the highest bit of the second register.
    private void WriteVectorPrefix(VectorInstruction instruction, int register, int first, int second)
    {
        var registerBit = register < LowRegisterCount ? 0x80 : 0;
        var lastByte = (byte)(((~first & 0xF) << 3) | 4 | ((int)instruction >> 8));
        if (second < LowRegisterCount)
        {
            Write(0xC5, (byte)(registerBit | lastByte), (byte)instruction);
        }
        else
        {
            Write(0xC4, (byte)(registerBit | 0x41), lastByte, (byte)instruction);
        }
    }
}
