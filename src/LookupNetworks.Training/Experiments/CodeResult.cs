namespace LookupNetworks.Training.Experiments;

// The time is unknown if this computer cannot run the machine code.
internal sealed record CodeResult(int OperationCount, double? NanosecondsPerImage);
