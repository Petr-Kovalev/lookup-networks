using LookupNetworks.Compiler.Networks;

namespace LookupNetworks.Compiler.Circuits;

// Turns a network into logic that always gives the same answers. What the network alone proves to be useless is left out.
internal sealed class CircuitBuilder
{
    private readonly LogicCircuit _circuit = new();
    private readonly List<NetworkValue> _values = [];
    private int _scaleCount;

    private CircuitBuilder(LookupNetwork network)
    {
        for (var input = 0; input < network.InputCount; input++)
        {
            _values.Add(new NetworkValue(_circuit.GetInput(input), _scaleCount++, Rank: 0));
        }

        foreach (var scale in network.InputScales)
        {
            foreach (var (rank, input) in scale.Index())
            {
                _values[input] = _values[input] with { Scale = _scaleCount, Rank = rank };
            }

            _scaleCount++;
        }
    }

    // The outputs are the binary digits of the predicted class, least significant first.
    internal static (LogicCircuit Circuit, LogicSignal[] ClassDigits) Build(LookupNetwork network)
    {
        var builder = new CircuitBuilder(network);
        foreach (var layer in network.HiddenLayers)
        {
            builder.AddHiddenLayer(layer);
        }

        return (builder._circuit, builder.BuildClassBlock(network.ClassBlock));
    }

    private void AddHiddenLayer(HiddenLayer layer)
    {
        var blocks = Array.ConvertAll(layer.Blocks, block => ReducedBlock.Create(block, _values));
        foreach (var (block, formulas) in blocks.Zip(ReducedBlock.FindFormulas(blocks)))
        {
            foreach (var (count, offset) in CountVotes(block, formulas).Zip(block.Offsets))
            {
                var scale = _scaleCount++;
                foreach (var (rank, level) in layer.Levels.Index())
                {
                    _values.Add(new NetworkValue(IsAtLeast(count, (long)level - offset), scale, rank));
                }
            }
        }
    }

    private LogicSignal[] BuildClassBlock(LookupBlock classBlock)
    {
        var allClasses = ReducedBlock.Create(classBlock, _values);
        var classes = allClasses.FindPossibleWinners();
        var block = allClasses.KeepUnits(classes);
        var counts = CountVotes(block, ReducedBlock.FindFormulas([block])[0]);
        var minimumScores = block.Offsets.Zip(counts, (offset, count) => (long)offset + count.Minimum).ToArray();
        var lowestScore = minimumScores.Min();
        var scores = counts.Zip(minimumScores, (count, score) => BinaryNumbers.Add(_circuit, count.Digits, (int)(score - lowestScore)));
        return BinaryNumbers.SelectLargest(_circuit, classes, scores.ToArray());
    }

    private LogicSignal IsAtLeast(VoteCount count, long threshold)
    {
        return threshold <= count.Minimum ? LogicSignal.True
            : threshold > count.Maximum ? LogicSignal.False
            : BinaryNumbers.IsAtLeast(_circuit, count.Digits, (int)threshold - count.Minimum);
    }

    private VoteCount[] CountVotes(ReducedBlock block, VoteFormulas[] formulas)
    {
        var counters = Array.ConvertAll(block.Offsets, _ => new BitCounter(_circuit));
        foreach (var (lookup, (circuit, outputs)) in block.Lookups.Zip(formulas))
        {
            foreach (var (unit, vote) in _circuit.Import(circuit, outputs, lookup.Variables).Index())
            {
                // The minimum already includes the votes that a unit always gets.
                if (lookup.Tables[unit] != lookup.CareSet)
                {
                    counters[unit].Add(vote);
                }
            }
        }

        return counters.Select((counter, unit) =>
        {
            var (minimum, maximum) = block.GetVoteLimits(unit);
            return new VoteCount(minimum, maximum, counter.Complete());
        }).ToArray();
    }
}
