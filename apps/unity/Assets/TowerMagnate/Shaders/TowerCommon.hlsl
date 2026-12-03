#ifndef TOWER_COMMON_INCLUDED
#define TOWER_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "PixelArt.hlsl"

// Matches BoxInstance in Core/Render/InstanceData.cs: 48 bytes.
struct BoxInstance
{
    float3 boxMin;
    float3 boxMax;
    uint backSprite;
    uint nightSprite;
    uint sideColor;
    uint flags;
    uint shade;
    uint pad;
};

// Matches QuadInstance in Core/Render/InstanceData.cs: 36 bytes, nine 4-byte fields.
struct QuadInstance
{
    float3 origin;
    float2 size;
    uint sprite;
    uint tint;
    uint flags;
    float startMs;
};

#define TOWER_NO_SPRITE 0xFFFFFFFFu
#define TOWER_OPEN_FRONT 1u
#define TOWER_NIGHT_EMISSIVE 2u
#define TOWER_FLAT_BACK 4u
#define TOWER_CLOSED_SOLID 8u
#define TOWER_QUAD_FLIP_X 1u
#define TOWER_QUAD_SHADED 2u
#define TOWER_QUAD_FLAT 4u
#define TOWER_QUAD_CHECKER 8u
#define TOWER_QUAD_CROPPED 16u
#define TOWER_QUAD_REVEAL 32u
#define TOWER_QUAD_NIGHT_SPRITE 64u
#define TOWER_QUAD_UNLIT 128u

// INTERIOR_SHADE_COLOR (#10183a), sRGB: the shade laid over a furnished room.
#define TOWER_ROOM_SHADE float3(16.0 / 255.0, 24.0 / 255.0, 58.0 / 255.0)

#define TOWER_FACE_FRONT 0
#define TOWER_FACE_BACK 1
#define TOWER_FACE_LEFT 2
#define TOWER_FACE_RIGHT 3
#define TOWER_FACE_TOP 4
#define TOWER_FACE_BOTTOM 5

// World units per art pixel.
#define TOWER_ART_PIXEL 0.125

// Frame rects of the batch's atlas: u0, v0, u1, v1, pulled half a texel inside the frame.
StructuredBuffer<float4> _UvRects;
TEXTURE2D(_Atlas);
SAMPLER(sampler_Atlas);
// 1 / width, 1 / height, width, height of _Atlas.
float4 _AtlasTexel;
// 0 by day, 1 by night: how much of the night look the sky shows (FrameGlobals).
float _NightWeight;

float4 UnpackRgba(uint packed)
{
    float4 srgb = float4(packed & 0xFFu, (packed >> 8) & 0xFFu, (packed >> 16) & 0xFFu, packed >> 24) / 255.0;
    return float4(SRGBToLinear(srgb.rgb), srgb.a);
}

// The atlas UV of a point inside a sprite, given in art pixels from the sprite's bottom-left corner.
// The point repeats every sprite width and height, so a long run shows the tile over and over.
float2 SpriteUv(uint sprite, float2 artPixels)
{
    float4 rect = _UvRects[sprite];
    float2 texel = _AtlasTexel.xy;
    float2 spriteSize = round((rect.zw - rect.xy) / texel) + 1.0;
    float2 wrapped = artPixels - spriteSize * floor(artPixels / spriteSize);
    // rect.xy is the centre of the frame's bottom-left texel.
    float2 uv = rect.xy + (wrapped - 0.5) * texel;
    uv = PixelArtUv(uv, texel);
    return clamp(uv, rect.xy, rect.zw);
}

// The day and the night texel of a sprite pair, and their blend by _NightWeight. Both are sampled on
// every pixel, so the derivatives in PixelArtUv stay outside flow control.
float4 SampleSpritePair(uint daySprite, uint nightSprite, float2 artPixels, out float4 day, out float4 night)
{
    day = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(daySprite, artPixels));
    night = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(nightSprite, artPixels));
    return lerp(day, night, _NightWeight);
}

// The glow of a lit window: a night texel brighter than 0.6 (sRGB luminance) whose day texel at the
// same place is darker by more than 0.2 shines at 2.5 times its color, scaled by _NightWeight, so it
// reaches past 1 in the HDR target for bloom.
#define TOWER_NIGHT_GLOW 2.5
float3 NightEmission(float4 day, float4 night)
{
    if (_NightWeight <= 0.0 || night.a < 0.5) return 0.0;
    float nightLuma = dot(LinearToSRGB(night.rgb), float3(0.2126, 0.7152, 0.0722));
    float dayLuma = day.a < 0.5 ? 0.0 : dot(LinearToSRGB(day.rgb), float3(0.2126, 0.7152, 0.0722));
    if (nightLuma <= 0.6 || nightLuma - dayLuma < 0.2) return 0.0;
    return night.rgb * (_NightWeight * TOWER_NIGHT_GLOW);
}

float4 SampleSprite(uint daySprite, uint nightSprite, float2 artPixels)
{
    float4 day = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(daySprite, artPixels));
    if (_NightWeight <= 0.0) return day;
    float4 night = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(nightSprite, artPixels));
    return lerp(day, night, _NightWeight);
}

// The shade over a furnished room (BoxInstance.Shade): the day alpha in the low byte, the night alpha in
// the next, blended by _NightWeight. Mixed in sRGB, as the web lays a translucent rectangle over the room.
float3 ApplyRoomShade(float3 linearColor, uint shade)
{
    if (shade == 0u) return linearColor;
    float alpha = lerp((shade & 0xFFu) / 255.0, ((shade >> 8) & 0xFFu) / 255.0, _NightWeight);
    return SRGBToLinear(lerp(LinearToSRGB(linearColor), TOWER_ROOM_SHADE, alpha));
}

// The main light and the ambient, with the diffuse term normalized to the back wall: a surface facing
// the camera (normal -z) gets exactly the light's color, so at noon the art keeps its exact colors.
// Side walls, floors and ceilings come out darker, down to the ambient times their color. SceneLighting
// sets both by sky phase; the ambient is a flat probe of the sky's horizon color times 0.35, which
// SampleSH reads in the instanced and indirect draws too (checked in Task 28).
float3 TowerLit(float3 albedo, float3 normalWS, float3 emission)
{
    Light light = GetMainLight();
    float backWall = max(dot(float3(0.0, 0.0, -1.0), light.direction), 1e-3);
    float3 diffuse = light.color * saturate(dot(normalWS, light.direction)) / backWall;
    float3 ambient = max(SampleSH(normalWS), 0.0);
    return albedo * min(1.0, diffuse + ambient) + emission;
}

// CarRecord.DepartHold and BoxT: a car that leaves a stop with its doors open, and its riders, wait
// at the stop for that share of the frame while the doors close, and move over the rest.
#define CAR_DEPART_HOLD 0.4
float CarBoxT(bool departs, float t)
{
    return departs ? saturate((t - CAR_DEPART_HOLD) / (1.0 - CAR_DEPART_HOLD)) : t;
}

#endif
