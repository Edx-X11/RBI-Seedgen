// E_DX Studio, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The maths behind EDX Matcap Gen and EDX Normal Map Maker, with no Unity types, so it is tested on its own in CI
// (against numpy). Images are float arrays, row by row from the BOTTOM row up (Unity's pixel order), values 0 to 1.
using System;

namespace RBI.Studio
{
    public static class StudioMath
    {
        /// Brightness of a colour (Rec. 709 weights), used as height when a picture becomes a normal map.
        public static float Luminance(float r, float g, float b)
        {
            return 0.2126f * r + 0.7152f * g + 0.0722f * b;
        }

        /// A box blur of radius pixels, run twice (close to a Gaussian). wrap: edges wrap round, for tiling textures.
        public static float[] Blur(float[] src, int width, int height, int radius, bool wrap)
        {
            if (radius <= 0) return (float[])src.Clone();
            float[] a = BoxPass(src, width, height, radius, wrap, true);
            a = BoxPass(a, width, height, radius, wrap, false);
            a = BoxPass(a, width, height, radius, wrap, true);
            return BoxPass(a, width, height, radius, wrap, false);
        }

        private static float[] BoxPass(float[] src, int width, int height, int radius, bool wrap, bool horizontal)
        {
            float[] dst = new float[src.Length];
            float scale = 1f / (2 * radius + 1);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++)
                        sum += horizontal ? At(src, width, height, x + k, y, wrap) : At(src, width, height, x, y + k, wrap);
                    dst[y * width + x] = sum * scale;
                }
            return dst;
        }

        /// A height (or any value) at x, y, with the edge wrapped round or clamped.
        public static float At(float[] img, int width, int height, int x, int y, bool wrap)
        {
            if (wrap)
            {
                x = ((x % width) + width) % width;
                y = ((y % height) + height) % height;
            }
            else
            {
                x = x < 0 ? 0 : (x >= width ? width - 1 : x);
                y = y < 0 ? 0 : (y >= height ? height - 1 : y);
            }
            return img[y * width + x];
        }

        /// A tangent-space normal map (OpenGL style, green up, as Unity expects) from heights, by the Sobel filter.
        /// Returns r, g, b per pixel, 0 to 1. strength: how steep; bigger is bumpier.
        public static float[] NormalMap(float[] heights, int width, int height, float strength, bool wrap)
        {
            float[] rgb = new float[width * height * 3];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float tl = At(heights, width, height, x - 1, y + 1, wrap), t = At(heights, width, height, x, y + 1, wrap), tr = At(heights, width, height, x + 1, y + 1, wrap);
                    float l = At(heights, width, height, x - 1, y, wrap), r = At(heights, width, height, x + 1, y, wrap);
                    float bl = At(heights, width, height, x - 1, y - 1, wrap), b = At(heights, width, height, x, y - 1, wrap), br = At(heights, width, height, x + 1, y - 1, wrap);
                    float dx = (tr + 2f * r + br) - (tl + 2f * l + bl);
                    float dy = (tl + 2f * t + tr) - (bl + 2f * b + br);
                    float nx = -dx * strength, ny = -dy * strength, nz = 1f;
                    float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    int i = (y * width + x) * 3;
                    rgb[i] = nx / len * 0.5f + 0.5f;
                    rgb[i + 1] = ny / len * 0.5f + 0.5f;
                    rgb[i + 2] = nz / len * 0.5f + 0.5f;
                }
            return rgb;
        }

        /// One pixel of a matcap: a lit sphere seen from the front. Colours are r, g, b arrays (0 to 1);
        /// light is the direction towards the light (need not be normalised; z points at the viewer).
        /// bands 0 = smooth shading, 1 to 4 = toon steps. Returns r, g, b, a (a is 0 outside the sphere).
        public static float[] MatcapPixel(int x, int y, int size, float[] shade, float[] baseColor, float[] highlight, float[] rim,
            float[] light, float shininess, float rimWidth, int bands)
        {
            float nx = (2f * x + 1f) / size - 1f, ny = (2f * y + 1f) / size - 1f;
            float r2 = nx * nx + ny * ny;
            float edge = 1f - Smooth(1f - 1.5f / size, 1f, (float)Math.Sqrt(r2));   // a pixel-wide soft rim on the circle
            if (r2 >= 1f) return new float[] { 0f, 0f, 0f, 0f };
            float nz = (float)Math.Sqrt(1f - r2);
            float ll = (float)Math.Sqrt(light[0] * light[0] + light[1] * light[1] + light[2] * light[2]);
            float lx = light[0] / ll, ly = light[1] / ll, lz = light[2] / ll;
            float diffuse = Math.Max(0f, nx * lx + ny * ly + nz * lz);
            if (bands > 0) diffuse = Steps(diffuse, bands);
            // Blinn-Phong highlight with the viewer straight ahead (0, 0, 1)
            float hx = lx, hy = ly, hz = lz + 1f;
            float hl = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
            float spec = (float)Math.Pow(Math.Max(0f, (nx * hx + ny * hy + nz * hz) / hl), shininess);
            if (bands > 0) spec = spec > 0.5f ? 1f : 0f;
            float rimAmount = (float)Math.Pow(1f - nz, rimWidth);
            float[] o = new float[4];
            for (int c = 0; c < 3; c++)
            {
                float v = shade[c] + (baseColor[c] - shade[c]) * diffuse;
                v += highlight[c] * spec + rim[c] * rimAmount;
                o[c] = v < 0f ? 0f : (v > 1f ? 1f : v);
            }
            o[3] = edge;
            return o;
        }

        /// Light (0..1) as bands steps, the same rule as the EDX Toon shader (evenly spaced thresholds).
        public static float Steps(float light, int bands)
        {
            int sum = 0;
            for (int k = 1; k <= bands; k++) if (light >= k / (bands + 1f)) sum++;
            return sum / (float)bands;
        }

        private static float Smooth(float a, float b, float x)
        {
            float t = (x - a) / (b - a);
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            return t * t * (3f - 2f * t);
        }
    }
}
