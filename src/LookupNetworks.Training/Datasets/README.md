# Datasets

Three of the four datasets are files, and these belong to their authors. Each folder holds the unchanged files under shorter names, together with their licence. Please cite the authors if you use the images.

| Folder | Images | Source | Licence |
|---|---|---|---|
| [qmnist](qmnist) | Handwritten digits | Chhavi Yadav and Léon Bottou, "Cold Case: The Lost MNIST Digits", Advances in Neural Information Processing Systems 32, 2019. [facebookresearch/qmnist](https://github.com/facebookresearch/qmnist) | [BSD](qmnist/LICENSE) |
| [fashion-mnist](fashion-mnist) | Pictures of clothes | Han Xiao, Kashif Rasul and Roland Vollgraf, "Fashion-MNIST: a Novel Image Dataset for Benchmarking Machine Learning Algorithms", [arXiv:1708.07747](https://arxiv.org/abs/1708.07747), 2017. [zalandoresearch/fashion-mnist](https://github.com/zalandoresearch/fashion-mnist) | [MIT](fashion-mnist/LICENSE) |
| [oracle-mnist](oracle-mnist) | Ancient Chinese characters | Mei Wang and Weihong Deng, "A dataset of oracle characters for benchmarking machine learning algorithms", [Scientific Data 11, 87](https://www.nature.com/articles/s41597-024-02933-w), 2024. [wm-bupt/oracle-mnist](https://github.com/wm-bupt/oracle-mnist) | [Apache 2.0](oracle-mnist/LICENSE) |

The fourth dataset, **digit sums**, has no files, because [DigitSums.cs](DigitSums.cs) makes it from the digits of QMNIST when the program starts. Every image shows two shrunken digits side by side, and its class is the last digit of their sum. Every digit is used once. The left ones come from the first half of the files and the right ones from the second half, because neighbours in QMNIST depend on each other.

QMNIST is a careful reconstruction of MNIST. Its training images are the same digits, and it has 60,000 test images instead of 10,000. Its label files say more about every digit than its class, and only the class is read.

To try another dataset of 28 × 28 grey images in ten classes, put its four files into a new folder here, and add one line to `LoadAll` in [Dataset.cs](Dataset.cs). The files need the format of MNIST and the same names as in the other folders. The classes should come in mixed order, because nothing shuffles the images.
