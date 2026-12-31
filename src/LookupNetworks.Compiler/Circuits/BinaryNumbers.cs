using System.Numerics;

namespace LookupNetworks.Compiler.Circuits;

// Numbers are given as their binary digits, least significant first.
internal static class BinaryNumbers
{
    internal static LogicSignal[] Add(LogicCircuit circuit, LogicSignal[] number, int constant)
    {
        var counter = new BitCounter(circuit);
        foreach (var (exponent, digit) in number.Index().Concat(GetDigits(constant).Index()))
        {
            counter.Add(digit, exponent);
        }

        return counter.Complete();
    }

    internal static LogicSignal IsAtLeast(LogicCircuit circuit, LogicSignal[] number, int threshold)
    {
        if (threshold >> number.Length != 0)
        {
            return LogicSignal.False;
        }

        var isAtLeast = LogicSignal.True;
        foreach (var (exponent, digit) in number.Index())
        {
            isAtLeast = ((threshold >> exponent) & 1) != 0 ? circuit.And(digit, isAtLeast) : circuit.Or(digit, isAtLeast);
        }

        return isAtLeast;
    }

    // Returns the digits of the key that belongs to the first largest number.
    internal static LogicSignal[] SelectLargest(LogicCircuit circuit, int[] keys, LogicSignal[][] numbers)
    {
        var paddedNumbers = Pad(numbers);
        var paddedKeys = Pad(Array.ConvertAll(keys, GetDigits));
        var (largest, largestKey) = (paddedNumbers[0], paddedKeys[0]);
        foreach (var (number, key) in paddedNumbers.Zip(paddedKeys).Skip(1))
        {
            var isLarger = LogicSignal.False;
            foreach (var (digit, largestDigit) in number.Zip(largest))
            {
                isLarger = circuit.Select(circuit.Xor(digit, largestDigit), digit, isLarger);
            }

            largest = SelectDigits(circuit, isLarger, number, largest);
            largestKey = SelectDigits(circuit, isLarger, key, largestKey);
        }

        return largestKey;
    }

    private static LogicSignal[] SelectDigits(LogicCircuit circuit, LogicSignal condition, LogicSignal[] whenTrue, LogicSignal[] whenFalse)
    {
        return whenTrue.Zip(whenFalse, (first, second) => circuit.Select(condition, first, second)).ToArray();
    }

    private static LogicSignal[] GetDigits(int number)
    {
        return Enumerable.Range(0, BitOperations.Log2((uint)number) + 1)
            .Select(exponent => ((number >> exponent) & 1) != 0 ? LogicSignal.True : LogicSignal.False)
            .ToArray();
    }

    private static LogicSignal[][] Pad(LogicSignal[][] numbers)
    {
        var width = numbers.Max(number => number.Length);
        return Array.ConvertAll<LogicSignal[], LogicSignal[]>(
            numbers, number => [.. number, .. Enumerable.Repeat(LogicSignal.False, width - number.Length)]);
    }
}
