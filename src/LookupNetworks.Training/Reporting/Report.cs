using System.Diagnostics;

namespace LookupNetworks.Training.Reporting;

// Everything the program tells its reader.
internal sealed class Report(TextWriter output)
{
    private const string ColumnGap = "   ";

    internal void WriteLine(string text = "")
    {
        output.WriteLine(text);
    }

    // Says what a step does before it starts, and what came out when it is done.
    internal T RunStep<T>(string step, Func<T> run, Func<T, string> describe)
    {
        output.Write($"  {step}: ");
        var start = Stopwatch.GetTimestamp();
        var result = run();
        output.WriteLine($"{describe(result)} ({Stopwatch.GetElapsedTime(start).TotalSeconds:F1} s)");
        return result;
    }

    // The first column starts at the left. All others hold numbers and end at the right.
    internal void WriteTable(string[] headers, IEnumerable<string[]> rows)
    {
        string[][] lines = [headers, .. rows];
        var widths = headers.Select((_, column) => lines.Max(line => line[column].Length)).ToArray();
        foreach (var line in lines)
        {
            var cells = line.Select((text, column) => column == 0 ? text.PadRight(widths[column]) : text.PadLeft(widths[column]));
            output.WriteLine($"  {string.Join(ColumnGap, cells)}");
        }
    }
}
