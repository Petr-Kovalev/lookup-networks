using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Networks;

namespace LookupNetworks.Compiler.Tests;

// Networks of all shapes, with everything that can be simplified: repeated inputs, scales, constant and equal tables,
// and units that never or always fire.
internal static class RandomNetworks
{
    internal const int InputCount = 40;

    private const int ScaleLength = 4;
    private const int ScaledInputCount = 24;

    internal static LookupNetwork Create(int hiddenLayerCount, Random random)
    {
        var scales = Enumerable.Range(0, ScaledInputCount).Chunk(ScaleLength).ToArray();
        var layers = new HiddenLayer[hiddenLayerCount];
        var valueCount = InputCount;
        for (var layer = 0; layer < layers.Length; layer++)
        {
            var levels = Enumerable.Range(-2, 5).Where(_ => random.Next(3) == 0).DefaultIfEmpty().Reverse().ToArray();
            var blocks = Enumerable.Range(0, random.Next(1, 4)).Select(_ => CreateBlock(random.Next(1, 20), valueCount, random)).ToArray();
            layers[layer] = new HiddenLayer(blocks, levels);
            valueCount += layers[layer].OutputCount;
        }

        return new LookupNetwork(InputCount, scales, layers, CreateBlock(random.Next(1, 13), valueCount, random));
    }

    // One value per input for each of the samples.
    internal static byte[][] CreateInputs(int sampleCount, Random random)
    {
        return Enumerable.Range(0, sampleCount).Select(_ => CreateInputs(random)).ToArray();
    }

    // Classes must not depend on what was in the caller's array before.
    internal static int[] CreateOldAnswers(int sampleCount)
    {
        return Enumerable.Repeat(-1, sampleCount).ToArray();
    }

    internal static Vector256<ulong>[] Pack(byte[][] samples)
    {
        const int batchSize = CompiledNetwork.BatchSize;
        var vectors = new ulong[(samples.Length + batchSize - 1) / batchSize * InputCount][];
        for (var vector = 0; vector < vectors.Length; vector++)
        {
            vectors[vector] = new ulong[Vector256<ulong>.Count];
        }

        foreach (var (sample, inputs) in samples.Index())
        {
            foreach (var (input, value) in inputs.Index())
            {
                vectors[(sample / batchSize * InputCount) + input][sample % batchSize / 64] |= (ulong)value << (sample % 64);
            }
        }

        return Array.ConvertAll(vectors, lanes => Vector256.Create(lanes));
    }

    // Most offsets are around the point where about half of the votes are enough.
    private static LookupBlock CreateBlock(int unitCount, int valueCount, Random random)
    {
        var lookupCount = random.Next(30);
        var firstInput = random.Next(valueCount - 1);
        var inputs = Enumerable.Range(0, lookupCount)
            .Select(_ => Enumerable.Range(0, random.Next(LookupBlock.MaximumInputCount + 1)))
            .Select(digits => digits.Select(_ => random.Next(firstInput, valueCount)).ToArray())
            .ToArray();
        var tables = inputs.Select(_ => CreateTables(unitCount, random)).ToArray();
        var offsets = Enumerable.Range(0, unitCount)
            .Select(_ => random.Next(20) switch { 0 => int.MinValue, 1 => int.MaxValue, _ => random.Next(-lookupCount - 3, 4) })
            .ToArray();
        return new LookupBlock(inputs, tables, offsets);
    }

    private static ulong[] CreateTables(int unitCount, Random random)
    {
        var tables = new ulong[unitCount];
        for (var unit = 0; unit < unitCount; unit++)
        {
            tables[unit] = random.Next(8) switch
            {
                0 => 0,
                1 => ulong.MaxValue,
                2 => tables[random.Next(unit + 1)],
                3 => ~tables[random.Next(unit + 1)],
                _ => (ulong)random.NextInt64(long.MinValue, long.MaxValue)
            };
        }

        return tables;
    }

    private static byte[] CreateInputs(Random random)
    {
        var inputs = new byte[InputCount];
        for (var scale = 0; scale < ScaledInputCount; scale += ScaleLength)
        {
            inputs.AsSpan(scale, ScaleLength)[random.Next(ScaleLength + 1)..].Fill(1);
        }

        for (var input = ScaledInputCount; input < InputCount; input++)
        {
            inputs[input] = (byte)random.Next(2);
        }

        return inputs;
    }
}
