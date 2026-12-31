namespace LookupNetworks.Training.Datasets;

// The identifier names files and classes that are made from the dataset.
internal sealed record Dataset(string Name, string Identifier, string Description, LabelledImages TrainingImages, LabelledImages TestImages)
{
    // The files are copied next to the program.
    private static readonly string DirectoryPath = Path.Combine(AppContext.BaseDirectory, "Datasets");

    internal static IEnumerable<Dataset> LoadAll()
    {
        var digits = Load("QMNIST", "Qmnist", "handwritten digits", "qmnist");
        yield return digits;
        yield return Load("Fashion-MNIST", "FashionMnist", "pictures of clothes", "fashion-mnist");
        yield return Load("Oracle-MNIST", "OracleMnist", "characters from ancient China", "oracle-mnist");
        yield return new Dataset(
            "Digit sums",
            "DigitSums",
            "two small handwritten digits, and the answer is the last digit of their sum",
            DigitSums.Create(digits.TrainingImages),
            DigitSums.Create(digits.TestImages));
    }

    private static Dataset Load(string name, string identifier, string description, string directoryName)
    {
        var directory = Path.Combine(DirectoryPath, directoryName);
        return new Dataset(name, identifier, description, LabelledImages.Load(directory, "train"), LabelledImages.Load(directory, "test"));
    }
}
