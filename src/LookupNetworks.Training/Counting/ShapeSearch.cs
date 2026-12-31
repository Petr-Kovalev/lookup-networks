using LookupNetworks.Training.Images;
using LookupNetworks.Training.Reporting;

namespace LookupNetworks.Training.Counting;

// Finds out how many layers and lookups a dataset needs: networks of many shapes learn from most of the images and are tested on the rest.
internal sealed class ShapeSearch(Report report)
{
    private const int MaximumVoteCount = 100_000;
    private const int MaximumHiddenLayerCount = 3;
    private const int HeldBackShare = 6;

    // Gives every window of the image the same number of blocks.
    private const int SmallestBlockCount = Wiring.WindowCount;

    internal NetworkShape Find(ImageBatch[] batches, int trainingImageCount)
    {
        var heldBackCount = batches.Length / HeldBackShare;
        var (trainingBatches, heldBackBatches) = (batches[..^heldBackCount], batches[^heldBackCount..]);
        var shapes = GetShapes().ToArray();
        var candidates = new Candidate[shapes.Length];
        report.RunStep($"Trying {shapes.Length} networks on images that they have not seen", () => Parallel.For(0, shapes.Length, index =>
        {
            var network = new CountingNetwork(shapes[index], trainingBatches);
            Trainer.Train(network, trainingBatches, trainingImageCount);
            candidates[index] = new Candidate(shapes[index], Trainer.Test(network, heldBackBatches));
        }), _ => "done");
        var choice = Choose(candidates);
        report.WriteTable(
            ["", "Hidden layers", "Lookups per layer", "Votes per image", "Right answers"],
            candidates.Select(candidate => FormatCandidate(candidate, isChosen: candidate.Shape == choice)));
        return choice;
    }

    internal static IEnumerable<NetworkShape> GetShapes()
    {
        for (var hiddenLayerCount = 0; hiddenLayerCount <= MaximumHiddenLayerCount; hiddenLayerCount++)
        {
            var shape = new NetworkShape(hiddenLayerCount, SmallestBlockCount);
            for (; shape.VoteCount <= MaximumVoteCount; shape = shape with { BlocksPerLayer = 2 * shape.BlocksPerLayer })
            {
                yield return shape;
            }
        }
    }

    // Takes the fastest network that is as good as the best one. Chance alone changes a number of errors by about its square root.
    internal static NetworkShape Choose(IReadOnlyCollection<Candidate> candidates)
    {
        var fewestErrors = candidates.Min(candidate => candidate.Result.ErrorCount);
        var largestErrorCount = fewestErrors + CountingBlock.GetRoot(fewestErrors);
        var goodCandidates = candidates.Where(candidate => candidate.Result.ErrorCount <= largestErrorCount);
        return goodCandidates.MinBy(candidate => candidate.Shape.VoteCount)!.Shape;
    }

    private static string[] FormatCandidate(Candidate candidate, bool isChosen)
    {
        var (shape, result) = candidate;
        return [isChosen ? "->" : "", $"{shape.HiddenLayerCount}", $"{shape.LookupsPerLayer:N0}", $"{shape.VoteCount:N0}", $"{result.Accuracy:P2}"];
    }

    internal sealed record Candidate(NetworkShape Shape, TestResult Result);
}
