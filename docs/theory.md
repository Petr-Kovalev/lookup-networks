# Theory

What a lookup network computes, why its corrections are backpropagation, what they cost, and where the limits are. [Learning](learning.md) describes the same rules in practice.

## One layer in four steps

All layers work alike, whether their units are hidden or stand for classes. In the words of sparse distributed representations (SDRs):

| Step | Rule | As SDRs |
|---|---|---|
| Join | Each lookup turns its *k* input bits into one of 2<sup>*k*</sup> addresses | The addresses of all lookups are a new SDR, in which one of every 2<sup>*k*</sup> bits is on |
| Count | score = offset + votes at these addresses | A vote is a connected synapse, and the score is the overlap of the unit's synapses with this SDR |
| Read | Output bits tell which levels a score reaches, or which class has the highest one | The input bits of the layers above, about half of them on, or the answer |
| Correct | counter += correction, at the current addresses only | A counter is the permanence of a synapse, and its sign tells whether the synapse is connected |

In a plain count, a bit always pulls the score in the same direction. Joining lets it mean one thing together with a second bit and the opposite without it, because every combination of the *k* bits becomes a bit of its own.

**Any goal will do.** Learning starts with one whole number for each score at the top: how strongly it should go up or down. For classes, the right one goes up and the others go down. If the goal is itself an SDR, the bits that should be on go up and the others go down. No layer below notices the difference. The program here only has classes as goals.

## Why this is backpropagation

| Step of the chain rule | Dense network | Lookup network |
|---|---|---|
| Loss | Usually cross-entropy after a softmax, whose slopes are fractions | A margin (hinge loss), whose slopes are only −1, 0 and +1 |
| From scores to weights | error × input | The correction itself at the current address, and 0 at all others, because only one bit of a joined address is on |
| From scores to inputs | Σ error × weight | The pull: Σ correction × (vote if the bit is on − vote if it is off) |
| Through the activation | × its slope | The pull counts if the score is at most one spread away from the level, as with the [straight-through estimator](https://arxiv.org/abs/1602.02830) of binarized networks |
| Update | weight −= rate × slope | counter += correction, and the vote is the sign of the counter |

So there are two approximations, both of the straight-through kind: near a level, a jump counts as a slope, and a counter learns as if it were its vote. Everything else is exact, apart from the division that keeps [hidden corrections](learning.md#how-corrections-are-found) small.

A bit cannot change a little, so it is not obvious what a derivative means here. Let *J* be the sum of correction × score over the units of a layer. It says how well the scores follow what the layers above ask for. Every function of bits has exactly one extension to the values between 0 and 1 that is linear in each of them, its [multilinear extension](https://doi.org/10.1287/mnsc.18.5.64). This is the average of the function if every bit is on with the given probability, independently of the others. Something linear has the same slope everywhere, so for every input bit *b*:

```
∂J / ∂b  =  J(b on) − J(b off)  =  pull(b)
```

The pull is therefore the true derivative, and at the same time the exact effect of the only step that a bit can take:

- **One bit:** always exact, although a lookup is not linear in its bits. A test compares the resulting corrections with those from trying out every bit. If several layers read a bit, their pulls add up, as the chain rule demands.
- **Several bits together:** exact as long as no lookup reads two of them. That holds for all hidden outputs together below the classes, because each lookup there reads only one. Between hidden layers, the pulls are a first approximation, as derivatives are.
- **Counters:** a correction moves a counter only in its own direction. If a vote changes, *J* rises by the size of the correction. A counter of a [shared table](learning.md#shared-tables) can cast several votes for the same image, and then gets the correction once for each of them. Only the [balance](learning.md#keeping-units-useful) of hidden units does not follow the corrections.

## What it costs

This is the work for one image in a layer of *L* lookups, each with *k* inputs and shared by *U* units, and in a dense layer with *n* inputs and *m* units:

| | Lookup layer | Dense layer |
|---|---|---|
| Scores | O(*L*·(*k* + *U*)) | O(*n*·*m*) |
| Passing errors down | O(*L*·*k*·*U*), only if the image needs a correction | O(*n*·*m*) |
| Learning | O(*L*·*U*), only if the image needs a correction | O(*n*·*m*) |
| Memory while learning | *L*·*U*·2<sup>*k*</sup> counters of 16 bits, or a quarter of them if four lookups share their tables | *n*·*m* weights of 32 bits |
| Memory afterwards | *L*·*U*·2<sup>*k*</sup> bits, or the compiled logic | *n*·*m* weights of 32 bits |
| Operations | Additions and comparisons of small whole numbers | Multiplications and additions of floating-point numbers |

*L*·*U* is the number of votes, and *k* is at most 6, so all work grows with the votes. One vote stands for *k* connections: a block of 128 lookups connects its 16 units with up to 768 inputs through 2,048 votes, where a dense layer needs 12,288 multiplications. Joining is paid for with memory: one more input per lookup doubles the tables, and halves the number of images from which each counter learns. Shared tables work the other way.

The better a network gets, the less it has to learn, because images that are clearly right cost only their votes.

## One family

Every function of *k* bits is a sum of products of up to *k* of these bits, each with a weight. This makes lookups, binarized networks and [factorization machines](https://arxiv.org/abs/1607.07195) relatives, which differ in the products that they can weigh:

| Layer | Products of input bits | Weights |
|---|---|---|
| Binarized dense | Single bits | One bit each |
| Lookups | All products inside each of the chosen groups of *k* bits | One bit for each address of a table, not tied to any other |
| Factorization machine of order *k* | All products of up to *k* bits | Tied to each other: every input bit has a few numbers, and the weight of a product is made from those of its bits |

- **Lookups and factorization machines can imitate each other.** A lookup is a factorization machine with at most 2<sup>*k*</sup> such numbers per bit. A machine of order *k* is a sum of lookups, one for every group of *k* bits, if their tables may hold any numbers instead of single bits.
- **Both pass errors down exactly.** A factorization machine is linear in each single bit as well, so its derivative is exact for every flip.
- **Both measure similarity by counting common groups.** If two images agree in *a* bits, they share the address in C(*a*, *k*) of all possible groups of *k* bits. Factorization machines are built on the same count, taken over the bits that are on in both images (the ANOVA kernel).
- **The three levels of a hidden unit are the first two orders.** Let *N* votes count as +1 and −1. Their sum changes its sign at 0, and the sum of the products of all pairs of them at ±√*N*, which is one spread above and below the middle. So a factorization machine with only +1 and −1 as its numbers tells the same by the signs of these two orders, apart from rounding. The offset of a hidden unit then moves all three levels together.
- **They suit different data.** Tied weights also say something about products that never occurred in training. This helps where most combinations are rare. Tables learn each combination that does occur without disturbing the others, and one-bit votes need no multiplications, so they can become [logic](compiler.md).

## Overlap as probability

- **How learning spreads:** if two images differ in a share *d* of their bits, a lookup with *k* random inputs sees the same address for both with probability (1 − *d*)<sup>*k*</sup>. With six inputs, this is 74 % at *d* = 5 % and 26 % at *d* = 20 %. So what one image teaches also counts for similar ones, and *k* sets how similar they have to be. [Rohwer and Morciniec (1996)](https://doi.org/10.1162/neco.1996.8.3.629) study when this scale fits a dataset. An image that has moved by one pixel differs in many bits, but lookups with [shared tables](learning.md#shared-tables) still give it at least half of the same votes.
- **How likeness fades:** an untrained layer tosses a coin wherever two images reach different addresses. With six inputs per lookup and three outputs per unit, 5 % of different bits become about 18 % after one such layer, 30 % after two and 35 % after three. Images that have nothing in common differ in 37 %. So at the top of a long chain all images look equally different, and there is nothing to learn from. This is why every hidden layer reads all those below it: the first one, where similar images still look similar, then reaches every other.
- **How votes become certain:** if *N* votes were coin tosses, their sum would miss its average by about √*N* / 2, the *spread*. If each is right a little more often than wrong, the lead grows with *N* itself. So many weak votes make a sure answer, as long as they err independently, and all margins and levels are measured in spreads.

## Votes as probability

The class with the largest product of probabilities also has the largest sum of their logarithms. So voters multiply their opinions by adding numbers, and counting votes is the simplest form of it:

```
P(class)  ∝  q^score  =  q^offset · q · q · … · q        one factor q > 1 for each vote
```

- **Every vote is worth the same:** it multiplies the odds of its class against every other class by *q*. One vote says very little and cannot rule a class out, but many of them multiply to near certainty. The highest score wins whatever *q* is, so the network does not need to know it.
- **Weight comes from many votes:** a factorization machine votes with real numbers (logits), so a single one can favour a class strongly or almost rule it out. Among lookups, a class gets more weight only when more of them vote for it. With the same number of lookups this costs little accuracy, and only counting is left to do.
- **Why lookups learn together:** multiplying is exact only if the voters are independent within each class. Voters that look at the same image are not, so if each learns alone, what several of them see counts several times. Lookups learn from their common score instead. A class that is clearly on the right side changes nothing, and otherwise all of them get the same correction, so they make up for each other's mistakes. For voters as weak as a lookup, this matters far more than the strength of a vote.

## Limits

- **What a single layer cannot do:** [Minsky and Papert (1969)](https://doi.org/10.7551/mitpress/11301.001.0001) studied sums of functions that each see only a few points, or only a small patch of the image. They proved, for example, that no such sum can tell whether a figure is connected. A single layer of lookups is such a sum, and so is a factorization machine of a fixed order. Where clues have to be combined that lie further apart than a lookup can see, more lookups cannot replace another layer.
- **How much fits in:** *N* lookups of *k* inputs give a class at most *N*(2<sup>*k*</sup> − 1) + 1 independent numbers, and fewer if they share inputs or tables. For a WiSARD with two classes, whose lookups share none, this is also the exact VC dimension ([Carneiro, Pedreira, França and Lima, 2019](https://doi.org/10.1162/neco_a_01149)). A single layer of 4,608 lookups with 1,152 different tables has more numbers per class than any dataset here has training images, so it can learn many of them by heart.
- **Why exact learning still makes mistakes:** whole numbers add up without rounding errors, and nearly all training images end up on the right side. What is missing is knowledge about images that were not there. More exact arithmetic cannot supply it. Bits that stay the same within a class do, and so do small patches, tables that serve neighbouring places, a margin, and many lookups that make different mistakes.
- **What is not proven:** a correction is made for one image, but images share counters, so it can harm another one. Neither single-bit votes nor hidden layers have a proof that learning ends at the best network, just as in other deep networks. Only held-back images can tell how good the result is.
