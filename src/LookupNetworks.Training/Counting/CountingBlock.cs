using System.Numerics;
using System.Numerics.Tensors;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Networks;
using LookupNetworks.Training.Images;

namespace LookupNetworks.Training.Counting;

// Units that share their lookups. Every lookup turns a few input bits into an address, where one counter per unit votes by its sign.
// The score of a unit is its offset plus its votes. All steps handle a batch of 256 images, one lookup after the other.
internal sealed class CountingBlock
{
    internal const int UnitCount = 16;

    // Keeps the sum of all corrections within 16 bits.
    internal const int MaximumCorrection = short.MaxValue / UnitCount;

    private const int BatchSize = ImageBatch.Size;
    private const int OffsetSteps = 1024;

    // A multiple of the lookups per table, so no table belongs to two slices.
    private const int LookupsPerSlice = 128;

    private readonly int[][] _inputs;
    private readonly int _lookupsPerTable;
    private readonly int _addressCount;

    // By lookup and image, from the last count of votes.
    private readonly byte[] _addresses;

    // By table and address, with one lane per unit.
    private readonly Vector256<short>[] _counters;
    private readonly int[] _offsets = new int[UnitCount];

    // By image, with one lane per unit.
    private readonly Vector256<short>[] _scores = new Vector256<short>[BatchSize];
    private readonly Vector256<short>[] _corrections = new Vector256<short>[BatchSize];
    private readonly Lock _scoresLock = new();

    // Every lookup needs the same number of inputs, and none of them twice. Lookups in a row can share a table if they read pixels.
    internal CountingBlock(int[][] inputs, int lookupsPerTable = 1)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(inputs.Length, short.MaxValue);
        _inputs = inputs;
        _lookupsPerTable = lookupsPerTable;
        _addressCount = 1 << inputs[0].Length;
        _addresses = new byte[inputs.Length * BatchSize];
        _counters = new Vector256<short>[inputs.Length / lookupsPerTable * _addressCount];
        Spread = GetRoot(inputs.Length / 4);

        // Votes that are coin tosses then give a score of about zero.
        Array.Fill(_offsets, -inputs.Length * OffsetSteps / 2);
    }

    // Hidden units that vote alike can stay alike forever. These start as the rows of a Hadamard matrix, so any two of them
    // vote alike in half of all cases.
    internal static CountingBlock CreateHidden(int[][] inputs, int lookupsPerTable = 1)
    {
        var block = new CountingBlock(inputs, lookupsPerTable);
        for (var place = 0; place < block._counters.Length; place++)
        {
            var (table, address) = Math.DivRem(place, block._addressCount);
            for (var unit = 0; unit < UnitCount; unit++)
            {
                var isNegative = BitOperations.PopCount((uint)((table ^ address) & (unit + 1))) % 2 != 0;
                block._counters[place] = block._counters[place].WithElement(unit, (short)(isNegative ? -1 : 0));
            }
        }

        return block;
    }

    // Two of three images would get a score between minus and plus this number if the votes were coin tosses.
    internal int Spread { get; }

    // By image and unit.
    internal ReadOnlySpan<short> Scores => MemoryMarshal.Cast<Vector256<short>, short>(_scores);

    internal Span<short> Corrections => MemoryMarshal.Cast<Vector256<short>, short>(_corrections);

    internal void CountVotes(Vector256<ulong>[] inputs)
    {
        Array.Fill(_scores, Vector256.Create<short>(Array.ConvertAll(_offsets, offset => (short)((offset / OffsetSteps) + _inputs.Length))));
        ForEachSlice(lookups =>
        {
            Span<Vector256<short>> votes = stackalloc Vector256<short>[BatchSize];
            votes.Clear();
            for (var lookup = lookups.Start.Value; lookup < lookups.End.Value; lookup++)
            {
                var counters = GetCounters(lookup);
                var addresses = GetAddresses(lookup);
                AddressReader.Read(inputs, _inputs[lookup], addresses);
                for (var image = 0; image < votes.Length; image++)
                {
                    // This is -1 for a negative counter, which takes back one of the votes that were given in advance.
                    votes[image] += Vector256.IsNegative(counters[addresses[image]]);
                }
            }

            lock (_scoresLock)
            {
                for (var image = 0; image < votes.Length; image++)
                {
                    _scores[image] += votes[image];
                }
            }
        });
    }

    // Corrects the counters that have just voted. If there are hidden outputs below, they also get their pulls.
    internal void Learn(int[] images, int balance, HiddenOutputs? below)
    {
        ForEachSlice(lookups =>
        {
            for (var lookup = lookups.Start.Value; lookup < lookups.End.Value; lookup++)
            {
                var counters = GetCounters(lookup);
                var addresses = GetAddresses(lookup);
                if (below is not null)
                {
                    AddPulls(counters, addresses, _inputs[lookup], images, below);
                }
                else if (!addresses.ContainsAnyExcept(addresses[0]))
                {
                    // Where all images are the same, a lookup is only a second offset. Many of them would change their votes all at once.
                    continue;
                }

                foreach (var image in images)
                {
                    ref var counter = ref counters[addresses[image]];
                    counter = Vector256.AddSaturate(counter, _corrections[image]);
                }
            }
        });
        MoveOffsets(images, balance);
    }

    // The first of the inputs has another number in the whole network.
    internal LookupBlock ToLookupBlock(int unitCount, int firstInput)
    {
        var units = Enumerable.Range(0, unitCount).ToArray();
        var tables = _counters.Chunk(_addressCount).Select(counters => Array.ConvertAll(units, unit => GetTable(counters, unit)))
            .SelectMany(table => Enumerable.Repeat(table, _lookupsPerTable));
        var inputs = Array.ConvertAll(_inputs, lookupInputs => Array.ConvertAll(lookupInputs, input => firstInput + input));
        return new LookupBlock(inputs, tables.ToArray(), Array.ConvertAll(units, unit => _offsets[unit] / OffsetSteps));
    }

    internal static int GetRoot(int value)
    {
        return Enumerable.Range(1, value).TakeWhile(root => root * root <= value).Count();
    }

    private static ulong GetTable(Vector256<short>[] counters, int unit)
    {
        return counters.Index().Aggregate(0UL, (table, row) => table | ((row.Item[unit] >= 0 ? 1UL : 0) << row.Index));
    }

    // Processor cores share the lookups. No counter belongs to two of them, and sums of whole numbers do not depend on their order,
    // so the result is always the same.
    private void ForEachSlice(Action<Range> action)
    {
        if (_inputs.Length <= LookupsPerSlice)
        {
            action(.._inputs.Length);
            return;
        }

        Parallel.For(0, (_inputs.Length + LookupsPerSlice - 1) / LookupsPerSlice, slice =>
            action((slice * LookupsPerSlice)..Math.Min((slice + 1) * LookupsPerSlice, _inputs.Length)));
    }

    private Span<byte> GetAddresses(int lookup)
    {
        return _addresses.AsSpan(lookup * BatchSize, BatchSize);
    }

    private Span<Vector256<short>> GetCounters(int lookup)
    {
        return _counters.AsSpan(lookup / _lookupsPerTable * _addressCount, _addressCount);
    }

    // An input pulls by the number of votes that it alone adds when it changes from 0 to 1, each weighted by the correction of its unit.
    private void AddPulls(
        ReadOnlySpan<Vector256<short>> counters, ReadOnlySpan<byte> addresses, int[] inputs, int[] images, HiddenOutputs below)
    {
        Span<int> pulls = stackalloc int[images.Length];
        for (var digit = 0; digit < inputs.Length; digit++)
        {
            var bit = 1 << digit;
            for (var i = 0; i < images.Length; i++)
            {
                var address = addresses[images[i]];
                var gains = Vector256.IsNegative(counters[address | bit]) - Vector256.IsNegative(counters[address & ~bit]);
                pulls[i] = Vector256.Dot(gains, _corrections[images[i]]);
            }

            below.AddPulls(inputs[digit], pulls);
        }
    }

    // An offset is one more counter, which every image reaches. The balance keeps about half of the scores of a unit positive.
    private void MoveOffsets(int[] images, int balance)
    {
        foreach (var image in images)
        {
            for (var unit = 0; unit < UnitCount; unit++)
            {
                _offsets[unit] += _corrections[image][unit] - (balance * Math.Sign(_scores[image][unit]));
            }
        }

        TensorPrimitives.Clamp(_offsets, -_inputs.Length * OffsetSteps, 0, _offsets);
    }
}
