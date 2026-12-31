using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace LookupNetworks.Compiler.Formulas;

// A set of known functions and their inversions. Inverting is free, so every function has two sides:
// side 2n is function n itself, and side 2n + 1 is its inversion.
internal readonly record struct SideSet(Vector256<ulong> Plain, Vector256<ulong> Inverted)
{
    internal const int FunctionCapacity = 256;

    internal const int WordsPerVector = 4;
    internal const int FunctionsPerWord = 64;

    private const int WordCount = 2 * WordsPerVector;

    // Both sides of the first functions, except for the constant function 0.
    internal static SideSet GetFirst(int functionCount)
    {
        var functions = Vector256<ulong>.Zero;
        for (var word = 0; word < WordsPerVector; word++)
        {
            var countInWord = Math.Clamp(functionCount - (word * FunctionsPerWord), 0, FunctionsPerWord);
            functions = functions.WithElement(word, countInWord == 0 ? 0 : ulong.MaxValue >> (FunctionsPerWord - countInWord));
        }

        functions &= ~Vector256.CreateScalar(1UL);
        return new SideSet(functions, functions);
    }

    // Both sides of a function.
    internal static SideSet Create(int function)
    {
        var plain = Vector256<ulong>.Zero.WithElement(function / FunctionsPerWord, 1UL << (function % FunctionsPerWord));
        return new SideSet(plain, plain);
    }

    public static SideSet operator &(SideSet first, SideSet second)
    {
        return new SideSet(first.Plain & second.Plain, first.Inverted & second.Inverted);
    }

    public static SideSet operator |(SideSet first, SideSet second)
    {
        return new SideSet(first.Plain | second.Plain, first.Inverted | second.Inverted);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Enumerator GetEnumerator()
    {
        return new Enumerator(this);
    }

    internal struct Enumerator
    {
        private readonly SideSet _sides;
        private uint _remainingWords;
        private uint _index;
        private ulong _word;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Enumerator(SideSet sides)
        {
            _sides = sides;
            var emptyWords = Vector256.Equals(sides.Plain, Vector256<ulong>.Zero).ExtractMostSignificantBits()
                | (Vector256.Equals(sides.Inverted, Vector256<ulong>.Zero).ExtractMostSignificantBits() << WordsPerVector);
            _remainingWords = ~emptyWords & ((1 << WordCount) - 1);
        }

        public int Current { get; private set; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            if (_word == 0)
            {
                if (_remainingWords == 0)
                {
                    return false;
                }

                _index = (uint)BitOperations.TrailingZeroCount(_remainingWords);
                _remainingWords &= _remainingWords - 1;
                _word = (_index < WordsPerVector ? _sides.Plain : _sides.Inverted)[(int)(_index % WordsPerVector)];
            }

            var function = (_index % WordsPerVector * FunctionsPerWord) + (uint)BitOperations.TrailingZeroCount(_word);
            Current = (int)((2 * function) + (_index / WordsPerVector));
            _word &= _word - 1;
            return true;
        }
    }
}
