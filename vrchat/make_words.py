"""Writes the Seed Board's word lists (SeedWords.cs) from spec/words.txt, the lists the website and Java library use.
CI checks the file is up to date."""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(HERE, "unity", "Assets", "EDX Assets", "Seed Board", "SeedWords.cs")

lists, current = {}, None
for line in open(os.path.join(ROOT, "spec", "words.txt"), encoding="utf-8"):
    line = line.strip()
    if not line or line.startswith("#"):
        continue
    if line.startswith("[") and line.endswith("]"):
        current = line[1:-1]
        lists[current] = []
    else:
        lists[current].append(line)


def array(words):
    rows, row = [], []
    for w in words:
        row.append('"%s"' % w)
        if len(row) == 10:
            rows.append(", ".join(row))
            row = []
    if row:
        rows.append(", ".join(row))
    return "{\n                " + ",\n                ".join(rows) + "\n            }"


code = """// RBI Seed Board, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Made by vrchat/make_words.py from spec/words.txt (the website's and Java library's lists): edit that file, not this one.
// Methods, not fields: UdonSharp has no static fields. Call them once and keep the arrays.

namespace RBI.Seeds
{
    public static class SeedWords
    {
        public static string[] Adjectives()
        {
            string[] words = %s;
            return words;
        }

        public static string[] Nouns()
        {
            string[] words = %s;
            return words;
        }
    }
}
""" % (array(lists["adjectives"]), array(lists["nouns"]))
open(OUT, "w", encoding="utf-8", newline="\n").write(code)
print("SeedWords.cs: %d adjectives, %d nouns" % (len(lists["adjectives"]), len(lists["nouns"])))
