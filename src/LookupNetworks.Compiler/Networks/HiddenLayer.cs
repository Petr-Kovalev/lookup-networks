namespace LookupNetworks.Compiler.Networks;

// Every unit has one output per level, which is on when the unit's score reaches that level. The highest level comes first.
public sealed record HiddenLayer(LookupBlock[] Blocks, int[] Levels)
{
    internal int OutputCount => checked(Blocks.Sum(block => block.Offsets.Length) * Levels.Length);

    internal IEnumerable<byte> GetOutputs(byte[] values)
    {
        return from block in Blocks from score in block.GetScores(values) from level in Levels select (byte)(score >= level ? 1 : 0);
    }

    // The path is the place of the layer in a network file.
    internal static void Validate(HiddenLayer? layer, string path, int valueCount)
    {
        if (layer is null || layer.Levels.Length == 0 || layer.Levels.Zip(layer.Levels.Skip(1)).Any(pair => pair.First <= pair.Second))
        {
            throw new InvalidDataException($"{path} needs levels that fall from the first to the last.");
        }

        foreach (var (index, block) in layer.Blocks.Index())
        {
            LookupBlock.Validate(block, $"{path}.blocks[{index}]", valueCount);
        }
    }
}
