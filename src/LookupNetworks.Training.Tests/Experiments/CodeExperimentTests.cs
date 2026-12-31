using LookupNetworks.Compiler;
using LookupNetworks.Compiler.Networks;
using LookupNetworks.Training.Counting;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Experiments;
using LookupNetworks.Training.Images;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Tests.Experiments;

[TestClass]
internal sealed class CodeExperimentTests
{
    [TestMethod]
    internal void Run_LeavesTheNetworkAndItsCodeBehind()
    {
        using var directory = new TemporaryDirectory();
        var output = new StringWriter();
        var images = RandomBits.CreateImages(ImageBatch.Size, new Random(1));
        var batches = ImageBatch.CreateAll(images);
        var countingNetwork = new CountingNetwork(new NetworkShape(HiddenLayerCount: 0, BlocksPerLayer: 1), batches);
        Trainer.Train(countingNetwork, batches, imageCount: 1_000);
        var network = countingNetwork.ToLookupNetwork();
        var expectedClasses = Enumerable.Range(0, images.Count).Select(image => network.Predict(batches[0].GetInputs(image))).ToArray();

        var result = new CodeExperiment(new Report(output), directory.FullName).Run("Example", network, images, batches);

        Assert.IsPositive(result.OperationCount);
        Assert.Contains("class Example", File.ReadAllText(Path.Combine(directory.FullName, "Example.cs")));
        using var networkFile = File.OpenRead(Path.Combine(directory.FullName, "Example.json"));
        var savedNetwork = LookupNetwork.Load(networkFile);
        var savedClasses = Enumerable.Range(0, images.Count).Select(image => savedNetwork.Predict(batches[0].GetInputs(image)));
        Assert.AreSequenceEqual(expectedClasses, savedClasses);

        if (CompiledNetwork.IsSupported)
        {
            using var machineCodeFile = File.OpenRead(Path.Combine(directory.FullName, "Example.bin"));
            using var compiledNetwork = CompiledNetwork.Load(machineCodeFile);
            var classes = new int[images.Count];
            compiledNetwork.Classify(batches[0].Inputs, classes);
            Assert.AreSequenceEqual(expectedClasses, classes);

            // The 256 images from above, and 10,000 random ones.
            Assert.Contains("the same answers as the lookup network for 10,256 images", output.ToString());
        }
    }

    // Only the last pixel of the last image is bright. The network says 0 if this pixel is bright, and the wrong code always says 1.
    [TestMethod]
    [MemberCondition(typeof(CompiledNetwork), nameof(CompiledNetwork.IsSupported))]
    internal void Check_NoticesASingleWrongAnswer()
    {
        var images = new LabelledImages(new byte[ImageBatch.Size * LabelledImages.PixelCount], new byte[ImageBatch.Size]);
        images.Pixels[^1] = byte.MaxValue;
        var classBlock = new LookupBlock([[LabelledImages.PixelCount - 1]], [[0b10, 0b01]], Offsets: [0, 0]);
        var network = new LookupNetwork(ImageEncoder.InputCount, InputScales: [], HiddenLayers: [], classBlock);
        using var wrongCode = NetworkLogic.Create(network with { ClassBlock = classBlock with { Tables = [[0b00, 0b11]] } }).Compile();
        var experiment = new CodeExperiment(new Report(TextWriter.Null), directory: "");

        var exception = Assert.Throws<AggregateException>(() => experiment.Check(wrongCode, network, ImageBatch.CreateAll(images)));

        Assert.IsInstanceOfType<InvalidOperationException>(exception.InnerException);
    }
}
