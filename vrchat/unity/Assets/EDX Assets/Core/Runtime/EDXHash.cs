// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// SHA-256 written for UdonSharp: no System.Security.Cryptography, no exceptions, no static fields.
// It gives the same bytes as every other SHA-256 (Python's hashlib, Java's MessageDigest, the browser's
// crypto.subtle), which is what lets a VRChat world agree with a website or an app without any networking.
//
//   byte[] digest = EDXHash.Sha256Text("hello");        // UTF-8, like every website and language does it
//   string hex    = EDXHash.ToHex(digest);              // "2cf24dba..."
//   long first8   = EDXHash.ReadLong(digest, 0);        // big-endian, signed, like Java's ByteBuffer.getLong()
//
// Cost: one 64-round block per 64 bytes of input. Fine for names, dates and short text; don't hash every frame.

namespace RBI.Core
{
    public static class EDXHash
    {
        /// SHA-256 of any bytes. Returns 32 bytes.
        public static byte[] Sha256(byte[] data)
        {
            if (data == null) data = new byte[0];
            uint[] k = {
                0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
                0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
                0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
                0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
                0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
                0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
                0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
                0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2
            };
            uint h0 = 0x6a09e667, h1 = 0xbb67ae85, h2 = 0x3c6ef372, h3 = 0xa54ff53a;
            uint h4 = 0x510e527f, h5 = 0x9b05688c, h6 = 0x1f83d9ab, h7 = 0x5be0cd19;

            // Padding: the data, a 1 bit, zeros, then the length in bits as 8 big-endian bytes
            int length = data.Length;
            int padded = ((length + 9 + 63) / 64) * 64;
            byte[] msg = new byte[padded];
            for (int i = 0; i < length; i++) msg[i] = data[i];
            msg[length] = 0x80;
            long bits = (long)length * 8;
            for (int i = 0; i < 8; i++) msg[padded - 1 - i] = (byte)((bits >> (8 * i)) & 0xff);

            uint[] w = new uint[64];
            for (int block = 0; block < padded; block += 64)
            {
                for (int i = 0; i < 16; i++)
                {
                    int j = block + i * 4;
                    w[i] = ((uint)msg[j] << 24) | ((uint)msg[j + 1] << 16) | ((uint)msg[j + 2] << 8) | (uint)msg[j + 3];
                }
                for (int i = 16; i < 64; i++)
                {
                    uint x = w[i - 15], y = w[i - 2];
                    uint s0 = ((x >> 7) | (x << 25)) ^ ((x >> 18) | (x << 14)) ^ (x >> 3);
                    uint s1 = ((y >> 17) | (y << 15)) ^ ((y >> 19) | (y << 13)) ^ (y >> 10);
                    w[i] = w[i - 16] + s0 + w[i - 7] + s1;
                }
                uint a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
                for (int i = 0; i < 64; i++)
                {
                    uint S1 = ((e >> 6) | (e << 26)) ^ ((e >> 11) | (e << 21)) ^ ((e >> 25) | (e << 7));
                    uint ch = (e & f) ^ ((e ^ 0xFFFFFFFFu) & g);   // e ^ all-ones is ~e (Udon has no ~ for uint)
                    uint t1 = h + S1 + ch + k[i] + w[i];
                    uint S0 = ((a >> 2) | (a << 30)) ^ ((a >> 13) | (a << 19)) ^ ((a >> 22) | (a << 10));
                    uint maj = (a & b) ^ (a & c) ^ (b & c);
                    uint t2 = S0 + maj;
                    h = g; g = f; f = e; e = d + t1; d = c; c = b; b = a; a = t1 + t2;
                }
                h0 += a; h1 += b; h2 += c; h3 += d; h4 += e; h5 += f; h6 += g; h7 += h;
            }

            byte[] digest = new byte[32];
            uint[] hs = { h0, h1, h2, h3, h4, h5, h6, h7 };
            for (int i = 0; i < 8; i++)
            {
                digest[i * 4] = (byte)(hs[i] >> 24);
                digest[i * 4 + 1] = (byte)((hs[i] >> 16) & 0xff);
                digest[i * 4 + 2] = (byte)((hs[i] >> 8) & 0xff);
                digest[i * 4 + 3] = (byte)(hs[i] & 0xff);
            }
            return digest;
        }

        /// SHA-256 of text, encoded as UTF-8.
        public static byte[] Sha256Text(string text)
        {
            return Sha256(Utf8(text));
        }

        /// Text as UTF-8 bytes. A lone half of a surrogate pair becomes U+FFFD, the replacement character.
        public static byte[] Utf8(string text)
        {
            if (text == null) text = "";
            int n = text.Length;
            int size = 0;
            for (int i = 0; i < n; i++)
            {
                int c = text[i];
                if (c < 0x80) size += 1;
                else if (c < 0x800) size += 2;
                else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < n && text[i + 1] >= 0xDC00 && text[i + 1] <= 0xDFFF) { size += 4; i++; }
                else size += 3;
            }
            byte[] bytes = new byte[size];
            int o = 0;
            for (int i = 0; i < n; i++)
            {
                int c = text[i];
                if (c < 0x80)
                {
                    bytes[o++] = (byte)c;
                }
                else if (c < 0x800)
                {
                    bytes[o++] = (byte)(0xC0 | (c >> 6));
                    bytes[o++] = (byte)(0x80 | (c & 0x3F));
                }
                else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < n && text[i + 1] >= 0xDC00 && text[i + 1] <= 0xDFFF)
                {
                    int cp = 0x10000 + ((c - 0xD800) << 10) + (text[i + 1] - 0xDC00);
                    bytes[o++] = (byte)(0xF0 | (cp >> 18));
                    bytes[o++] = (byte)(0x80 | ((cp >> 12) & 0x3F));
                    bytes[o++] = (byte)(0x80 | ((cp >> 6) & 0x3F));
                    bytes[o++] = (byte)(0x80 | (cp & 0x3F));
                    i++;
                }
                else
                {
                    if (c >= 0xD800 && c <= 0xDFFF) c = 0xFFFD;
                    bytes[o++] = (byte)(0xE0 | (c >> 12));
                    bytes[o++] = (byte)(0x80 | ((c >> 6) & 0x3F));
                    bytes[o++] = (byte)(0x80 | (c & 0x3F));
                }
            }
            return bytes;
        }

        /// Bytes as lower-case hex.
        public static string ToHex(byte[] bytes)
        {
            string digits = "0123456789abcdef";
            char[] chars = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                chars[i * 2] = digits[bytes[i] >> 4];
                chars[i * 2 + 1] = digits[bytes[i] & 0xF];
            }
            return new string(chars);
        }

        /// 8 bytes from offset as a big-endian signed 64-bit number (Java's ByteBuffer.getLong).
        public static long ReadLong(byte[] bytes, int offset)
        {
            long v = 0;
            for (int i = 0; i < 8; i++) v = (v << 8) | (long)bytes[offset + i];   // shifts wrap; no checked casts
            return v;
        }

        /// 4 bytes from offset as a big-endian unsigned 32-bit number.
        public static uint ReadUInt(byte[] bytes, int offset)
        {
            return ((uint)bytes[offset] << 24) | ((uint)bytes[offset + 1] << 16) | ((uint)bytes[offset + 2] << 8) | (uint)bytes[offset + 3];
        }
    }
}
