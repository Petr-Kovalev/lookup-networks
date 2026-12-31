# Compiler

`LookupNetworks.Compiler` turns a [network](network-format.md) into fast code. The tables of the network hold single bits, so every vote is a logic function of up to six inputs, and every score is a count of votes. The whole network is therefore one large logic circuit. The compiler makes this circuit small, and then runs it for 256 samples at once.

This is a complete program for a project that references the compiler. It classifies samples with machine code:

```csharp
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using LookupNetworks.Compiler;
using LookupNetworks.Compiler.Networks;

using var networkFile = File.OpenRead("Qmnist.json");
var network = LookupNetwork.Load(networkFile);
var logic = NetworkLogic.Create(network);

// One byte for each input of each sample, 0 or 1.
var samples = File.ReadAllBytes("samples.bin");
var classes = new int[samples.Length / network.InputCount];
using var code = logic.Compile();
code.Classify(Pack(samples, network.InputCount), classes);
Console.WriteLine(string.Join(" ", classes));

// Every batch of 256 samples has one vector per input, whose bit n belongs to sample n of the batch.
static Vector256<ulong>[] Pack(byte[] samples, int inputCount)
{
    const int batchSize = CompiledNetwork.BatchSize;
    var sampleCount = samples.Length / inputCount;
    var inputs = new Vector256<ulong>[(sampleCount + batchSize - 1) / batchSize * inputCount];
    var words = MemoryMarshal.Cast<Vector256<ulong>, ulong>(inputs.AsSpan());
    for (var sample = 0; sample < sampleCount; sample++)
    {
        var (batch, bit) = Math.DivRem(sample, batchSize);
        for (var input = 0; input < inputCount; input++)
        {
            var word = (batch * inputCount + input) * Vector256<ulong>.Count + bit / 64;
            words[word] |= (ulong)samples[sample * inputCount + input] << bit % 64;
        }
    }

    return inputs;
}
```

Compiling takes longer than everything else here, so the machine code can also go into a [file](#machine-code-files) that other programs load:

```csharp
// In the program that compiles.
using var newFile = File.Create("Qmnist.bin");
logic.WriteMachineCode(newFile);

// In a program that only classifies.
using var codeFile = File.OpenRead("Qmnist.bin");
using var code = CompiledNetwork.Load(codeFile);
```

The same logic can also become C# code for another project. There, `QmnistClassifier.Classify` takes the same inputs and gives the same answers:

```csharp
using var codeFile = File.CreateText("../Classifier/QmnistClassifier.cs");
logic.WriteCSharp(codeFile, "Classifier", "QmnistClassifier");
```

- **Any network.** The library knows nothing about images or training. It takes any number of layers, blocks and units, and lookups with up to six inputs. Binarized networks fit too: a weight of +1 is a lookup with one input that votes if the input is on, and a weight of −1 is one that votes if it is off.
- **Always the same answers.** The compiler needs no examples. It only leaves out what can never change an answer. All it relies on is that the inputs keep the [scales](network-format.md#limits) of the network.
- **Always the same code.** Nothing depends on chance, on the time or on the number of processor cores.

## Leaving things out

[CircuitBuilder](../src/LookupNetworks.Compiler/Circuits/CircuitBuilder.cs) goes through the layers from the inputs to the classes. What becomes constant in one layer makes the next one smaller.

- **Inputs:** a lookup loses its constant and repeated inputs.
- **Impossible addresses:** an input that is on turns on all later ones of its scale, and the levels of a hidden unit are such a scale as well. So lookups that read several of them have addresses that never occur. A formula may give anything there, which makes it shorter. The networks of this program have none, but decision tables with several thresholds per value have many.
- **Votes:** a vote that is always on or always off becomes part of the unit's offset.
- **Units:** a hidden output becomes a constant if even the fewest possible votes reach its level, or not even the most.
- **Classes:** a class that another one always beats is dropped.
- **Operations:** the circuit folds constants, stores every operation only once, and treats inversion as a property of a wire, so NOT costs nothing. Operations that no answer needs are never written.

## Short formulas

Each lookup has one function per unit. [FormulaFinder](../src/LookupNetworks.Compiler/Formulas/FormulaFinder.cs) builds them one after the other, and every function that was built becomes a *known function*, from which the next ones can be made. Balanced functions come first, because they are the most useful parts of others.

[FormulaSearch](../src/LookupNetworks.Compiler/Formulas/FormulaSearch.cs) looks for a cheap way to make a function from the known ones. It tries formulas without a new operation first, then those with one, and so on. It skips combinations that could only be right by great luck, so there is no promise that the result is the shortest. Three ideas make it fast:

- **One form for everything.** Every formula with more than one operation has the form `Base XOR (Selector AND Difference)`, and the selector is a known function. Where it is off, the base alone has to be right, and the difference only matters where it is on. So with every step there are fewer addresses left to care about, and fewer addresses are easier to get right.
- **All known functions at once.** A lookup has at most 64 addresses and 256 known functions. The outputs are stored by address, one bit per function, so a few vector operations find all functions that are on at certain addresses, or equal to the wanted one there.
- **No question twice.** Many ways lead to the same smaller question. An answer ends the search, so a question that comes again has none.

Two rules handle what the search alone would miss:

- **Independent parts:** a function that is made of two parts with different inputs can be built from these parts, or by the search. The shorter way wins.
- **Splitting:** the search ends after eight new operations or a fixed number of steps. If it has found nothing by then, the function is split on one input, and both halves are built on their own. Counting steps instead of time keeps the result the same on every computer.

## Counting votes

[BitCounter](../src/LookupNetworks.Compiler/Circuits/BitCounter.cs) adds up the votes of a unit as a binary number. It takes two pairs of bits at once and keeps every pair as its first bit and the XOR of both. That needs 8 operations where two ordinary full adders need 10. A hidden output compares the count with its threshold, and the classes are compared one after the other, so what remains are the binary digits of the best class.

## From the circuit to code

[LogicProgram](../src/LookupNetworks.Compiler/Code/LogicProgram.cs) is what all kinds of code have in common: a list of loads, stores and logic operations, which knows three kinds of memory (inputs, slots and scratch) and a given number of registers.

- **Order:** operations stay in the order in which they were built. Neighbours are mostly independent of each other, so the processor can overlap them. The lookups of a block are sorted by their first input, which keeps related work together.
- **Parts:** the program is cut into parts of about equal size, where the fewest values are waiting for later use. These values get a slot, which is free again after the last part that reads it.
- **Registers:** the value whose next use is furthest away leaves its register first.

Two writers turn a program into code:

| | [Machine code](../src/LookupNetworks.Compiler/Code/MachineCodeWriter.cs) | [C#](../src/LookupNetworks.Compiler/Code/CSharpWriter.cs) |
|---|---|---|
| Runs on | 64-bit Windows and a processor with AVX2, if `CompiledNetwork.IsSupported` is true | Everything that .NET runs on |
| Ready | At once, in memory or from a file | After the C# compiler, which takes minutes and gigabytes of memory for a large network, and the just-in-time compiler. With Native AOT, large networks start much faster. |

Another language needs nothing but one more writer.

## Running it

`Classify` gets the samples in batches of 256. Every batch has one vector per network input, and bit *n* of these vectors belongs to sample *n*. The length of `classes` tells how many samples there are, so the last batch can be incomplete (it then takes as long as a full one), and `inputs` has to hold exactly the batches of these samples. There are no branches on data, so the time per sample is always the same.

The code of a network is much larger than the caches next to a processor core. Fetching it from memory would take longer than running it, so every part runs for up to 16 batches before the next part starts. While a part runs, it asks for the code of the next part and for the data of the next batch. So it is best to classify a few thousand samples per call. Vectors that start at multiples of 32 bytes are read a little faster.

Packing samples byte by byte, as in the example, takes much longer than classifying them. [ImageEncoder](../src/LookupNetworks.Training/Images/ImageEncoder.cs) makes the vectors directly from the pixels of 256 images.

`Classify` uses one core. Several threads can call it at the same time, each with its own samples.

## Machine code files

`WriteMachineCode` works on every computer, even if the code cannot run there. `CompiledNetwork.Load` refuses files that are damaged or have another version. The code can do everything that a program can, so load only files that you trust, as with a DLL.

Other languages can run the code too, because it calls nothing and can start at any address. All numbers in front of it are 32-bit integers, lowest byte first:

| Content | Bytes |
|---|---|
| SHA-256 hash of the rest of the file | 32 |
| Version of this format, which is 1 | 4 |
| Number of inputs, of slots and of scratch vectors | 12 |
| Number of binary digits of the class | 4 |
| For each digit, lowest first: its place (0 for none, 1 for the inputs, 2 for the slots), its position there, and 1 if it is inverted or 0 if not | 12 each |
| The code | the rest |

The code is one function, which is called like any C function on 64-bit Windows:

```c
void classify(const uint64_t *inputs, uint64_t *slots, uint64_t *scratch, int32_t batchCount);
```

All three arrays consist of vectors with 32 bytes. Every batch has its own inputs and slots, which follow those of the batch before, while all batches use the same scratch vectors. There has to be at least one batch. After the call, the vector at the place of a digit holds this digit for all 256 samples of the batch. A digit without a place is 0. If a digit is inverted, 0 means 1 and 1 means 0.

## How it is checked

- The tests compare the steps of the formula search with simple versions that try everything, and every formula with the function that it was made for.
- Random networks go through the machine code and the generated C#, whose answers have to be those of `LookupNetwork.Predict`. They have several hidden layers and everything that can be left out: constant, equal and opposite tables, repeated inputs, scales, and units that always or never fire.
- The program loads the machine code of each chosen network from its file and compares it with `LookupNetwork.Predict`, for all test images and for images of noise, which reach addresses that no picture has.
