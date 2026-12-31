using System.Numerics;
using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Formulas;

// Finds a short formula that gives the wanted outputs in a zone of addresses. The cost is the number of new operations.
// The longer ones have the form Base XOR (Selector AND Difference), so the difference only matters where the selector is on.
internal sealed class FormulaSearch
{
    internal const int PairCost = 1;
    internal const int JoinCost = 2;

    private const int KnownCost = 0;
    private const int MaximumCost = 8;

    // Joining something with a constant saves the XOR.
    private const int ConstantCost = -1;

    // More of it finds shorter formulas and takes longer.
    private const int LuckyOutputCount = 4;

    // Few outputs need as much. They get a longer formula instead of taking minutes.
    private const int StepsPerOutput = 50_000;

    private const int QuestionHashBits = 10;
    private const ulong HashFactor = 0x9E3779B97F4A7C15;

    private readonly FunctionIndex _index = new();
    private readonly XorFilter _xorFilter;
    private readonly int[] _largestZones = new int[MaximumCost + 1];
    private readonly int[] _coveringSides = new int[2 * SideSet.FunctionCapacity];
    private readonly ulong[] _unwantedOutputs = new ulong[2 * SideSet.FunctionCapacity];

    // By hash. New questions replace old ones.
    private readonly (ulong Target, ulong Zone, int Cost)[] _earlierQuestions = new (ulong, ulong, int)[1 << QuestionHashBits];
    private int _remainingSteps;

    internal FormulaSearch()
    {
        _xorFilter = new XorFilter(_index);
    }

    internal void StartOutput()
    {
        _remainingSteps = StepsPerOutput;
    }

    internal Formula? Find(ReadOnlySpan<ulong> knownTables, ulong wanted, ulong zone, int limit)
    {
        _index.Load(knownTables, wanted, zone);
        var target = _index.Compact(wanted) & _index.Zone;
        if (target == 0 || target == _index.Zone)
        {
            return new Formula.Known(target == 0 ? 0 : 1);
        }

        _xorFilter.Clear();
        Array.Clear(_earlierQuestions);
        SetLargestZones();
        for (var cost = KnownCost; cost <= Math.Min(limit, _remainingSteps > 0 ? MaximumCost : PairCost); cost++)
        {
            if (Find(target, _index.Zone, cost) is { } formula)
            {
                return formula;
            }
        }

        return null;
    }

    // Among n formulas, the best one is right by luck at about log2(n) addresses. In a much larger zone, searching is a waste of time.
    private void SetLargestZones()
    {
        var formulaCount = UInt128.One;
        for (var cost = 0; cost <= MaximumCost; cost++)
        {
            formulaCount *= (UInt128)_index.Sides.Length;
            _largestZones[cost] = (int)UInt128.Log2(formulaCount) + LuckyOutputCount;
        }
    }

    // Tries formulas of exactly this cost. The target is off outside the zone.
    private Formula? Find(ulong target, ulong zone, int cost)
    {
        if (--_remainingSteps < 0 && cost > PairCost)
        {
            return null;
        }

        // An answer ends the search, so a question that comes again has none.
        var question = (target, zone, cost);
        var hash = ((((target * HashFactor) + zone) * HashFactor) + (ulong)cost) * HashFactor;
        ref var earlierQuestion = ref _earlierQuestions[hash >> (64 - QuestionHashBits)];
        if (earlierQuestion == question)
        {
            return null;
        }

        earlierQuestion = question;
        return cost switch
        {
            KnownCost => FindKnown(target, zone),
            PairCost => FindAnd(target, zone) ?? FindXor(target, zone),
            _ => FindWithConstantBase(target, zone, cost - JoinCost - ConstantCost) ?? FindWithKnownBase(target, zone, cost - JoinCost)
        };
    }

    private Formula.Known? FindKnown(ulong target, ulong zone)
    {
        foreach (var side in _index.GetEqual(target, zone))
        {
            return new Formula.Known(side);
        }

        return null;
    }

    private Formula.Pair? FindAnd(ulong target, ulong zone)
    {
        return FindCoveringPair(target, zone) is var (first, second) ? new(LogicOperation.And, first, second, IsInverted: false)
            : FindCoveringPair(zone ^ target, zone) is var (third, fourth) ? new(LogicOperation.And, third, fourth, IsInverted: true)
            : null;
    }

    private Formula.Pair? FindXor(ulong target, ulong zone)
    {
        if (BitOperations.PopCount(zone) > _largestZones[PairCost])
        {
            return null;
        }

        _xorFilter.Load(zone);
        var position = 0;
        for (var first = _xorFilter.FindNext(target, ref position); first >= 0; first = _xorFilter.FindNext(target, ref position))
        {
            if (FindKnown(target ^ _index.Sides[first], zone) is { } second)
            {
                return new Formula.Pair(LogicOperation.Xor, first, second.Side, IsInverted: false);
            }
        }

        return null;
    }

    // Finds two sides that are both on where the target is on, and never both on elsewhere in the zone.
    private (int First, int Second)? FindCoveringPair(ulong target, ulong zone)
    {
        var unwanted = zone & ~target;
        var count = 0;
        foreach (var side in _index.GetCovers(target))
        {
            var unwantedOutputs = _index.Sides[side] & unwanted;
            var earlierOutputs = _unwantedOutputs.AsSpan(0, count);
            for (var i = 0; i < earlierOutputs.Length; i++)
            {
                if ((earlierOutputs[i] & unwantedOutputs) == 0)
                {
                    return (_coveringSides[i], side);
                }
            }

            _coveringSides[count] = side;
            _unwantedOutputs[count++] = unwantedOutputs;
        }

        return null;
    }

    private Formula.Joined? FindWithConstantBase(ulong target, ulong zone, int differenceCost)
    {
        var selectors = GetSelectors(zone, differenceCost);
        for (var side = 0; side < 2; side++)
        {
            var errors = side == 0 ? target : zone ^ target;
            foreach (var selector in selectors & _index.GetCovers(errors))
            {
                if (Find(errors, zone & _index.Sides[selector], differenceCost) is { } difference)
                {
                    return new Formula.Joined(new Formula.Known(side), selector, difference);
                }
            }
        }

        return null;
    }

    private Formula.Joined? FindWithKnownBase(ulong target, ulong zone, int differenceCost)
    {
        foreach (var selector in GetSelectors(zone, differenceCost))
        {
            var selectedZone = zone & _index.Sides[selector];
            foreach (var side in _index.GetEqual(target, zone ^ selectedZone))
            {
                if (selectedZone != 0 && Find((target ^ _index.Sides[side]) & selectedZone, selectedZone, differenceCost) is { } difference)
                {
                    return new Formula.Joined(new Formula.Known(side), selector, difference);
                }
            }
        }

        return null;
    }

    // The sides that leave a promising number of addresses to the difference.
    private SideSet GetSelectors(ulong zone, int differenceCost)
    {
        return _index.GetSmall(zone, Math.Min(BitOperations.PopCount(zone) - 1, _largestZones[differenceCost]));
    }
}
