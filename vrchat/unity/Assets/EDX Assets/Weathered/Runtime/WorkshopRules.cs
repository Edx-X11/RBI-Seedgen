// RBI Weathered: Workshop, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grid maths for build mode: snapping, footprints when turned, overlaps, and packing a placement into one int.
// Tested on every push.
using UnityEngine;

namespace RBI.Weathered
{
    public static class WorkshopRules
    {
        public const int Unplaced = -1;

        /// The cell a point lands in (local x/z on the floor), or -1 off the floor. Cells count from the floor's corner.
        public static int CellOf(float x, float z, float cellSize, int width, int depth)
        {
            if (cellSize <= 0f) return -1;
            int cx = Mathf.FloorToInt(x / cellSize), cz = Mathf.FloorToInt(z / cellSize);
            if (cx < 0 || cz < 0 || cx >= width || cz >= depth) return -1;
            return cz * width + cx;
        }

        /// Footprint size once turned (rot in quarter turns): odd turns swap width and depth.
        public static int FootW(int w, int d, int rot) { return (rot & 1) == 0 ? w : d; }
        public static int FootD(int w, int d, int rot) { return (rot & 1) == 0 ? d : w; }

        /// Moves a footprint so it fits on the floor, keeping it as close to the chosen cell as possible.
        public static int Fit(int cell, int fw, int fd, int width, int depth)
        {
            if (cell < 0 || fw > width || fd > depth) return -1;
            int cx = cell % width, cz = cell / width;
            cx = Mathf.Min(cx, width - fw);
            cz = Mathf.Min(cz, depth - fd);
            return cz * width + cx;
        }

        /// Do two placed footprints share a cell?
        public static bool Overlaps(int cellA, int fwA, int fdA, int cellB, int fwB, int fdB, int width)
        {
            if (cellA < 0 || cellB < 0) return false;
            int ax = cellA % width, az = cellA / width, bx = cellB % width, bz = cellB / width;
            return ax < bx + fwB && bx < ax + fwA && az < bz + fdB && bz < az + fdA;
        }

        /// One int per piece: cell * 4 + rotation, or Unplaced.
        public static int Pack(int cell, int rot) { return cell < 0 ? Unplaced : cell * 4 + (rot & 3); }
        public static int CellOfPacked(int packed) { return packed < 0 ? -1 : packed / 4; }
        public static int RotOfPacked(int packed) { return packed < 0 ? 0 : packed & 3; }

        /// The centre of a footprint, in floor-local x/z (y = 0).
        public static Vector3 Centre(int cell, int fw, int fd, float cellSize, int width)
        {
            int cx = cell % width, cz = cell / width;
            return new Vector3((cx + fw * 0.5f) * cellSize, 0f, (cz + fd * 0.5f) * cellSize);
        }

        /// The cell to try for a piece dropped with its centre at (x, z): its corner, half a footprint back.
        public static int CornerFor(float x, float z, int fw, int fd, float cellSize, int width, int depth)
        {
            return CellOf(x - (fw - 1) * 0.5f * cellSize, z - (fd - 1) * 0.5f * cellSize, cellSize, width, depth);
        }

        /// How many comma-separated entries a saved list holds (0 for an empty save).
        public static int EntriesIn(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return 0;
            int n = 1;
            for (int i = 0; i < saved.Length; i++) if (saved[i] == ',') n++;
            return n;
        }

        /// The nearest quarter turn to a yaw in degrees.
        public static int QuarterOf(float yaw)
        {
            int q = Mathf.RoundToInt(yaw / 90f) % 4;
            return q < 0 ? q + 4 : q;
        }
    }
}
