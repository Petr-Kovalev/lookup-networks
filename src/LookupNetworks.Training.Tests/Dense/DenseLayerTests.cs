using LookupNetworks.Training.Dense;

namespace LookupNetworks.Training.Tests.Dense;

[TestClass]
internal sealed class DenseLayerTests
{
    private const int InputCount = 100;
    private const int UnitCount = 2 * DenseLayer.UnitsPerBlock;
    private const float LearningRate = 0.0001f;

    private static readonly int[] Images = Enumerable.Range(0, LayerInputs.ImageCount).ToArray();
    private static readonly int[] Units = Enumerable.Range(0, UnitCount).ToArray();

    private readonly DenseLayer _layer;

    // By image. The bias acts like one more input, which is always 1.
    private readonly float[][] _positiveInputs = Array.ConvertAll(Images, _ => new float[InputCount + 1]);

    public DenseLayerTests()
    {
        var random = new Random(1);
        var inputs = new LayerInputs(InputCount);
        for (var input = 0; input < InputCount; input++)
        {
            var values = Array.ConvertAll(Images, _ => (2 * random.NextSingle()) - 1);
            inputs.Set(input, values);
            foreach (var image in Images)
            {
                _positiveInputs[image][input] = Math.Max(0, values[image]);
                _positiveInputs[image][InputCount] = 1;
            }
        }

        _layer = new DenseLayer(inputs, UnitCount, weightVariance: 1.0 / InputCount, random);
        _layer.ComputeOutputs();
    }

    [TestMethod]
    internal void Learn_ChangesTheOutputsOfAllImagesThatShareInputs()
    {
        var oldOutputs = _layer.Outputs.ToArray();
        SetErrors(_layer);

        _layer.Learn(LearningRate);
        _layer.ComputeOutputs();

        foreach (var (image, unit) in from image in Images from unit in Units select (image, unit))
        {
            var change = -LearningRate * Images.Sum(other => _layer.Errors[GetPosition(other, unit)] * GetSimilarity(image, other));
            Assert.AreEqual(oldOutputs[GetPosition(image, unit)] + change, _layer.Outputs[GetPosition(image, unit)], delta: 1e-5f);
        }
    }

    // The errors that arrive below have to predict what a small step against them does to the outputs above.
    [TestMethod]
    internal void PassErrorsDown_TellsHowTheLayerBelowInfluencesTheResult()
    {
        var upperLayer = new DenseLayer(_layer.NextInputs, UnitCount, weightVariance: 1.0 / UnitCount, new Random(2));
        upperLayer.ComputeOutputs();
        SetErrors(upperLayer);
        var oldResult = GetResult();

        upperLayer.PassErrorsDown(_layer);
        _layer.Learn(LearningRate);
        _layer.ComputeOutputs();
        upperLayer.ComputeOutputs();

        var changes = from image in Images
                      from other in Images
                      from unit in Units
                      let errors = (double)_layer.Errors[GetPosition(image, unit)] * _layer.Errors[GetPosition(other, unit)]
                      select errors * GetSimilarity(image, other);
        var expectedChange = -LearningRate * changes.Sum();
        Assert.AreEqual(expectedChange, GetResult() - oldResult, delta: 0.02 * Math.Abs(expectedChange));

        double GetResult()
        {
            var positions = from image in Images from unit in Units select GetPosition(image, unit);
            return positions.Sum(position => (double)upperLayer.Errors[position] * upperLayer.Outputs[position]);
        }
    }

    private static void SetErrors(DenseLayer layer)
    {
        var random = new Random(3);
        foreach (ref var error in layer.Errors)
        {
            error = random.NextSingle() - 0.5f;
        }
    }

    private static int GetPosition(int image, int unit)
    {
        var (block, blockUnit) = Math.DivRem(unit, DenseLayer.UnitsPerBlock);
        return (((block * Images.Length) + image) * DenseLayer.UnitsPerBlock) + blockUnit;
    }

    private float GetSimilarity(int first, int second)
    {
        return _positiveInputs[first].Zip(_positiveInputs[second], (firstValue, secondValue) => firstValue * secondValue).Sum();
    }
}
