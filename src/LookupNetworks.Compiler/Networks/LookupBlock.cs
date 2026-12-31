namespace LookupNetworks.Compiler.Networks;

// Units that share their lookups. The inputs of a lookup form an address, and a table with a 1 at that address is one vote for its unit.
// Inputs[lookup][digit] is the number of a network input or of a hidden output. Tables[lookup][unit] holds one bit per address.
public sealed record LookupBlock(int[][] Inputs, ulong[][] Tables, int[] Offsets)
{
    // A table is one 64-bit number, which leaves room for the addresses of six inputs.
    public const int MaximumInputCount = 6;

    // The score of a unit is its offset plus its votes. Every value is 0 or 1.
    internal long[] GetScores(ReadOnlySpan<byte> values)
    {
        var scores = Array.ConvertAll(Offsets, offset => (long)offset);
        for (var lookup = 0; lookup < Inputs.Length; lookup++)
        {
            var address = 0;
            for (var digit = 0; digit < Inputs[lookup].Length; digit++)
            {
                address |= values[Inputs[lookup][digit]] << digit;
            }

            for (var unit = 0; unit < scores.Length; unit++)
            {
                scores[unit] += (long)((Tables[lookup][unit] >> address) & 1);
            }
        }

        return scores;
    }

    // The path is the place of the block in a network file.
    internal static void Validate(LookupBlock? block, string path, int valueCount)
    {
        if (block is null || block.Offsets.Length == 0 || block.Tables.Length != block.Inputs.Length)
        {
            throw new InvalidDataException($"{path} needs at least one unit, and inputs and tables for the same number of lookups.");
        }

        foreach (var (lookup, (inputs, tables)) in block.Inputs.Zip(block.Tables).Index())
        {
            if (inputs is null || inputs.Length > MaximumInputCount || inputs.Any(input => input < 0 || input >= valueCount))
            {
                throw new InvalidDataException(
                    $"{path}.inputs[{lookup}] needs up to {MaximumInputCount} numbers of network inputs or outputs of earlier layers.");
            }

            if (tables is null || tables.Length != block.Offsets.Length)
            {
                throw new InvalidDataException($"{path}.tables[{lookup}] needs one table for each unit of the block.");
            }
        }
    }
}
