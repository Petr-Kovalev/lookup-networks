using System.Runtime.InteropServices;

namespace LookupNetworks.Training.Dense;

// Connects every input with every unit. Handles a group of images at once, and skips the inputs that count as 0.
internal sealed class DenseLayer
{
    // Processor cores share the work in blocks of units.
    internal const int UnitsPerBlock = UnitValues.UnitCount;

    private const int ImageCount = LayerInputs.ImageCount;

    private readonly LayerInputs _inputs;
    private readonly int _blockCount;
    private readonly int _rowsPerBlock;

    // By block and input.
    private readonly UnitValues[] _weights;

    // By block.
    private readonly UnitValues[] _biases;

    // By block and image.
    private readonly UnitValues[] _outputs;
    private readonly UnitValues[] _errors;

    // Fills up the last block with units that nobody uses.
    internal DenseLayer(LayerInputs inputs, int unitCount, double weightVariance, Random random)
    {
        _inputs = inputs;
        _blockCount = (unitCount + UnitsPerBlock - 1) / UnitsPerBlock;

        // The unused row keeps the weights of one input from competing for the same place in the processor's cache.
        _rowsPerBlock = inputs.Count + 1;
        _weights = new UnitValues[_blockCount * _rowsPerBlock];
        _biases = new UnitValues[_blockCount];
        _outputs = new UnitValues[_blockCount * ImageCount];
        _errors = new UnitValues[_outputs.Length];
        NextInputs = new LayerInputs(_blockCount * UnitsPerBlock);
        var limit = MathF.Sqrt((float)(3 * weightVariance));
        foreach (ref var weight in MemoryMarshal.Cast<UnitValues, float>(_weights))
        {
            weight = limit * ((2 * random.NextSingle()) - 1);
        }
    }

    // What the layer above gets.
    internal LayerInputs NextInputs { get; }

    // By block, image and unit.
    internal ReadOnlySpan<float> Outputs => MemoryMarshal.Cast<UnitValues, float>(_outputs);

    internal Span<float> Errors => MemoryMarshal.Cast<UnitValues, float>(_errors);

    internal void ComputeOutputs()
    {
        Parallel.For(0, _blockCount, block =>
        {
            var outputs = _outputs.AsSpan(block * ImageCount, ImageCount);
            outputs.Fill(_biases[block]);
            for (var input = 0; input < _inputs.Count; input++)
            {
                var weights = _weights[(block * _rowsPerBlock) + input];
                var values = _inputs.GetValues(input);
                foreach (var image in _inputs.GetPositiveImages(input))
                {
                    outputs[image] = outputs[image].AddProducts(weights, UnitValues.Create(values[image]));
                }
            }

            PassOn(block, MemoryMarshal.Cast<UnitValues, float>(outputs));
        });
    }

    internal void PassErrorsDown(DenseLayer below)
    {
        Parallel.For(0, below._blockCount, belowBlock =>
        {
            var errors = MemoryMarshal.Cast<UnitValues, float>(below._errors.AsSpan(belowBlock * ImageCount, ImageCount));
            errors.Clear();
            for (var unit = 0; unit < UnitsPerBlock; unit++)
            {
                var input = (belowBlock * UnitsPerBlock) + unit;
                foreach (var image in _inputs.GetPositiveImages(input))
                {
                    var products = default(UnitValues);
                    for (var block = 0; block < _blockCount; block++)
                    {
                        products = products.AddProducts(_weights[(block * _rowsPerBlock) + input], _errors[(block * ImageCount) + image]);
                    }

                    errors[(image * UnitsPerBlock) + unit] = products.Sum();
                }
            }
        });
    }

    internal void Learn(float learningRate)
    {
        Parallel.For(0, _blockCount, block =>
        {
            var errors = _errors.AsSpan(block * ImageCount, ImageCount);
            foreach (ref readonly var imageErrors in errors)
            {
                _biases[block] = _biases[block].AddProducts(imageErrors, UnitValues.Create(-learningRate));
            }

            for (var input = 0; input < _inputs.Count; input++)
            {
                ref var weights = ref _weights[(block * _rowsPerBlock) + input];
                var newWeights = weights;
                var values = _inputs.GetValues(input);
                foreach (var image in _inputs.GetPositiveImages(input))
                {
                    newWeights = newWeights.AddProducts(errors[image], UnitValues.Create(-learningRate * values[image]));
                }

                weights = newWeights;
            }
        });
    }

    private void PassOn(int block, ReadOnlySpan<float> outputs)
    {
        Span<float> values = stackalloc float[ImageCount];
        for (var unit = 0; unit < UnitsPerBlock; unit++)
        {
            for (var image = 0; image < values.Length; image++)
            {
                values[image] = outputs[(image * UnitsPerBlock) + unit];
            }

            NextInputs.Set((block * UnitsPerBlock) + unit, values);
        }
    }
}
