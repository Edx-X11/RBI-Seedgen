// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The block rules shared by the mesher, the terrain maker and the shaders: what each block is, which faces show,
// which atlas tile each face uses, corner shading (ambient occlusion), and the terrain height. Tested on every push.
using UnityEngine;

namespace RBI.Blocks
{
    public static class VoxelRules
    {
        // Block ids. 0 is air. Kept small so a block fits in a byte.
        public const int Air = 0, Grass = 1, Dirt = 2, Stone = 3, Sand = 4, Log = 5, Leaves = 6, Planks = 7,
            Brick = 8, Glass = 9, Water = 10, Snow = 11, Cobble = 12, Lamp = 13, RoseBlock = 14, HazeBlock = 15;
        public const int Count = 16;

        // How a block draws: solid (opaque), cutout (leaves: opaque with holes), glass, water.
        public const int Solid = 0, Cutout = 1, GlassKind = 2, WaterKind = 3, None = -1;

        public static string Name(int block)
        {
            switch (block)
            {
                case Grass: return "Grass"; case Dirt: return "Dirt"; case Stone: return "Stone"; case Sand: return "Sand";
                case Log: return "Log"; case Leaves: return "Leaves"; case Planks: return "Planks"; case Brick: return "Brick";
                case Glass: return "Glass"; case Water: return "Water"; case Snow: return "Snow"; case Cobble: return "Cobble";
                case Lamp: return "Lamp"; case RoseBlock: return "Rose Block"; case HazeBlock: return "Haze Block";
            }
            return "Air";
        }

        public static int Kind(int block)
        {
            if (block <= Air || block >= Count) return None;
            if (block == Leaves) return Cutout;
            if (block == Glass) return GlassKind;
            if (block == Water) return WaterKind;
            return Solid;
        }

        /// Does a face of 'block' show when 'neighbour' is on the other side?
        /// Opaque neighbours hide everything; the same see-through block hides itself (no faces inside a glass wall
        /// or a lake); water hides nothing but water and solids; leaves always show (you see through them).
        public static bool FaceShows(int block, int neighbour)
        {
            int k = Kind(block), n = Kind(neighbour);
            if (k == None) return false;
            if (n == None) return true;
            if (n == Solid) return false;
            if (k == n && k != Cutout) return false;
            if (k == Solid && n == Cutout) return true;
            return true;
        }

        // Faces: 0 +x, 1 -x, 2 +y (top), 3 -y (bottom), 4 +z, 5 -z.
        public const int Top = 2, Bottom = 3;

        /// The atlas tile for one face of a block. The atlas is 8 x 4 tiles; see RBIBlocksBuilder.PaintAtlas.
        public static int Tile(int block, int face)
        {
            switch (block)
            {
                case Grass: return face == Top ? 0 : face == Bottom ? 2 : 1;
                case Dirt: return 2;
                case Stone: return 3;
                case Sand: return 4;
                case Log: return face == Top || face == Bottom ? 6 : 5;
                case Leaves: return 7;
                case Planks: return 8;
                case Brick: return 9;
                case Glass: return 10;
                case Water: return 11;
                case Snow: return face == Top ? 12 : face == Bottom ? 2 : 13;
                case Cobble: return 14;
                case Lamp: return 15;
                case RoseBlock: return 16;
                case HazeBlock: return 17;
            }
            return 3;
        }

        /// Blocks that give off light (the shader makes their tile glow).
        public static bool Glows(int block) { return block == Lamp; }

        /// Classic corner shading: 3 = open, 0 = tucked into a corner. side1/side2/corner are "is there a solid block".
        public static int CornerAO(bool side1, bool side2, bool corner)
        {
            if (side1 && side2) return 0;
            return 3 - ((side1 ? 1 : 0) + (side2 ? 1 : 0) + (corner ? 1 : 0));
        }

        /// Pick the quad diagonal that keeps corner shading smooth (avoids the "anisotropy" seam).
        public static bool FlipQuad(int ao0, int ao1, int ao2, int ao3)
        {
            return ao0 + ao2 < ao1 + ao3;
        }

        /// Does this block cast corner shade on its neighbours?
        public static bool Occludes(int block) { int k = Kind(block); return k == Solid || k == Cutout; }

        // ------------------------------------------------------------ terrain

        private static float Hash(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        private static float Smooth(float t) { return t * t * (3f - 2f * t); }

        /// Value noise 0..1 on a grid of 'scale' blocks.
        public static float Noise(float x, float z, float scale, int seed)
        {
            float fx = x / scale, fz = z / scale;
            int ix = Mathf.FloorToInt(fx), iz = Mathf.FloorToInt(fz);
            float tx = Smooth(fx - ix), tz = Smooth(fz - iz);
            float a = Hash(ix, iz, seed), b = Hash(ix + 1, iz, seed), c = Hash(ix, iz + 1, seed), d = Hash(ix + 1, iz + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        /// Ground height for column (x, z): rolling hills on gentle plains. Always within 1..maxHeight-1.
        public static int Height(int x, int z, int seed, int sea, int hills, int maxHeight)
        {
            float n = Noise(x, z, 32f, seed) * 0.6f + Noise(x, z, 12f, seed + 17) * 0.3f + Noise(x, z, 5f, seed + 31) * 0.1f;
            float lift = n * n * 1.6f;   // squared: flat lowlands, steeper hills
            int h = sea - 3 + Mathf.RoundToInt(lift * hills);
            return Mathf.Max(1, Mathf.Min(maxHeight - 1, h));
        }

        /// The block at height y in a column whose ground is at 'ground' (y counts from 0 at the bottom).
        public static int Column(int y, int ground, int sea, int snowLine)
        {
            if (y > ground) return y <= sea ? Water : Air;
            bool beach = ground <= sea + 1;
            if (y == ground)
            {
                if (beach) return Sand;
                return ground >= snowLine ? Snow : Grass;
            }
            if (y >= ground - 3) return beach ? Sand : Dirt;
            return Stone;
        }

        /// Is there a tree trunk rooted at this column? Spread out so trees never touch.
        public static bool TreeAt(int x, int z, int seed, float density)
        {
            if (density <= 0f) return false;
            if (Hash(x, z, seed + 101) >= density) return false;
            // Only the highest-scoring column in its 5x5 neighbourhood gets a tree.
            float me = Hash(x, z, seed + 202);
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    if (Hash(x + dx, z + dz, seed + 101) < density && Hash(x + dx, z + dz, seed + 202) > me) return false;
                }
            return true;
        }

        // ------------------------------------------------------------ cel lighting (mirrors RBICel.cginc)

        /// Light 0..1 snapped into bands with soft edges. softness 0 = hard steps.
        public static float Band(float light, int bands, float softness)
        {
            light = Mathf.Clamp01(light);
            if (bands < 1) return light;
            float x = light * bands;
            float step = Mathf.Floor(x);
            float f = x - step;
            float s = Mathf.Max(softness, 0.0001f) * 0.5f;
            float edge = Mathf.Clamp01((f - (1f - s)) / s);   // eases into the next band
            edge = edge * edge * (3f - 2f * edge);
            return Mathf.Min(1f, (step + edge) / bands);
        }
    }
}
