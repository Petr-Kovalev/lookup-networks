using System.Collections.Concurrent;
using LookupNetworks.Compiler.Formulas;
using LookupNetworks.Compiler.Networks;

namespace LookupNetworks.Compiler.Circuits;

// What is left of a block when its lookups are reduced.
internal sealed record ReducedBlock(ReducedLookup[] Lookups, int[] Offsets)
{
    internal static ReducedBlock Create(LookupBlock block, IReadOnlyList<NetworkValue> values)
    {
        var lookups = block.Inputs
            .Zip(block.Tables, (inputs, tables) => ReducedLookup.Create(Array.ConvertAll(inputs, input => values[input]), tables));

        // Neighbours then share inputs and partial sums, which keeps related work close together in the generated code.
        var sortedLookups = lookups.OrderBy(lookup => lookup.Variables.Select(variable => variable.Node).DefaultIfEmpty().Min());
        return new ReducedBlock(sortedLookups.ToArray(), block.Offsets);
    }

    internal ReducedBlock KeepUnits(int[] units)
    {
        var lookups = Array.ConvertAll(Lookups, lookup => lookup with { Tables = Array.ConvertAll(units, unit => lookup.Tables[unit]) });
        return new ReducedBlock(lookups, Array.ConvertAll(units, unit => Offsets[unit]));
    }

    // Searches all blocks at the same time, because one alone has too few lookups to keep many cores busy.
    internal static VoteFormulas[][] FindFormulas(ReducedBlock[] blocks)
    {
        var formulas = Array.ConvertAll(blocks, block => new VoteFormulas[block.Lookups.Length]);
        var places = blocks.SelectMany((block, index) => block.Lookups.Select((_, lookup) => (Block: index, Lookup: lookup)));

        // Some lookups take many times longer than others, so every thread gets them one at a time.
        var partitioner = Partitioner.Create(places, EnumerablePartitionerOptions.NoBuffering);
        using var searches = new ThreadLocal<FormulaSearch>(() => new FormulaSearch());
        Parallel.ForEach(partitioner, place =>
            formulas[place.Block][place.Lookup] = blocks[place.Block].Lookups[place.Lookup].FindFormulas(searches.Value!));
        return formulas;
    }

    // The fewest and the most votes that the tables of a unit allow.
    internal (int Minimum, int Maximum) GetVoteLimits(int unit)
    {
        return (Lookups.Count(lookup => lookup.Tables[unit] == lookup.CareSet), Lookups.Count(lookup => lookup.Tables[unit] != 0));
    }

    // A unit never wins if another one always has a higher score, or at least the same score and an earlier place.
    internal int[] FindPossibleWinners()
    {
        var units = Enumerable.Range(0, Offsets.Length).ToArray();
        return units.AsParallel().AsOrdered().Where(candidate => !units.Any(other => AlwaysLoses(candidate, other))).ToArray();

        bool AlwaysLoses(int candidate, int other)
        {
            // Every lookup can take back only one vote of a lead, so a larger one is safe.
            var lead = (long)Offsets[candidate] - Offsets[other];
            for (var lookup = 0; lookup < Lookups.Length && lead <= Lookups.Length - lookup; lookup++)
            {
                lead += Lookups[lookup].GetLargestLead(candidate, other);
            }

            return lead < 0 || (lead == 0 && other < candidate);
        }
    }
}
