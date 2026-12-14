// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// IDs for things in your world: UUIDs and short codes people can type.
//
//   string id   = EDXId.NameUuid("my-world", "lamp-12");     // the same UUID every time, on every machine
//   string any  = EDXId.NewUuid(ref state);                 // a random UUID v4 from an EDXRandom state
//   string code = EDXId.ShortCode(ref state, 8);            // "K7MQ-2XDA": Crockford base32, no O/0 or I/1 mix-ups
//   string todays = EDXId.DailyCode("my-world:room", 2026, 12, 14, 6);   // a code of the day everyone shares
//   string typed = EDXId.NormalizeCode(" k7mq 2xda ");      // "K7MQ2XDA": reads what players type, o as 0, i/l as 1
//
// Name-based UUIDs follow RFC 9562's version 8 example: SHA-256 of the namespace's 16 bytes and the name's
// UTF-8, cut to 16 bytes, with the version and variant bits set. NameUuidIn(EDXId.DnsNamespace, "www.example.com")
// gives the RFC's own answer, 5c146b14-3c52-8afd-938a-375d0df1fbf6.
// Random IDs are only as unpredictable as the state you give them: fine for save slots and sessions,
// not for secrets.

namespace RBI.Core
{
    public static class EDXId
    {
        public const string DnsNamespace = "6ba7b810-9dad-11d1-80b4-00c04fd430c8";
        /// E_DX's own namespace: NameUuidIn(DnsNamespace, "etworks.xyz").
        public const string EdxNamespace = "647983bc-c7b7-8c7d-8393-ccad4a06cd5b";
        private const string Crockford = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        /// A name-based UUID for a name within a scope of yours ("my-world"), in E_DX's namespace.
        public static string NameUuid(string scope, string name)
        {
            return NameUuidIn(EdxNamespace, (scope == null ? "" : scope) + "/" + (name == null ? "" : name));
        }

        /// A name-based UUID (RFC 9562 version 8, SHA-256) for a name in any namespace UUID. "" if the namespace isn't a UUID.
        public static string NameUuidIn(string namespaceUuid, string name)
        {
            byte[] ns = ParseUuid(namespaceUuid);
            if (ns == null) return "";
            byte[] text = EDXHash.Utf8(name);
            byte[] all = new byte[16 + text.Length];
            for (int i = 0; i < 16; i++) all[i] = ns[i];
            for (int i = 0; i < text.Length; i++) all[16 + i] = text[i];
            byte[] digest = EDXHash.Sha256(all);
            byte[] id = new byte[16];
            for (int i = 0; i < 16; i++) id[i] = digest[i];
            id[6] = (byte)((id[6] & 0x0F) | 0x80);   // version 8
            id[8] = (byte)((id[8] & 0x3F) | 0x80);   // RFC variant
            return Format(id);
        }

        /// A random UUID (version 4) drawn from an EDXRandom state.
        public static string NewUuid(ref long state)
        {
            byte[] id = new byte[16];
            WriteLong(id, 0, EDXRandom.Next(ref state));
            WriteLong(id, 8, EDXRandom.Next(ref state));
            id[6] = (byte)((id[6] & 0x0F) | 0x40);   // version 4
            id[8] = (byte)((id[8] & 0x3F) | 0x80);   // RFC variant
            return Format(id);
        }

        /// True for a UUID written as 8-4-4-4-12 hex digits (either case).
        public static bool IsUuid(string text)
        {
            return ParseUuid(text) != null;
        }

        /// The UUID's 16 bytes, or null if the text isn't one.
        public static byte[] ParseUuid(string text)
        {
            if (text == null || text.Length != 36) return null;
            byte[] bytes = new byte[16];
            int b = 0;
            for (int i = 0; i < 36; i += 2)
            {
                if (i == 8 || i == 13 || i == 18 || i == 23)
                {
                    if (text[i] != '-') return null;
                    i--;   // the loop adds 2: step over the hyphen only
                    continue;
                }
                int hi = HexValue(text[i]), lo = HexValue(text[i + 1]);
                if (hi < 0 || lo < 0) return null;
                bytes[b++] = (byte)(hi * 16 + lo);
            }
            return b == 16 ? bytes : null;
        }

        /// The version number of a UUID (4, 8 ...), or -1.
        public static int Version(string uuid)
        {
            byte[] id = ParseUuid(uuid);
            return id == null ? -1 : id[6] >> 4;
        }

        /// A random code of length characters (Crockford base32), in groups of 4 joined by hyphens.
        public static string ShortCode(ref long state, int length)
        {
            string code = "";
            for (int i = 0; i < length; i++)
            {
                if (i > 0 && i % 4 == 0) code += "-";
                code += Crockford[EDXRandom.Range(ref state, 0, 32)];
            }
            return code;
        }

        /// The code of the day for a topic: the same for every player on that date (UTC dates via EDXDaily.TodayKeyUtc).
        public static string DailyCode(string topic, int year, int month, int day, int length)
        {
            long state = EDXDaily.Seed(topic, year, month, day);
            return ShortCode(ref state, length);
        }

        /// What a player typed, as a code to compare: capitals, no spaces or hyphens, O read as 0, I and L as 1.
        /// "" if anything else isn't a Crockford character.
        public static string NormalizeCode(string typed)
        {
            if (typed == null) return "";
            string upper = typed.ToUpperInvariant();
            string code = "";
            for (int i = 0; i < upper.Length; i++)
            {
                char c = upper[i];
                if (c == ' ' || c == '-' || c == '\t') continue;
                if (c == 'O') c = '0';
                else if (c == 'I' || c == 'L') c = '1';
                if (Crockford.IndexOf(c) < 0) return "";
                code += c;
            }
            return code;
        }

        /// True when two codes are the same once normalised (so "k7mq-2xda" matches "K7MQ2XDA").
        public static bool SameCode(string a, string b)
        {
            string x = NormalizeCode(a);
            return x.Length > 0 && x == NormalizeCode(b);
        }

        private static string Format(byte[] id)
        {
            string hex = EDXHash.ToHex(id);
            return hex.Substring(0, 8) + "-" + hex.Substring(8, 4) + "-" + hex.Substring(12, 4) + "-" + hex.Substring(16, 4) + "-" + hex.Substring(20, 12);
        }

        private static void WriteLong(byte[] bytes, int offset, long value)
        {
            for (int i = 7; i >= 0; i--)
            {
                bytes[offset + i] = (byte)(value & 0xFF);
                value = EDXRandom.ShiftRight(value, 8);
            }
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
