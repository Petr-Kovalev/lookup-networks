using System.Numerics;

namespace LookupNetworks.Training.Dense;

// Enumerates the positions of the bits that are 1.
internal ref struct SetBits(uint bits)
{
    private uint _remainingBits = bits;

    public int Current { get; private set; }

    public readonly SetBits GetEnumerator()
    {
        return this;
    }

    public bool MoveNext()
    {
        Current = BitOperations.TrailingZeroCount(_remainingBits);
        var hasNext = _remainingBits != 0;
        _remainingBits &= _remainingBits - 1;
        return hasNext;
    }
}
