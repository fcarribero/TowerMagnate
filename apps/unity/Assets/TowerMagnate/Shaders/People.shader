// Every drawn person in one instanced draw. Each instance is a PersonRecord: the vertex shader lerps
// it from its from to its to position by _LerpT, moves people inside units with InsideLook on
// _AnimMs, picks the depth from the mode and the frame from the mode, the column and the clock
// (PeopleFrames.hlsl), and stretches the 12 by 24 frame by the look's scale with the feet as the anchor. The fragment shader stacks the five
// layers of the frame (pants, shirt, skin, hair, fixed), tints the first four with the look's
// colors, alpha-clips and applies the wedding guest tint. The placement and the tint
// code live in PeopleCommon.hlsl, which the portrait bake shares.
Shader "TowerMagnate/People"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "People"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"
            #include "PeopleCommon.hlsl"

            StructuredBuffer<PersonRecord> _People;
            StructuredBuffer<PersonLook> _Looks;
            // 0 at a frame's FromStep, 1 at its Step (RenderClock.T).
            float _LerpT;
            // AnimationClock.WrappedMs.
            float _AnimMs;
            // The record of instance 0. Always 0 for the crowd; SelectionFocusRenderer draws one
            // instance from the selected person's record with its own material.
            uint _FirstInstance;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Art pixels from the frame's bottom-left corner, mirrored for a person facing left.
                float2 artPixels : TEXCOORD0;
                // Look index, frame offset, record bits.
                nointerpolation uint3 data : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                PersonRecord person = _People[input.instanceID + _FirstInstance];
                PersonLook look = _Looks[person.look];
                float3 positionWS;
                float2 artPixels;
                uint frame;
                if (!PlacePerson(person, look, input.positionOS, input.uv, _LerpT, _AnimMs, positionWS, artPixels, frame))
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    output.artPixels = 0.0;
                    output.data = 0u;
                    return output;
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.artPixels = artPixels;
                output.data = uint3(person.look, frame, person.bits);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                PersonLook look = _Looks[input.data.x];
                float4 color = StackLayers(look, input.data.y, input.artPixels);
                clip(color.a - 0.5);
                color.rgb = PersonTint(color.rgb, input.data.z);
                return float4(TowerLit(color.rgb, float3(0.0, 0.0, -1.0), 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
