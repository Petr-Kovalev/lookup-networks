using System.Numerics;
using LookupNetworks.Compiler.Circuits;

namespace LookupNetworks.Compiler.Formulas;

// Two functions of different variables that give a wanted function together.
// Sets of variables have bit k for variable k.
internal readonly record struct IndependentParts(
    LogicOperation Operation, ulong First, int FirstVariables, ulong Second, int SecondVariables, bool IsInverted)
{
    internal static IndependentParts? Find(ulong wanted, ulong zone, int variables)
    {
        // The highest variable is always in the second part, so that every division comes up only once.
        var firstChoices = variables & ~(1 << BitOperations.Log2((uint)variables));
        for (var firstVariables = firstChoices; firstVariables != 0; firstVariables = (firstVariables - 1) & firstChoices)
        {
            var secondVariables = variables & ~firstVariables;
            var parts = FindAnd(wanted & zone, zone, firstVariables, secondVariables, isInverted: false)
                ?? FindAnd(~wanted & zone, zone, firstVariables, secondVariables, isInverted: true)
                ?? FindXor(wanted & zone, zone, firstVariables, secondVariables);
            if (parts is not null)
            {
                return parts;
            }
        }

        return null;
    }

    private static IndependentParts? FindAnd(ulong wanted, ulong zone, int firstVariables, int secondVariables, bool isInverted)
    {
        var (first, second) = (Project(wanted, firstVariables), Project(wanted, secondVariables));
        return (first & second & zone) == wanted && !IsConstant(first, zone) && !IsConstant(second, zone)
            ? new IndependentParts(LogicOperation.And, first, firstVariables, second, secondVariables, isInverted)
            : null;
    }

    // The second part is what is left when the variables of the first one are off. Where they never are, it counts as 0,
    // and the last check finds out whether that fits.
    private static IndependentParts? FindXor(ulong wanted, ulong zone, int firstVariables, int secondVariables)
    {
        var whenOff = zone & Project(1, firstVariables);
        var second = Project(wanted & whenOff, secondVariables);
        var difference = (wanted ^ second) & zone;
        var first = Project(difference, firstVariables);
        return (first & zone) == difference && !IsConstant(first, zone) && !IsConstant(second, zone)
            ? new IndependentParts(LogicOperation.Xor, first, firstVariables, second, secondVariables, IsInverted: false)
            : null;
    }

    private static bool IsConstant(ulong table, ulong zone)
    {
        return (table & zone) == 0 || (table & zone) == zone;
    }

    // Turns the function on wherever it is on for the same values of these variables.
    private static ulong Project(ulong table, int variables)
    {
        for (var variable = 0; variable < TruthTable.VariableCount; variable++)
        {
            if (((variables >> variable) & 1) == 0)
            {
                var whenOn = TruthTable.Variables[variable];
                table |= ((table & whenOn) >> (1 << variable)) | ((table & ~whenOn) << (1 << variable));
            }
        }

        return table;
    }
}
