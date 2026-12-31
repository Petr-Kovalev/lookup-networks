using System.Runtime.InteropServices;
using System.Security.Cryptography;
using LookupNetworks.Compiler.Code;

namespace LookupNetworks.Compiler.Tests.Code;

[TestClass]
internal sealed class MachineCodeTests
{
    private const int FormatVersion = 1;

    private static readonly byte[] Instructions = [0x53, 0x55, 0xC3];

    private static readonly ProgramOutput[] ClassDigits =
        [new(null, false), new(null, true), new(new Location(Storage.Input, 0), true), new(new Location(Storage.Slot, 17), false)];

    // One line for each of the four digits: its storage, its index, and whether it is inverted.
    private static readonly int[] Numbers =
    [
        FormatVersion, 40, 30, 20, 4,
        0, 0, 0,
        0, 0, 1,
        1, 0, 1,
        2, 17, 0
    ];

    [TestMethod]
    internal void Save_WritesAHashThenNumbersThenInstructions()
    {
        var file = new MemoryStream();

        new MachineCode(InputCount: 40, SlotCount: 30, ScratchCount: 20, ClassDigits, Instructions).Save(file);

        Assert.AreSequenceEqual(CreateFile(Numbers), file.ToArray());
    }

    [TestMethod]
    internal void Load_ReadsWhatSaveWrites()
    {
        var (inputCount, slotCount, scratchCount, classDigits, instructions) = MachineCode.Load(new MemoryStream(CreateFile(Numbers)));

        Assert.AreEqual((40, 30, 20), (inputCount, slotCount, scratchCount));
        Assert.AreSequenceEqual(ClassDigits, classDigits);
        Assert.AreSequenceEqual(Instructions, instructions);
    }

    [TestMethod]
    internal void Load_RejectsFilesWithAWrongByte()
    {
        for (var position = 0; position < CreateFile(Numbers).Length; position++)
        {
            var file = CreateFile(Numbers);
            file[position]++;

            Assert.ThrowsExactly<InvalidDataException>(() => MachineCode.Load(new MemoryStream(file)));
        }
    }

    [TestMethod]
    internal void Load_RejectsFilesThatAreCutOff()
    {
        var file = CreateFile(Numbers);
        for (var length = 0; length < file.Length; length++)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => MachineCode.Load(new MemoryStream(file[..length])));
        }
    }

    [TestMethod]
    internal void Load_RejectsFilesOfAnotherVersion()
    {
        var file = CreateFile([FormatVersion + 1, .. Numbers[1..]]);

        Assert.ThrowsExactly<InvalidDataException>(() => MachineCode.Load(new MemoryStream(file)));
    }

    private static byte[] CreateFile(int[] numbers)
    {
        byte[] content = [.. MemoryMarshal.AsBytes<int>(numbers), .. Instructions];
        return [.. SHA256.HashData(content), .. content];
    }
}
