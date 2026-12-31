namespace LookupNetworks.Training;

internal readonly record struct TrainingProgress(int RemainingImageCount, int TotalImageCount)
{
    // Stays the same for half of the training, and then falls to 1.
    internal int GetStrength(int maximum)
    {
        return (int)Math.Min(maximum, ((2L * maximum * RemainingImageCount) + TotalImageCount - 1) / TotalImageCount);
    }
}
