# Lookup networks

Neural networks whose units count the votes of small lookup tables, instead of adding up weighted inputs. They learn by backpropagation with whole numbers only and without any random numbers, and a compiler turns them into very fast code without tables or arithmetic. Research knows their closest relatives as weightless neural networks or lookup table (LUT) networks.

- **Learning.** Every pixel becomes a few bits. Small lookups read up to six bits each and vote for the classes with single bits, and behind every such bit stands a whole-number counter. Networks can have any number of hidden layers, and each reads all those below it. Corrections of different strength travel down through them, as in any backpropagation.
- **Compiling.** A trained network is nothing but small logic functions and counts of votes. The compiler finds short formulas for them and writes machine code that classifies 256 images at once. The code always gives exactly the answers of the network.
- **Choosing.** How many layers and lookups a dataset needs is found out by trying ten networks on images that they have not seen. The search takes the fastest one that is as good as the best, as far as these images can tell.

One run does all of this for four image datasets. Three are part of the repository, and the fourth is made from one of them. It also trains an ordinary dense network for comparison, checks the generated code and measures its speed. Every run gives the same lookup networks and the same code, on any number of processor cores.

| Dataset | Lookup network | Dense network | Time per image |
|---|---|---|---|
| QMNIST, handwritten digits | 98.60 % | 98.12 % | 804 ns |
| Fashion-MNIST, pictures of clothes | 90.86 % | 88.68 % | 564 ns |
| Oracle-MNIST, characters from ancient China | 87.33 % | 79.83 % | 586 ns |
| Digit sums, two digits and the last digit of their sum | 92.89 % | 89.62 % | 766 ns |

The percentages are the shares of the test images that get the right class. The [dense network](docs/learning.md#the-dense-network) is an ordinary fully connected one with 1,024 units per hidden layer. It learns from the same images, but as grey pixels. If it gets the bits of the lookups instead, it comes close to them on Fashion-MNIST, but not on the other three. The time is that of the generated code on one core of an AMD EPYC 7502P, in the fastest of 20 rounds. Turning the pixels into bits takes about 400 ns more. The dense network, which the program does not time, needs about 40,000 to 80,000 ns on the same core.

Published results for comparison. The 10,000 test digits of MNIST are the first ones of QMNIST's, and of these the lookup network gets 98.9 % right:

| | MNIST | Fashion-MNIST | Oracle-MNIST |
|---|---|---|---|
| [Small convolutional network](https://arxiv.org/abs/2205.09442) | 99.3 % | 92.1 % | 93.8 % |
| [Best support vector machine](https://arxiv.org/abs/2205.09442) | 97.8 % | 89.7 % | 75.5 % |
| [Differentiable weightless networks](https://arxiv.org/abs/2410.11112), which are much smaller | 98.3 % (98.8 % with data augmentation) | 89.1 % | |

Small sets of input bits that vote for a class are also the idea behind [Punched cards](https://github.com/Petr-Kovalev/punched-cards-qmnist).

## Running it

With the [.NET 11 SDK](https://dotnet.microsoft.com/download):

```powershell
cd src/LookupNetworks.Training
dotnet run
```

In Visual Studio 2026 (18.12 or later), open `src/LookupNetworks.slnx` and press Ctrl+F5. F5 alone attaches the debugger, which makes everything many times slower.

The machine code needs 64-bit Windows and a processor with AVX2. On other computers the program does everything else, and writes the same logic as C# code.

`dotnet publish` in the same folder makes a single native `.exe` that needs no .NET, and puts it next to the datasets in `bin/Release/net11.0/win-x64/publish`. This needs the Visual Studio workload "Desktop development with C++". The `.exe` uses all instructions of the processor that it was made on, so it may not start on an older one.

`dotnet test` in `src` runs all tests.

## Program output

The digit sums and the end of the output (the other three datasets look the same):

```
Lookup networks that learn by counting, and become fast code without tables or arithmetic

Digit sums: two small handwritten digits, and the answer is the last digit of their sum
  Trying 10 networks on images that they have not seen: done (30.6 s)
       Hidden layers   Lookups per layer   Votes per image   Right answers
                   0               1,152            11,520         13.81 %
                   0               2,304            23,040         15.16 %
                   0               4,608            46,080         15.34 %
                   0               9,216            92,160         15.64 %
                   1               1,152            22,752         18.28 %
                   1               2,304            45,504         25.58 %
                   1               4,608            91,008         28.01 %
                   2               1,152            41,184         92.31 %
                   2               2,304            82,368         92.98 %
  ->               3               1,152            59,616         93.34 %
  Training the chosen network with all images: 92.89 % of the test images right (5.6 s)
  Training a dense floating-point network for comparison: 89.62 % of the test images right (30.1 s)
  Compiling the lookup network: 774,101 logic operations (17.9 s)
  Checking the machine code: the same answers as the lookup network for 40,000 images (2.6 s)
  One core needs 766 ns per image, after 413 ns for turning its pixels into bits.

  Dataset         Hidden layers   Lookups per layer   Lookup network   Dense network   Operations   Time per image
  QMNIST                      3               1,152          98.60 %         98.12 %      821,260           804 ns
  Fashion-MNIST               0               4,608          90.86 %         88.68 %      737,120           564 ns
  Oracle-MNIST                0               4,608          87.33 %         79.83 %      745,708           586 ns
  Digit sums                  3               1,152          92.89 %         89.62 %      774,101           766 ns

All this took 4.8 minutes on 6 logical processors.
```

- **Digit sums** are where hidden layers pay: neither of the two digits says anything about the last digit of their sum, and a lookup only sees a small part of the image. Without hidden layers, the answers are hardly better than guessing. A single one helps little: each of its units sees only a quarter of the image, and the classes can only add up what the units say.
- **Votes per image** tell how fast a network will be, because every vote becomes about the same amount of code. The arrow marks the chosen network.
- **Operations** are logic operations on vectors that hold one bit of each of 256 images.
- **Files:** each network, its [machine code](docs/compiler.md#machine-code-files) and its C# code end up in `bin/Release/net11.0/Output`, next to the program.

## Layout

| Folder | Content |
|---|---|
| [src/LookupNetworks.Training](src/LookupNetworks.Training) | The program: images, both kinds of networks, their training, and the experiments |
| [src/LookupNetworks.Training/Datasets](src/LookupNetworks.Training/Datasets) | The images, their sources and licences |
| [src/LookupNetworks.Compiler](src/LookupNetworks.Compiler) | The compiler, a library that knows nothing about images or training |
| [src/LookupNetworks.Training.Tests](src/LookupNetworks.Training.Tests), [src/LookupNetworks.Compiler.Tests](src/LookupNetworks.Compiler.Tests) | One test project for each |

The compiler gets nothing from the program but networks in this [format](docs/network-format.md), so it can be used on its own.

## Documentation

- [Learning](docs/learning.md): from pixels to bits, how corrections find their way down, and how the network is chosen
- [Theory](docs/theory.md): why this is backpropagation, what it costs, which networks are related, and where the limits are
- [Compiler](docs/compiler.md): how to use it, what can be left out, how formulas get short, and how the code runs
- [Network format](docs/network-format.md): what a network file means, precise enough to write one with another program
- [Related work](docs/related-work.md): where the ideas come from, and what is different here
