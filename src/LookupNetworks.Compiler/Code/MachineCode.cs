using System.Security.Cryptography;

namespace LookupNetworks.Compiler.Code;

// The instructions for a network, and what it takes to call them and to find the answers.
internal sealed record MachineCode(int InputCount, int SlotCount, int ScratchCount, ProgramOutput[] ClassDigits, byte[] Instructions)
{
    // Has to grow with every change of the files or of the way to call the instructions.
    private const int FormatVersion = 1;

    internal static MachineCode Load(Stream stream)
    {
        using var file = new MemoryStream();
        stream.CopyTo(file);
        file.Position = 0;
        using var reader = new BinaryReader(file);

        // Damaged instructions would crash the program instead of throwing an exception.
        var hash = reader.ReadBytes(SHA256.HashSizeInBytes);
        var isDamaged = !SHA256.HashData(file).AsSpan().SequenceEqual(hash);
        file.Position = hash.Length;
        if (isDamaged || reader.ReadInt32() != FormatVersion)
        {
            throw new InvalidDataException("The machine code is damaged, or another version of the compiler has written it.");
        }

        var (inputCount, slotCount, scratchCount) = (reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        var classDigits = new ProgramOutput[reader.ReadInt32()];
        for (var digit = 0; digit < classDigits.Length; digit++)
        {
            var location = new Location((Storage)reader.ReadInt32(), reader.ReadInt32());
            classDigits[digit] = new ProgramOutput(location == default ? null : location, IsInverted: reader.ReadInt32() == 1);
        }

        return new MachineCode(inputCount, slotCount, scratchCount, classDigits, reader.ReadBytes((int)(file.Length - file.Position)));
    }

    internal void Save(Stream stream)
    {
        using var content = new MemoryStream();
        using var writer = new BinaryWriter(content);
        writer.Write(FormatVersion);
        writer.Write(InputCount);
        writer.Write(SlotCount);
        writer.Write(ScratchCount);
        writer.Write(ClassDigits.Length);
        foreach (var (location, isInverted) in ClassDigits)
        {
            // Answers never stay in a register, so register 0 means that there is no location.
            var (storage, index) = location.GetValueOrDefault();
            writer.Write((int)storage);
            writer.Write(index);
            writer.Write(isInverted ? 1 : 0);
        }

        writer.Write(Instructions);
        content.Position = 0;
        stream.Write(SHA256.HashData(content));
        content.WriteTo(stream);
    }
}
