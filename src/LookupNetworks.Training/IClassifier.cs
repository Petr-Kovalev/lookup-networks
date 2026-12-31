using LookupNetworks.Training.Images;

namespace LookupNetworks.Training;

internal interface IClassifier
{
    internal void Learn(ImageBatch batch, TrainingProgress progress);

    internal void Classify(ImageBatch batch, Span<int> classes);
}
