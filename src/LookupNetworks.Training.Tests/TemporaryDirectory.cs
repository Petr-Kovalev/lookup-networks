namespace LookupNetworks.Training.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    internal string FullName { get; } = Directory.CreateTempSubdirectory().FullName;

    void IDisposable.Dispose()
    {
        Directory.Delete(FullName, recursive: true);
    }
}
