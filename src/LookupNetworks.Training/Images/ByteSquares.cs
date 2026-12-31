using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace LookupNetworks.Training.Images;

// Two squares of 16 by 16 bytes lie side by side, one in the lower and one in the upper halves of 16 vectors.
internal static class ByteSquares
{
    internal const int Side = 16;

    // Turns the rows of each square into its columns.
    internal static void Transpose(Span<Vector256<byte>> rows)
    {
        Span<Vector256<byte>> zippedRows = stackalloc Vector256<byte>[Side];
        ZipRows(rows, zippedRows);
        ZipRows(zippedRows, rows);
        ZipRows(rows, zippedRows);
        ZipRows(zippedRows, rows);
    }

    private static void ZipRows(ReadOnlySpan<Vector256<byte>> rows, Span<Vector256<byte>> zippedRows)
    {
        for (var row = 0; row < Side / 2; row++)
        {
            (zippedRows[2 * row], zippedRows[(2 * row) + 1]) = Zip(rows[row], rows[row + (Side / 2)]);
        }
    }

    private static (Vector256<byte> Start, Vector256<byte> End) Zip(Vector256<byte> first, Vector256<byte> second)
    {
        if (Avx2.IsSupported)
        {
            return (Avx2.UnpackLow(first, second), Avx2.UnpackHigh(first, second));
        }

        var (lowerStart, lowerEnd) = Vector128.Zip(first.GetLower(), second.GetLower());
        var (upperStart, upperEnd) = Vector128.Zip(first.GetUpper(), second.GetUpper());
        return (Vector256.Create(lowerStart, upperStart), Vector256.Create(lowerEnd, upperEnd));
    }
}
