using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Tests.Images;

[TestClass]
internal sealed class ByteSquaresTests
{
    private const int Side = ByteSquares.Side;

    [TestMethod]
    internal void Transpose_ExchangesRowsAndColumnsOfBothSquares()
    {
        var bytes = new byte[2 * Side * Side];
        new Random(1).NextBytes(bytes);
        var transposedBytes = bytes.ToArray();

        ByteSquares.Transpose(MemoryMarshal.Cast<byte, Vector256<byte>>(transposedBytes));

        var expectedBytes = from row in Enumerable.Range(0, Side)
                            from square in Enumerable.Range(0, 2)
                            from column in Enumerable.Range(0, Side)
                            select bytes[(((2 * column) + square) * Side) + row];
        Assert.AreSequenceEqual(expectedBytes, transposedBytes);
    }
}
