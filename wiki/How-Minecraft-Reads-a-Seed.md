# How Minecraft reads a seed

When you make a world in Minecraft: Java Edition, the text in **Seed for the World Generator** becomes a 64-bit number:

1. **Whitespace at both ends is removed** (Java's `String.strip()`): spaces, tabs, new lines and other Unicode spaces. No-break spaces (U+00A0, U+2007, U+202F) are *not* whitespace to Java, so they stay and change the seed.
2. **If what's left is a whole number** from −9223372036854775808 to 9223372036854775807, that number is the seed (`Long.parseLong`). An optional `+` or `-` is allowed, and digits can come from any script: `٤٢` is 42 and `１２３` is 123. Maths digits like `𝟏𝟐` are outside the Basic Multilingual Plane, so they don't count and are hashed instead.
3. **Anything else is hashed** with `String.hashCode()`: `h = 31 × h + c` over each UTF-16 code unit, as a signed 32-bit number. So text only reaches about 4.3 billion of the 18 quintillion seeds, and every capital, space and punctuation mark matters.
4. **Empty** means Minecraft picks a random seed.

Examples from the test files (`spec/text-vectors.tsv`):

| You type | Seed |
| --- | --- |
| `hello` | 99162322 |
| `Glacier` | 1772835215 |
| `glacier` | 108181935 |
| `9223372036854775808` (one too big) | -1773151197 |
| `misty quiet harbor` | -288089476 |

Bedrock Edition reads text seeds its own way, so these text results are for Java Edition. Number seeds are typed the same in both.
