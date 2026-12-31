using System.Text.Json;

namespace LookupNetworks.Compiler.Networks;

// Hidden outputs are numbered after the network inputs: layer by layer, unit by unit, level by level.
// The inputs of a scale are thresholds of one value, highest first: an input that is on turns on all later ones of its scale.
public sealed record LookupNetwork(int InputCount, int[][] InputScales, HiddenLayer[] HiddenLayers, LookupBlock ClassBlock)
{
    public static LookupNetwork Load(Stream stream)
    {
        var network = JsonSerializer.Deserialize(stream, NetworkJsonContext.Default.LookupNetwork)
            ?? throw new JsonException("The file holds no network.");
        network.Validate();
        return network;
    }

    public void Save(Stream stream)
    {
        JsonSerializer.Serialize(stream, this, NetworkJsonContext.Default.LookupNetwork);
    }

    // Every input is 0 or 1. The first of the classes with the highest score wins.
    public int Predict(ReadOnlySpan<byte> inputs)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(inputs.Length, InputCount);
        var values = inputs.ToArray();
        foreach (var layer in HiddenLayers)
        {
            values = [.. values, .. layer.GetOutputs(values)];
        }

        var scores = ClassBlock.GetScores(values);
        return scores.IndexOf(scores.Max());
    }

    internal void Validate()
    {
        if (InputCount < 0)
        {
            throw new InvalidDataException("inputCount cannot be negative.");
        }

        foreach (var (index, scale) in InputScales.Index())
        {
            if (scale is null || scale.Any(input => input < 0 || input >= InputCount))
            {
                throw new InvalidDataException($"inputScales[{index}] can only hold network inputs.");
            }
        }

        var valueCount = InputCount;
        foreach (var (index, layer) in HiddenLayers.Index())
        {
            HiddenLayer.Validate(layer, $"hiddenLayers[{index}]", valueCount);
            valueCount = checked(valueCount + layer.OutputCount);
        }

        LookupBlock.Validate(ClassBlock, "classBlock", valueCount);
    }
}
