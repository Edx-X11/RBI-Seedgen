// RBI Blocks & Cel, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Block mesh data (written by the mesher in RBIBlocksBuilder):
//   uv0  where on the face, 0..1        uv2.x atlas tile    uv2.y edge mask (glass)    uv2.z glows
//   colour.rgb corner shade (ambient occlusion)            colour.a water depth below this face (0..1 = 0..8 blocks)
#ifndef RBI_VOXEL_INCLUDED
#define RBI_VOXEL_INCLUDED

sampler2D _Atlas;
float4 _Atlas_TexelSize;
float _AtlasColumns, _AtlasRows, _TilePixels;

// A pixel-exact atlas lookup: snap to the tile's pixels so neighbouring tiles never bleed in.
float4 rbiv_tile(float tile, float2 faceUV, float2 scroll)
{
    float col = fmod(tile, _AtlasColumns), row = floor(tile / _AtlasColumns);
    float2 px = floor(frac(faceUV + scroll) * _TilePixels - 0.0001) + 0.5;
    float2 uv = (float2(col, _AtlasRows - 1 - row) * _TilePixels + px) / (float2(_AtlasColumns, _AtlasRows) * _TilePixels);
    return tex2Dlod(_Atlas, float4(uv, 0, 0));
}

// Glass and water edge mask: 4 bits (left, right, bottom, top) set where the next block is NOT the same kind.
float rbiv_frame(float mask, float2 faceUV, float width)
{
    float m = mask;
    float l = fmod(m, 2.0); m = floor(m / 2.0);
    float r = fmod(m, 2.0); m = floor(m / 2.0);
    float b = fmod(m, 2.0); m = floor(m / 2.0);
    float t = fmod(m, 2.0);
    float e = max(max(l * step(faceUV.x, width), r * step(1.0 - width, faceUV.x)),
                  max(b * step(faceUV.y, width), t * step(1.0 - width, faceUV.y)));
    return e;
}
#endif
