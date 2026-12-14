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

# ---------------------------------------------------------------- EDXNoise: Ken Perlin's reference improved noise
import math  # noqa: E402

# from Perlin's reference Java code (mrl.nyu.edu/~perlin/noise/)
PERM = [151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,65,25,63,161,1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180]
assert sorted(PERM) == list(range(256))


def perlin(p, x, y, z):
    p = p + p if len(p) == 256 else p
    X, Y, Z = math.floor(x) & 255, math.floor(y) & 255, math.floor(z) & 255
    x, y, z = x - math.floor(x), y - math.floor(y), z - math.floor(z)
    fade = lambda t: t * t * t * (t * (t * 6 - 15) + 10)
    lerp = lambda t, a, b: a + t * (b - a)

    def grad(h, x, y, z):
        h &= 15
        u = x if h < 8 else y
        v = y if h < 4 else (x if h in (12, 14) else z)
        return (u if h & 1 == 0 else -u) + (v if h & 2 == 0 else -v)

    u, v, w = fade(x), fade(y), fade(z)
    A = p[X] + Y; AA = p[A] + Z; AB = p[A + 1] + Z
    B = p[X + 1] + Y; BA = p[B] + Z; BB = p[B + 1] + Z
    return lerp(w, lerp(v, lerp(u, grad(p[AA], x, y, z), grad(p[BA], x - 1, y, z)),
                        lerp(u, grad(p[AB], x, y - 1, z), grad(p[BB], x - 1, y - 1, z))),
                lerp(v, lerp(u, grad(p[AA + 1], x, y, z - 1), grad(p[BA + 1], x - 1, y, z - 1)),
                        lerp(u, grad(p[AB + 1], x, y - 1, z - 1), grad(p[BB + 1], x - 1, y - 1, z - 1))))


def seeded(seed):
    g = SplitMix(seed)
    order = list(range(256))
    for i in range(255, 0, -1):
        j = g.range(0, i + 1)
        order[i], order[j] = order[j], order[i]
    return order


with open(os.path.join(HERE, "noise.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# table (perlin or a seed), x, y, z, then Perlin(x, y, z) and Fbm(x, y, z, 4, 2, 0.5), from a Python port of Perlin's reference code.\n")
    tables = [("perlin", PERM), ("1836", seeded(1836)), ("-42", seeded(-42))]
    for name, table in tables:
        for _ in range(150):
            x, y, z = (round(rng.uniform(-300, 300), 3) for _ in range(3))
            if rng.random() < 0.2:
                z = 0.0
            fb, amp, tot, s = 0.0, 1.0, 0.0, 1.0
            for _o in range(4):
                fb += amp * perlin(table, x * s, y * s, z * s)
                tot += amp
                s *= 2
                amp *= 0.5
            f.write("%s\t%r\t%r\t%r\t%.7f\t%.7f\n" % (name, x, y, z, perlin(table, x, y, z), fb / tot))
print("noise written")

# ---------------------------------------------------------------- E_DX Studio: normal maps (numpy) and colours (colorsys)
import colorsys  # noqa: E402
import numpy as np  # noqa: E402


def at(img, x, y, wrap):
    h, w = img.shape
    if wrap:
        return img[y % h, x % w]
    return img[min(max(y, 0), h - 1), min(max(x, 0), w - 1)]


def box(img, r, wrap, horizontal):
    h, w = img.shape
    out = np.zeros_like(img)
    for y in range(h):
        for x in range(w):
            out[y, x] = sum(at(img, x + k, y, wrap) if horizontal else at(img, x, y + k, wrap) for k in range(-r, r + 1)) / (2 * r + 1)
    return out


def normal_map(img, strength, wrap):
    h, w = img.shape
    out = np.zeros((h, w, 3))
    for y in range(h):
        for x in range(w):
            g = lambda dx, dy: at(img, x + dx, y + dy, wrap)
            dx = (g(1, 1) + 2 * g(1, 0) + g(1, -1)) - (g(-1, 1) + 2 * g(-1, 0) + g(-1, -1))
            dy = (g(-1, 1) + 2 * g(0, 1) + g(1, 1)) - (g(-1, -1) + 2 * g(0, -1) + g(1, -1))
            n = np.array([-dx * strength, -dy * strength, 1.0])
            out[y, x] = n / np.linalg.norm(n) * 0.5 + 0.5
    return out


nrng = np.random.default_rng(1836)
with open(os.path.join(HERE, "normals.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# width, height, strength, wrap (1/0), blur radius, heights (comma list, bottom row first), then the normal map r,g,b list, from numpy.\n")
    for w, h, s, wrap, r in [(8, 6, 2.0, 1, 0), (13, 9, 5.0, 0, 0), (16, 16, 1.0, 1, 1), (11, 7, 3.0, 0, 2), (5, 5, 0.5, 1, 0)]:
        img = nrng.random((h, w)).astype(np.float64)
        src = img.copy()
        if r:
            for horizontal in (True, False, True, False):
                img = box(img, r, bool(wrap), horizontal)
        nm = normal_map(img, s, bool(wrap))
        f.write("%d\t%d\t%r\t%d\t%d\t%s\t%s\n" % (w, h, s, wrap, r, ",".join("%.9f" % v for v in src.ravel()), ",".join("%.7f" % v for v in nm.ravel())))

with open(os.path.join(HERE, "colors.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# h, s, v (0..1), then r, g, b from Python's colorsys, then the hex.\n")
    for _ in range(300):
        hh, ss, vv = rng.random(), rng.random(), rng.random()
        r, g, b = colorsys.hsv_to_rgb(hh, ss, vv)
        f.write("%.6f\t%.6f\t%.6f\t%.6f\t%.6f\t%.6f\t#%02X%02X%02X\n" % (hh, ss, vv, r, g, b, int(r * 255 + 0.5), int(g * 255 + 0.5), int(b * 255 + 0.5)))
print("studio written")

# ---------------------------------------------------------------- RBI Persistence: the save format


def pesc(s):
    return s.replace("\\", "\\\\").replace("\t", "\\t").replace("\n", "\\n").replace("\r", "\\r")


with open(os.path.join(HERE, "saves.tsv"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# A save as keys and values (escaped as in sha256.tsv, joined by |), then the saved text (escaped).\n")
    alphabet = "abcXYZ019 /-_.\t\n\\☔é🐑,"
    for _ in range(120):
        n = rng.randint(0, 6)
        keys = ["".join(rng.choice(alphabet) for _ in range(rng.randint(1, 12))) for _ in range(n)]
        values = ["".join(rng.choice(alphabet) for _ in range(rng.randint(0, 20))) for _ in range(n)]
        text = "rbi1" + "".join("\n" + pesc(k) + "\t" + pesc(v) for k, v in zip(keys, values))
        f.write("%s\t%s\t%s\n" % (esc("|".join(keys)) if keys else "\\e", esc("|".join(values)) if values else "\\e", esc(text)))
print("saves written")
