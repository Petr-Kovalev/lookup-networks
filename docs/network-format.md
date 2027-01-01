# Network format

A network file is all that the [compiler](compiler.md) needs. It is JSON, so any other program can write one. `LookupNetwork` in [src/LookupNetworks.Compiler/Networks](../src/LookupNetworks.Compiler/Networks) reads, checks, evaluates and writes it. Its `Predict` is deliberately simple, because all generated code is compared with it.

## Example

This network recognises handwritten digits. The program of this repository has trained it, and writes such files to its `Output` folder. The comments are not part of the file. They only tell how much is left out here.

```jsonc
{
  "inputCount": 6272,
  "inputScales": [],
  "hiddenLayers": [
    {
      "blocks": [
        {
          "inputs": [[32, 87, 140, 169, 170, 203], [33, 88, 141, 170, 171, 204], /* 126 more */],
          "tables": [[6076575622221878613, 3689067339765134131, /* 14 more */], /* 127 more */],
          "offsets": [-105, -111, /* 14 more */]
        },
        /* 17 more */
      ],
      "levels": [5, 0, -5]
    },
    /* 1 more */
  ],
  "classBlock": {
    "inputs": [[7136], [7137], /* 862 more */],
    "tables": [[0, 2, 1, 2, 0, 1, 2, 1, 2, 2], /* 863 more */],
    "offsets": [-433, -433, -433, -433, -433, -433, -433, -433, -433, -433]
  }
}
```

Every part has to be there exactly once, and there are no others. Lists of scales, layers, blocks, lookups and inputs may be empty. A small complete file is in [LookupNetworkTests](../src/LookupNetworks.Compiler.Tests/Networks/LookupNetworkTests.cs).

| Part | Meaning |
|---|---|
| `inputCount` | The number of network inputs, each 0 or 1 |
| `inputScales[scale]` | Inputs that are thresholds of the same value, highest first. An input that is on turns on all later ones of its scale. |
| `hiddenLayers[layer].blocks[block]` | A block: units that share their lookups |
| `hiddenLayers[layer].levels` | Every unit has one output per level, which is on if the unit's score reaches that level. Highest first. |
| `classBlock` | One more block, whose units are the classes |
| `inputs[lookup][digit]` | The number of the value that gives this digit of the lookup's address. Up to six digits, the lowest first. |
| `tables[lookup][unit]` | An unsigned 64-bit number. Its bit *a* is the unit's vote at address *a*. Bits beyond the last address have no meaning. |
| `offsets[unit]` | Where the unit's score starts |

Table numbers use all 64 bits, more than the numbers of JavaScript can hold exactly.

## Meaning

- **Numbers:** the network inputs come first, starting at 0. The hidden outputs follow layer by layer, block by block, unit by unit and level by level. A layer can read everything that comes before it. In the example, the first unit has the outputs 6272 to 6274. Each layer has 18 blocks × 16 units × 3 levels = 864 outputs, so those of the second layer start at 7136.
- **Votes:** the first lookup tells which of six pixels are [bright](learning.md#from-pixels-to-bits). If only its inputs 87 and 169 are on, its address is 2 + 8 = 10. Bit 10 of the first table is 1, so the first unit gets a vote. The second lookup reads the pixels to the right of these six. It has the same tables, because [the two have learned together](learning.md#shared-tables), and the file repeats them for every lookup.
- **Scores:** the score of a unit is its offset plus its votes, one vote of 0 or 1 per lookup. The first unit starts at −105 and has 128 lookups, so its score is between −105 and 23. Its outputs tell whether it reaches 5, 0 and −5.
- **Classes:** the class with the highest score wins, and the first one wins a tie. The first lookup of the class block reads only output 7136. A table of 2 gives a vote if this output is on, and a table of 1 if it is off. So the digits 1, 3, 6, 8 and 9 get a vote if the first unit of the second layer reaches 5, the digits 2, 5 and 7 get one if it does not, and the 0 and the 4 never get one.
- **Scales:** if input 0 of the example is on, the first pixel has a brightness of at least 160. Input 784 is on from 32, so it is then on as well, and `[0, 784]` would be a scale. The file has none, because no lookup reads two inputs of the same scale, and scales make no difference elsewhere.

## Limits

`Load` refuses files that cannot be computed, and tells the place of the mistake: missing, repeated or unknown parts, inputs that do not exist yet, lookups with more than six inputs, tables that do not match the units, and levels that do not fall. `inputCount`, offsets, levels and the number of all inputs and hidden outputs are 32-bit numbers. There are no other limits on the shape. Lookups can have different sizes and read the same input twice, blocks can have different numbers of units, and a layer can read any earlier one.

Scales are a promise that a file makes about its inputs. The compiler relies on it, so the code can give other answers than the network for inputs that break it.
