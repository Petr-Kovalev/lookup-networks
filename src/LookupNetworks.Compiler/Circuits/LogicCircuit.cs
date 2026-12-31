namespace LookupNetworks.Compiler.Circuits;

// Folds constants and returns the existing node when the same operation is requested twice.
internal sealed class LogicCircuit
{
    private readonly List<LogicNode> _nodes = [];
    private readonly Dictionary<LogicNode, int> _nodeIndices = [];

    internal IReadOnlyList<LogicNode> Nodes => _nodes;

    internal LogicSignal GetInput(int input)
    {
        return GetOrAdd(new LogicNode(LogicOperation.Input, input, 0));
    }

    internal LogicSignal And(LogicSignal first, LogicSignal second)
    {
        if (first == LogicSignal.False || second == LogicSignal.False || first == !second)
        {
            return LogicSignal.False;
        }

        if (first == LogicSignal.True || first == second)
        {
            return second;
        }

        if (second == LogicSignal.True)
        {
            return first;
        }

        return (first.IsInverted, second.IsInverted) switch
        {
            (false, false) => GetOrAddCommutative(LogicOperation.And, first.Node, second.Node),
            (false, true) => GetOrAdd(new LogicNode(LogicOperation.AndNot, first.Node, second.Node)),
            (true, false) => GetOrAdd(new LogicNode(LogicOperation.AndNot, second.Node, first.Node)),
            (true, true) => !GetOrAddCommutative(LogicOperation.Or, first.Node, second.Node)
        };
    }

    internal LogicSignal Or(LogicSignal first, LogicSignal second)
    {
        return !And(!first, !second);
    }

    internal LogicSignal Xor(LogicSignal first, LogicSignal second)
    {
        var isInverted = first.IsInverted ^ second.IsInverted;
        if (first.Node == second.Node)
        {
            return isInverted ? LogicSignal.True : LogicSignal.False;
        }

        if (first.IsConstant)
        {
            return first.IsInverted ? !second : second;
        }

        if (second.IsConstant)
        {
            return second.IsInverted ? !first : first;
        }

        var difference = GetOrAddCommutative(LogicOperation.Xor, first.Node, second.Node);
        return isInverted ? !difference : difference;
    }

    internal LogicSignal Combine(LogicOperation operation, LogicSignal first, LogicSignal second)
    {
        return operation switch
        {
            LogicOperation.And => And(first, second),
            LogicOperation.AndNot => And(first, !second),
            LogicOperation.Or => Or(first, second),
            LogicOperation.Xor => Xor(first, second),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }

    internal LogicSignal Select(LogicSignal condition, LogicSignal whenTrue, LogicSignal whenFalse)
    {
        return Xor(whenFalse, And(condition, Xor(whenTrue, whenFalse)));
    }

    // Copies what the outputs of another circuit need. The inputs of that circuit become the given signals.
    internal LogicSignal[] Import(LogicCircuit source, LogicSignal[] outputs, LogicSignal[] inputs)
    {
        var signals = new Dictionary<int, LogicSignal>();
        foreach (var index in source.FindNeededNodes(outputs))
        {
            var (operation, first, second) = source.Nodes[index];
            signals.Add(index, operation == LogicOperation.Input ? inputs[first] : Combine(operation, signals[first], signals[second]));
        }

        return Array.ConvertAll(outputs, output => output.IsConstant ? output
            : output.IsInverted ? !signals[output.Node]
            : signals[output.Node]);
    }

    // Returns the nodes that the outputs depend on, every node after the ones that it reads.
    internal int[] FindNeededNodes(LogicSignal[] outputs)
    {
        var isNeeded = new bool[_nodes.Count];
        foreach (var output in outputs.Where(output => !output.IsConstant))
        {
            isNeeded[output.Node] = true;
        }

        for (var index = isNeeded.Length - 1; index >= 0; index--)
        {
            if (isNeeded[index] && _nodes[index].Operation != LogicOperation.Input)
            {
                isNeeded[_nodes[index].First] = true;
                isNeeded[_nodes[index].Second] = true;
            }
        }

        return isNeeded.Index().Where(entry => entry.Item).Select(entry => entry.Index).ToArray();
    }

    private LogicSignal GetOrAddCommutative(LogicOperation operation, int first, int second)
    {
        return GetOrAdd(new LogicNode(operation, Math.Min(first, second), Math.Max(first, second)));
    }

    private LogicSignal GetOrAdd(LogicNode node)
    {
        if (!_nodeIndices.TryGetValue(node, out var index))
        {
            index = _nodes.Count;
            _nodes.Add(node);
            _nodeIndices.Add(node, index);
        }

        return new LogicSignal(index, IsInverted: false);
    }
}
