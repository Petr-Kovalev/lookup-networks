using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Formulas;

// Builds the functions of one lookup with as few operations as it can find, reusing every function that was built before.
// What it builds becomes a known function, and the results are sides of known functions.
internal sealed class FormulaFinder(ulong careSet, LogicCircuit circuit, FormulaSearch search)
{
    private const int PairCost = FormulaSearch.PairCost;
    private const int JoinCost = FormulaSearch.JoinCost;
    private const int SmallestSplitCost = 5;
    private const int LargestCost = 64;
    private const int AllVariables = (1 << TruthTable.VariableCount) - 1;

    private readonly KnownFunctions _known = new(careSet, circuit);

    // Outputs outside the care set become whatever is cheapest.
    internal LogicSignal Build(ulong table)
    {
        _known.MakeRoom(LargestCost);
        search.StartOutput();
        return _known.GetSignal(BuildFrom(table, AllVariables, LargestCost)!.Value);
    }

    // Independent parts give the shortest formula, unless functions that were built before offer something better.
    private int? BuildFrom(ulong wanted, int variables, int limit)
    {
        return IndependentParts.Find(wanted, careSet, variables) is { } parts
            ? BuildShortest([partsLimit => BuildParts(parts, partsLimit), zoneLimit => BuildInZone(wanted, careSet, zoneLimit)], limit)
            : BuildInZone(wanted, careSet, limit);
    }

    private int? BuildParts(IndependentParts parts, int limit)
    {
        var knownCount = _known.Count;
        return BuildFrom(parts.First, parts.FirstVariables, limit - PairCost) is { } first
            && BuildFrom(parts.Second, parts.SecondVariables, limit - (_known.Count - knownCount) - PairCost) is { } second
            ? Combine(parts.Operation, first, second, parts.IsInverted)
            : null;
    }

    // Returns null when the limit is not enough. Splitting on one variable after the other never takes more than the largest cost.
    private int? BuildInZone(ulong wanted, ulong zone, int limit)
    {
        return search.Find(_known.Tables, wanted, zone, limit) is { } formula ? Build(formula)
            : limit >= SmallestSplitCost ? BuildShortest(GetSplits(wanted, zone), limit)
            : null;
    }

    private IEnumerable<Func<int, int?>> GetSplits(ulong wanted, ulong zone)
    {
        for (var side = 2; side < 2 * (_known.VariableCount + 1); side++)
        {
            var selector = side;
            var selectedZone = zone & _known.GetTable(selector);
            if (selectedZone != 0 && selectedZone != zone)
            {
                yield return limit => BuildHalves(wanted, zone ^ selectedZone, selector, selectedZone, limit);
            }
        }
    }

    // The half that is built first gets at most its share of the limit.
    private int? BuildHalves(ulong wanted, ulong baseZone, int selector, ulong selectedZone, int limit)
    {
        var knownCount = _known.Count;
        return BuildInZone(wanted, baseZone, limit / 2) is { } baseSide
            && BuildInZone(wanted ^ _known.GetTable(baseSide), selectedZone, limit - (_known.Count - knownCount) - JoinCost) is { } difference
            ? Join(baseSide, selector, difference)
            : null;
    }

    // Every attempt gets a limit that makes it shorter than the ones before.
    private int? BuildShortest(IEnumerable<Func<int, int?>> attempts, int limit)
    {
        var knownCount = _known.Count;
        int? shortest = null;
        (ulong, LogicSignal)[] shortestParts = [];
        foreach (var attempt in attempts)
        {
            var result = attempt(limit);
            var parts = _known.ForgetFrom(knownCount);
            if (result is not null)
            {
                (shortest, shortestParts, limit) = (result, parts, parts.Length - 1);
            }
        }

        foreach (var (table, signal) in shortestParts)
        {
            _known.Add(table, signal);
        }

        return shortest;
    }

    private int Build(Formula formula)
    {
        return formula switch
        {
            Formula.Known known => known.Side,
            Formula.Pair pair => Combine(pair.Operation, pair.First, pair.Second, pair.IsInverted),
            Formula.Joined joined => Join(Build(joined.Base), joined.Selector, Build(joined.Difference))
        };
    }

    private int Join(int baseSide, int selector, int difference)
    {
        return Combine(LogicOperation.Xor, baseSide, Combine(LogicOperation.And, selector, difference, isInverted: false), isInverted: false);
    }

    private int Combine(LogicOperation operation, int first, int second, bool isInverted)
    {
        var (firstTable, secondTable) = (_known.GetTable(first), _known.GetTable(second));
        var table = operation == LogicOperation.And ? firstTable & secondTable : firstTable ^ secondTable;
        var side = _known.Find(table) ?? _known.Add(table, circuit.Combine(operation, _known.GetSignal(first), _known.GetSignal(second)));
        return isInverted ? side ^ 1 : side;
    }
}
