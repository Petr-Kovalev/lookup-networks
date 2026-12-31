# Learning

The networks learn with whole numbers only, and nothing depends on chance. Votes are counted on the way up, and corrections travel down. This page explains the parts and why they are there. [Theory](theory.md) shows that this is backpropagation, and what it costs. The code is in [src/LookupNetworks.Training/Counting](../src/LookupNetworks.Training/Counting).

## From pixels to bits

[ImageEncoder](../src/LookupNetworks.Training/Images/ImageEncoder.cs) gives every pixel eight bits, each in its own plane of 28 × 28 bits. Input number: plane × 784 + row × 28 + column.

| Planes | On if |
|---|---|
| 0 and 1 | the pixel has a brightness of at least 160, or at least 32 |
| 2 and 3 | the pixel is at least 6 brighter than its surroundings, or at least 6 darker |
| 4 to 7 | there is an edge: the next pixel to the right, below, to the left or above is at least 32 brighter than the one on the opposite side |

Most of these bits are off, and similar images share more of the others, as in a sparse distributed representation (SDR). Away from the border, contrasts and edges stay the same if the whole image gets brighter by the same amount. The surroundings are the average of the four pixels two steps away in each direction. Averages are taken in pairs and rounded up, and everything outside the image counts as 0.

## The network

A **lookup** takes up to six input bits as an address. For each unit it has a table with one counter per address, and it votes for the unit if the counter at the current address is not negative. The **score** of a unit is its offset plus its votes:

```
score(u) = offset(u) + number of lookups l with counter(l, u, address(l)) ≥ 0
```

Units that share their lookups form a **block**. The ten classes are one block, and every hidden layer consists of blocks of 16 units with 128 lookups. So one address serves many units, and all layers learn by the same rule. The first hidden layer reads the bits of the pixels, and every further one reads all hidden layers below it.

A hidden unit passes on how strongly it fires, as three bits: whether its score reaches *spread*, 0 and −*spread*. The spread is the standard deviation that the score would have if all votes were coin tosses: √lookups / 2, rounded down.

Every output of the last hidden layer votes for the classes on its own. Lookups that combine several of them are no better, and worse in deep networks.

## How corrections are found

Every network learns from 300,000 images in batches of 256, so each training image comes up about five to eleven times, depending on the dataset.

All images of a batch get their scores first. Then the corrections go from the top layer down. [CountingNetwork](../src/LookupNetworks.Training/Counting/CountingNetwork.cs) takes the first of these steps, [CountingBlock](../src/LookupNetworks.Training/Counting/CountingBlock.cs) the next two, and [CountingLayer](../src/LookupNetworks.Training/Counting/CountingLayer.cs) the last one:

1. **Classes.** The right class should score clearly above zero, and all others clearly below. Every class that is not more than three spreads on its side gets a correction of ±16, and [less towards the end](#keeping-units-useful). Images without any such class teach nothing and are skipped.
2. **Pulls.** If there are layers below, a lookup tells each of its input bits what the votes would gain if this bit were 1 instead of 0. This is its **pull**:

   ```
   pull(b) = Σ over lookups l and units u: correction(u) · (vote(l, u) if b = 1  −  vote(l, u) if b = 0)
   ```

3. **Counters.** Only then does the lookup add the correction of each unit to the counter that the image has reached. A single bit does the voting, and the counter behind it remembers how much evidence there is.
4. **Hidden units.** The correction of a hidden unit is the sum of the pulls on its outputs. Only outputs whose level is at most one spread away from the score count, because others cannot change soon. The sum is divided by the square root of the average number of votes that depend on an output. Both the root and the result lose their fractions. Votes add up like random steps, so this keeps corrections about equally strong at any depth.

## An example

The network in [Network format](network-format.md#example) gets a training image of a 4 that looks a little like a 7. These are the same four steps:

1. **Classes.** The 432 class lookups have a spread of 10, so every score should be more than 30 away from zero. The 4 has a score of only 18 and the 7 one of −20, so the 4 gets a correction of +16 and the 7 one of −16. All other classes are low enough.
2. **Pulls.** Output 7136 is on if the first unit of the third hidden layer has a score of at least 5. If it is on, the 7 gets a vote, and if it is off, the 4 gets one. So the pull is 16 · (0 − 1) − 16 · (1 − 0) = −32.
3. **Counters.** In each of the 432 lookups, the counter of the 4 rises by 16, and that of the 7 falls by 16.
4. **Hidden units.** The unit's outputs for the levels 0 and −5 have pulls of −32 as well. But the score is −7, more than one spread of 5 away from both 5 and 0, so only the last pull counts. Ten votes depend on each output, one per class, and the root of 10 is rounded down to 3. So this unit gets a correction of −32 / 3, which becomes −10, and each of its 128 lookups takes 10 from the counter that the image has reached.

## Keeping units useful

- **Start.** Units of the last hidden layer that vote alike also get the same corrections, so they would stay alike forever. Hidden units therefore start as different rows of a Hadamard matrix: the counter of unit *u* at address *a* of lookup *l* is −1 if the binary number (*l* XOR *a*) AND (*u* + 1) has an odd number of ones, and 0 otherwise. Any two units then vote alike in exactly half of all cases. The counters of the classes simply start at 0. All offsets start at minus half of the lookups, so that coin tosses would give a score of zero.
- **Balance.** A unit that is on for all images tells nothing. The offset is one more counter, which every image reaches, so it moves in steps of only 1/1024 of a vote, and the score takes its whole part. For hidden units it also moves a little against the sign of the score, until about half of the scores are positive. This is the only step that does not follow the corrections, but it too leaves out the images that teach nothing.
- **Constant pixels.** Where all images of a batch are the same, such as at a black border, a lookup is nothing but a second offset, and it learns nothing from this batch. Otherwise hundreds of these lookups would move in step and change their votes all at once, which can drown all others.
- **Calming down.** The strength of the class corrections and of the balance falls to 1 in the second half of the training, so the last images do not count more than all others.

## Wiring

Fixed rules decide what each lookup reads, and the images come in the order of the dataset, again and again. [Wiring](../src/LookupNetworks.Training/Counting/Wiring.cs) has two such rules:

- **First layer:** the blocks take turns on nine windows of 14 × 14 pixels, which overlap by half. Each window holds 16 patches of 8 × 8 pixels, two pixels apart. A block has one lookup for each patch and each plane, and it reads six pixels there. All 74,974,368 ways to pick six of 64 pixels stand in [one list](https://en.wikipedia.org/wiki/Combinatorial_number_system). Every lookup gets 16 candidates from it, and the candidates of all lookups are spread evenly over the whole list. Of these 16, a lookup keeps the one that on its own would classify the most of the first 5,120 images. That needs only class counts. More candidates take longer and hardly change the accuracy.
- **Further layers:** the outputs of all hidden layers below form one list, because in a mere chain of layers [likeness fades](theory.md#overlap-as-probability). They are dealt in equal steps, from block to block and from unit to unit, until each has been read once. The next round takes another step, so the lookups combine other outputs. A lookup never reads the same unit twice.

## Whole numbers and their limits

Whole numbers add up to the same sum in any order. Only counters can stop at their limits on the way, so each of them is changed by a single thread, image after image. All cores can therefore work on the same batch, and the result does not depend on their number.

| Number | Limit |
|---|---|
| Score | At most 32,767 lookups per block, so a score fits into 16 bits |
| Counter | 16 bits, and it stops at its limits instead of changing its sign |
| Correction | ±2,047, so the sum over the 16 units of a block fits into 16 bits |
| Pull | 32 bits, enough for 65,000 lookups that read the same output |

## Choosing the network

How many layers a dataset needs cannot be read from its images. [ShapeSearch](../src/LookupNetworks.Training/Counting/ShapeSearch.cs) therefore trains networks of ten shapes with the first five sixths of the training images and tests them on the rest. They have zero to three hidden layers and up to 100,000 votes per image. Every vote becomes about the same amount of code, so the number of votes tells how fast a network will be. The search takes the network with the fewest votes among those that are as good as the best one, as far as this number of images can tell: if the best one makes *e* mistakes, the others may make up to √*e* more.

All of them are trained in full. Deep networks learn slowly at first, so a short trial would pick the wrong ones. The test images play no part in the choice.

Depth pays when evidence from different places has to be combined, as in the digit sums. The [limit of single layers](theory.md#limits) has been known since 1969. Pictures of single objects gain much less. Networks with more than three hidden layers learn as well, but none of these datasets gains from them.

## The dense network

[DenseNetwork](../src/LookupNetworks.Training/Dense/DenseNetwork.cs) is the yardstick: an ordinary network with floating-point weights, 1,024 ReLU units per hidden layer, softmax and gradient descent. It has as many hidden layers as the lookup network, but at least one. Its first weights are the only random numbers in the training, the same in every run. It learns from the same images in the same order, 32 at a time, with a learning rate that falls steadily to zero. It reads the grey pixels, as such networks usually do. It is fully connected and knows nothing about the neighbourhood of pixels, so it is no measure for what convolutional networks can do.
