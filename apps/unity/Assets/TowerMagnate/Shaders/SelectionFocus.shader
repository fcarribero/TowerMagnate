// The selection focus (SelectionFocusRenderer): while a person or a unit is selected, the rest of
// the scene is drawn again from URP's opaque copy, blurred and a little darker. One instance per
// rectangle of _Rects (x, y, width, height in world units on the tower front, z = 0); the renderer
// lays them around the selected unit, so the unit and the people in it keep the image they were
// drawn with. For a person the rectangles cover the whole view and the person is drawn again over
// them (People.shader, queue Transparent-1).
// Queue Transparent-2 is after the opaque copy and before every transparent: the clouds, the heat
// overlay, the rain, the stress view and the markers draw over the blurred image as before. The
// depth of field still runs after it. It ignores depth and writes none.
Shader "Hidden/TowerMagnate/SelectionFocus"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-2" }

        Pass
        {
            Name "SelectionFocus"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #define TAPS 16
            // The golden angle in radians: the taps spiral out over a disc.
            #define GOLDEN_ANGLE 2.39996323

            float4 _Rects[4];
            // How much light is kept outside the focus (1 is none taken).
            float _Brightness;
            // The blur's radius in screen pixels.
            float _BlurPixels;

            struct Attributes
            {
                float3 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                float4 rect = _Rects[input.instanceID];
                float3 positionWS = float3(rect.xy + input.positionOS.xy * rect.zw, 0.0);
                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 step = _BlurPixels / _ScaledScreenParams.xy;
                float3 sum = SampleSceneColor(uv);
                float weight = 1.0;
                [unroll]
                for (int tap = 0; tap < TAPS; tap++)
                {
                    float radius = sqrt((tap + 0.5) / TAPS);
                    float angle = tap * GOLDEN_ANGLE;
                    float2 offset = float2(cos(angle), sin(angle)) * radius;
                    // A gaussian falloff over the disc, so the edge taps count least.
                    float w = exp(-2.0 * radius * radius);
                    sum += SampleSceneColor(uv + offset * step) * w;
                    weight += w;
                }
                return float4(sum / weight * _Brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
