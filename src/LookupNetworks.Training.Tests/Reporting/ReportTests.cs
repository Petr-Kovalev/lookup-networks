using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Tests.Reporting;

[TestClass]
internal sealed class ReportTests
{
    [TestMethod]
    internal void WriteTable_AlignsTheColumns()
    {
        using var output = new StringWriter { NewLine = "\n" };

        new Report(output).WriteTable(["Name", "Count"], [["long name", "5"], ["a", "1,000"]]);

        Assert.EndsWith(
            """
              Name        Count
              long name       5
              a           1,000

            """.ReplaceLineEndings("\n"), output.ToString());
    }

    [TestMethod]
    internal void RunStep_AnnouncesTheStepBeforeItRuns()
    {
        using var output = new StringWriter { NewLine = "\n" };
        var textBeforeStep = "";
        var report = new Report(output);

        var result = report.RunStep("Counting", () =>
        {
            textBeforeStep = output.ToString();
            return 3;
        }, count => $"{count} things");

        Assert.AreEqual(3, result);
        Assert.EndsWith("Counting: ", textBeforeStep);
        Assert.MatchesRegex(@"Counting: 3 things \(\d+\.\d s\)\n$", output.ToString());
    }
}
