// RBI Blocks & Cel: the block mesher, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Turns a grid of block ids into meshes: only faces that show (VoxelRules.FaceShows), corner shading per vertex,
// atlas tiles, joined-up glass frames, and water an eighth lower with its depth recorded.
// For your own editor scripts: VoxelMesher.Build(blocks, x0, z0, size, kind) or RBIBlocksBuilder.BuildWorld(...).
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RBI.Blocks
{
    public static class VoxelMesher
    {
        // Per face: normal, right, up (integer directions) and the corner the quad starts from (in the block cell).
        private static readonly Vector3Int[] N = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
        private static readonly Vector3Int[] R = { new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0) };
        private static readonly Vector3Int[] U = { new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, 1), new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 0) };
        private static readonly Vector3Int[] Base = { new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 1, 0), new Vector3Int(1, 0, 0), new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 0) };
        private static readonly int[] CornerR = { 0, 1, 1, 0 }, CornerU = { 0, 0, 1, 1 };

        public const int SolidMesh = 0, GlassMesh = 1, WaterMesh = 2;

        private static int At(int[,,] b, int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= b.GetLength(0) || y >= b.GetLength(1) || z >= b.GetLength(2)) return VoxelRules.Air;
            return b[x, y, z];
        }

        private static int At(int[,,] b, Vector3Int p) { return At(b, p.x, p.y, p.z); }

        /// One mesh for the columns x0..x0+size-1, z0..z0+size-1 holding blocks of one draw kind
        /// (SolidMesh = solid + leaves, GlassMesh, WaterMesh). Positions are relative to (x0, 0, z0). Null if empty.
        public static Mesh Build(int[,,] blocks, int x0, int z0, int size, int which, string name)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var data = new List<Vector4>();
            var col = new List<Color>(); var nrm = new List<Vector3>(); var tri = new List<int>();
            int H = blocks.GetLength(1);
            int xEnd = Mathf.Min(x0 + size, blocks.GetLength(0)), zEnd = Mathf.Min(z0 + size, blocks.GetLength(2));
            for (int x = x0; x < xEnd; x++)
                for (int y = 0; y < H; y++)
                    for (int z = z0; z < zEnd; z++)
                    {
                        int b = blocks[x, y, z];
                        int kind = VoxelRules.Kind(b);
                        if (kind == VoxelRules.None) continue;
                        int mine = kind == VoxelRules.GlassKind ? GlassMesh : kind == VoxelRules.WaterKind ? WaterMesh : SolidMesh;
                        if (mine != which) continue;
                        var p = new Vector3Int(x, y, z);
                        bool water = kind == VoxelRules.WaterKind;
                        bool waterTop = water && VoxelRules.Kind(At(blocks, x, y + 1, z)) != VoxelRules.WaterKind;
                        float depth = 0f;
                        if (water) { int d = 0; while (d < 8 && VoxelRules.Kind(At(blocks, x, y - d, z)) == VoxelRules.WaterKind) d++; depth = d / 8f; }

                        for (int f = 0; f < 6; f++)
                        {
                            int nb = At(blocks, p + N[f]);
                            if (!VoxelRules.FaceShows(b, nb)) continue;
                            // A water surface under open air still shows even next to solid sides lower down.
                            int tile = VoxelRules.Tile(b, f);
                            // Glass/water edge mask: left, right, bottom, top neighbours in this face's plane.
                            float mask = 0f;
                            if (kind == VoxelRules.GlassKind)
                            {
                                if (VoxelRules.Kind(At(blocks, p - R[f])) != kind) mask += 1f;
                                if (VoxelRules.Kind(At(blocks, p + R[f])) != kind) mask += 2f;
                                if (VoxelRules.Kind(At(blocks, p - U[f])) != kind) mask += 4f;
                                if (VoxelRules.Kind(At(blocks, p + U[f])) != kind) mask += 8f;
                            }
                            int start = v.Count;
                            int[] ao = new int[4];
                            Vector3Int outer = p + N[f];
                            for (int k = 0; k < 4; k++)
                            {
                                Vector3 pos = Base[f] + (Vector3)R[f] * CornerR[k] + (Vector3)U[f] * CornerU[k] + p;
                                if (waterTop && pos.y > y + 0.5f) pos.y -= 0.125f;
                                v.Add(pos - new Vector3(x0, 0, z0));
                                uv.Add(new Vector2(CornerR[k], CornerU[k]));
                                data.Add(new Vector4(tile, mask, VoxelRules.Glows(b) ? 1f : 0f, 0f));
                                nrm.Add(N[f]);
                                Vector3Int sR = R[f] * (CornerR[k] == 0 ? -1 : 1), sU = U[f] * (CornerU[k] == 0 ? -1 : 1);
                                ao[k] = water || kind == VoxelRules.GlassKind ? 3 : VoxelRules.CornerAO(
                                    VoxelRules.Occludes(At(blocks, outer + sR)), VoxelRules.Occludes(At(blocks, outer + sU)),
                                    VoxelRules.Occludes(At(blocks, outer + sR + sU)));
                                float s = 0.4f + 0.2f * ao[k];
                                col.Add(new Color(s, s, s, depth));
                            }
                            if (VoxelRules.FlipQuad(ao[0], ao[1], ao[2], ao[3]))
                                tri.AddRange(new[] { start + 1, start, start + 3, start + 1, start + 3, start + 2 });
                            else
                                tri.AddRange(new[] { start, start + 3, start + 2, start, start + 2, start + 1 });
                        }
                    }
            if (v.Count == 0) return null;
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetUVs(2, data); m.SetColors(col);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
#endif
