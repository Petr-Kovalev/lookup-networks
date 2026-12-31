using System.Runtime.Intrinsics;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Dense;

// What a group of images passes on to a layer. Values that are not positive count as 0.
internal sealed class LayerInputs(int inputCount)
{
    internal const int ImageCount = ImageBatch.GroupSize;

    // By input and image.
    private readonly float[] _values = new float[inputCount * ImageCount];

    // By input. Bit n tells whether the value of image n is positive.
    private readonly uint[] _masks = new uint[inputCount];

    internal int Count => inputCount;

    // Takes one value per image.
    internal void Set(int input, ReadOnlySpan<float> values)
    {
        values.CopyTo(_values.AsSpan(input * ImageCount, ImageCount));
        _masks[input] = (uint)(GetPositiveLanes(values) | (GetPositiveLanes(values[Vector512<float>.Count..]) << Vector512<float>.Count));
    }

    internal ReadOnlySpan<float> GetValues(int input)
    {
        return _values.AsSpan(input * ImageCount, ImageCount);
    }

    internal SetBits GetPositiveImages(int input)
    {
        return new SetBits(_masks[input]);
    }

    private static ulong GetPositiveLanes(ReadOnlySpan<float> values)
    {
        return Vector512.GreaterThan(Vector512.Create(values), Vector512<float>.Zero).ExtractMostSignificantBits();
    }
}
