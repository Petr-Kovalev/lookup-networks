using System.Diagnostics;
using System.Runtime.Intrinsics;
using LookupNetworks.Compiler;
using LookupNetworks.Compiler.Networks;
using LookupNetworks.Training.Datasets;
using LookupNetworks.Training.Images;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Experiments;

// Turns a trained network into code, and finds out whether the code is right and how fast it is.
internal sealed class CodeExperiment(Report report, string directory)
{
    private const string GeneratedNamespace = "LookupNetworks.Generated";
    private const int RandomImageCount = 10_000;
    private const int RandomImageSeed = 1;
    private const int TimingRoundCount = 20;

    internal CodeResult Run(string name, LookupNetwork trainedNetwork, LabelledImages testImages, ImageBatch[] testBatches)
    {
        var network = SaveAndLoad(trainedNetwork, Path.Combine(directory, $"{name}.json"));
        var machineCodePath = Path.Combine(directory, $"{name}.bin");
        var logic = report.RunStep("Compiling the lookup network", () =>
        {
            var logic = NetworkLogic.Create(network);
            using var file = File.Create(machineCodePath);
            logic.WriteMachineCode(file);
            return logic;
        }, logic => $"{logic.OperationCount:N0} logic operations");
        using (var file = File.CreateText(Path.Combine(directory, $"{name}.cs")))
        {
            logic.WriteCSharp(file, GeneratedNamespace, name);
        }

        if (!CompiledNetwork.IsSupported)
        {
            report.WriteLine("  This computer cannot run the machine code. The C# code runs everywhere.");
            return new CodeResult(logic.OperationCount, NanosecondsPerImage: null);
        }

        using var machineCodeFile = File.OpenRead(machineCodePath);
        using var code = CompiledNetwork.Load(machineCodeFile);
        Check(code, network, [.. testBatches, .. CreateRandomBatches()]);
        return new CodeResult(logic.OperationCount, MeasureTime(code, testImages));
    }

    // Compares the code with the network itself.
    internal void Check(CompiledNetwork code, LookupNetwork network, ImageBatch[] batches)
    {
        report.RunStep("Checking the machine code", () =>
        {
            Parallel.ForEach(batches, batch =>
            {
                var classes = new int[batch.Labels.Length];
                code.Classify(batch.Inputs, classes);
                for (var image = 0; image < classes.Length; image++)
                {
                    if (classes[image] != network.Predict(batch.GetInputs(image)))
                    {
                        throw new InvalidOperationException("The machine code gives another answer than the network.");
                    }
                }
            });
            return batches.Sum(batch => batch.Labels.Length);
        }, imageCount => $"the same answers as the lookup network for {imageCount:N0} images");
    }

    // The compiler gets nothing but the file.
    private static LookupNetwork SaveAndLoad(LookupNetwork network, string path)
    {
        using (var newFile = File.Create(path))
        {
            network.Save(newFile);
        }

        using var file = File.OpenRead(path);
        return LookupNetwork.Load(file);
    }

    // Random pixels lead to addresses that no picture has.
    private static ImageBatch[] CreateRandomBatches()
    {
        var pixels = new byte[RandomImageCount * LabelledImages.PixelCount];
        new Random(RandomImageSeed).NextBytes(pixels);
        return ImageBatch.CreateAll(new LabelledImages(pixels, new byte[RandomImageCount]));
    }

    private double MeasureTime(CompiledNetwork code, LabelledImages images)
    {
        var encoder = new ImageEncoder();
        var batchCount = (images.Count + ImageBatch.Size - 1) / ImageBatch.Size;
        var pixels = new Vector256<byte>[PixelLoader.VectorCount];
        var inputs = new Vector256<ulong>[batchCount * ImageEncoder.InputCount];
        var classes = new int[images.Count];
        var encodingTime = MeasureFastest(images.Count, () =>
        {
            for (var batch = 0; batch < batchCount; batch++)
            {
                PixelLoader.Load(images, batch * ImageBatch.Size, pixels);
                encoder.Encode(pixels, inputs.AsSpan(batch * ImageEncoder.InputCount, ImageEncoder.InputCount));
            }
        });
        var time = MeasureFastest(images.Count, () => code.Classify(inputs, classes));
        report.WriteLine($"  One core needs {time:N0} ns per image, after {encodingTime:N0} ns for turning its pixels into bits.");
        return time;
    }

    // Returns nanoseconds per image. The fastest round counts, because other programs can only slow it down.
    private static double MeasureFastest(int imageCount, Action work)
    {
        var fastest = TimeSpan.MaxValue;
        for (var round = 0; round < TimingRoundCount; round++)
        {
            var start = Stopwatch.GetTimestamp();
            work();
            var duration = Stopwatch.GetElapsedTime(start);
            fastest = duration < fastest ? duration : fastest;
        }

        return fastest.TotalNanoseconds / imageCount;
    }
}
