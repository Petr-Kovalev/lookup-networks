using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace LookupNetworks.Training.Dense;

// One value for each of 64 units, few enough to stay in registers.
internal readonly record struct UnitValues(Vector512<float> First, Vector512<float> Second, Vector512<float> Third, Vector512<float> Fourth)
{
    internal const int UnitCount = 64;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static UnitValues Create(float value)
    {
        var values = Vector512.Create(value);
        return new UnitValues(values, values, values, values);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal UnitValues AddProducts(in UnitValues values, in UnitValues factors)
    {
        return new UnitValues(
            Vector512.FusedMultiplyAdd(values.First, factors.First, First),
            Vector512.FusedMultiplyAdd(values.Second, factors.Second, Second),
            Vector512.FusedMultiplyAdd(values.Third, factors.Third, Third),
            Vector512.FusedMultiplyAdd(values.Fourth, factors.Fourth, Fourth));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float Sum()
    {
        return Vector512.Sum(First + Second + Third + Fourth);
    }
}
