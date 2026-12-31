using System.Numerics;

namespace LookupNetworks.Compiler.Formulas;

// Finds out quickly which functions could give a target when they are combined with another one by XOR.
// This hash of an XOR is the XOR of both hashes, so the hash of the missing function is known without searching for it.
internal sealed class XorFilter(FunctionIndex index)
{
    private const int HashCount = 1 << 12;
    private const int BitsPerWord = 64;

    private readonly ulong[] _usedHashes = new ulong[HashCount / BitsPerWord];
    private readonly (int Side, int Hash)[] _functions = new (int, int)[SideSet.FunctionCapacity];
    private int _functionCount;
    private ulong _zone;

    internal void Clear()
    {
        _zone = 0;
    }

    internal void Load(ulong zone)
    {
        if (zone == _zone)
        {
            return;
        }

        _zone = zone;
        _functionCount = 0;
        Array.Clear(_usedHashes);
        foreach (var side in index.All with { Inverted = default })
        {
            var hash = GetHash(index.Sides[side]);
            _functions[_functionCount++] = (side, hash);
            _usedHashes[hash / BitsPerWord] |= 1UL << hash;
        }
    }

    // Returns the side of the next function that may be one of the two, starting at this position, or -1.
    internal int FindNext(ulong target, ref int position)
    {
        var targetHash = GetHash(target);
        while (position < _functionCount)
        {
            var (side, hash) = _functions[position++];
            hash ^= targetHash;
            if (((_usedHashes[hash / BitsPerWord] >> hash) & 1) != 0)
            {
                return side;
            }
        }

        return -1;
    }

    // Both sides of a function get the same hash.
    private int GetHash(ulong table)
    {
        table &= _zone;
        table = ((table >> BitOperations.TrailingZeroCount(_zone)) & 1) == 0 ? table : table ^ _zone;
        table ^= table >> 32;
        table ^= table >> 16;
        return (int)(table ^ (table >> 5)) & (HashCount - 1);
    }
}
