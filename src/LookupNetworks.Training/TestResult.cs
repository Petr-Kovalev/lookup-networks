namespace LookupNetworks.Training;

internal readonly record struct TestResult(int ErrorCount, int ImageCount)
{
    // The share of the images that got the right class.
    internal double Accuracy => 1 - ((double)ErrorCount / ImageCount);
}
