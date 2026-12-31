using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace LookupNetworks.Compiler.Formulas;

// Finds known functions by their outputs in one zone of addresses. Variables that are constant in the zone are taken out of all
// tables, which leaves fewer addresses to look at.
internal sealed class FunctionIndex
{
    private const int TablesPerVector = 4;
    private const int TablesPerLane = 64;
    private const int GroupSize = 4;
    private const int SubsetCount = 1 << GroupSize;

    private readonly Vector256<ulong>[] _tables = new Vector256<ulong>[SideSet.FunctionCapacity / TablesPerVector];
    private readonly ulong[] _sides = new ulong[2 * SideSet.FunctionCapacity];

    // By address: the sides that are on there.
    private readonly SideSet[] _sidesByAddress = new SideSet[TruthTable.AddressCount];

    // By group of four addresses and subset of the group: the sides that are on at all addresses of the subset.
    private readonly SideSet[] _sidesByGroup = new SideSet[TruthTable.AddressCount / GroupSize * SubsetCount];
    private ulong _originalZone;

    internal int FunctionCount { get; private set; }

    internal SideSet All { get; private set; }

    internal ulong Zone { get; private set; }

    internal ReadOnlySpan<ulong> Sides => _sides.AsSpan(0, 2 * FunctionCount);

    // Ignores variables that never change the wanted outputs, and the functions that depend on them. What is right for the others
    // where such a variable is off, is right everywhere.
    internal void Load(ReadOnlySpan<ulong> tables, ulong wanted, ulong zone)
    {
        FunctionCount = tables.Length;
        All = SideSet.GetFirst(FunctionCount);
        for (var variable = 0; variable < TruthTable.VariableCount; variable++)
        {
            if ((TruthTable.GetChanges(zone, variable) | (TruthTable.GetChanges(wanted, variable) & zone)) == 0)
            {
                All &= FindIndependentFunctions(tables, variable, zone);
                zone &= ~TruthTable.Variables[variable];
            }
        }

        _originalZone = zone;
        Zone = Compact(zone);

        var compactTables = MemoryMarshal.Cast<Vector256<ulong>, ulong>(_tables.AsSpan());
        tables.CopyTo(compactTables);
        foreach (ref var fourTables in _tables.AsSpan(0, (FunctionCount + TablesPerVector - 1) / TablesPerVector))
        {
            fourTables = Compact(fourTables);
        }

        for (var function = 0; function < FunctionCount; function++)
        {
            _sides[2 * function] = compactTables[function];
            _sides[(2 * function) + 1] = ~compactTables[function];
        }

        FillSidesByAddress(compactTables);
        FillSidesByGroup();
    }

    internal ulong Compact(ulong table)
    {
        return Compact(Vector256.CreateScalar(table)).ToScalar();
    }

    // The sides that are on at all of these addresses.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SideSet GetCovers(ulong addresses)
    {
        ref var group = ref MemoryMarshal.GetArrayDataReference(_sidesByGroup);
        var (plain, inverted) = All;
        for (; addresses != 0; addresses >>= GroupSize)
        {
            ref var sides = ref Unsafe.Add(ref group, (nint)(addresses % SubsetCount));
            plain &= sides.Plain;
            inverted &= sides.Inverted;
            group = ref Unsafe.Add(ref group, SubsetCount);
        }

        return new SideSet(plain, inverted);
    }

    // The sides that equal the target at all of these addresses.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SideSet GetEqual(ulong target, ulong addresses)
    {
        ref var group = ref MemoryMarshal.GetArrayDataReference(_sidesByGroup);
        var (plain, inverted) = All;
        for (var (ones, zeros) = (target & addresses, ~target & addresses); (ones | zeros) != 0; ones >>= GroupSize, zeros >>= GroupSize)
        {
            ref var on = ref Unsafe.Add(ref group, (nint)(ones % SubsetCount));
            ref var off = ref Unsafe.Add(ref group, (nint)(zeros % SubsetCount));
            plain &= on.Plain & off.Inverted;
            inverted &= on.Inverted & off.Plain;
            group = ref Unsafe.Add(ref group, SubsetCount);
        }

        return new SideSet(plain, inverted);
    }

    // The sides that are on at no more than this many of these addresses.
    internal SideSet GetSmall(ulong addresses, int largestCount)
    {
        var addressCount = BitOperations.PopCount(addresses);
        Span<ulong> plain = stackalloc ulong[SideSet.WordsPerVector];
        Span<ulong> inverted = stackalloc ulong[SideSet.WordsPerVector];
        plain.Clear();
        inverted.Clear();
        for (var function = 0; function < FunctionCount; function++)
        {
            var count = BitOperations.PopCount(_sides[2 * function] & addresses);
            var word = function / SideSet.FunctionsPerWord;
            plain[word] |= (count <= largestCount ? 1UL : 0) << function;
            inverted[word] |= (addressCount - count <= largestCount ? 1UL : 0) << function;
        }

        return new SideSet(Vector256.Create<ulong>(plain), Vector256.Create<ulong>(inverted)) & All;
    }

    private static SideSet FindIndependentFunctions(ReadOnlySpan<ulong> tables, int variable, ulong zone)
    {
        var sides = default(SideSet);
        for (var function = 0; function < tables.Length; function++)
        {
            if ((TruthTable.GetChanges(tables[function], variable) & zone) == 0)
            {
                sides |= SideSet.Create(function);
            }
        }

        return sides;
    }

    // Moves the outputs together that are left without the constant variables.
    private Vector256<ulong> Compact(Vector256<ulong> tables)
    {
        for (var variable = TruthTable.VariableCount - 1; variable >= 0; variable--)
        {
            var whenOn = _originalZone & TruthTable.Variables[variable];
            if (whenOn != 0 && whenOn != _originalZone)
            {
                continue;
            }

            tables = (whenOn == 0 ? tables : tables >>> (1 << variable)) & Vector256.Create(~TruthTable.Variables[variable]);
            for (var next = variable + 1; next < TruthTable.VariableCount; next++)
            {
                tables = (tables | (tables >>> (1 << (next - 1)))) & Vector256.Create(~TruthTable.Variables[next]);
            }
        }

        return tables;
    }

    // Every lane is a square of 64 functions by 64 addresses. Exchanging ever smaller parts across its diagonal swaps rows and columns.
    private void FillSidesByAddress(ReadOnlySpan<ulong> tables)
    {
        Span<Vector256<ulong>> square = stackalloc Vector256<ulong>[TablesPerLane];
        for (var row = 0; row < square.Length; row++)
        {
            square[row] = Vector256.Create(
                tables[row], tables[row + TablesPerLane], tables[row + (2 * TablesPerLane)], tables[row + (3 * TablesPerLane)]);
        }

        var mask = (ulong)uint.MaxValue;
        for (var size = square.Length / 2; size != 0; size /= 2, mask ^= mask << size)
        {
            for (var row = 0; row < square.Length; row = ((row | size) + 1) & ~size)
            {
                var difference = ((square[row] >>> size) ^ square[row | size]) & Vector256.Create(mask);
                square[row] ^= difference << size;
                square[row | size] ^= difference;
            }
        }

        for (var address = 0; address < square.Length; address++)
        {
            _sidesByAddress[address] = new SideSet(square[address], ~square[address]);
        }
    }

    private void FillSidesByGroup()
    {
        var addressCount = TruthTable.AddressCount - BitOperations.LeadingZeroCount(Zone);
        for (var firstAddress = 0; firstAddress < addressCount; firstAddress += GroupSize)
        {
            var group = _sidesByGroup.AsSpan(firstAddress / GroupSize * SubsetCount, SubsetCount);
            group[0] = All;
            for (var subset = 1; subset < group.Length; subset++)
            {
                group[subset] = group[subset & (subset - 1)] & _sidesByAddress[firstAddress + BitOperations.TrailingZeroCount(subset)];
            }
        }
    }
}
