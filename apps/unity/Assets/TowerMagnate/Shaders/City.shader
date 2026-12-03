// The city behind the tower: three skyline planes and the hills, each one quad on its own far plane
// that the CPU stretches over the view at that depth. The plane's art repeats sideways, scaled by
// CityLayout.PlaneScale so it keeps its art size on screen, and stands on y = 0; below its bottom row
// the bottom row goes on down, so no ground shows between the planes. The day, dusk and night strips
// are mixed by the sky phase, then the color fades toward the sky's horizon by the plane's fade. Unlit:
// the night strips carry the night look.
Shader "TowerMagnate/City"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "City"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"

            // Matches CityPlane in Scene/Sky/CityRenderer.cs: 48 bytes.
            struct CityPlane
            {
                float3 origin;
                float2 size;
                float scale;
                float offsetPixels;
                float fade;
                uint daySprite;
                uint duskSprite;
                uint nightSprite;
                float heightPixels;
            };

            StructuredBuffer<CityPlane> _CityPlanes;
            // The sky's horizon color of the phase, sRGB 0 to 1.
            float4 _CityHorizon;
            // PhaseWeight of day, dusk and night.
            float4 _CityWeights;

            struct Attributes
            {
                float3 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                nointerpolation uint instance : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                CityPlane plane = _CityPlanes[input.instanceID];
                float3 positionWS = plane.origin + float3(input.positionOS.xy * plane.size, 0.0);
                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.instance = input.instanceID;
                return output;
            }

            // SpriteUv with the screen-pixel width of a texel taken from the unwrapped art position, so the
            // snap holds across the seam where the strip repeats (a wrapped coordinate jumps there, and its
            // derivative with it). The samples take level 0 explicitly: a sampler that reads the UV
            // derivative (anisotropic filtering) would average across the atlas on the seam's pixels.
            float2 StripUv(uint sprite, float2 art, float2 texelsPerPixel)
            {
                float4 rect = _UvRects[sprite];
                float2 texel = _AtlasTexel.xy;
                float2 spriteSize = round((rect.zw - rect.xy) / texel) + 1.0;
                float2 wrapped = art - spriteSize * floor(art / spriteSize);
                float2 px = rect.xy / texel + (wrapped - 0.5);
                float2 seam = floor(px + 0.5);
                px = seam + clamp((px - seam) / max(texelsPerPixel, 1e-5), -0.5, 0.5);
                return clamp(px * texel, rect.xy, rect.zw);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                CityPlane plane = _CityPlanes[input.instance];
                // Art pixels of the strip: x repeats from the plane's offset, y from its bottom at y = 0.
                float2 art = input.positionWS.xy / (plane.scale * TOWER_ART_PIXEL);
                art.x += plane.offsetPixels;
                float above = art.y;
                art.y = max(art.y, 0.5);
                float2 texelsPerPixel = fwidth(input.positionWS.xy / (plane.scale * TOWER_ART_PIXEL));
                float4 day = SAMPLE_TEXTURE2D_LOD(_Atlas, sampler_Atlas, StripUv(plane.daySprite, art, texelsPerPixel), 0);
                float4 dusk = SAMPLE_TEXTURE2D_LOD(_Atlas, sampler_Atlas, StripUv(plane.duskSprite, art, texelsPerPixel), 0);
                float4 night = SAMPLE_TEXTURE2D_LOD(_Atlas, sampler_Atlas, StripUv(plane.nightSprite, art, texelsPerPixel), 0);
                clip(plane.heightPixels - above);
                float4 color = day * _CityWeights.x + dusk * _CityWeights.y + night * _CityWeights.z;
                clip(color.a - 0.5);
                float3 srgb = lerp(LinearToSRGB(color.rgb), _CityHorizon.rgb, plane.fade);
                return float4(SRGBToLinear(srgb), 1.0);
            }
            ENDHLSL
        }
    }
}
