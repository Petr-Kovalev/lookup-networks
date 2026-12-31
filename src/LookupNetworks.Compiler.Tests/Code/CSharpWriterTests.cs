using System.Runtime.Intrinsics;
using LookupNetworks.Compiler.Networks;

namespace LookupNetworks.Compiler.Tests.Code;

[TestClass]
internal sealed class CSharpWriterTests
{
    private const string Namespace = "Generated.Networks";
    private const string ClassName = "SmallNetwork";
    private const int RepetitionCount = 3;

    [TestMethod, CombinatorialData]
    internal void Write_GivesCodeWithTheAnswersOfTheNetwork(
        [CombinatorialValues(0, 1, 2)] int hiddenLayerCount, [CombinatorialValues(1, 5_000)] int sampleCount)
    {
        var random = new Random(hiddenLayerCount);
        for (var repetition = 0; repetition < RepetitionCount; repetition++)
        {
            var network = RandomNetworks.Create(hiddenLayerCount, random);
            var samples = RandomNetworks.CreateInputs(sampleCount, random);
            var classes = RandomNetworks.CreateOldAnswers(sampleCount);

            Compile(network)(RandomNetworks.Pack(samples), classes);

            Assert.AreSequenceEqual(samples.Select(sample => network.Predict(sample)), classes);
        }
    }

    [TestMethod]
    internal void Write_GivesCodeThatRejectsInputsForAnotherNumberOfSamples()
    {
        var classify = Compile(RandomNetworks.Create(hiddenLayerCount: 0, new Random(1)));

        Assert.Throws<ArgumentException>(
            () => classify(new Vector256<ulong>[2 * RandomNetworks.InputCount], new int[CompiledNetwork.BatchSize]));
    }

    [TestMethod, CombinatorialData]
    internal void Write_EndsAllLinesInTheSameWay([CombinatorialValues("\n", "\r\n")] string newLine)
    {
        using var writer = new StringWriter { NewLine = newLine };

        NetworkLogic.Create(RandomNetworks.Create(hiddenLayerCount: 1, new Random(1))).WriteCSharp(writer, Namespace, ClassName);

        Assert.AreEqual(writer.ToString().ReplaceLineEndings(newLine), writer.ToString());
    }

    private static Classify Compile(LookupNetwork network)
    {
        using var writer = new StringWriter();
        NetworkLogic.Create(network).WriteCSharp(writer, Namespace, ClassName);
        return CSharpCompiler.Compile(writer.ToString(), $"{Namespace}.{ClassName}");
    }
}
