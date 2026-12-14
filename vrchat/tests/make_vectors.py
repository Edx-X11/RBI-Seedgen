"""Writes the reference answers that the C# (UdonSharp) code is tested against, from Python's own hashlib and an
independent SplitMix64. CI runs this and fails if the files changed. Run after changing the cases below."""
import hashlib
import os
import random
from datetime import date, timedelta

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "vectors")
M = (1 << 64) - 1


def signed(x):
    x &= M
    return x - (1 << 64) if x >> 63 else x


def esc(s):
    out = []
    for ch in s:
        o = ord(ch)
        if ch == " ":
            out.append("\\s")
        elif ch == "\\":
            out.append("\\\\")
        elif 0x21 <= o < 0x7F:
            out.append(ch)
        elif o > 0xFFFF:
            o -= 0x10000
            out.append("\\u%04X\\u%04X" % (0xD800 + (o >> 10), 0xDC00 + (o & 0x3FF)))
        else:
            out.append("\\u%04X" % o)
    return "".join(out) if out else "\\e"


class SplitMix:
    def __init__(self, seed):
        self.s = seed & M

    def next(self):
        self.s = (self.s + 0x9E3779B97F4A7C15) & M
        z = self.s
        z = ((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9) & M
        z = ((z ^ (z >> 27)) * 0x94D049BB133111EB) & M
        return z ^ (z >> 31)

    def range(self, lo, hi):
        if hi <= lo:
            return lo
        return lo + (self.next() >> 1) % (hi - lo)

    def value(self):
        return (self.next() >> 40) / 16777216


rng = random.Random(1836)
texts = ["", "a", "abc", "hello", "RBIndustries", "foggy lunar orchard", "rbi-seedgen:daily:2026-12-14",
         "x" * 55, "x" * 56, "x" * 63, "x" * 64, "x" * 65, "y" * 200, "Glasgow ☔", "Māddie", "KyØta",
         "日本語のテキスト", "emoji 🐑🌙", "tab\there", "line\nbreak"]
for _ in range(40):
    n = rng.randrange(0, 150)
    texts.append("".join(chr(rng.choice([rng.randrange(0x20, 0x7F), rng.randrange(0xA0, 0x800), rng.randrange(0x800, 0xD7FF), rng.randrange(0x10000, 0x1F9FF)])) for _ in range(n)))
with open(os.path.join(HERE, "sha256.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# Text (escaped: \\s space, \\e empty, \\uXXXX one UTF-16 unit), its UTF-8 as hex, and its SHA-256, from Python's hashlib.\n")
    for t in texts:
        b = t.encode("utf-8")
        f.write("%s\t%s\t%s\n" % (esc(t), b.hex(), hashlib.sha256(b).hexdigest()))

with open(os.path.join(HERE, "splitmix.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# Seed, then 4 Next() values, 4 Range(0, 100), 2 Range(-5, 5) and 2 Value() (as text with 9 decimals), from one state.\n")
    seeds = [0, 1, -1, 42, 1836, -9223372036854775808, 9223372036854775807] + [rng.randrange(-(1 << 63), 1 << 63) for _ in range(30)]
    for s in seeds:
        g = SplitMix(s)
        row = [str(s)] + [str(signed(g.next())) for _ in range(4)] + [str(g.range(0, 100)) for _ in range(4)]
        row += [str(g.range(-5, 5)) for _ in range(2)] + ["%.9f" % g.value() for _ in range(2)]
        f.write("\t".join(row) + "\n")

with open(os.path.join(HERE, "daily.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# Topic, date, Seed (first 8 bytes of SHA-256(topic:date), signed), Seed32, Number(1..100), Number(1..6).\n")
    day = date(2026, 1, 1)
    for i in range(120):
        d = day + timedelta(days=i * 7)
        for topic in ("daily-baa", "rbi-seedgen:daily", "my-world:maze"):
            h = hashlib.sha256(("%s:%s" % (topic, d.isoformat())).encode()).digest()
            u32 = int.from_bytes(h[:4], "big")
            f.write("%s\t%s\t%d\t%d\t%d\t%d\n" % (topic, d.isoformat(), signed(int.from_bytes(h[:8], "big")), u32, u32 % 100 + 1, u32 % 6 + 1))
print("vectors written")

# ---------------------------------------------------------------- EDXId, checked with Python's uuid module
import uuid  # noqa: E402

CROCKFORD = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"
DNS = "6ba7b810-9dad-11d1-80b4-00c04fd430c8"


def v8(ns, name):
    h = bytearray(hashlib.sha256(uuid.UUID(ns).bytes + name.encode("utf-8")).digest()[:16])
    h[6] = (h[6] & 0x0F) | 0x80
    h[8] = (h[8] & 0x3F) | 0x80
    u = uuid.UUID(bytes=bytes(h))
    assert u.version == 8 and u.variant == uuid.RFC_4122
    return str(u)


assert v8(DNS, "www.example.com") == "5c146b14-3c52-8afd-938a-375d0df1fbf6"   # RFC 9562, appendix B.2
EDX = v8(DNS, "etworks.xyz")
with open(os.path.join(HERE, "ids.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# kind, inputs..., expected. name: scope, name -> NameUuid. v4: seed -> two NewUuid. code: seed, length -> two ShortCode. daily: topic, date, length -> DailyCode.\n")
    f.write("namespace\t%s\twww.example.com\t%s\n" % (DNS, v8(DNS, "www.example.com")))
    f.write("namespace\t%s\tetworks.xyz\t%s\n" % (DNS, EDX))
    for scope, name in [("my-world", "lamp-12"), ("rbi", "save-1"), ("", ""), ("Glasgow ☔", "Māddie"), ("x" * 40, "y" * 70)]:
        f.write("name\t%s\t%s\t%s\n" % (esc(scope), esc(name), v8(EDX, scope + "/" + name)))
    for s in [0, 1, -1, 1836, rng.randrange(-(1 << 63), 1 << 63)]:
        g = SplitMix(s)
        ids = []
        for _ in range(2):
            b = bytearray(g.next().to_bytes(8, "big") + g.next().to_bytes(8, "big"))
            b[6] = (b[6] & 0x0F) | 0x40
            b[8] = (b[8] & 0x3F) | 0x80
            u = uuid.UUID(bytes=bytes(b))
            assert u.version == 4
            ids.append(str(u))
        f.write("v4\t%d\t%s\t%s\n" % (s, ids[0], ids[1]))
    for s, n in [(0, 8), (42, 6), (-7, 12), (1836, 1), (99, 0)]:
        g = SplitMix(s)
        codes = []
        for _ in range(2):
            c = ""
            for i in range(n):
                if i and i % 4 == 0:
                    c += "-"
                c += CROCKFORD[g.range(0, 32)]
            codes.append(c)
        f.write("code\t%d\t%d\t%s\t%s\n" % (s, n, codes[0] or "\\e", codes[1] or "\\e"))
    for topic, d, n in [("my-world:room", "2026-12-14", 6), ("rbi:door", "2027-01-01", 8)]:
        seed = int.from_bytes(hashlib.sha256(("%s:%s" % (topic, d)).encode()).digest()[:8], "big")
        g = SplitMix(seed)
        c = ""
        for i in range(n):
            if i and i % 4 == 0:
                c += "-"
            c += CROCKFORD[g.range(0, 32)]
        f.write("daily\t%s\t%s\t%d\t%s\n" % (topic, d, n, c))
print("ids written")
