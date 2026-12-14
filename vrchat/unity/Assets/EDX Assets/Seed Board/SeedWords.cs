// RBI Seed Board, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Made by vrchat/make_words.py from spec/words.txt (the website's and Java library's lists): edit that file, not this one.
// Methods, not fields: UdonSharp has no static fields. Call them once and keep the arrays.

namespace RBI.Seeds
{
    public static class SeedWords
    {
        public static string[] Adjectives()
        {
            string[] words = {
                "amber", "ancient", "arctic", "ashen", "autumn", "bright", "brisk", "calm", "cedar", "chalk",
                "cherry", "cinder", "clever", "cobalt", "copper", "coral", "cosy", "crimson", "crystal", "dawn",
                "deep", "distant", "dusky", "dusty", "early", "ember", "emerald", "faint", "feral", "fern",
                "foggy", "frosty", "gentle", "gilded", "glassy", "golden", "granite", "hazel", "hidden", "hollow",
                "honey", "icy", "indigo", "ivory", "jade", "jolly", "lantern", "late", "lilac", "lively",
                "lone", "lucky", "lunar", "marble", "meadow", "mellow", "misty", "mossy", "neon", "nimble",
                "noble", "northern", "olive", "opal", "pale", "pebble", "pine", "plum", "polar", "quiet",
                "rainy", "restless", "river", "rose", "rosy", "rustic", "sable", "salt", "scarlet", "secret",
                "shady", "shiny", "silent", "silver", "sleepy", "slow", "snowy", "soft", "solar", "spare",
                "starry", "still", "stormy", "sunny", "swift", "tawny", "tidal", "tiny", "twilight", "velvet",
                "violet", "wandering", "warm", "wild", "windy", "winter", "wispy", "woolly"
            };
            return words;
        }

        public static string[] Nouns()
        {
            string[] words = {
                "acorn", "anchor", "arch", "badger", "bay", "beacon", "bell", "birch", "bramble", "bridge",
                "brook", "burrow", "cabin", "canyon", "castle", "cave", "cliff", "clover", "comet", "coral",
                "cottage", "crane", "creek", "crow", "dale", "delta", "dune", "eagle", "ember", "falcon",
                "fern", "field", "fjord", "forest", "fox", "garden", "glacier", "glen", "grove", "gull",
                "harbor", "hare", "haven", "heath", "hedge", "heron", "hill", "hollow", "island", "ivy",
                "kettle", "lagoon", "lake", "lantern", "lark", "ledge", "lighthouse", "lily", "loch", "marsh",
                "meadow", "mill", "moon", "moor", "moth", "mountain", "oak", "orchard", "otter", "owl",
                "peak", "pebble", "pine", "pond", "quarry", "rabbit", "raven", "reef", "ridge", "river",
                "robin", "rock", "sheep", "shore", "sparrow", "spire", "spring", "stag", "star", "stone",
                "storm", "stream", "summit", "swan", "thicket", "thistle", "tide", "tower", "trail", "tundra",
                "vale", "valley", "village", "volcano", "wave", "well", "willow", "wolf", "wood", "wren"
            };
            return words;
        }
    }
}
