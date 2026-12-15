// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The no-repeat tiling maths (mirrors RBINoRepeat.cginc): the plane is split into hexagons; each pixel blends three
// copies of the texture, each shifted and turned at random, weighted by how close the pixel is to each hexagon's
// middle. Tested on every push: the weights always sum to 1 and the hexagons tile with no gaps.
using UnityEngine;

namespace RBI.Blocks
{
    public static class HexTiling
    {
        private const float Root3 = 1.7320508f;

        /// The three hexagon cells around a point (as skewed grid ids) and their blend weights.
        /// cells holds 6 ints (x,y per cell), weights 3 floats.
        public static void Cells(float u, float v, int[] cells, float[] weights)
        {
            // Skew into a triangle grid (same matrix as the shader).
            float sx = u - v / Root3;
            float sy = v * 2f / Root3;
            int bx = Mathf.FloorToInt(sx), by = Mathf.FloorToInt(sy);
            float fx = sx - bx, fy = sy - by;
            float fz = 1f - fx - fy;
            if (fz > 0f)
            {
                cells[0] = bx; cells[1] = by; cells[2] = bx; cells[3] = by + 1; cells[4] = bx + 1; cells[5] = by;
                weights[0] = fz; weights[1] = fy; weights[2] = fx;
            }
            else
            {
                cells[0] = bx + 1; cells[1] = by + 1; cells[2] = bx + 1; cells[3] = by; cells[4] = bx; cells[5] = by + 1;
                weights[0] = -fz; weights[1] = 1f - fy; weights[2] = 1f - fx;
            }
        }

        /// Sharpen the blend so each copy shows mostly on its own (contrast 1 = plain blend, higher = crisper).
        public static void Sharpen(float[] weights, float contrast)
        {
            float sum = 0f;
            for (int i = 0; i < 3; i++) { weights[i] = Mathf.Pow(Mathf.Max(weights[i], 0f), contrast); sum += weights[i]; }
            if (sum <= 0f) { weights[0] = 1f; weights[1] = 0f; weights[2] = 0f; return; }
            for (int i = 0; i < 3; i++) weights[i] /= sum;
        }
    }
}
