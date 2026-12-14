// RBI World Tools, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Mesh simplification for LODs, free of Unity so CI can test it: vertex clustering. The mesh's bounding box is cut into a
// grid; every vertex in a cell merges into one (the average position), triangles that collapse are dropped, and the
// same triangle twice is kept once. Fast, stable, no holes from bad edge picks; good for distant LODs.
// Positions are flat x,y,z arrays; triangles are index triples.
namespace RBI.WorldTools
{
    public static class LodRules
    {
        /// Simplifies a mesh. cells = grid cells along the box's longest side (more cells keeps more detail).
        /// Returns the new triangle list; remap[v] is the new vertex for old vertex v, and newCount the number of new vertices.
        /// The new vertex k sits at the average of the old vertices mapped to it (see Positions).
        public static int[] Simplify(float[] xyz, int[] tris, int cells, out int[] remap, out int newCount)
        {
            int n = xyz.Length / 3;
            remap = new int[n];
            newCount = 0;
            if (n == 0 || cells < 1) { for (int i = 0; i < n; i++) remap[i] = i; newCount = n; return (int[])tris.Clone(); }

            float minX = xyz[0], minY = xyz[1], minZ = xyz[2], maxX = minX, maxY = minY, maxZ = minZ;
            for (int i = 1; i < n; i++)
            {
                float x = xyz[i * 3], y = xyz[i * 3 + 1], z = xyz[i * 3 + 2];
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
                if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
            }
            float longest = maxX - minX;
            if (maxY - minY > longest) longest = maxY - minY;
            if (maxZ - minZ > longest) longest = maxZ - minZ;
            float size = longest <= 0f ? 1f : longest / cells;

            // cell key -> new index, with a simple open-addressing table (no Dictionary, so this also runs in old runtimes)
            int capacity = 16;
            while (capacity < n * 2) capacity <<= 1;
            long[] keys = new long[capacity];
            int[] vals = new int[capacity];
            for (int i = 0; i < capacity; i++) vals[i] = -1;

            for (int i = 0; i < n; i++)
            {
                long cx = Cell(xyz[i * 3] - minX, size), cy = Cell(xyz[i * 3 + 1] - minY, size), cz = Cell(xyz[i * 3 + 2] - minZ, size);
                long key = (cx * 2097152L + cy) * 2097152L + cz;
                int slot = (int)((ulong)(key * -7046029254386353131L) >> 40) & (capacity - 1);
                while (vals[slot] >= 0 && keys[slot] != key) slot = (slot + 1) & (capacity - 1);
                if (vals[slot] < 0) { keys[slot] = key; vals[slot] = newCount++; }
                remap[i] = vals[slot];
            }

            int[] outTris = new int[tris.Length];
            int count = 0;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = remap[tris[t]], b = remap[tris[t + 1]], c = remap[tris[t + 2]];
                if (a == b || b == c || a == c) continue;
                if (Seen(outTris, count, a, b, c)) continue;
                outTris[count++] = a; outTris[count++] = b; outTris[count++] = c;
            }
            int[] result = new int[count];
            for (int i = 0; i < count; i++) result[i] = outTris[i];
            return result;
        }

        private static long Cell(float v, float size)
        {
            long c = (long)System.Math.Floor(v / size);
            return c < 0 ? 0 : c;
        }

        // The same triangle (same winding, any rotation) already kept. Checks back a short way: duplicates from clustering are
        // near each other in the list, and a full scan would be quadratic on big meshes.
        private static bool Seen(int[] t, int count, int a, int b, int c)
        {
            int start = count - 3 * 64;
            if (start < 0) start = 0;
            for (int i = start; i < count; i += 3)
            {
                int x = t[i], y = t[i + 1], z = t[i + 2];
                if ((x == a && y == b && z == c) || (x == b && y == c && z == a) || (x == c && y == a && z == b)) return true;
            }
            return false;
        }

        /// Average of the old values (stride floats each, e.g. 3 for positions, 2 for UVs) for each new vertex.
        public static float[] Average(float[] values, int stride, int[] remap, int newCount)
        {
            float[] sum = new float[newCount * stride];
            int[] hits = new int[newCount];
            for (int i = 0; i < remap.Length; i++)
            {
                int k = remap[i];
                hits[k]++;
                for (int s = 0; s < stride; s++) sum[k * stride + s] += values[i * stride + s];
            }
            for (int k = 0; k < newCount; k++)
                if (hits[k] > 0) for (int s = 0; s < stride; s++) sum[k * stride + s] /= hits[k];
            return sum;
        }

        /// Grid cells that bring a mesh down to about 'keep' of its triangles (0 to 1). Clustering roughly scales triangles
        /// with cells squared on surfaces, so the cell count follows the square root, from a first estimate.
        public static int CellsFor(int triangles, float keep)
        {
            if (keep >= 1f) return 1 << 20;
            if (keep <= 0f) return 1;
            double full = System.Math.Sqrt(triangles / 2.0);   // a surface of t triangles spans about sqrt(t/2) cells a side
            int c = (int)System.Math.Round(full * System.Math.Sqrt(keep));
            return c < 2 ? 2 : c;
        }

        /// Screen heights for a LOD group of 'levels' meshes then culled: each level hands over at half the last height,
        /// and the object is culled below 'cull' (e.g. 0.01 = 1% of the screen). Strictly decreasing, as Unity requires.
        public static float[] Heights(int levels, float first, float cull)
        {
            float[] h = new float[levels];
            float v = first;
            for (int i = 0; i < levels; i++)
            {
                h[i] = i == levels - 1 ? cull : v;
                v *= 0.5f;
                if (i < levels - 1 && v <= cull) v = cull + (h[i] - cull) * 0.5f;
            }
            for (int i = 1; i < levels; i++) if (h[i] >= h[i - 1]) h[i] = h[i - 1] * 0.9f;
            return h;
        }
    }
}
