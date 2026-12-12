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
#define TOWER_ART_PIXEL (1.0 / 12.0)

// Frame rects of the batch's atlas: u0, v0, u1, v1, pulled half a texel inside the frame.
StructuredBuffer<float4> _UvRects;
TEXTURE2D(_Atlas);
SAMPLER(sampler_Atlas);
// 1 / width, 1 / height, width, height of _Atlas.
float4 _AtlasTexel;
// 0 by day, 1 by night: how much of the night look the sky shows (FrameGlobals).
float _NightWeight;
// SceneLighting: the least light a camera-facing face gets, LightKeys.BackWallFloor as linear multipliers.
float3 _BackWallTint;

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

// A lit texel, as NightGlow.IsLit: its sprite has night art of its own (the night index differs from
// the day one), its night texel is not darker than its day texel at the same place (each sRGB channel
// within one step) and its night sRGB luminance is over 0.6. The lights-on night sprites equal their
// day sprites; the darker night sprites and the sprites with no night art are never lit.
#define TOWER_NIGHT_LIT_LUMINANCE 0.6
#define TOWER_NIGHT_LIT_TOLERANCE (1.0 / 255.0)
// NightGlow.EmissionLuminance and EmissionGain: a lit texel brighter than this adds its color times
// _NightWeight times the gain, past 2 in the HDR target at full night, so bloom sees the lamps and the
// glass (the brightest channel of such a texel is at least 0.69 linear, times 3 is 2.08).
#define TOWER_NIGHT_EMISSION_LUMINANCE 0.85
#define TOWER_NIGHT_EMISSION_GAIN 3.0
bool NightLit(uint daySprite, uint nightSprite, float4 day, float4 night)
{
    if (_NightWeight <= 0.0 || daySprite == nightSprite || night.a < 0.5) return false;
    float3 nightSrgb = LinearToSRGB(night.rgb);
    float3 daySrgb = day.a < 0.5 ? 0.0 : LinearToSRGB(day.rgb);
    float nightLuma = dot(nightSrgb, float3(0.2126, 0.7152, 0.0722));
    return nightLuma > TOWER_NIGHT_LIT_LUMINANCE && all(nightSrgb >= daySrgb - (TOWER_NIGHT_LIT_TOLERANCE + 1e-4));
}

float3 NightEmission(float4 night)
{
    float nightLuma = dot(LinearToSRGB(night.rgb), float3(0.2126, 0.7152, 0.0722));
    return nightLuma > TOWER_NIGHT_EMISSION_LUMINANCE ? night.rgb * (_NightWeight * TOWER_NIGHT_EMISSION_GAIN) : 0.0;
}

// NightGlow.EffectGlowLuminance and EffectGlowLevel: an unlit event effect's texel (fire, flames)
// brighter than this has its brightest channel lifted to the level, past the bloom threshold. The other
// channels stay, so the drawn color keeps its hue (the lifted channel was the one nearest 1) and the
// halo takes the flame's color. A fire is a light at any hour, so this does not follow _NightWeight.
// Darker texels (smoke) keep their art color.
#define TOWER_EFFECT_GLOW_LUMINANCE 0.6
#define TOWER_EFFECT_GLOW_LEVEL 3.0
float3 EffectEmission(float3 albedo)
{
    float luma = dot(LinearToSRGB(albedo), float3(0.2126, 0.7152, 0.0722));
    if (luma <= TOWER_EFFECT_GLOW_LUMINANCE) return 0.0;
    float brightest = max(albedo.r, max(albedo.g, albedo.b));
    return float3(albedo >= brightest) * (TOWER_EFFECT_GLOW_LEVEL - brightest);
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
// SampleSH reads in the instanced and indirect draws too (checked in Task 28). A camera-facing face
// (the back wall and what is drawn on it) never gets less than _BackWallTint, per channel: the night
// and dusk sprites already carry their darkening, so the key only tints them (LightKeys.BackWallTint;
// the dev `light` override scales it, LightKeys.BackWallFloor).
float3 TowerLight(float3 normalWS)
{
    Light light = GetMainLight();
    float backWall = max(dot(float3(0.0, 0.0, -1.0), light.direction), 1e-3);
    float3 diffuse = light.color * saturate(dot(normalWS, light.direction)) / backWall;
    float3 ambient = max(SampleSH(normalWS), 0.0);
    float3 lit = min(1.0, diffuse + ambient);
    if (normalWS.z < -0.5) lit = max(lit, _BackWallTint);
    return lit;
}

float3 TowerLit(float3 albedo, float3 normalWS, float3 emission)
{
    return albedo * TowerLight(normalWS) + emission;
}

// CarRecord.DepartHold and BoxT: a car that leaves a stop with its doors open, and its riders, wait
// at the stop for that share of the frame while the doors close, then speed up from rest; a car that
// arrives at a stop slows to rest there. Cubic Hermite segments whose end speeds match the even speed
// of the frames in between.
#define CAR_DEPART_HOLD 0.4
float CarBoxT(bool departs, bool arrives, float t)
{
    if (!departs && !arrives) return t;
    float u = saturate(departs ? (t - CAR_DEPART_HOLD) / (1.0 - CAR_DEPART_HOLD) : t);
    float u2 = u * u;
    float u3 = u2 * u;
    if (departs && arrives) return 3.0 * u2 - 2.0 * u3;
    if (departs) return -2.0 * u3 + 3.0 * u2 + (1.0 - CAR_DEPART_HOLD) * (u3 - u2);
    return -u3 + u2 + u;
}

#endif
