using System.Diagnostics;
using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Experiments;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training;

internal static class Program
{
    private const int TrainingImageCount = 300_000;

    private static void Main()
    {
        var start = Stopwatch.GetTimestamp();
        var report = new Report(Console.Out);
        report.WriteLine("Lookup networks that learn by counting, and become fast code without tables or arithmetic");
        if (Debugger.IsAttached)
        {
            report.WriteLine("The debugger makes everything many times slower. Ctrl+F5 in Visual Studio starts the program without it.");
        }

        var outputDirectory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Output")).FullName;
        var codeExperiment = new CodeExperiment(report, outputDirectory);
        var experiment = new Experiment(report, new ShapeSearch(report), codeExperiment, TrainingImageCount);
        var results = Dataset.LoadAll().Select(experiment.Run).ToArray();

        report.WriteLine();
        report.WriteTable(
            ["Dataset", "Hidden layers", "Lookups per layer", "Lookup network", "Dense network", "Operations", "Time per image"],
            results.Select(FormatResult));
        report.WriteLine();
        var minutes = Stopwatch.GetElapsedTime(start).TotalMinutes;
        report.WriteLine($"All this took {minutes:F1} minutes on {Environment.ProcessorCount} logical processors.");
        report.WriteLine($"The lookup networks, their machine code and their C# code are in {outputDirectory}");
        if (!Console.IsInputRedirected && !Console.IsOutputRedirected)
        {
            report.WriteLine("Press \"Enter\" to exit the program...");
            Console.ReadLine();
        }
    }

    private static string[] FormatResult(ExperimentResult result)
    {
        var (name, shape, counting, dense, code) = result;
        return
        [
            name,
            $"{shape.HiddenLayerCount}",
            $"{shape.LookupsPerLayer:N0}",
            $"{counting.Accuracy:P2}",
            $"{dense.Accuracy:P2}",
            $"{code.OperationCount:N0}",
            code.NanosecondsPerImage is { } time ? $"{time:N0} ns" : "unknown"
        ];
    }
}
