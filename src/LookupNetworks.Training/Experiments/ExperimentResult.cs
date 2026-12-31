using LookupNetworks.Training.Counting;

namespace LookupNetworks.Training.Experiments;

internal sealed record ExperimentResult(string DatasetName, NetworkShape Shape, TestResult Counting, TestResult Dense, CodeResult Code);
