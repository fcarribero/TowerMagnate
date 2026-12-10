// The portrait bake (PortraitBaker): one full-screen triangle into a small point-filtered render
// texture, a whole number of pixels per art pixel. Mode 0 draws a person standing, as the web's
// drawPortrait does: the idle_01 frame of the look's five layers, stretched into the portrait's
// whole art pixels and tinted by the people shader's layer code (PeopleCommon.hlsl), without the
// light of the tower and without the stress tint. Mode 1 draws one sprite of an atlas (the parked
// vehicle), mirrored when asked. Each portrait pixel reads the centre of one atlas texel, so the
// colors are the art's own. A clear texel stays clear; anything else is opaque, as the people
// shader's alpha clip draws it.
Shader "Hidden/TowerMagnate/PortraitBlit"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PortraitBlit"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"
            #include "PeopleCommon.hlsl"

            // One look: the person of this bake.
            StructuredBuffer<PersonLook> _PortraitLook;
            // The portrait's art pixels (xy) and those of the frame or sprite it shows (zw).
            float4 _PortraitArt;
            // 0 for a person, 1 for one sprite.
            float _PortraitMode;
            // The frame offset from the stand frame (idle_01 is 3).
            float _PortraitFrame;
            // Mode 1: the sprite's index in the atlas and 1 to mirror it.
            float _PortraitSprite;
            float _PortraitFlip;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                output.uv = GetFullScreenTriangleTexCoord(vertexID);
                return output;
            }

            // The centre of one texel of a sprite, given in whole art pixels from its bottom-left corner.
            float4 SpriteTexel(uint sprite, float2 artPixel)
            {
                float4 rect = _UvRects[sprite];
                // rect.xy is the centre of the sprite's bottom-left texel.
                return SAMPLE_TEXTURE2D_LOD(_Atlas, sampler_Atlas, rect.xy + artPixel * _AtlasTexel.xy, 0);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // The portrait's art pixel under this pixel, then the source art pixel it shows, as a
                // canvas drawImage that stretches the source into the portrait without smoothing.
                float2 portraitPixel = min(floor(input.uv * _PortraitArt.xy), _PortraitArt.xy - 1.0);
                float2 source = min(floor((portraitPixel + 0.5) * _PortraitArt.zw / _PortraitArt.xy), _PortraitArt.zw - 1.0);
                float4 color = 0.0;
                if (_PortraitMode < 0.5)
                {
                    PersonLook look = _PortraitLook[0];
                    uint frame = (uint)round(_PortraitFrame);
                    // The same order as StackLayers in PeopleCommon.hlsl: skin under the clothes.
                    StackTexel(color, SpriteTexel(look.skinFrame + frame, source), UnpackRgb(look.skin));
                    StackTexel(color, SpriteTexel(look.pantsFrame + frame, source), UnpackRgb(look.pants));
                    StackTexel(color, SpriteTexel(look.shirtFrame + frame, source), UnpackRgb(look.shirt));
                    StackTexel(color, SpriteTexel(look.hairFrame + frame, source), UnpackRgb(look.hair));
                    StackTexel(color, SpriteTexel(look.fixedFrame + frame, source), 1.0);
                }
                else
                {
                    if (_PortraitFlip > 0.5) source.x = _PortraitArt.z - 1.0 - source.x;
                    color = SpriteTexel((uint)round(_PortraitSprite), source);
                }
                return color.a < 0.5 ? 0.0 : float4(color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
